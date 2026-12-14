using System.IO;
using System.Windows.Media;
using TabataTimer.Services.Interfaces;

namespace TabataTimer.Services
{
    /// <summary>
    /// Plays synthesized tones via WPF MediaPlayer, which correctly routes
    /// to the Windows default audio device (including HDMI/Bluetooth outputs).
    /// Tones are written once as temporary WAV files, and each one gets a single
    /// MediaPlayer that is opened up front and reused, so playback starts
    /// immediately. All players live on one long-lived playback thread whose
    /// Dispatcher keeps running (and keeps the players referenced) until Dispose.
    /// </summary>
    public class AudioService : IAudioService
    {
        private double _volume = 0.8;
        private readonly string _tempDir;

        // Pre-generate the sound files once at startup
        private readonly string _warningFile;
        private readonly string _phaseEndFile;
        private readonly string _finalFile;
        private readonly string _midWorkFile;

        private readonly MediaPlaybackThread _playback = new("AudioService.Playback");

        // One pre-opened player per sound file. Only touched on the playback thread.
        private readonly Dictionary<string, MediaPlayer> _players = [];

        private bool _disposed;

        public AudioService()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "TabataTimer");
            Directory.CreateDirectory(_tempDir);

            // Clean up any orphaned .wav files left behind from a previous run
            // (files still locked by another open timer window are skipped).
            foreach (var f in Directory.GetFiles(_tempDir, "*.wav"))
                TryDelete(f);

            // Use a unique suffix per instance so multiple TimerWindows don't
            // collide on the same temp files.
            string id = Guid.NewGuid().ToString("N");
            _warningFile  = Path.Combine(_tempDir, $"warning_{id}.wav");
            _phaseEndFile = Path.Combine(_tempDir, $"phaseend_{id}.wav");
            _finalFile    = Path.Combine(_tempDir, $"final_{id}.wav");
            _midWorkFile  = Path.Combine(_tempDir, $"midwork_{id}.wav");

            // Warning: short high tick
            WriteWav(_warningFile, [(880.0, 90)]);

            // Phase end: double mid beep
            WriteWav(_phaseEndFile, [(660.0, 130), (0.0, 80), (660.0, 130)]);

            // Final: ascending C5-E5-G5 fanfare
            WriteWav(_finalFile, [(523.0, 210), (0.0, 60), (659.0, 210), (0.0, 60), (784.0, 480)]);

            // Mid-work: ascending two-note signal for * exercises
            WriteWav(_midWorkFile, [(523.0, 120), (0.0, 40), (660.0, 160)]);

            // Open every player now so the first play of each sound has no load delay.
            string[] files = [_warningFile, _phaseEndFile, _finalFile, _midWorkFile];
            _playback.Post(() =>
            {
                foreach (var file in files)
                {
                    var player = new MediaPlayer();
                    player.Open(new Uri(file, UriKind.Absolute));
                    _players[file] = player;
                }
            });
        }

        public void SetVolume(double volume) => _volume = Math.Clamp(volume, 0.0, 1.0);

        public void PlayWarningBeep()  => PlayFile(_warningFile);
        public void PlayPhaseEndBeep() => PlayFile(_phaseEndFile);
        public void PlayFinalBeep()    => PlayFile(_finalFile);
        public void PlayMidWorkBeep()  => PlayFile(_midWorkFile);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            // Close the players (releasing their file locks) before deleting the files.
            _playback.Invoke(() =>
            {
                foreach (var player in _players.Values)
                {
                    try { player.Stop(); player.Close(); } catch { }
                }
                _players.Clear();
            }, TimeSpan.FromSeconds(2));
            _playback.Dispose();

            TryDelete(_warningFile);
            TryDelete(_phaseEndFile);
            TryDelete(_finalFile);
            TryDelete(_midWorkFile);
            GC.SuppressFinalize(this);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        // ── Playback ────────────────────────────────────────────────────────

        private void PlayFile(string path)
        {
            if (_disposed || _volume <= 0) return;

            double volume = _volume;
            _playback.Post(() =>
            {
                if (!_players.TryGetValue(path, out var player)) return;

                // Rewind and replay the already-open player. If it is still
                // opening, MediaPlayer queues the Play until it is ready.
                player.Volume = volume;
                player.Stop();
                player.Play();
            });
        }

        // ── WAV synthesis ───────────────────────────────────────────────────

        /// <summary>
        /// Writes a multi-segment WAV. Each tuple is (frequency Hz, duration ms).
        /// Use frequency = 0 for silence gaps.
        /// </summary>
        private static void WriteWav(string path, IEnumerable<(double freq, int ms)> segments)
        {
            const int sampleRate    = 44100;
            const int channels      = 1;
            const int bitsPerSample = 16;

            var allSamples = new List<short>();

            foreach (var (freq, ms) in segments)
            {
                int count     = (int)(sampleRate * ms / 1000.0);
                int fadeStart = (int)(count * 0.88);

                for (int i = 0; i < count; i++)
                {
                    double envelope = (i >= fadeStart && freq > 0)
                        ? 1.0 - (double)(i - fadeStart) / (count - fadeStart)
                        : 1.0;
                    double sample = (freq > 0)
                        ? Math.Sin(2 * Math.PI * freq * i / sampleRate) * envelope * 0.8
                        : 0.0;
                    allSamples.Add((short)(sample * short.MaxValue));
                }
            }

            int dataSize   = allSamples.Count * (bitsPerSample / 8);
            int byteRate   = sampleRate * channels * (bitsPerSample / 8);
            int blockAlign = channels * (bitsPerSample / 8);

            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataSize);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(byteRate);
            bw.Write((short)blockAlign);
            bw.Write((short)bitsPerSample);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataSize);

            foreach (var s in allSamples)
                bw.Write(s);
        }
    }
}
