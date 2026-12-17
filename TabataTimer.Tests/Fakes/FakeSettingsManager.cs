using TabataTimer.Models;
using TabataTimer.Services.Interfaces;

namespace TabataTimer.Tests.Fakes;

/// <summary>Counts saves instead of writing settings to disk.</summary>
public sealed class FakeSettingsManager : ISettingsManager
{
    public int SaveCount { get; private set; }

    public AppSettings Load() => new();
    public void Save(AppSettings settings) => SaveCount++;
}
