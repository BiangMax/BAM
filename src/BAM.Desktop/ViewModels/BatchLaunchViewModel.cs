using BAM.Core;
using BAM.Desktop.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BAM.Desktop.ViewModels;

/// <summary>批量启动选择窗口中的一行。</summary>
internal sealed partial class BatchLaunchOption(ScriptItem script, bool canSelect, bool isSelected) : ObservableObject
{
    [ObservableProperty] private bool _isSelected = isSelected && canSelect;

    public ScriptItem Script { get; } = script;
    public bool CanSelect { get; } = canSelect;
    public string Name => Script.Name;
    public string Detail => CanSelect ? Describe(Script) : $"当前不可启动 · {Script.ProcessLabel}";

    private static string Describe(ScriptItem script) => script.Installation switch
    {
        { Kind: ProgramKind.Maa } => "由 MAA 按原设置启动模拟器",
        { Emulator: { } emulator } => $"先启动模拟器，等待 {emulator.WaitSeconds} 秒后启动软件",
        _ => "直接启动软件"
    };
}

/// <summary>勾选这次批量启动要处理的脚本，并记住上次选择。</summary>
internal sealed partial class BatchLaunchViewModel : ObservableObject
{
    public BatchLaunchViewModel(IEnumerable<BatchLaunchOption> options, string intervalHint)
    {
        Options = options.ToArray();
        IntervalHint = intervalHint;
        foreach (var option in Options)
            option.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(BatchLaunchOption.IsSelected)) RefreshCounts();
            };
    }

    public IReadOnlyList<BatchLaunchOption> Options { get; }
    public string IntervalHint { get; }
    public IReadOnlyList<ScriptItem> Selection =>
        Options.Where(option => option.IsSelected).Select(option => option.Script).ToArray();
    public bool HasSelection => Options.Any(option => option.IsSelected);
    public int SelectedCount => Options.Count(option => option.IsSelected);
    public int SelectableCount => Options.Count(option => option.CanSelect);
    public string CountLabel => $"已选择 {SelectedCount} / {SelectableCount} 组";
    public bool HasSelectable => SelectableCount > 0;

    [RelayCommand]
    private void SelectAll() => SetAll(true);

    [RelayCommand]
    private void SelectNone() => SetAll(false);

    private void SetAll(bool value)
    {
        foreach (var option in Options)
            if (option.CanSelect) option.IsSelected = value;
        RefreshCounts();
    }

    private void RefreshCounts()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(CountLabel));
    }
}
