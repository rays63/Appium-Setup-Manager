using Avalonia.Controls;
using Avalonia.Platform.Storage;
using AppiumSetupManager.Localization;
using AppiumSetupManager.ViewModels;

namespace AppiumSetupManager.Views;

public partial class CommandLogView : UserControl
{
    private CommandLogViewModel? _subscribedVm;

    public CommandLogView()
    {
        InitializeComponent();
        LogScroll.FollowEnd(LogScrollViewer);
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.SaveFilePickerAsync = null;
            _subscribedVm = null;
        }

        if (DataContext is CommandLogViewModel vm)
        {
            _subscribedVm = vm;
            // The VM has no window reference — the view supplies StorageProvider access so the
            // export command can open a native save dialog without leaving MVVM.
            vm.SaveFilePickerAsync = PickSaveFileAsync;
        }
    }

    private async Task<IStorageFile?> PickSaveFileAsync(string suggestedName)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return null;

        return await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Strings.CommandLogExportDialogTitle,
            SuggestedFileName = suggestedName,
            DefaultExtension = "txt",
            ShowOverwritePrompt = true,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(Strings.CommandLogExportFileTypeName) { Patterns = new[] { "*.txt" } },
            },
        });
    }
}
