using TabataTimer.Models;
using TabataTimer.Services;
using TabataTimer.Tests.Fakes;
using TabataTimer.ViewModels;

namespace TabataTimer.Tests;

public class TimerWindowViewModelTests
{
    private readonly FakeAudioService _audio = new();
    private readonly FakeTtsService _tts = new();

    /// <summary>3 s wait, 2 rounds of 4 s work / 2 s rest, with call-outs in Follow mode.</summary>
    private static TabataSequence ShortSequence() => new()
    {
        Name = "Short",
        WaitSeconds = 3,
        Repeats = 2,
        WorkSeconds = 4,
        RestSeconds = 2,
        CallOutMode = CallOutMode.Follow,
        CallOutList = ["Squats", "*Lunges"],
        VoiceName = "Test Voice",
        WarningBeepEnabled = true
    };

    private TimerWindowViewModel CreateViewModel(TabataSequence sequence, AppSettings? settings = null) =>
        new(sequence, settings ?? new AppSettings(), _audio, _tts, new CallOutEngine(sequence));

    private static int RunToDone(TimerWindowViewModel vm)
    {
        int ticks = 0;
        while (vm.Phase != TimerPhase.Done)
        {
            Assert.True(ticks++ < 500, "Workout never finished");
            vm.Tick();
        }
        return ticks;
    }

    [Fact]
    public void Constructor_PreparesEveryPhraseTheWorkoutCanSpeak()
    {
        CreateViewModel(ShortSequence());

        Assert.Equal(["Squats", "Lunges", "Switch", "Workout complete. Great job!"], _tts.Prepared);
        Assert.Equal("Test Voice", _tts.VoiceName);
    }

    [Fact]
    public void Constructor_WithCallOutsOff_PreparesOnlyTheCompletionPhrase()
    {
        var seq = ShortSequence();
        seq.CallOutMode = CallOutMode.Off;

        CreateViewModel(seq);

        Assert.Equal(["Workout complete. Great job!"], _tts.Prepared);
    }

    [Fact]
    public void Constructor_UnsetSequenceVolume_UsesAppVolume()
    {
        var vm = CreateViewModel(ShortSequence(), new AppSettings { Volume = 0.6 });

        Assert.Equal(0.6, vm.Volume);
        Assert.Equal(0.6, _audio.Volume);
        Assert.Equal(0.6, _tts.Volume);
    }

    [Fact]
    public void Constructor_ShowsReadyState()
    {
        var vm = CreateViewModel(ShortSequence());

        Assert.Equal(TimerPhase.Idle, vm.Phase);
        Assert.Equal("READY", vm.PhaseLabel);
        Assert.Equal("0 of 2", vm.RoundDisplay);
        Assert.True(vm.StartEnabled);
        Assert.False(vm.PauseEnabled);
    }

    [Fact]
    public void Start_WithWait_BeginsInWaitPhase()
    {
        var vm = CreateViewModel(ShortSequence());

        vm.StartCommand.Execute(null);

        Assert.Equal(TimerPhase.Wait, vm.Phase);
        Assert.Equal("00:03", vm.CountdownDisplay);
        Assert.False(vm.StartEnabled);
        Assert.True(vm.PauseEnabled);
        Assert.True(vm.StopEnabled);
    }

    [Fact]
    public void Start_WithoutWait_BeginsInFirstWorkRound()
    {
        var seq = ShortSequence();
        seq.WaitSeconds = 0;
        var vm = CreateViewModel(seq);

        vm.StartCommand.Execute(null);

        Assert.Equal(TimerPhase.Work, vm.Phase);
        Assert.Equal("1 of 2", vm.RoundDisplay);
        Assert.Equal("00:04", vm.CountdownDisplay);
    }

