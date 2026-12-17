using System.IO;
using TabataTimer.Models;
using TabataTimer.Services;

namespace TabataTimer.Tests;

public sealed class SettingsManagerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "TabataTimerTests", Guid.NewGuid().ToString("N"));
    private string SettingsPath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaultsAndCreatesDirectory()
    {
        var settings = new SettingsManager(SettingsPath).Load();

        Assert.Empty(settings.Sequences);
        Assert.Empty(settings.RootFolders);
        Assert.Equal(0.8, settings.Volume);
        Assert.True(Directory.Exists(_dir));
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, "{ this is not json");

        var settings = new SettingsManager(SettingsPath).Load();

        Assert.Empty(settings.Sequences);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSequencesAndFolders()
    {
        var seq = new TabataSequence
        {
            Name = "Friday",
            WaitSeconds = 5,
            Repeats = 12,
            WorkSeconds = 10,
            RestSeconds = 5,
            CallOutMode = CallOutMode.Repeat,
            CallOutList = ["*Power Punches, Windmills", "Burpees"],
            VoiceName = "Microsoft Zira",
            Volume = 0.35,
            WarningBeepEnabled = false
        };
        var nested = new SequenceFolder { Name = "Inner", Sequences = [new TabataSequence { Name = "Deep" }] };
        var original = new AppSettings
        {
            Sequences = [seq],
            RootFolders = [new SequenceFolder { Name = "Outer", SubFolders = [nested] }]
        };
        var manager = new SettingsManager(SettingsPath);

        manager.Save(original);
        var loaded = manager.Load();

        var loadedSeq = Assert.Single(loaded.Sequences);
        Assert.Equal(seq.Id, loadedSeq.Id);
        Assert.Equal("Friday", loadedSeq.Name);
        Assert.Equal(12, loadedSeq.Repeats);
        Assert.Equal(CallOutMode.Repeat, loadedSeq.CallOutMode);
        Assert.Equal(seq.CallOutList, loadedSeq.CallOutList);
        Assert.Equal("Microsoft Zira", loadedSeq.VoiceName);
        Assert.Equal(0.35, loadedSeq.Volume);
        Assert.False(loadedSeq.WarningBeepEnabled);

        var outer = Assert.Single(loaded.RootFolders);
        var inner = Assert.Single(outer.SubFolders);
        Assert.Equal("Deep", Assert.Single(inner.Sequences).Name);
    }

    [Fact]
    public void SaveThenLoad_KeepsUnsetVolumeAsNaN()
    {
        var manager = new SettingsManager(SettingsPath);

        manager.Save(new AppSettings { Sequences = [new TabataSequence()] });

        Assert.True(double.IsNaN(manager.Load().Sequences[0].Volume));
    }
}
