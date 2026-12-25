// The invariant page's code: a playlist that holds at most five songs, and what a listener does to it.
namespace Patterns;

/// <summary>Songs queued to play next, at most five.</summary>
public sealed class Playlist
{
    public const int Limit = 5;

    private readonly List<string> songs = [];

    // snippet: playlist
    public void Add(string song)
    {
        if (songs.Count <= Limit)
        {
            songs.Add(song);
        }
    }

    public void Remove(string song) => songs.Remove(song);

    public int Count => songs.Count;
    // end snippet
}

// snippet: playlist-change
/// <summary>One thing a listener does to the playlist.</summary>
public abstract record PlaylistChange
{
    public abstract void ApplyTo(Playlist playlist);
}

public sealed record AddSong(string Song) : PlaylistChange
{
    public override void ApplyTo(Playlist playlist) => playlist.Add(Song);
}

public sealed record RemoveSong(string Song) : PlaylistChange
{
    public override void ApplyTo(Playlist playlist) => playlist.Remove(Song);
}
// end snippet
