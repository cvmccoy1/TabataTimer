using TabataTimer.Models;
using TabataTimer.Tests.Fakes;
using TabataTimer.ViewModels;

namespace TabataTimer.Tests;

public class MainWindowViewModelTests
{
    private readonly FakeSettingsManager _settingsManager = new();
    private readonly AppSettings _settings = new();

    // What the fake dialogs return, and what they were last asked.
    private string? _folderDialogResult;
    private string? _folderDialogProposed;
    private List<string> _folderDialogUsedNames = [];
    private Func<TabataSequence?, TabataSequence?> _editDialog = _ => null;

    private MainWindowViewModel CreateViewModel() => new(
        _settings,
        _settingsManager,
        (existing, _, _) => _editDialog(existing),
        (proposed, used) =>
        {
            _folderDialogProposed = proposed;
            _folderDialogUsedNames = [.. used];
            return _folderDialogResult;
        });

    private static TabataSequence Seq(string name) => new() { Name = name };
    private static SequenceFolder Folder(string name) => new() { Name = name };

    private static List<string> Names(MainWindowViewModel vm) => vm.CurrentItems
        .Select(i => i switch
        {
            FolderViewModel f => "folder:" + f.Name,
            TabataSequenceViewModel s => "seq:" + s.Name,
            _ => "?"
        })
        .ToList();

    private static FolderViewModel FolderItem(MainWindowViewModel vm, string name) =>
        vm.CurrentItems.OfType<FolderViewModel>().Single(f => f.Name == name);

    private static TabataSequenceViewModel SeqItem(MainWindowViewModel vm, string name) =>
        vm.CurrentItems.OfType<TabataSequenceViewModel>().Single(s => s.Name == name);

    // ── Display ─────────────────────────────────────────────────────────────

    [Fact]
    public void Empty_ShowsEmptyStatus()
    {
        var vm = CreateViewModel();

        Assert.True(vm.IsEmpty);
        Assert.True(vm.IsAtRoot);
        Assert.Equal("Empty — create a sequence or folder", vm.StatusText);
        Assert.Equal("Home", Assert.Single(vm.Breadcrumbs).Name);
    }

    [Fact]
    public void CurrentItems_ListsFoldersBeforeSequences()
    {
        _settings.Sequences.AddRange([Seq("A"), Seq("B")]);
        _settings.RootFolders.Add(Folder("F"));

        var vm = CreateViewModel();

        Assert.Equal(["folder:F", "seq:A", "seq:B"], Names(vm));
        Assert.Equal("1 folder, 2 sequences", vm.StatusText);
        Assert.False(vm.IsEmpty);
    }

    // ── Navigation ──────────────────────────────────────────────────────────

    [Fact]
    public void OpenFolder_ShowsItsContentsAndBreadcrumbs()
    {
        var inner = Folder("Inner");
        inner.Sequences.Add(Seq("Deep"));
        _settings.RootFolders.Add(inner);
        var vm = CreateViewModel();

        vm.OpenFolderCommand.Execute(FolderItem(vm, "Inner"));

        Assert.Equal(["seq:Deep"], Names(vm));
        Assert.False(vm.IsAtRoot);
        Assert.Equal(["Home", "Inner"], vm.Breadcrumbs.Select(b => b.Name));
    }

    [Fact]
    public void Back_ReturnsToParentLevel()
    {
        _settings.RootFolders.Add(Folder("Inner"));
        var vm = CreateViewModel();
        vm.OpenFolderCommand.Execute(FolderItem(vm, "Inner"));

        vm.BackCommand.Execute(null);

        Assert.True(vm.IsAtRoot);
        Assert.Equal(["folder:Inner"], Names(vm));
    }

    [Fact]
    public void HomeBreadcrumb_JumpsToRootFromAnyDepth()
    {
        var b = Folder("B");
        var a = Folder("A");
        a.SubFolders.Add(b);
        _settings.RootFolders.Add(a);
        var vm = CreateViewModel();
        vm.OpenFolderCommand.Execute(FolderItem(vm, "A"));
        vm.OpenFolderCommand.Execute(FolderItem(vm, "B"));

        vm.Breadcrumbs[0].NavigateCommand.Execute(null);

        Assert.True(vm.IsAtRoot);
        Assert.Single(vm.Breadcrumbs);
    }

    // ── Folders ─────────────────────────────────────────────────────────────

    [Fact]
    public void NewFolder_AddsFolderAndSaves()
    {
        _settings.RootFolders.Add(Folder("Existing"));
        _folderDialogResult = "Legs";
        var vm = CreateViewModel();

        vm.NewFolderCommand.Execute(null);

        Assert.Equal(["Existing", "Legs"], _settings.RootFolders.Select(f => f.Name));
        Assert.Equal(["Existing"], _folderDialogUsedNames);
        Assert.Equal(1, _settingsManager.SaveCount);
    }

    [Fact]
    public void NewFolder_CancelledDialog_ChangesNothing()
    {
        _folderDialogResult = null;
        var vm = CreateViewModel();

        vm.NewFolderCommand.Execute(null);

        Assert.Empty(_settings.RootFolders);
        Assert.Equal(0, _settingsManager.SaveCount);
    }

