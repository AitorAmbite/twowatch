using System.Text.Json;
using TwoWatch.Data;

namespace TwoWatch.Rooms;

public record Note(string Name, string Text, DateTime AtUtc);

public record RoomSnapshot(
    int Rev, string[] Queue, int Index, bool IsPlaying, double Position, string[] Online, Note[] Notes)
{
    public string? VideoId => Index >= 0 && Index < Queue.Length ? Queue[Index] : null;
}

/// <summary>Estado único de la sala, en memoria y compartido por todas las conexiones.</summary>
public class RoomState(IServiceScopeFactory scopes)
{
    private const int MaxQueue = 50, MaxNotes = 50;
    private readonly object gate = new();
    private readonly List<string> queue = [];
    private readonly List<Note> notes = [];
    private readonly Dictionary<string, string> online = []; // connectionId -> nombre
    private int index = -1;
    private int rev; // sube al cambiar de vídeo: los clientes solo recargan el reproductor si cambia
    private bool playing;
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

    private double PositionNow() => playing ? position + (DateTime.UtcNow - updatedAt).TotalSeconds : position;

    public RoomSnapshot Snapshot()
    {
        lock (gate)
            return new(rev, queue.ToArray(), index, playing, PositionNow(),
                online.Values.Distinct().Order().ToArray(), notes.ToArray());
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
