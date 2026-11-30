using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TwoWatch.Rooms;

public interface IRoomClient
{
    Task State(RoomSnapshot snapshot);           // cambios de lista/vídeo/presencia
    Task Playback(bool isPlaying, double position); // play/pausa/seek de otro usuario
    Task NoteAdded(Note note);
    Task Heart(string name);
}

[Authorize]
public class RoomHub(RoomState room) : Hub<IRoomClient>
{
    private string UserName => Context.User?.Identity?.Name ?? "?";

    public override async Task OnConnectedAsync()
    {
        room.Connect(Context.ConnectionId, UserName);
        await Clients.All.State(room.Snapshot());
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        room.Disconnect(Context.ConnectionId);
        await Clients.All.State(room.Snapshot());
        await base.OnDisconnectedAsync(exception);
    }

    public RoomSnapshot GetState() => room.Snapshot();

    public async Task<bool> AddVideo(string url)
    {
        var id = YouTubeId.Parse(url);
        if (id is null || !room.Add(id)) return false;
        await Clients.All.State(room.Snapshot());
        _ = room.FetchTitlesAsync();
        return true;
    }

    public async Task Select(int index)
    {
        if (room.Select(index)) await Clients.All.State(room.Snapshot());
    }

    public async Task Clear()
    {
        room.Clear();
        await Clients.All.State(room.Snapshot());
    }

    public async Task Next()
    {
        if (room.Next()) await Clients.All.State(room.Snapshot());
    }

    /// <summary>Play/pausa/seek: se reenvía a los demás (el emisor ya lo aplicó localmente).</summary>
    public async Task SetPlayback(bool isPlaying, double position)
    {
        room.SetPlayback(isPlaying, position);
        await Clients.Others.Playback(isPlaying, position);
    }

    public async Task SendNote(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length is 0 or > 200) return;
        await Clients.All.NoteAdded(room.AddNote(UserName, text));
    }

    public Task SendHeart() => Clients.All.Heart(UserName);

    public async Task ToggleFuma()
    {
        if (!string.Equals(UserName, "aitor", StringComparison.OrdinalIgnoreCase))
            throw new HubException("Solo aitor puede asomar u ocultar a Fuma.");

        room.ToggleFuma();
        await Clients.All.State(room.Snapshot());
    }
}