    [Fact]
    public void RenameFolder_ExcludesOwnNameFromUsedNames()
    {
        _settings.RootFolders.AddRange([Folder("Arms"), Folder("Legs")]);
        _folderDialogResult = "Upper Body";
        var vm = CreateViewModel();

        vm.RenameFolderCommand.Execute(FolderItem(vm, "Arms"));

        Assert.Equal("Arms", _folderDialogProposed);
        Assert.Equal(["Legs"], _folderDialogUsedNames);
        Assert.Equal(["Upper Body", "Legs"], _settings.RootFolders.Select(f => f.Name));
    }

    [Fact]
    public void CopyFolder_ProposesUniqueNameAndDeepCopiesWithNewIds()
    {
        var sub = Folder("Sub");
        sub.Sequences.Add(Seq("Inner"));
        var original = Folder("Arms");
        original.SubFolders.Add(sub);
        original.Sequences.Add(Seq("Curls"));
        _settings.RootFolders.AddRange([original, Folder("Copy of Arms")]);
        var vm = CreateViewModel();
        _folderDialogResult = "Arms 2";

        vm.CopyFolderCommand.Execute(FolderItem(vm, "Arms"));

        Assert.Equal("Copy of Arms (2)", _folderDialogProposed);
        var copy = _settings.RootFolders.Single(f => f.Name == "Arms 2");
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal("Curls", Assert.Single(copy.Sequences).Name);
        Assert.NotEqual(original.Sequences[0].Id, copy.Sequences[0].Id);
        var copiedSub = Assert.Single(copy.SubFolders);
        Assert.Equal("Sub", copiedSub.Name);
        Assert.NotEqual(sub.Id, copiedSub.Id);
        Assert.Equal("Inner", Assert.Single(copiedSub.Sequences).Name);
    }

    [Fact]
    public void MoveFolder_MovesUpAndIgnoresMovesPastTheEnds()
    {
        _settings.RootFolders.AddRange([Folder("A"), Folder("B")]);
        var vm = CreateViewModel();

        vm.MoveFolderCommand.Execute((FolderItem(vm, "B"), -1));
        Assert.Equal(["B", "A"], _settings.RootFolders.Select(f => f.Name));

        vm.MoveFolderCommand.Execute((FolderItem(vm, "B"), -1));
        Assert.Equal(["B", "A"], _settings.RootFolders.Select(f => f.Name));
    }

    // ── Sequences ───────────────────────────────────────────────────────────

    [Fact]
    public void NewSequence_AddsDialogResultAtCurrentLevel()
    {
        var folder = Folder("F");
        _settings.RootFolders.Add(folder);
        _editDialog = existing => existing == null ? Seq("Fresh") : null;
        var vm = CreateViewModel();
        vm.OpenFolderCommand.Execute(FolderItem(vm, "F"));

        vm.NewSequenceCommand.Execute(null);

        Assert.Equal("Fresh", Assert.Single(folder.Sequences).Name);
        Assert.Empty(_settings.Sequences);
        Assert.Equal(1, _settingsManager.SaveCount);
    }

    [Fact]
    public void EditSequence_ReplacesSequenceInPlace()
    {
        var original = Seq("B");
        _settings.Sequences.AddRange([Seq("A"), original, Seq("C")]);
        _editDialog = existing => new TabataSequence { Id = existing!.Id, Name = "B2" };
        var vm = CreateViewModel();

        vm.EditSequenceCommand.Execute(SeqItem(vm, "B"));

        Assert.Equal(["A", "B2", "C"], _settings.Sequences.Select(s => s.Name));
        Assert.Equal(original.Id, _settings.Sequences[1].Id);
    }

    [Fact]
    public void EditSequence_CancelledDialog_ChangesNothing()
    {
        _settings.Sequences.Add(Seq("A"));
        var vm = CreateViewModel();

        vm.EditSequenceCommand.Execute(SeqItem(vm, "A"));

        Assert.Equal("A", _settings.Sequences[0].Name);
        Assert.Equal(0, _settingsManager.SaveCount);
    }

    [Fact]
    public void DuplicateSequence_CopiesSettingsUnderUniqueName()
    {
        var original = new TabataSequence
        {
            Name = "Friday",
            Repeats = 12,
            WorkSeconds = 10,
            CallOutMode = CallOutMode.Repeat,
            CallOutList = ["Squats"],
            Volume = 0.3
        };
        _settings.Sequences.AddRange([original, Seq("Copy of Friday")]);
        var vm = CreateViewModel();

        vm.DuplicateSequenceCommand.Execute(SeqItem(vm, "Friday"));

        var copy = _settings.Sequences[^1];
        Assert.Equal("Copy of Friday (2)", copy.Name);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal(12, copy.Repeats);
        Assert.Equal(CallOutMode.Repeat, copy.CallOutMode);
        Assert.Equal(["Squats"], copy.CallOutList);
        Assert.NotSame(original.CallOutList, copy.CallOutList);
        Assert.Equal(0.3, copy.Volume);
    }

