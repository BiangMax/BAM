using System.IO;
using BAM.Core;
using BAM.Desktop.Data;
using BAM.Desktop.ViewModels;
using Wpf.Ui.Controls;
using Xunit;

namespace BAM.Desktop.Tests;

public sealed class BatchLaunchTests
{
    [Fact]
    public void StartableScriptsAreSelectedByDefault()
    {
        var model = new BatchLaunchViewModel(
        [
            new(Script("MaaEnd", ProcessState.Stopped), canSelect: true, isSelected: true),
            new(Script("BBchannel", ProcessState.Stopped), canSelect: true, isSelected: true),
            new(Script("MAA", ProcessState.Running), canSelect: false, isSelected: true)
        ], "hint");

        Assert.Equal(2, model.SelectedCount);
        Assert.Equal(2, model.SelectableCount);
        Assert.Equal(new[] { "MaaEnd", "BBchannel" }, model.Selection.Select(script => script.Name));
        Assert.Equal("已选择 2 / 2 组", model.CountLabel);
        Assert.True(model.HasSelection);
    }

    [Fact]
    public void RememberedChoiceSurvivesEvenWhenThatScriptCannotStart()
    {
        var script = Script("MAA", ProcessState.Running);
        var model = new BatchLaunchViewModel([new(script, canSelect: false, isSelected: true)], "hint");

        Assert.True(model.Options[0].IsSelected);
        Assert.False(model.HasSelection);
        Assert.Empty(model.Selection);
        Assert.Equal(new[] { script.Installation!.Id }, model.SelectedIds);
        Assert.Equal("已选择 0 / 0 组", model.CountLabel);
    }

    [Fact]
    public void TogglingARowReportsTheWholeSelection()
    {
        var first = Script("MaaEnd", ProcessState.Stopped);
        var second = Script("BBchannel", ProcessState.Stopped);
        var reported = new List<IReadOnlyList<Guid>>();
        var model = new BatchLaunchViewModel(
        [
            new(first, canSelect: true, isSelected: true),
            new(second, canSelect: true, isSelected: true)
        ], "hint");
        model.SelectionChanged += ids => reported.Add(ids);

        model.Options[1].IsSelected = false;

        Assert.Equal(new[] { first.Installation!.Id }, Assert.Single(reported));
        Assert.Equal(new[] { first.Installation!.Id }, model.SelectedIds);
    }

    [Fact]
    public void SelectNoneClearsEveryRow()
    {
        var model = new BatchLaunchViewModel(
        [
            new(Script("MaaEnd", ProcessState.Stopped), canSelect: true, isSelected: true),
            new(Script("BBchannel", ProcessState.Stopped), canSelect: true, isSelected: false)
        ], "hint");

        model.SelectNoneCommand.Execute(null);

        Assert.False(model.HasSelection);
        Assert.Empty(model.Selection);
        Assert.All(model.Options, option => Assert.False(option.IsSelected));
    }

    [Fact]
    public void SelectAllChecksEveryRowButOnlyStartableOnesLaunch()
    {
        var model = new BatchLaunchViewModel(
        [
            new(Script("MaaEnd", ProcessState.Stopped), canSelect: true, isSelected: false),
            new(Script("MAA", ProcessState.Running), canSelect: false, isSelected: false)
        ], "hint");

        model.SelectAllCommand.Execute(null);

        Assert.All(model.Options, option => Assert.True(option.IsSelected));
        Assert.Equal("MaaEnd", Assert.Single(model.Selection).Name);
    }

    [Fact]
    public void UnstartableRowExplainsItsState()
    {
        var option = new BatchLaunchOption(Script("MAA", ProcessState.Running), canSelect: false, isSelected: false);

        Assert.Equal("当前不可启动 · 已启动", option.Detail);
    }

    private static ScriptItem Script(string name, ProcessState process)
    {
        var folder = Path.Combine(Path.GetTempPath(), name);
        var target = Path.Combine(folder, $"{name}.exe");
        var program = new ProgramInstallation(Guid.NewGuid(), name, ProgramKind.MaaEnd,
            new LaunchEntry(Path.Combine(folder, $"{name}.lnk"), target, folder, ""), folder, [target]);
        return new ScriptItem(name, "游戏", "版本未知", SymbolRegular.Apps24, Tone.Success, process,
            GameTaskState.Unsupported, folder, folder, "—", "") { Installation = program };
    }
}
