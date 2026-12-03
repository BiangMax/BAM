using System.IO;
using System.Text.Json;

namespace BAM.Desktop.Settings;

/// <summary>
/// 界面持久化状态：总览卡片、批量勾选、日志筛选、脚本选中、上次页面与窗口尺寸。
/// 只保存安装 ID 与界面选项，不保存路径、名称或任何本机标识。
/// </summary>
internal sealed class OverviewState(OverviewStateStore store, OverviewStateDocument document)
{
    private readonly HashSet<Guid> _paired = [.. document.Paired ?? []];
    private bool _showMemoryChart = document.ShowMemoryChart;
    private Guid[] _batchSelection = [.. document.BatchSelection ?? []];
    private string? _logSource = document.LogSource;
    private string? _logLevel = document.LogLevel;
    private bool _logFollow = document.LogFollow;
    private Guid? _scriptSelection = document.ScriptSelection;
    private string? _lastPage = document.LastPage;
    private double? _windowWidth = document.WindowWidth;
    private double? _windowHeight = document.WindowHeight;
    private bool _windowMaximized = document.WindowMaximized;

    public OverviewStateStore Store { get; } = store;
    public bool IsPaired(Guid id) => _paired.Contains(id);

    public void SetPaired(Guid id, bool paired)
    {
        if (paired ? !_paired.Add(id) : !_paired.Remove(id)) return;
        Save();
    }

    /// <summary>资源监控是否显示内存曲线。false 时显示 CPU。</summary>
    public bool ShowMemoryChart
    {
        get => _showMemoryChart;
        set
        {
            if (_showMemoryChart == value) return;
            _showMemoryChart = value;
            Save();
        }
    }

    /// <summary>上次批量启动勾选的安装。空集表示尚未选择过，界面默认全选。</summary>
    public IReadOnlyList<Guid> BatchSelection => _batchSelection;

    public void SetBatchSelection(IEnumerable<Guid> ids)
    {
        var next = ids.Distinct().ToArray();
        if (next.SequenceEqual(_batchSelection)) return;
        _batchSelection = next;
        Save();
    }

    /// <summary>运行日志页的来源筛选。null 表示全部来源。</summary>
    public string? LogSource
    {
        get => _logSource;
        set
        {
            if (_logSource == value) return;
            _logSource = value;
            Save();
        }
    }

    /// <summary>运行日志页的级别筛选。null 表示全部级别。</summary>
    public string? LogLevel
    {
        get => _logLevel;
        set
        {
            if (_logLevel == value) return;
            _logLevel = value;
            Save();
        }
    }

    /// <summary>运行日志页是否跟随最新记录。</summary>
    public bool LogFollow
    {
        get => _logFollow;
        set
        {
            if (_logFollow == value) return;
            _logFollow = value;
            Save();
        }
    }

    /// <summary>脚本管理页上次选中的安装。null 表示还没选过。</summary>
    public Guid? ScriptSelection
    {
        get => _scriptSelection;
        set
        {
            if (_scriptSelection == value) return;
            _scriptSelection = value;
            Save();
        }
    }

    /// <summary>上次停留的页面名称。null 表示还没记录。</summary>
    public string? LastPage
    {
        get => _lastPage;
        set
        {
            if (_lastPage == value) return;
            _lastPage = value;
            Save();
        }
    }

    /// <summary>上次的窗口宽度，未记录时为 null。</summary>
    public double? WindowWidth => _windowWidth;

    /// <summary>上次的窗口高度，未记录时为 null。</summary>
    public double? WindowHeight => _windowHeight;

    /// <summary>上次是否最大化。</summary>
    public bool WindowMaximized => _windowMaximized;

    /// <summary>一次写入窗口尺寸与最大化状态，避免连续多次保存。</summary>
    public void SetWindowSize(double width, double height, bool maximized)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0) return;
        if (_windowWidth == width && _windowHeight == height && _windowMaximized == maximized) return;
        _windowWidth = width;
        _windowHeight = height;
        _windowMaximized = maximized;
        Save();
    }

    private void Save() => _ = Store.QueueSave(new(OverviewStateStore.SchemaVersion, _paired.ToArray(),
        _showMemoryChart, _batchSelection, _logSource, _logLevel, _logFollow, _scriptSelection, _lastPage,
        _windowWidth, _windowHeight, _windowMaximized));
}

/// <summary>
/// 界面状态单独成文，避免与主题、托盘偏好或卡片顺序互相覆盖。
/// 文件名沿用 overview-state.json，改名会让已保存的状态丢失。
/// </summary>
internal sealed class OverviewStateStore(string? file = null, bool sessionOnly = false)
{
    public const int SchemaVersion = 1;
    private readonly string _file = file ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BAM", "overview-state.json");
    private bool _canWrite = true;
    private Task _pending = Task.CompletedTask;

    public async Task<OverviewStateDocument> LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ReadAsync(_file, cancellationToken);
        }
        catch (FileNotFoundException) { return new(SchemaVersion); }
        catch (DirectoryNotFoundException) { return new(SchemaVersion); }
        catch (NotSupportedException)
        {
            _canWrite = false;
            return new(SchemaVersion);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _canWrite = false;
            try
            {
                return await ReadAsync(_file + ".bak", cancellationToken);
            }
            catch (Exception backupError) when (backupError is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
            {
                return new(SchemaVersion);
            }
        }
    }

    public Task QueueSave(OverviewStateDocument document)
    {
        if (sessionOnly || !_canWrite) return Task.CompletedTask;
        return _pending = SaveAfterAsync(_pending, document);
    }

    public Task FlushAsync() => _pending;

    private static async Task<OverviewStateDocument> ReadAsync(string file, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
        if (stream.Length > 16384) throw new JsonException();
        var document = await JsonSerializer.DeserializeAsync<OverviewStateDocument>(stream, cancellationToken: cancellationToken);
        if (document is null || document.SchemaVersion != SchemaVersion) throw new NotSupportedException();
        return document;
    }

    private async Task SaveAfterAsync(Task previous, OverviewStateDocument document)
    {
        await previous.ConfigureAwait(false);
        await Task.Run(async () =>
        {
            var temporary = _file + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
                    await JsonSerializer.SerializeAsync(stream, document,
                        cancellationToken: CancellationToken.None).ConfigureAwait(false);

                if (File.Exists(_file)) File.Replace(temporary, _file, _file + ".bak");
                else File.Move(temporary, _file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // 只影响界面记忆，写入失败时保留会话内状态即可，不必打断用户。
                _canWrite = false;
            }
        }).ConfigureAwait(false);
    }
}

internal sealed record OverviewStateDocument(int SchemaVersion, IReadOnlyList<Guid>? Paired = null,
    bool ShowMemoryChart = false, IReadOnlyList<Guid>? BatchSelection = null,
    string? LogSource = null, string? LogLevel = null, bool LogFollow = true, Guid? ScriptSelection = null,
    string? LastPage = null, double? WindowWidth = null, double? WindowHeight = null,
    bool WindowMaximized = false);