    [Fact]
    public void MoveSequence_MovesDownAndIgnoresMovesPastTheEnds()
    {
        _settings.Sequences.AddRange([Seq("A"), Seq("B")]);
        var vm = CreateViewModel();

        vm.MoveSequenceCommand.Execute((SeqItem(vm, "A"), 1));
        Assert.Equal(["B", "A"], _settings.Sequences.Select(s => s.Name));

        vm.MoveSequenceCommand.Execute((SeqItem(vm, "A"), 1));
        Assert.Equal(["B", "A"], _settings.Sequences.Select(s => s.Name));
    }

    // ── Drag-drop ───────────────────────────────────────────────────────────

    [Fact]
    public void ReorderItem_MovesSequenceToDropPosition()
    {
        _settings.RootFolders.Add(Folder("F"));
        _settings.Sequences.AddRange([Seq("A"), Seq("B"), Seq("C")]);
        var vm = CreateViewModel();

        // CurrentItems: F(0) A(1) B(2) C(3); drop A after C → index 4.
        vm.ReorderItem(SeqItem(vm, "A"), 4);

        Assert.Equal(["B", "C", "A"], _settings.Sequences.Select(s => s.Name));
        Assert.Equal(["folder:F", "seq:B", "seq:C", "seq:A"], Names(vm));
    }

    [Fact]
    public void ReorderItem_MovesFolderUp()
    {
        _settings.RootFolders.AddRange([Folder("X"), Folder("Y"), Folder("Z")]);
        var vm = CreateViewModel();

        vm.ReorderItem(FolderItem(vm, "Z"), 0);

        Assert.Equal(["Z", "X", "Y"], _settings.RootFolders.Select(f => f.Name));
    }

    [Fact]
    public void ReorderItem_IgnoresSequenceDroppedAmongFolders()
    {
        _settings.RootFolders.AddRange([Folder("X"), Folder("Y")]);
        _settings.Sequences.AddRange([Seq("A"), Seq("B")]);
        var vm = CreateViewModel();

        vm.ReorderItem(SeqItem(vm, "B"), 1);

        Assert.Equal(["A", "B"], _settings.Sequences.Select(s => s.Name));
        Assert.Equal(0, _settingsManager.SaveCount);
    }

    [Fact]
    public void ReorderItem_IgnoresFolderDroppedAmongSequences()
    {
        _settings.RootFolders.AddRange([Folder("X"), Folder("Y")]);
        _settings.Sequences.AddRange([Seq("A"), Seq("B")]);
        var vm = CreateViewModel();

        vm.ReorderItem(FolderItem(vm, "X"), 4);

        Assert.Equal(["X", "Y"], _settings.RootFolders.Select(f => f.Name));
    }

    [Fact]
    public void MoveItemToFolder_MovesSequenceAndFolderIntoTarget()
    {
        var target = Folder("Target");
        _settings.RootFolders.AddRange([target, Folder("Other")]);
        _settings.Sequences.Add(Seq("A"));
        var vm = CreateViewModel();

        vm.MoveItemToFolder(SeqItem(vm, "A"), target);
        vm.MoveItemToFolder(FolderItem(vm, "Other"), target);

        Assert.Empty(_settings.Sequences);
        Assert.Equal("A", Assert.Single(target.Sequences).Name);
        Assert.Equal("Other", Assert.Single(target.SubFolders).Name);
        Assert.Equal(["folder:Target"], Names(vm));
    }

    [Fact]
    public void MoveItemToFolder_IgnoresFolderDroppedOnItself()
    {
        var folder = Folder("F");
        _settings.RootFolders.Add(folder);
        var vm = CreateViewModel();

        vm.MoveItemToFolder(FolderItem(vm, "F"), folder);

        Assert.Single(_settings.RootFolders);
        Assert.Empty(folder.SubFolders);
    }

    [Fact]
    public void MoveItemToBreadcrumb_MovesItemsUpToRoot()
    {
        var folder = Folder("F");
        folder.Sequences.Add(Seq("Deep"));
        folder.SubFolders.Add(Folder("Sub"));
        _settings.RootFolders.Add(folder);
        var vm = CreateViewModel();
        vm.OpenFolderCommand.Execute(FolderItem(vm, "F"));

        vm.MoveItemToBreadcrumb(SeqItem(vm, "Deep"), null);
        vm.MoveItemToBreadcrumb(FolderItem(vm, "Sub"), null);

        Assert.Empty(folder.Sequences);
        Assert.Empty(folder.SubFolders);
        Assert.Equal("Deep", Assert.Single(_settings.Sequences).Name);
        Assert.Equal(["F", "Sub"], _settings.RootFolders.Select(f => f.Name));
    }

    [Fact]
    public void MoveItemToBreadcrumb_CurrentLevelIsNoOp()
    {
        _settings.Sequences.Add(Seq("A"));
        var vm = CreateViewModel();

        vm.MoveItemToBreadcrumb(SeqItem(vm, "A"), null);

        Assert.Single(_settings.Sequences);
        Assert.Equal(0, _settingsManager.SaveCount);
    }
}
