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
    public void RunningScriptStaysUnselectedEvenWhenMarkedBefore()
    {
        var model = new BatchLaunchViewModel(
            [new(Script("MAA", ProcessState.Running), canSelect: false, isSelected: true)], "hint");

        Assert.False(model.HasSelection);
        Assert.Empty(model.Selection);
        Assert.Equal("已选择 0 / 0 组", model.CountLabel);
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
    public void SelectAllSkipsRowsThatCannotStart()
    {
        var model = new BatchLaunchViewModel(
        [
            new(Script("MaaEnd", ProcessState.Stopped), canSelect: true, isSelected: false),
            new(Script("MAA", ProcessState.Running), canSelect: false, isSelected: false)
        ], "hint");

        model.SelectAllCommand.Execute(null);

        Assert.Single(model.Selection);
        Assert.Equal("MaaEnd", model.Selection[0].Name);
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
