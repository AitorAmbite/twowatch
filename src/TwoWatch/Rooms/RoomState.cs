using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using TwoWatch.Data;

namespace TwoWatch.Rooms;

public record Note(string Name, string Text, DateTime AtUtc);

public record RoomSnapshot(
    int Rev, string[] Queue, int Index, bool IsPlaying, double Position, string[] Online, Note[] Notes, string[] Titles)
{
    public string? VideoId => Index >= 0 && Index < Queue.Length ? Queue[Index] : null;
    public bool FumaVisible { get; init; }
    public int FumaCorner { get; init; } // 0 = abajo-der, 1 = abajo-izq, 2 = arriba-izq, 3 = arriba-der
}

/// <summary>Estado único de la sala, en memoria y compartido por todas las conexiones.</summary>
public class RoomState(IServiceScopeFactory scopes, IHttpClientFactory http, IHubContext<RoomHub, IRoomClient> hub, ILogger<RoomState> log)
{
    private const int MaxQueue = 50, MaxNotes = 50;
    private readonly object gate = new();
    private readonly List<string> queue = [];
    private readonly List<Note> notes = [];
    private readonly Dictionary<string, string> online = []; // connectionId -> nombre
    private readonly Dictionary<string, string> titles = []; // videoId -> título de YouTube
    private int index = -1;
    private int rev; // sube al cambiar de vídeo: los clientes solo recargan el reproductor si cambia
    private bool playing;
    private bool fumaVisible;
    private int fumaCorner;
    private double position;
    private DateTime updatedAt = DateTime.UtcNow;

    /// <summary>Recupera lista y vídeo actual de la base de datos (tras un reinicio). Arranca en pausa.</summary>
    public void Load()
    {
        using var scope = scopes.CreateScope();
        var save = scope.ServiceProvider.GetRequiredService<AppDb>().RoomSaves.Find(1);
        if (save is null) return;
        var ids = JsonSerializer.Deserialize<string[]>(save.QueueJson) ?? [];
        lock (gate)
        {
            queue.AddRange(ids.Where(YouTubeId.IsValid).Take(MaxQueue));
            index = queue.Count == 0 ? -1 : Math.Clamp(save.Index, 0, queue.Count - 1);
            playing = false; position = 0; updatedAt = DateTime.UtcNow; rev = 1;
        }
    }

    private void Persist()
    {
        string json; int idx;
        lock (gate) { json = JsonSerializer.Serialize(queue); idx = index; }
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var save = db.RoomSaves.Find(1);
        if (save is null) db.RoomSaves.Add(save = new RoomSave());
        save.QueueJson = json; save.Index = idx;
        db.SaveChanges();
    }

    private readonly SemaphoreSlim fetching = new(1, 1);
    private readonly Dictionary<string, DateTime> failedUntil = []; // caché negativa: no reintentar al instante

    /// <summary>Busca (sin clave de API, vía oEmbed) los títulos que falten y avisa a los clientes.</summary>
    public async Task FetchTitlesAsync()
    {
        if (!await fetching.WaitAsync(0)) return; // ya hay una búsqueda en curso
        try
        {
            var client = http.CreateClient("youtube");
            // Repite mientras queden vídeos sin título (p. ej. añadidos durante la búsqueda).
            for (var pass = 0; pass < 5; pass++)
            {
                string[] missing;
                lock (gate)
                    missing = queue.Where(id => !titles.ContainsKey(id)
                        && failedUntil.GetValueOrDefault(id) < DateTime.UtcNow).Distinct().ToArray();
                if (missing.Length == 0) return;
                var found = false;
                foreach (var id in missing)
                {
                    string title = "";
                    try
                    {
                        using var doc = await JsonDocument.ParseAsync(await client.GetStreamAsync(
                            $"https://www.youtube.com/oembed?format=json&url=https://www.youtube.com/watch?v={id}"));
                        title = Clean(doc.RootElement.GetProperty("title").GetString());
                    }
                    catch (Exception e) { log.LogDebug(e, "Sin título para {Id}", id); }
                    lock (gate)
                    {
                        if (!queue.Contains(id)) continue; // la lista cambió mientras tanto
                        if (title.Length == 0) failedUntil[id] = DateTime.UtcNow.AddMinutes(10);
                        else { titles[id] = title; found = true; }
                    }
                }
                if (found) await hub.Clients.All.State(Snapshot());
            }
        }
        catch (Exception e) { log.LogWarning(e, "Fallo al obtener títulos"); }
        finally { fetching.Release(); }
    }

    /// <summary>Quita caracteres de control/bidi y recorta sin partir pares subrogados.</summary>
    private static string Clean(string? t)
    {
        var chars = (t ?? "").Where(c => !char.IsControl(c) && c is not ('\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069')));
        var r = new string(chars.ToArray()).Trim();
        if (r.Length > 200) { r = r[..200]; if (char.IsHighSurrogate(r[^1])) r = r[..^1]; }
        return r;
    }

    private double PositionNow() => playing ? position + (DateTime.UtcNow - updatedAt).TotalSeconds : position;

    public RoomSnapshot Snapshot()
    {
        lock (gate)
            return new(rev, queue.ToArray(), index, playing, PositionNow(),
                online.Values.Distinct().Order().ToArray(), notes.ToArray(),
                queue.Select(id => titles.GetValueOrDefault(id, "")).ToArray()) { FumaVisible = fumaVisible, FumaCorner = fumaCorner };
    }

    public void ToggleFuma()
    {
        lock (gate)
        {
            fumaVisible = !fumaVisible;
            // Al asomar, esquina aleatoria distinta de la anterior.
            if (fumaVisible) fumaCorner = (fumaCorner + Random.Shared.Next(1, 4)) % 4;
        }
    }

    public void Connect(string connectionId, string name) { lock (gate) online[connectionId] = name; }
    public void Disconnect(string connectionId) { lock (gate) online.Remove(connectionId); }

    public bool Add(string id)
    {
        lock (gate)
        {
            if (queue.Count >= MaxQueue) return false;
            queue.Add(id);
            if (queue.Count == 1 || index < 0) SelectLocked(queue.Count - 1);
        }
        Persist();
        return true;
    }

    private bool SelectLocked(int i)
    {
        if (i < 0 || i >= queue.Count) return false;
        index = i; rev++; playing = true; position = 0; updatedAt = DateTime.UtcNow;
        return true;
    }

    public bool Select(int i)
    {
        bool ok;
        lock (gate) ok = SelectLocked(i);
        if (ok) Persist();
        return ok;
    }

    public void Clear()
    {
        lock (gate)
        {
            queue.Clear(); titles.Clear(); failedUntil.Clear();
            index = -1; rev++; playing = false; position = 0; updatedAt = DateTime.UtcNow;
        }
        Persist();
    }

    public bool Next()
    {
        bool ok;
        lock (gate) ok = queue.Count > 1 && SelectLocked((index + 1) % queue.Count);
        if (ok) Persist();
        return ok;
    }

    public void SetPlayback(bool isPlaying, double pos)
    {
        lock (gate)
        {
            playing = isPlaying;
            position = double.IsFinite(pos) ? Math.Clamp(pos, 0, 60 * 60 * 24) : 0;
            updatedAt = DateTime.UtcNow;
        }
    }

    public Note AddNote(string name, string text)
    {
        var note = new Note(name, text, DateTime.UtcNow);
        lock (gate)
        {
            notes.Add(note);
            if (notes.Count > MaxNotes) notes.RemoveAt(0);
        }
        return note;
    }
}
