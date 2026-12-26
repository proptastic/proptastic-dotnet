// The invariant page's code: a playlist that holds at most five songs, and what a listener does
// to it.
namespace Patterns

/// Songs queued to play next, at most five.
type Playlist = string list

module Playlist =
    let limit = 5

    // snippet: fsharp-playlist
    let add song (playlist: Playlist) : Playlist =
        if List.length playlist <= limit then
            playlist @ [ song ]
        else
            playlist

    let remove song (playlist: Playlist) : Playlist =
        match List.tryFindIndex ((=) song) playlist with
        | Some at -> List.removeAt at playlist
        | None -> playlist
    // end snippet

// snippet: fsharp-playlist-change
/// One thing a listener does to the playlist.
type PlaylistChange =
    | AddSong of song: string
    | RemoveSong of song: string

module PlaylistChange =
    let apply playlist change =
        match change with
        | AddSong song -> playlist |> Playlist.add song
        | RemoveSong song -> playlist |> Playlist.remove song
// end snippet
