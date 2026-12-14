using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using TabataTimer.Services.Interfaces;
using Windows.Media.SpeechSynthesis;

namespace TabataTimer.Services
{
    /// <summary>
    /// Text-to-Speech service using Windows.Media.SpeechSynthesis (WinRT API).
    /// Each phrase is synthesized once to a temporary WAV file and cached, so
    /// phrases passed to <see cref="Prepare"/> play with no synthesis delay.
    /// Playback runs on one long-lived STA thread that keeps every active
    /// MediaPlayer referenced until it finishes, so audio is never cut short.
    /// </summary>
    public class TtsService : ITtsService
    {
        private readonly SpeechSynthesizer _synth;
        private readonly SemaphoreSlim _synthLock = new(1, 1);
        private double _volume = 0.8;
        private volatile bool _disposed;
        private VoiceInformation? _voice;

        // Cache of synthesized phrases: key = voice + text, value = WAV file path.
        private readonly ConcurrentDictionary<string, Lazy<Task<string>>> _cache = new();

        private readonly MediaPlaybackThread _playback = new("TtsService.Playback");

        // Players currently playing, with the task that completes when each ends.
        // Only touched on the playback thread.
        private readonly Dictionary<MediaPlayer, TaskCompletionSource> _active = [];

        public TtsService() => _synth = new SpeechSynthesizer();

        public void SetVolume(double volume)
        {
            _volume = Math.Clamp(volume, 0.0, 1.0);
        }

        /// <summary>Set the TTS voice by display name. Null or unknown name uses system default.</summary>
        public void SetVoice(string? voiceName)
        {
            if (string.IsNullOrEmpty(voiceName)) { _voice = null; return; }
            _voice = SpeechSynthesizer.AllVoices
                .FirstOrDefault(v => v.DisplayName == voiceName);
        }

        /// <summary>Returns all installed TTS voices.</summary>
        public IReadOnlyList<VoiceInformation> GetAvailableVoices()
            => [.. SpeechSynthesizer.AllVoices];

        /// <summary>Static convenience wrapper for GetAvailableVoices().</summary>
        public static IReadOnlyList<VoiceInformation> GetAvailableVoices_Static()
            => [.. SpeechSynthesizer.AllVoices];

        /// <summary>
        /// Synthesize phrases in the background so later <see cref="Speak"/> calls
        /// for them start playing immediately.
        /// </summary>
        public void Prepare(IEnumerable<string> texts)
        {
            var phrases = texts
                .Select(t => t?.Trim() ?? "")
                .Where(t => t.Length > 0)
                .Distinct()
                .ToList();

            _ = Task.Run(async () =>
            {
                foreach (var text in phrases)
                {
                    if (_disposed) return;
                    try { await GetAudioFile(text).ConfigureAwait(false); } catch { }
                }
            });
        }

        /// <summary>
        /// Speak text. The returned task completes when playback ends (or is stopped).
        /// Callers that must not wait, such as the timer tick, can discard the task.
        /// </summary>
        public async Task Speak(string text)
        {
            if (_disposed || string.IsNullOrWhiteSpace(text) || _volume <= 0) return;

            try
            {
                string path = await GetAudioFile(text.Trim()).ConfigureAwait(false);
                if (_disposed) return;

                var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                double volume = _volume;
                _playback.Post(() => PlayWav(path, volume, done));
                await done.Task.ConfigureAwait(false);
            }
            catch { /* never crash the timer over TTS */ }
        }

        /// <summary>Returns the cached WAV file for a phrase, synthesizing it if needed.</summary>
        private Task<string> GetAudioFile(string text)
        {
            var voice = _voice ?? SpeechSynthesizer.DefaultVoice;
            string key = $"{voice.Id}\n{text}";

            var entry = _cache.GetOrAdd(key, _ => new Lazy<Task<string>>(() => Synthesize(voice, text)));
            var task = entry.Value;

            // Don't keep failed syntheses in the cache, so a later call can retry.
            if (task.IsFaulted || task.IsCanceled)
                _cache.TryRemove(new KeyValuePair<string, Lazy<Task<string>>>(key, entry));

            return task;
        }

        private async Task<string> Synthesize(VoiceInformation voice, string text)
        {
            // SpeechSynthesizer is not safe for overlapping calls: run one at a time.
            await _synthLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_disposed) throw new ObjectDisposedException(nameof(TtsService));

                _synth.Voice = voice;
                using var stream = await _synth.SynthesizeTextToStreamAsync(text);

                var path = Path.Combine(Path.GetTempPath(), $"TabataTts_{Guid.NewGuid():N}.wav");
                using (var input = stream.AsStreamForRead())
                using (var output = File.Create(path))
                {
                    await input.CopyToAsync(output).ConfigureAwait(false);
                }
                return path;
            }
            finally
            {
                _synthLock.Release();
            }
        }

        // Runs on the playback thread.
        private void PlayWav(string path, double volume, TaskCompletionSource done)
        {
            if (_disposed) { done.TrySetResult(); return; }

            var player = new MediaPlayer { Volume = volume };
            _active[player] = done;

            player.MediaEnded += (s, e) => Finish(player);
            player.MediaFailed += (s, e) => Finish(player);

            player.Open(new Uri(path, UriKind.Absolute));
            player.Play();
        }

        // Runs on the playback thread.
        private void Finish(MediaPlayer player)
        {
            try { player.Close(); } catch { }
            if (_active.Remove(player, out var done))
                done.TrySetResult();
        }

        // Runs on the playback thread.
        private void StopAll()
        {
            foreach (var player in _active.Keys.ToList())
            {
                try { player.Stop(); } catch { }
                Finish(player);
            }
        }

        /// <summary>Cancel any in-progress speech.</summary>
        public void Stop()
        {
            if (_disposed) return;
            _playback.Post(StopAll);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            // Stop playback (releasing file locks) before deleting the cached files.
            _playback.Invoke(StopAll, TimeSpan.FromSeconds(2));
            _playback.Dispose();

            foreach (var entry in _cache.Values)
            {
                if (entry.IsValueCreated && entry.Value.IsCompletedSuccessfully)
                {
                    try { File.Delete(entry.Value.Result); } catch { }
                }
            }
            _cache.Clear();

            // Wait for any synthesis in progress before disposing the synthesizer.
            if (_synthLock.Wait(TimeSpan.FromSeconds(2)))
            {
                try { _synth.Dispose(); } catch { }
            }

            GC.SuppressFinalize(this);
        }
    }
}
