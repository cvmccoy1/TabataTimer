using TabataTimer.Models;
using TabataTimer.ViewModels;

namespace TabataTimer.Tests;

public class EditSequenceWindowViewModelTests
{
    private readonly AppSettings _settings = new();
    private readonly List<TabataSequence> _allSequences = [];

    private EditSequenceWindowViewModel CreateViewModel(TabataSequence? existing = null) =>
        new(existing, _settings, _allSequences, _ => { });

    private static EditSequenceWindowViewModel WithItems(EditSequenceWindowViewModel vm, params string[] texts)
    {
        foreach (var text in texts)
            vm.CallOutItems.Add(new CallOutItemViewModel(vm.CallOutItems.Count + 1, text));
        return vm;
    }

    // ── New vs. edit ────────────────────────────────────────────────────────

    [Fact]
    public void New_StartsWithDefaultsAndRequiresAName()
    {
        var vm = CreateViewModel();

        Assert.Equal("NEW SEQUENCE", vm.TitleText);
        Assert.Equal(10, vm.WaitSeconds);
        Assert.Equal(8, vm.Repeats);
        Assert.Equal(20, vm.WorkSeconds);
        Assert.Equal(10, vm.RestSeconds);
        Assert.False(vm.IsOkEnabled);
        Assert.Equal("Sequence name is required.", vm.ValidationMessage);
    }

    [Fact]
    public void Edit_LoadsTheExistingSequence()
    {
        var existing = new TabataSequence
        {
            Name = "Friday",
            WaitSeconds = 5,
            Repeats = 12,
            CallOutMode = CallOutMode.Repeat,
            CallOutList = ["Squats", "Lunges"],
            Volume = 0.4,
            WarningBeepEnabled = false
        };
        _allSequences.Add(existing);

        var vm = CreateViewModel(existing);

        Assert.Equal("EDIT SEQUENCE", vm.TitleText);
        Assert.Equal("Friday", vm.Name);
        Assert.Equal(12, vm.Repeats);
        Assert.Equal(0.4, vm.Volume);
        Assert.False(vm.WarningBeepEnabled);
        Assert.True(vm.IsCallOutPanelVisible);
        Assert.Equal(["Squats", "Lunges"], vm.CallOutItems.Select(i => i.Text));
        Assert.Equal([1, 2], vm.CallOutItems.Select(i => i.Index));
        Assert.True(vm.IsOkEnabled);
    }

    // ── Validation ──────────────────────────────────────────────────────────

    [Fact]
    public void DuplicateName_IsRejectedIgnoringCase()
    {
        _allSequences.Add(new TabataSequence { Name = "Friday" });
        var vm = CreateViewModel();

        vm.Name = "FRIDAY";

        Assert.False(vm.IsOkEnabled);
        Assert.Equal("A sequence named \"FRIDAY\" already exists.", vm.ValidationMessage);
    }

    [Fact]
    public void EditingKeepsItsOwnNameValid()
    {
        var existing = new TabataSequence { Name = "Friday" };
        _allSequences.Add(existing);

        var vm = CreateViewModel(existing);

        Assert.True(vm.IsOkEnabled);
        Assert.Equal("", vm.ValidationMessage);
    }

    [Theory]
    [InlineData(nameof(EditSequenceWindowViewModel.WaitSeconds), 31, "Wait time must be 0–30 seconds.")]
    [InlineData(nameof(EditSequenceWindowViewModel.Repeats), 0, "Repeats must be 1–25.")]
    [InlineData(nameof(EditSequenceWindowViewModel.Repeats), 26, "Repeats must be 1–25.")]
    [InlineData(nameof(EditSequenceWindowViewModel.WorkSeconds), 0, "Work time must be 1–120 seconds.")]
    [InlineData(nameof(EditSequenceWindowViewModel.WorkSeconds), 121, "Work time must be 1–120 seconds.")]
    [InlineData(nameof(EditSequenceWindowViewModel.RestSeconds), 31, "Rest time must be 1–30 seconds.")]
    public void OutOfRangeValues_AreRejected(string field, int value, string message)
    {
        var vm = CreateViewModel();
        vm.Name = "Valid";
        Assert.True(vm.IsOkEnabled);

        typeof(EditSequenceWindowViewModel).GetProperty(field)!.SetValue(vm, value);

        Assert.False(vm.IsOkEnabled);
        Assert.Equal(message, vm.ValidationMessage);
    }

    // ── OK / Cancel ─────────────────────────────────────────────────────────

