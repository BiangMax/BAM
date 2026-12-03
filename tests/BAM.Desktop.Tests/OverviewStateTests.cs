using System.IO;
using BAM.Core;
using BAM.Desktop.Data;
using BAM.Desktop.Settings;
using BAM.Desktop.ViewModels;
using Wpf.Ui.Controls;
using Xunit;

namespace BAM.Desktop.Tests;

public sealed class OverviewStateTests : IDisposable
{
    private static readonly Guid MaaEndId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ChannelId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("BamOverviewTests-");
    private string StateFile => Path.Combine(_directory.FullName, "overview-state.json");
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PairingSwitchSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var model = NewModel(store, await store.LoadAsync(Cancellation));
        model.Cards[0].PairEnabled = true;

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        Assert.True(new OverviewState(reopened, await reopened.LoadAsync(Cancellation)).IsPaired(MaaEndId));
    }

    [Fact]
    public async Task TurningPairingOffIsAlsoRemembered()
    {
        var store = new OverviewStateStore(StateFile);
        await store.QueueSave(new(OverviewStateStore.SchemaVersion, new[] { MaaEndId }));
        await store.FlushAsync();
        var model = NewModel(store, await store.LoadAsync(Cancellation));
        Assert.True(model.Cards[0].PairEnabled);

        model.Cards[0].PairEnabled = false;

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        Assert.False(new OverviewState(reopened, await reopened.LoadAsync(Cancellation)).IsPaired(MaaEndId));
    }

    [Fact]
    public void RestoringPairingDoesNotWriteTheFile()
    {
        var store = new OverviewStateStore(StateFile);
        var model = NewModel(store, new(OverviewStateStore.SchemaVersion, new[] { MaaEndId }));

        Assert.True(model.Cards[0].PairEnabled);
        Assert.False(File.Exists(StateFile));
    }

    [Fact]
    public void CardWithoutInstallationKeepsTheSwitchOff()
    {
        var model = new DashboardViewModel(new StateData(
            new ScriptItem("演示", "游戏", "版本未知", SymbolRegular.Apps24, Tone.Neutral, ProcessState.Stopped,
                GameTaskState.Unsupported, "", "", "—", "")));

        Assert.False(model.Cards[0].PairEnabled);
        model.Cards[0].PairEnabled = true;
        Assert.True(model.Cards[0].PairEnabled);
    }

    [Fact]
    public async Task ChartSelectionSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var model = NewModel(store, await store.LoadAsync(Cancellation));
        Assert.False(model.ShowMemory);

        model.ShowMemory = true;

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        var next = NewModel(reopened, await reopened.LoadAsync(Cancellation));
        Assert.True(next.ShowMemory);
        Assert.False(next.ShowCpu);
    }

    [Fact]
    public void RestoredChartSelectionDoesNotWriteTheFile()
    {
        var store = new OverviewStateStore(StateFile);
        var model = NewModel(store, new(OverviewStateStore.SchemaVersion, null, ShowMemoryChart: true));

        Assert.True(model.ShowMemory);
        Assert.False(File.Exists(StateFile));
    }

    [Fact]
    public async Task BatchSelectionSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var state = new OverviewState(store, await store.LoadAsync(Cancellation));

        state.SetBatchSelection(new[] { ChannelId, ChannelId, MaaEndId });

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        Assert.Equal(new[] { ChannelId, MaaEndId },
            new OverviewState(reopened, await reopened.LoadAsync(Cancellation)).BatchSelection);
    }

    [Fact]
    public async Task CorruptFileFallsBackToDefaults()
    {
        await File.WriteAllTextAsync(StateFile, "{ not json", Cancellation);

        var document = await new OverviewStateStore(StateFile).LoadAsync(Cancellation);

        Assert.Empty(document.Paired ?? []);
    }

    [Fact]
    public async Task SessionOnlyStoreNeverWrites()
    {
        var store = new OverviewStateStore(StateFile, sessionOnly: true);
        var model = NewModel(store, await store.LoadAsync(Cancellation));
        model.Cards[0].PairEnabled = true;

        await store.FlushAsync();

        Assert.False(File.Exists(StateFile));
    }

    [Fact]
    public async Task UnknownSchemaVersionIsNotOverwritten()
    {
        await File.WriteAllTextAsync(StateFile, """{"SchemaVersion":9,"Paired":[]}""", Cancellation);
        var store = new OverviewStateStore(StateFile);
        var model = NewModel(store, await store.LoadAsync(Cancellation));

        model.Cards[0].PairEnabled = true;
        await store.FlushAsync();

        Assert.Contains("\"SchemaVersion\":9", await File.ReadAllTextAsync(StateFile, Cancellation));
    }

    [Fact]
    public async Task ScriptSelectionSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var model = new ScriptsViewModel(Data(), new OverviewState(store, await store.LoadAsync(Cancellation)));
        Assert.Equal("MaaEnd", model.Selected?.Name);

        model.Selected = model.Items[1];

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        var next = new ScriptsViewModel(Data(), new OverviewState(reopened, await reopened.LoadAsync(Cancellation)));

        Assert.Equal("BBchannel", next.Selected?.Name);
    }

    [Fact]
    public async Task UnavailableRememberedScriptFallsBackToTheFirstOne()
    {
        var store = new OverviewStateStore(StateFile);
        await store.QueueSave(new(OverviewStateStore.SchemaVersion, ScriptSelection: Guid.NewGuid()));
        await store.FlushAsync();

        var model = new ScriptsViewModel(Data(), new OverviewState(store, await store.LoadAsync(Cancellation)));

        Assert.Equal("MaaEnd", model.Selected?.Name);
    }

    [Fact]
    public async Task LastPageSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var model = NewShell(new OverviewState(store, await store.LoadAsync(Cancellation)));
        Assert.Equal("总览", model.Selected.Label);

        model.Selected = model.Navigation[2];

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        var next = NewShell(new OverviewState(reopened, await reopened.LoadAsync(Cancellation)));

        Assert.Equal("运行日志", next.Selected.Label);
    }

    [Fact]
    public async Task UnknownRememberedPageFallsBackToOverview()
    {
        var store = new OverviewStateStore(StateFile);
        await store.QueueSave(new(OverviewStateStore.SchemaVersion, LastPage: "已移除的页面"));
        await store.FlushAsync();

        var model = NewShell(new OverviewState(store, await store.LoadAsync(Cancellation)));

        Assert.Equal("总览", model.Selected.Label);
    }

    [Fact]
    public async Task WindowSizeSurvivesReload()
    {
        var store = new OverviewStateStore(StateFile);
        var state = new OverviewState(store, await store.LoadAsync(Cancellation));

        state.SetWindowSize(1280, 800, maximized: true);

        await store.FlushAsync();
        var reopened = new OverviewStateStore(StateFile);
        var next = new OverviewState(reopened, await reopened.LoadAsync(Cancellation));
        Assert.Equal(1280, next.WindowWidth);
        Assert.Equal(800, next.WindowHeight);
        Assert.True(next.WindowMaximized);
    }

    [Fact]
    public void InvalidWindowSizeIsIgnored()
    {
        var store = new OverviewStateStore(StateFile);
        var state = new OverviewState(store, new(OverviewStateStore.SchemaVersion));

        state.SetWindowSize(0, double.NaN, maximized: true);

        Assert.Null(state.WindowWidth);
        Assert.Null(state.WindowHeight);
        Assert.False(state.WindowMaximized);
        Assert.False(File.Exists(StateFile));
    }

    private ShellViewModel NewShell(OverviewState state)
    {
        var settings = new SettingsViewModel(
            new SettingsStore(false, Path.Combine(_directory.FullName, "settings.json"), sessionOnly: true),
            new DesktopPreferences(), null, true, false);
        return new ShellViewModel(Data(), new DashboardViewModel(Data()), new ScriptsViewModel(Data()),
            new LogsViewModel(Data()), settings, state);
    }

    private static IDesktopData Data() =>
        new StateData(Script(MaaEndId, "MaaEnd", ProgramKind.MaaEnd), Script(ChannelId, "BBchannel", ProgramKind.BBchannel));

    private DashboardViewModel NewModel(OverviewStateStore store, OverviewStateDocument document) =>
        new(new StateData(
            Script(MaaEndId, "MaaEnd", ProgramKind.MaaEnd),
            Script(ChannelId, "BBchannel", ProgramKind.BBchannel)), null, new OverviewState(store, document));

    private static ScriptItem Script(Guid id, string name, ProgramKind kind)
    {
        var folder = Path.Combine(Path.GetTempPath(), name);
        var target = Path.Combine(folder, $"{name}.exe");
        var program = new ProgramInstallation(id, name, kind,
            new LaunchEntry(Path.Combine(folder, $"{name}.lnk"), target, folder, ""), folder, [target]);
        return new ScriptItem(name, "游戏", "版本未知", SymbolRegular.Apps24, Tone.Success, ProcessState.Stopped,
            GameTaskState.Unsupported, folder, folder, "—", "") { Installation = program };
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private sealed class StateData(params ScriptItem[] scripts) : IDesktopData
    {
        public bool IsDemo => true;
        public bool HasResourceSource => false;
        public IReadOnlyList<ScriptItem> Scripts { get; } = scripts;
        public IReadOnlyList<LogEntry> Logs => [];
        public string? GetLogSourceNotice(string source) => null;
        public ResourceFrame? ReadResources(DateTimeOffset time) => null;
    }
}
