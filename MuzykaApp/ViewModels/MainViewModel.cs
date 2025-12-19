using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MuzykaApp.Models;
using MuzykaApp.Services;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace MuzykaApp.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        private readonly AudioPlayerService _player = new();
        private readonly StateService _stateService = new();
        private FileSystemWatcher _musicWatcher;
        private const int RecentLimit = 100;
        private const string ComputerPlaylistName = "Wczytane z komputera";

        public ObservableCollection<Track> Tracks { get; } = new();
        public ObservableCollection<Track> RecentTracks { get; } = new();
        public ICollectionView TracksView { get; }
        public ObservableCollection<Playlist> Playlists { get; } = new();
        public ObservableCollection<Playlist> AvailablePlaylistsForRemove { get; } = new();

        private Playlist _selectedPlaylist;
        public Playlist SelectedPlaylist
        {
            get => _selectedPlaylist;
            set => SetProperty(ref _selectedPlaylist, value);
        }

        private Playlist _selectedPlaylistForAdd;
        public Playlist SelectedPlaylistForAdd
        {
            get => _selectedPlaylistForAdd;
            set => SetProperty(ref _selectedPlaylistForAdd, value);
        }

        private Playlist _selectedPlaylistForRemove;
        public Playlist SelectedPlaylistForRemove
        {
            get => _selectedPlaylistForRemove;
            set => SetProperty(ref _selectedPlaylistForRemove, value);
        }

        private double _volume = 0.5;
        public double Volume
        {
            get => _volume;
            set
            {
                if (SetProperty(ref _volume, value))
                {
                    _player.SetVolume(value);
                    SaveState();
                }
            }
        }

        private double _selectedTrackLength;
        public double SelectedTrackLength
        {
            get => _selectedTrackLength;
            set => SetProperty(ref _selectedTrackLength, value);
        }

        public string PositionString => TimeSpan.FromSeconds(Position).ToString(@"mm\:ss");


        public IRelayCommand PlayPauseCommand { get; }
        public IRelayCommand NextCommand { get; }
        public IRelayCommand PreviousCommand { get; }
        public IRelayCommand OpenFilesCommand { get; }
        public IRelayCommand CreatePlaylistCommand { get; }
        public IRelayCommand AddToPlaylistCommand { get; }
        public IRelayCommand RemoveFromPlaylistCommand { get; }
        public IRelayCommand DeletePlaylistCommand { get; }
        public IRelayCommand AddToSelectedPlaylistCommand { get; }
        public IRelayCommand RemoveFromSelectedPlaylistCommand { get; }

        public MainViewModel()
        {
            TracksView = CollectionViewSource.GetDefaultView(RecentTracks);

            Playlists.CollectionChanged += Playlists_CollectionChanged;
            RecentTracks.CollectionChanged += (s, e) => UpdateCommands();
            Tracks.CollectionChanged += (s, e) => UpdateCommands();

            LoadState();
            EnsureComputerPlaylistSynced();

            _player.PositionChanged += pos =>
            {
                Application.Current.Dispatcher.Invoke(() => UpdatePositionFromPlayer(pos));
            };

            _player.TrackLengthChanged += len =>
            {
                SelectedTrackLength = len;
                OnPropertyChanged(nameof(SelectedTrackLength));
            };

            _player.MediaEnded += () => Application.Current.Dispatcher.Invoke(() => PlayNextInSelectedPlaylist());

            PlayPauseCommand = new RelayCommand(() =>
            {
                if (IsPlaying)
                {
                    _player.Pause();
                    IsPlaying = false;
                }
                else
                {
                    if (SelectedTrack == null)
                        SelectFirstAvailableTrack();
                    if (SelectedTrack != null)
                    {
                        _player.Play();
                        IsPlaying = true;
                    }
                }
            }, () => (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any()) || RecentTracks.Any() || Tracks.Any());

            NextCommand = new RelayCommand(() => PlayNextInSelectedPlaylist(), () => (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any()) || RecentTracks.Any() || Tracks.Any());
            PreviousCommand = new RelayCommand(() => PlayPreviousInSelectedPlaylist(), () => (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any()) || RecentTracks.Any() || Tracks.Any());

            OpenFilesCommand = new RelayCommand(OpenFiles);
            CreatePlaylistCommand = new RelayCommand(CreatePlaylist);
            AddToPlaylistCommand = new RelayCommand(AddSelectedToPlaylist);
            RemoveFromPlaylistCommand = new RelayCommand(RemoveSelectedFromPlaylist);
            DeletePlaylistCommand = new RelayCommand(DeleteSelectedPlaylist);
            AddToSelectedPlaylistCommand = new RelayCommand(AddToSelectedPlaylist);
            RemoveFromSelectedPlaylistCommand = new RelayCommand(RemoveFromSelectedPlaylist);
        }

        private void UpdatePositionFromPlayer(double pos)
        {
            _suppressSeek = true;
            _position = pos;
            OnPropertyChanged(nameof(Position));
            OnPropertyChanged(nameof(PositionString));
            _suppressSeek = false;
        }

        private void Playlists_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateAvailablePlaylistsForRemove();
            SaveState();
            UpdateCommands();
        }

        private void UpdateCommands()
        {
            if (PlayPauseCommand is RelayCommand pc) pc.NotifyCanExecuteChanged();
            if (NextCommand is RelayCommand nc) nc.NotifyCanExecuteChanged();
            if (PreviousCommand is RelayCommand prc) prc.NotifyCanExecuteChanged();
        }

        private void SelectFirstAvailableTrack()
        {
            if (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any())
                SelectedTrack = SelectedPlaylist.Tracks.First();
            else if (RecentTracks.Any())
                SelectedTrack = RecentTracks.First();
            else if (Tracks.Any())
                SelectedTrack = Tracks.First();
        }

        private Track _selectedTrack;
        public Track SelectedTrack
        {
            get => _selectedTrack;
            set
            {
                SelectedTrackLength = 0;
                _position = 0;
                OnPropertyChanged(nameof(Position));
                OnPropertyChanged(nameof(PositionString));

                if (SetProperty(ref _selectedTrack, value))
                {
                    OnPropertyChanged(nameof(SelectedTrackAlbumArt));

                    if (_selectedTrack != null)
                    {
                        if (!TrackFileExists(_selectedTrack))
                        {
                            MessageBox.Show(
                                $"Plik nie istnieje:\n{_selectedTrack.FilePath}",
                                "Brak pliku",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);

                            RemoveMissingEntries();
                            UpdateCommands();
                            return;
                        }

                        _player.Load(_selectedTrack.FilePath);
                        _player.SetVolume(Volume);
                        _player.Play();
                        IsPlaying = true;
                        AddToRecent(_selectedTrack);
                        SaveState();
                    }

                    UpdateAvailablePlaylistsForRemove();
                    UpdateCommands();
                }
            }
        }
        public string SelectedTrackAlbumArt
        {
            get => SelectedTrack?.AlbumArtPath;
        }

        private bool _isPlaying;
        public bool IsPlaying
        {
            get => _isPlaying;
            set => SetProperty(ref _isPlaying, value);
        }

        private double _position;
        private bool _suppressSeek;
        public double Position
        {
            get => _position;
            set
            {
                if (Math.Abs(_position - value) < 0.01) return;
                SetProperty(ref _position, value);
                if (!_suppressSeek)
                {
                    try { _player.Seek(value); } catch { }
                }
                OnPropertyChanged(nameof(PositionString));
            }
        }

        private void LoadFromMusicFolder()
        {
            try
            {
                var musicPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (!Directory.Exists(musicPath)) return;
                var allowedExt = new[] { ".mp3", ".wav", ".wma", ".aac", ".mp4" };
                var files = Directory.EnumerateFiles(musicPath, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => allowedExt.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .OrderBy(f => f)
                    .ToList();
                foreach (var file in files)
                {
                    var title = Path.GetFileNameWithoutExtension(file);
                    if (!Tracks.Any(x => string.Equals(x.FilePath, file, StringComparison.OrdinalIgnoreCase)))
                    {
                        var track = new Track { Title = title, Artist = "Unknown", FilePath = file, Duration = "" };
                        Tracks.Add(track);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd wczytywania katalogu Music: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenFiles()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Wybierz pliki audio/video",
                Multiselect = true,
                Filter = "Audio/Video (*.mp3;*.wav;*.wma;*.aac;*.mp4)|*.mp3;*.wav;*.wma;*.aac;*.mp4|All files (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                foreach (var file in dlg.FileNames)
                {
                    var title = Path.GetFileNameWithoutExtension(file);
                    if (!Tracks.Any(x => string.Equals(x.FilePath, file, StringComparison.OrdinalIgnoreCase)))
                    {
                        var track = new Track { Title = title, Artist = "Unknown", FilePath = file, Duration = "" };
                        Tracks.Add(track);
                        SelectedPlaylist?.Tracks.Add(track);
                    }
                }
                TracksView.Refresh();
                SaveState();
            }
        }

        private void CreatePlaylist()
        {
            var baseName = "Nowa playlista";
            string name = baseName;
            int i = 1;
            while (Playlists.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                name = $"{baseName} {i++}";

            var pl = new Playlist { Name = name };
            Playlists.Add(pl);
            SelectedPlaylist = pl;
            SaveState();
        }

        private void AddSelectedToPlaylist()
        {
            var targetPlaylist = SelectedPlaylistForAdd ?? SelectedPlaylist;
            if (targetPlaylist == null)
            {
                MessageBox.Show("Wybierz playlistę.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (SelectedTrack == null)
            {
                MessageBox.Show("Wybierz utwór, aby dodać.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!targetPlaylist.Tracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase)))
            {
                targetPlaylist.Tracks.Add(SelectedTrack);
                UpdateAvailablePlaylistsForRemove();
                SaveState();
            }
        }

        private void RemoveSelectedFromPlaylist()
        {
            if (SelectedPlaylist == null || SelectedTrack == null) return;
            var inPl = SelectedPlaylist.Tracks.FirstOrDefault(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase));
            if (inPl != null)
            {
                SelectedPlaylist.Tracks.Remove(inPl);
                UpdateAvailablePlaylistsForRemove();
                SaveState();
            }
        }

        private void DeleteSelectedPlaylist()
        {
            if (SelectedPlaylist == null) return;
            var toRemove = SelectedPlaylist;
            SelectedPlaylist = null;
            Playlists.Remove(toRemove);
            UpdateAvailablePlaylistsForRemove();
            SaveState();
        }

        private void AddToSelectedPlaylist()
        {
            if (SelectedPlaylistForAdd == null)
            {
                MessageBox.Show("Wybierz playlistę z listy do dodania.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (SelectedTrack == null) return;
            if (!SelectedPlaylistForAdd.Tracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase)))
            {
                SelectedPlaylistForAdd.Tracks.Add(SelectedTrack);
                UpdateAvailablePlaylistsForRemove();
                SaveState();
            }
        }

        private void RemoveFromSelectedPlaylist()
        {
            if (SelectedPlaylistForRemove == null) return;
            if (SelectedTrack == null) return;
            var inPl = SelectedPlaylistForRemove.Tracks.FirstOrDefault(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase));
            if (inPl != null)
            {
                SelectedPlaylistForRemove.Tracks.Remove(inPl);
                UpdateAvailablePlaylistsForRemove();
                SaveState();
            }
        }

        private void UpdateAvailablePlaylistsForRemove()
        {
            AvailablePlaylistsForRemove.Clear();
            if (SelectedTrack == null) return;
            foreach (var pl in Playlists)
            {
                if (pl.Tracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase)))
                    AvailablePlaylistsForRemove.Add(pl);
            }
            if (SelectedPlaylistForRemove != null && !AvailablePlaylistsForRemove.Contains(SelectedPlaylistForRemove))
                SelectedPlaylistForRemove = null;
        }

        private void AddToRecent(Track track)
        {
            if (track == null) return;
            var existing = RecentTracks.FirstOrDefault(t => string.Equals(t.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase));
            if (existing != null) RecentTracks.Remove(existing);
            RecentTracks.Insert(0, track);
            while (RecentTracks.Count > RecentLimit) RecentTracks.RemoveAt(RecentTracks.Count - 1);
        }

        private bool TrackFileExists(Track t)
        {
            try
            {
                return t != null && !string.IsNullOrWhiteSpace(t.FilePath) && File.Exists(t.FilePath);
            }
            catch { return false; }
        }

        private void RemoveMissingEntries()
        {
            for (int i = Playlists.Count - 1; i >= 0; i--)
            {
                var pl = Playlists[i];
                for (int j = pl.Tracks.Count - 1; j >= 0; j--)
                {
                    if (!TrackFileExists(pl.Tracks[j])) pl.Tracks.RemoveAt(j);
                }
            }
            for (int i = RecentTracks.Count - 1; i >= 0; i--)
            {
                if (!TrackFileExists(RecentTracks[i])) RecentTracks.RemoveAt(i);
            }
            for (int i = Tracks.Count - 1; i >= 0; i--)
            {
                if (!TrackFileExists(Tracks[i])) Tracks.RemoveAt(i);
            }
            UpdateAvailablePlaylistsForRemove();
        }

        private void EnsureComputerPlaylistSynced()
        {
            SyncComputerPlaylist();
            SetupMusicWatcher();
        }

        private void SyncComputerPlaylist()
        {
            var musicPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (!Directory.Exists(musicPath)) return;
            var allowedExt = new[] { ".mp3", ".wav", ".wma", ".aac", ".mp4" };
            var files = Directory.EnumerateFiles(musicPath, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => allowedExt.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => f)
                .ToList();

            Application.Current.Dispatcher.Invoke(() =>
            {
                foreach (var file in files)
                {
                    if (!Tracks.Any(t => string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase)))
                    {
                        var track = new Track
                        {
                            Title = Path.GetFileNameWithoutExtension(file),
                            Artist = "Unknown",
                            FilePath = file,
                            Duration = ""
                        };
                        Tracks.Add(track);
                    }
                }

                var pl = Playlists.FirstOrDefault(p => string.Equals(p.Name, ComputerPlaylistName, StringComparison.OrdinalIgnoreCase));
                if (pl == null)
                {
                    pl = new Playlist { Name = ComputerPlaylistName };
                    Playlists.Insert(0, pl);
                }

                for (int i = pl.Tracks.Count - 1; i >= 0; i--)
                {
                    var t = pl.Tracks[i];
                    if (!files.Any(f => string.Equals(f, t.FilePath, StringComparison.OrdinalIgnoreCase))) pl.Tracks.RemoveAt(i);
                }

                foreach (var file in files)
                {
                    if (!pl.Tracks.Any(t => string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase)))
                    {
                        var existing = Tracks.FirstOrDefault(t => string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase));
                        if (existing != null) pl.Tracks.Add(existing);
                    }
                }

                TracksView.Refresh();
                UpdateAvailablePlaylistsForRemove();
                SaveState();
            });
        }

        private void SetupMusicWatcher()
        {
            try
            {
                var musicPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (!Directory.Exists(musicPath)) return;

                _musicWatcher?.Dispose();
                _musicWatcher = new FileSystemWatcher(musicPath)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true,
                    Filter = "*.*"
                };

                _musicWatcher.Created += (s, e) => Application.Current.Dispatcher.Invoke(() => SyncComputerPlaylist());
                _musicWatcher.Deleted += (s, e) => Application.Current.Dispatcher.Invoke(() => SyncComputerPlaylist());
                _musicWatcher.Renamed += (s, e) => Application.Current.Dispatcher.Invoke(() => SyncComputerPlaylist());
                _musicWatcher.Changed += (s, e) => Application.Current.Dispatcher.Invoke(() => SyncComputerPlaylist());
            }
            catch { }
        }

        private void LoadState()
        {
            var st = _stateService.Load();
            LoadFromMusicFolder();
            if (st == null) return;

            Volume = st.Volume;

            Playlists.Clear();
            foreach (var pl in st.Playlists ?? Enumerable.Empty<Playlist>())
            {
                var p = new Playlist { Name = pl.Name };
                foreach (var t in pl.Tracks ?? Enumerable.Empty<Track>())
                {
                    if (TrackFileExists(t)) p.Tracks.Add(t);
                }
                Playlists.Add(p);
            }

            RecentTracks.Clear();
            foreach (var t in st.RecentTracks ?? Enumerable.Empty<Track>())
            {
                if (TrackFileExists(t))
                {
                    var existing = Tracks.FirstOrDefault(x => string.Equals(x.FilePath, t.FilePath, StringComparison.OrdinalIgnoreCase));
                    RecentTracks.Add(existing ?? t);
                }
            }

            SelectedPlaylist = Playlists.FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(st.LastPlayedFilePath))
            {
                var last = Tracks.FirstOrDefault(x => string.Equals(x.FilePath, st.LastPlayedFilePath, StringComparison.OrdinalIgnoreCase))
                           ?? RecentTracks.FirstOrDefault(x => string.Equals(x.FilePath, st.LastPlayedFilePath, StringComparison.OrdinalIgnoreCase));
                if (last != null) SelectedTrack = last;
            }

            RemoveMissingEntries();
        }

        private void SaveState()
        {
            var state = new AppState
            {
                Volume = Volume,
                LastPlayedFilePath = SelectedTrack?.FilePath ?? string.Empty,
                Playlists = Playlists.Select(p =>
                {
                    var clone = new Playlist { Name = p.Name };
                    foreach (var t in p.Tracks) clone.Tracks.Add(t);
                    return clone;
                }).ToList(),
                RecentTracks = RecentTracks.Select(t => new Track
                {
                    Title = t.Title,
                    Artist = t.Artist,
                    FilePath = t.FilePath,
                    Duration = t.Duration,
                    AlbumArtPath = t.AlbumArtPath
                }).ToList()
            };
            _stateService.Save(state);
        }

        private int IndexOfTrackByPath(IList<Track> list, Track track)
        {
            if (track == null) return -1;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (string.Equals(t.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private IList<Track> GetPlaybackList()
        {
            if (SelectedTrack == null)
            {
                if (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any()) return SelectedPlaylist.Tracks;
                if (RecentTracks.Any()) return RecentTracks;
                if (Tracks.Any()) return Tracks;
                return null;
            }

            if (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase))) return SelectedPlaylist.Tracks;
            if (RecentTracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase))) return RecentTracks;
            if (Tracks.Any(t => string.Equals(t.FilePath, SelectedTrack.FilePath, StringComparison.OrdinalIgnoreCase))) return Tracks;
            if (SelectedPlaylist != null && SelectedPlaylist.Tracks.Any()) return SelectedPlaylist.Tracks;
            if (RecentTracks.Any()) return RecentTracks;
            if (Tracks.Any()) return Tracks;
            return null;
        }

        private void PlayNextInSelectedPlaylist()
        {
            var list = GetPlaybackList();
            if (list == null || list.Count == 0)
            {
                _player.Stop();
                IsPlaying = false;
                return;
            }

            if (SelectedTrack == null)
            {
                SelectedTrack = list.First();
                return;
            }

            var idx = IndexOfTrackByPath(list, SelectedTrack);
            if (idx >= 0 && idx < list.Count - 1)
                SelectedTrack = list[idx + 1];
            else
            {
                _player.Stop();
                IsPlaying = false;
            }
        }

        private void PlayPreviousInSelectedPlaylist()
        {
            var list = GetPlaybackList();
            if (list == null || list.Count == 0)
            {
                _player.Stop();
                IsPlaying = false;
                return;
            }

            if (SelectedTrack == null)
            {
                SelectedTrack = list.First();
                return;
            }

            var idx = IndexOfTrackByPath(list, SelectedTrack);
            if (idx > 0)
                SelectedTrack = list[idx - 1];
            else
                SelectedTrack = list.First();
        }

    }
}
