using TabataTimer.Services.Interfaces;

namespace TabataTimer.Tests.Fakes;

/// <summary>Records which sounds were played instead of playing them.</summary>
public sealed class FakeAudioService : IAudioService
{
    public List<string> Played { get; } = [];
    public double Volume { get; private set; }
    public bool Disposed { get; private set; }

    public void SetVolume(double volume) => Volume = volume;
    public void PlayWarningBeep() => Played.Add("Warning");
    public void PlayPhaseEndBeep() => Played.Add("PhaseEnd");
    public void PlayFinalBeep() => Played.Add("Final");
    public void PlayMidWorkBeep() => Played.Add("MidWork");
    public void Dispose() => Disposed = true;

    public int Count(string sound) => Played.Count(p => p == sound);
}
