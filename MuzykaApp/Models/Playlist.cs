using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace MuzykaApp.Models
{
    public class Playlist : ObservableObject
    {
        private string _name;
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        public ObservableCollection<Track> Tracks { get; set; } = new();

        public Playlist()
        {
            _name = "Nowa playlista";
        }
    }
}