    [Fact]
    public void Ok_BuildsTrimmedResultAndRaisesOkRequested()
    {
        var vm = CreateViewModel();
        vm.Name = "  Leg Day  ";
        vm.CallOutMode = CallOutMode.Follow;
        WithItems(vm, "  Squats ", "Lunges");
        bool ok = false;
        vm.OkRequested += (_, _) => ok = true;

        vm.OkCommand.Execute(null);

        Assert.True(ok);
        var result = vm.ResultSequence!;
        Assert.Equal("Leg Day", result.Name);
        Assert.Equal(CallOutMode.Follow, result.CallOutMode);
        Assert.Equal(["Squats", "Lunges"], result.CallOutList);
    }

    [Fact]
    public void Ok_WhenEditing_KeepsTheSequenceId()
    {
        var existing = new TabataSequence { Name = "Friday" };
        var vm = CreateViewModel(existing);

        vm.OkCommand.Execute(null);

        Assert.Equal(existing.Id, vm.ResultSequence!.Id);
    }

    [Fact]
    public void Cancel_RaisesCancelRequestedWithoutResult()
    {
        var vm = CreateViewModel();
        bool cancelled = false;
        vm.CancelRequested += (_, _) => cancelled = true;

        vm.CancelCommand.Execute(null);

        Assert.True(cancelled);
        Assert.Null(vm.ResultSequence);
    }

    // ── Call Out list ───────────────────────────────────────────────────────

    [Fact]
    public void CallOutPanel_IsShownOnlyWhenModeIsNotOff()
    {
        var vm = CreateViewModel();
        Assert.False(vm.IsCallOutPanelVisible);

        vm.CallOutMode = CallOutMode.Random;
        Assert.True(vm.IsCallOutPanelVisible);

        vm.CallOutMode = CallOutMode.Off;
        Assert.False(vm.IsCallOutPanelVisible);
    }

    [Fact]
    public void SwitchingToRepeat_TrimsListToRepeats()
    {
        var vm = CreateViewModel();
        vm.Repeats = 2;
        vm.CallOutMode = CallOutMode.Follow;
        WithItems(vm, "A", "B", "C", "D");

        vm.CallOutMode = CallOutMode.Repeat;

        Assert.Equal(["A", "B"], vm.CallOutItems.Select(i => i.Text));
    }

    [Fact]
    public void AddCallOutItem_InsertsAfterSelectionAndReindexes()
    {
        var vm = CreateViewModel();
        vm.CallOutMode = CallOutMode.Follow;
        WithItems(vm, "A", "B");
        vm.SelectedCallOutItem = vm.CallOutItems[0];

        vm.AddCallOutItemCommand.Execute(null);

        Assert.Equal(["A", "", "B"], vm.CallOutItems.Select(i => i.Text));
        Assert.Equal([1, 2, 3], vm.CallOutItems.Select(i => i.Index));
        Assert.Same(vm.CallOutItems[1], vm.SelectedCallOutItem);
    }

    [Fact]
    public void AddCallOutItem_DoesNothingWhenOff()
    {
        var vm = CreateViewModel();

        vm.AddCallOutItemCommand.Execute(null);

        Assert.Empty(vm.CallOutItems);
    }

    [Fact]
    public void RemoveCallOutItem_RemovesSelectionAndReindexes()
    {
        var vm = CreateViewModel();
        vm.CallOutMode = CallOutMode.Follow;
        WithItems(vm, "A", "B", "C");
        vm.SelectedCallOutItem = vm.CallOutItems[0];

        vm.RemoveCallOutItemCommand.Execute(null);

        Assert.Equal(["B", "C"], vm.CallOutItems.Select(i => i.Text));
        Assert.Equal([1, 2], vm.CallOutItems.Select(i => i.Index));
        Assert.Null(vm.SelectedCallOutItem);
    }

    [Fact]
    public void MoveCallOutItem_MovesToDropPositionAndReindexes()
    {
        var vm = WithItems(CreateViewModel(), "A", "B", "C");
        var a = vm.CallOutItems[0];

        // Drop A after C (insertion index 3).
        vm.MoveCallOutItem(a, 3);

        Assert.Equal(["B", "C", "A"], vm.CallOutItems.Select(i => i.Text));
        Assert.Equal([1, 2, 3], vm.CallOutItems.Select(i => i.Index));
        Assert.Same(a, vm.SelectedCallOutItem);
    }

    [Theory]
    [InlineData(0)] // its own position
    [InlineData(1)] // just after itself
    [InlineData(9)] // out of range
    public void MoveCallOutItem_IgnoresDropsThatDoNotMoveIt(int target)
    {
        var vm = WithItems(CreateViewModel(), "A", "B", "C");

        vm.MoveCallOutItem(vm.CallOutItems[0], target);

        Assert.Equal(["A", "B", "C"], vm.CallOutItems.Select(i => i.Text));
    }
}
