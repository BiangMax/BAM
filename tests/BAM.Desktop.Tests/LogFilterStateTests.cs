using System.IO;
using BAM.Core;
using BAM.Desktop.Data;
using BAM.Desktop.Settings;
using BAM.Desktop.ViewModels;
using Wpf.Ui.Controls;
using Xunit;

namespace BAM.Desktop.Tests;

public sealed class LogFilterStateTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("BamLogFilterTests-");
    private string StateFile => Path.Combine(_directory.FullName, "overview-state.json");
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FiltersSurviveReload()
    {
        var store = new OverviewStateStore(StateFile);
        var model = new LogsViewModel(Data(), new OverviewState(store, await store.LoadAsync(Cancellation)));
        Assert.Equal("全部来源", model.Source);
        Assert.Equal("全部级别", model.Level);
        Assert.True(model.Follow);

        model.Source = "MaaEnd";
        model.Level = "错误";
        model.Follow = false;

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        var next = new LogsViewModel(Data(), new OverviewState(reopened, await reopened.LoadAsync(Cancellation)));

        Assert.Equal("MaaEnd", next.Source);
        Assert.Equal("错误", next.Level);
        Assert.False(next.Follow);
    }

    [Fact]
    public async Task UnavailableSourceFallsBackToAllSources()
    {
        var store = new OverviewStateStore(StateFile);
        await store.QueueSave(new(OverviewStateStore.SchemaVersion, LogSource: "已卸载的软件", LogLevel: "信息"));
        await store.FlushAsync();

        var next = new LogsViewModel(Data(), new OverviewState(store, await store.LoadAsync(Cancellation)));

        Assert.Equal("全部来源", next.Source);
        Assert.Equal("信息", next.Level);
    }

    [Fact]
    public void RestoringFiltersDoesNotWriteTheFile()
    {
        var store = new OverviewStateStore(StateFile);
        _ = new LogsViewModel(Data(), new OverviewState(store,
            new(OverviewStateStore.SchemaVersion, LogSource: "MaaEnd", LogLevel: "错误", LogFollow: false)));

        Assert.False(File.Exists(StateFile));
    }

    private static IDesktopData Data() => new LogData();

    private static ScriptItem Script(string name) => new(name, "游戏", "版本未知", SymbolRegular.Apps24, Tone.Success,
        ProcessState.Stopped, GameTaskState.Unsupported, "", "", "—", "");

    private sealed class LogData : IDesktopData
    {
        public bool IsDemo => true;
        public bool HasResourceSource => false;
        public IReadOnlyList<ScriptItem> Scripts => [Script("MaaEnd"), Script("BBchannel")];
        public IReadOnlyList<LogEntry> Logs =>
        [
            new(DateTimeOffset.UnixEpoch, "MaaEnd", LogLevel.Error, "连接模拟器失败", ""),
            new(DateTimeOffset.UnixEpoch, "BBchannel", LogLevel.Information, "已启动", "")
        ];
        public string? GetLogSourceNotice(string source) => null;
        public ResourceFrame? ReadResources(DateTimeOffset time) => null;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
