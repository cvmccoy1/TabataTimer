using TabataTimer.Services.Interfaces;
using Windows.Media.SpeechSynthesis;

namespace TabataTimer.Tests.Fakes;

/// <summary>Records what would have been spoken instead of speaking it.</summary>
public sealed class FakeTtsService : ITtsService
{
    public List<string> Spoken { get; } = [];
    public List<string> Prepared { get; } = [];
    public double Volume { get; private set; }
    public string? VoiceName { get; private set; }
    public int StopCount { get; private set; }
    public bool Disposed { get; private set; }

    public void SetVolume(double volume) => Volume = volume;
    public void SetVoice(string? voiceName) => VoiceName = voiceName;
    public void Prepare(IEnumerable<string> texts) => Prepared.AddRange(texts);

    public Task Speak(string text)
    {
        Spoken.Add(text);
        return Task.CompletedTask;
    }

    public void Stop() => StopCount++;
    public IReadOnlyList<VoiceInformation> GetAvailableVoices() => [];
    public void Dispose() => Disposed = true;
}