    [Fact]
    public void Tick_CountsDownAndMovesThroughPhases()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);

        for (int i = 0; i < 3; i++) vm.Tick();
        Assert.Equal(TimerPhase.Work, vm.Phase);
        Assert.Equal("1 of 2", vm.RoundDisplay);

        for (int i = 0; i < 4; i++) vm.Tick();
        Assert.Equal(TimerPhase.Rest, vm.Phase);

        for (int i = 0; i < 2; i++) vm.Tick();
        Assert.Equal(TimerPhase.Work, vm.Phase);
        Assert.Equal("2 of 2", vm.RoundDisplay);
        Assert.Equal("00:09", vm.TotalDisplay);
    }

    [Fact]
    public void FullWorkout_TakesWaitPlusWorkPlusRestBetweenRounds()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);

        int ticks = RunToDone(vm);

        Assert.Equal(3 + 4 + 2 + 4, ticks);
        Assert.Equal(13, vm.TotalSecondsElapsed);
        Assert.Equal("DONE!", vm.PhaseLabel);
        Assert.Equal("2 of 2", vm.RoundDisplay);
        Assert.True(vm.StartEnabled);
        Assert.False(vm.PauseEnabled);
    }

    [Fact]
    public void FullWorkout_SpeaksCallOutsSwitchAndCompletion()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);

        RunToDone(vm);

        // "Switch" is spoken at the Work midpoint of the starred exercise only.
        Assert.Equal(["Squats", "Lunges", "Switch", "Workout complete. Great job!"], _tts.Spoken);
    }

    [Fact]
    public void FullWorkout_PlaysWarningPhaseEndAndFinalBeeps()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);

        RunToDone(vm);

        // Warnings at 3/2/1 s left in each phase, capped by phase length: wait 2 + work 3 + rest 1 + work 3.
        Assert.Equal(9, _audio.Count("Warning"));
        // Wait→Work, Work→Rest, Rest→Work.
        Assert.Equal(3, _audio.Count("PhaseEnd"));
        Assert.Equal(1, _audio.Count("Final"));
        Assert.Equal("Final", _audio.Played[^1]);
    }

    [Fact]
    public void WarningBeepDisabled_PlaysNoWarnings()
    {
        var seq = ShortSequence();
        seq.WarningBeepEnabled = false;
        var vm = CreateViewModel(seq);
        vm.StartCommand.Execute(null);

        RunToDone(vm);

        Assert.Equal(0, _audio.Count("Warning"));
        Assert.Equal(3, _audio.Count("PhaseEnd"));
    }

    [Fact]
    public void CallOutsOff_SpeaksOnlyCompletion()
    {
        var seq = ShortSequence();
        seq.CallOutMode = CallOutMode.Off;
        var vm = CreateViewModel(seq);
        vm.StartCommand.Execute(null);

        RunToDone(vm);

        Assert.Equal(["Workout complete. Great job!"], _tts.Spoken);
        Assert.False(vm.ExerciseVisible);
    }

    [Fact]
    public void CallOut_ShowsExerciseLabelWithoutStar()
    {
        var seq = ShortSequence();
        seq.CallOutList = ["*Lunges"];
        seq.WaitSeconds = 0;
        var vm = CreateViewModel(seq);
        vm.StartCommand.Execute(null);

        for (int i = 0; i < 3; i++) vm.Tick();

        Assert.Equal("LUNGES", vm.ExerciseLabel);
        Assert.True(vm.ExerciseVisible);
        Assert.Equal(["Lunges"], _tts.Spoken);
    }

    [Fact]
    public void Pause_TogglesAndStopsSpeech()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);

        vm.PauseCommand.Execute(null);
        Assert.True(vm.IsPaused);
        Assert.Equal("▶  RESUME", vm.PauseButtonContent);
        Assert.Equal(1, _tts.StopCount);

        vm.PauseCommand.Execute(null);
        Assert.False(vm.IsPaused);
        Assert.Equal("⏸  PAUSE", vm.PauseButtonContent);
    }

    [Fact]
    public void Stop_ResetsToReadyAndStopsSpeech()
    {
        var vm = CreateViewModel(ShortSequence());
        vm.StartCommand.Execute(null);
        for (int i = 0; i < 5; i++) vm.Tick();

        vm.StopCommand.Execute(null);

        Assert.Equal(TimerPhase.Idle, vm.Phase);
        Assert.Equal("00:00", vm.TotalDisplay);
        Assert.Equal("0 of 2", vm.RoundDisplay);
        Assert.True(vm.StartEnabled);
        Assert.Equal(1, _tts.StopCount);
    }

    [Fact]
    public void VolumeChange_UpdatesServicesAndSequence()
    {
        var seq = ShortSequence();
        var vm = CreateViewModel(seq);
        bool changed = false;
        vm.SettingsChanged += (_, _) => changed = true;

        vm.Volume = 0.25;

        Assert.Equal(0.25, _audio.Volume);
        Assert.Equal(0.25, _tts.Volume);
        Assert.Equal(0.25, seq.Volume);
        Assert.True(changed);
    }

    [Fact]
    public void WarningBeepToggle_IsSavedOnTheSequence()
    {
        var seq = ShortSequence();
        var vm = CreateViewModel(seq);

        vm.WarningBeepEnabled = false;

        Assert.False(seq.WarningBeepEnabled);
    }

    [Fact]
    public void Exit_RaisesExitRequestedAndDisposesServices()
    {
        var vm = CreateViewModel(ShortSequence());
        bool exited = false;
        vm.ExitRequested += (_, _) => exited = true;

        vm.ExitCommand.Execute(null);

        Assert.True(exited);
        Assert.True(_audio.Disposed);
        Assert.True(_tts.Disposed);
    }
}
