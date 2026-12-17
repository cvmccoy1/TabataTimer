using TabataTimer.Models;
using TabataTimer.Services;

namespace TabataTimer.Tests;

public class CallOutEngineTests
{
    private static CallOutEngine CreateEngine(CallOutMode mode, params string[] slots)
    {
        var engine = new CallOutEngine(new TabataSequence { CallOutMode = mode, CallOutList = [.. slots] });
        engine.Reset();
        return engine;
    }

    [Fact]
    public void Off_ReturnsNull()
    {
        var engine = CreateEngine(CallOutMode.Off, "Squats");

        Assert.Null(engine.Next());
    }

    [Theory]
    [InlineData(CallOutMode.Follow)]
    [InlineData(CallOutMode.Repeat)]
    [InlineData(CallOutMode.Random)]
    public void EmptyList_ReturnsNull(CallOutMode mode)
    {
        var engine = CreateEngine(mode);

        Assert.Null(engine.Next());
    }

    [Fact]
    public void Follow_ReturnsSlotsInOrder_ThenNull()
    {
        var engine = CreateEngine(CallOutMode.Follow, "Squats", "Lunges", "Burpees");

        Assert.Equal("Squats", engine.Next());
        Assert.Equal("Lunges", engine.Next());
        Assert.Equal("Burpees", engine.Next());
        Assert.Null(engine.Next());
    }

    [Fact]
    public void Follow_BlankSlot_ReturnsNullForThatSlotOnly()
    {
        var engine = CreateEngine(CallOutMode.Follow, "Squats", "  ", "Burpees");

        Assert.Equal("Squats", engine.Next());
        Assert.Null(engine.Next());
        Assert.Equal("Burpees", engine.Next());
    }

    [Fact]
    public void Repeat_WrapsAroundToTheStart()
    {
        var engine = CreateEngine(CallOutMode.Repeat, "Squats", "Lunges");

        var calls = Enumerable.Range(0, 5).Select(_ => engine.Next()).ToList();

        Assert.Equal(["Squats", "Lunges", "Squats", "Lunges", "Squats"], calls);
    }

    [Fact]
    public void Reset_RestartsFollowFromTheFirstSlot()
    {
        var engine = CreateEngine(CallOutMode.Follow, "Squats", "Lunges");
        engine.Next();
        engine.Next();

        engine.Reset();

        Assert.Equal("Squats", engine.Next());
    }

    [Fact]
    public void Random_UsesEveryExerciseOncePerCycle()
    {
        var engine = CreateEngine(CallOutMode.Random, "Squats, Lunges", "Burpees", "Planks");

        var firstCycle = Enumerable.Range(0, 4).Select(_ => engine.Next()).ToList();
        var secondCycle = Enumerable.Range(0, 4).Select(_ => engine.Next()).ToList();

        string[] all = ["Burpees", "Lunges", "Planks", "Squats"];
        Assert.Equal(all, firstCycle.Order());
        Assert.Equal(all, secondCycle.Order());
    }

    [Fact]
    public void MultiOptionSlot_DoesNotRepeatUntilAllOptionsUsed()
    {
        // Three identical slots, each with three options: every option must be used once.
        var engine = CreateEngine(CallOutMode.Follow, "A, B, C", "A, B, C", "A, B, C");

        var picks = Enumerable.Range(0, 3).Select(_ => engine.Next()).ToList();

        Assert.Equal(["A", "B", "C"], picks.Order());
    }

    [Fact]
    public void MultiOptionSlot_StartsANewCycleOnceAllOptionsUsed()
    {
        var engine = CreateEngine(CallOutMode.Repeat, "A, B");

        var picks = Enumerable.Range(0, 6).Select(_ => engine.Next()).ToList();

        // Each consecutive pair is one full cycle of the slot's options.
        for (int i = 0; i < picks.Count; i += 2)
            Assert.Equal(["A", "B"], picks.Skip(i).Take(2).Order());
    }

    [Fact]
    public void MultiOptionSlot_TrimsWhitespaceAndSkipsEmptyOptions()
    {
        var engine = CreateEngine(CallOutMode.Follow, "  Squats  , , ");

        Assert.Equal("Squats", engine.Next());
    }

    [Fact]
    public void StarredExercise_NeedsMidWorkBeep()
    {
        var engine = CreateEngine(CallOutMode.Follow, "*Lunges", "Squats");

        Assert.Equal("*Lunges", engine.Next());
        Assert.Equal("*Lunges", engine.CurrentExercise);
        Assert.True(engine.CurrentExerciseNeedsMidWorkBeep);

        Assert.Equal("Squats", engine.Next());
        Assert.False(engine.CurrentExerciseNeedsMidWorkBeep);
    }
}
