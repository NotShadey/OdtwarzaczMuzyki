using System;
using System.Windows.Media;
using System.Windows.Threading;

namespace MuzykaApp.Services
{
    public class AudioPlayerService
    {
        private readonly MediaPlayer _player;
        private readonly DispatcherTimer _timer;

        public event Action<double> PositionChanged;   
        public event Action MediaEnded;
        public event Action<double> TrackLengthChanged;

        public AudioPlayerService()
        {
            _player = new MediaPlayer();

            _player.MediaEnded += (s, e) => MediaEnded?.Invoke();

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _timer.Tick += (s, e) =>
            {
                PositionChanged?.Invoke(_player.Position.TotalSeconds);
            };
        }

        public void Load(string path)
        {
            _player.Open(new Uri(path));

            _player.MediaOpened += (s, e) =>
            {
                if (_player.NaturalDuration.HasTimeSpan)
                {
                    TrackLengthChanged?.Invoke(_player.NaturalDuration.TimeSpan.TotalSeconds);
                }
            };
        }


        public void Play()
        {
            _player.Play();
            _timer.Start();
        }

        public void Pause()
        {
            _player.Pause();
            _timer.Stop();
        }

        public void Stop()
        {
            _player.Stop();
            _timer.Stop();
        }

        public void Seek(double seconds)
        {
            _player.Position = TimeSpan.FromSeconds(seconds);
        }

        public void SetVolume(double volume)
        {
            _player.Volume = volume;
        }
    }
}
