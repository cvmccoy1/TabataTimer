using TabataTimer.Models;
using TabataTimer.ViewModels;

namespace TabataTimer.Tests;

public class TabataSequenceTests
{
    [Fact]
    public void TotalDisplay_CountsWaitWorkAndRestBetweenRounds()
    {
        // 10 + 8×20 + 7×10 = 240 s (no rest after the final round)
        var seq = new TabataSequence { WaitSeconds = 10, Repeats = 8, WorkSeconds = 20, RestSeconds = 10 };

        Assert.Equal("04:00", seq.TotalDisplay);
    }

    [Fact]
    public void TotalDisplay_ShowsHoursWhenAnHourOrLonger()
    {
        // 0 + 25×120 + 24×30 = 3720 s = 1:02:00
        var seq = new TabataSequence { WaitSeconds = 0, Repeats = 25, WorkSeconds = 120, RestSeconds = 30 };

        Assert.Equal("1:02:00", seq.TotalDisplay);
    }

    [Fact]
    public void PhaseDisplays_AreMinutesAndSeconds()
    {
        var seq = new TabataSequence { WaitSeconds = 5, WorkSeconds = 65, RestSeconds = 30 };

        Assert.Equal("00:05", seq.WaitDisplay);
        Assert.Equal("01:05", seq.WorkDisplay);
        Assert.Equal("00:30", seq.RestDisplay);
    }

    [Fact]
    public void SequenceViewModel_ShowsRepeatsWithMultiplicationSign()
    {
        var vm = new TabataSequenceViewModel(new TabataSequence { Repeats = 12 });

        Assert.Equal("12×", vm.RepeatsDisplay);
    }

    [Theory]
    [InlineData(0, "0 items")]
    [InlineData(1, "1 item")]
    [InlineData(3, "3 items")]
    public void FolderViewModel_ItemCountDisplay(int sequences, string expected)
    {
        var folder = new SequenceFolder();
        for (int i = 0; i < sequences; i++) folder.Sequences.Add(new TabataSequence());

        Assert.Equal(expected, new FolderViewModel(folder).ItemCountDisplay);
    }
}
