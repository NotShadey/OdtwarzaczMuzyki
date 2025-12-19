using System.Collections.Generic;

namespace MuzykaApp.Models
{
    public class AppState
    {
        public double Volume { get; set; }
        public string LastPlayedFilePath { get; set; }
        public List<Playlist> Playlists { get; set; } = new();
        public List<Track> RecentTracks { get; set; } = new();
    }
}