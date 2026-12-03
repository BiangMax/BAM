using System.Windows;
using BAM.Desktop.Data;
using BAM.Desktop.ViewModels;

namespace BAM.Desktop.Views;

internal partial class BatchLaunchWindow
{
    private readonly BatchLaunchViewModel _model;

    public BatchLaunchWindow(BatchLaunchViewModel model)
    {
        _model = model;
        DataContext = model;
        InitializeComponent();
    }

    /// <summary>用户勾选并确认的脚本，按总览卡片顺序排列。</summary>
    public IReadOnlyList<ScriptItem> Selection => _model.Selection;

    private void StartClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
