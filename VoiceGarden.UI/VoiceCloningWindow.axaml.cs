using System.Globalization;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.Layout;
using VoiceGarden.UI.Services;
using VoiceGarden.UI.Localization;

namespace VoiceGarden.UI;

/// <summary>
/// Hosts the reference file picker and microphone dialog. Only WAV files
/// created by this window are temporary; a browsed file belongs to the user.
/// </summary>
public partial class VoiceCloningWindow : Window
{
    private readonly VoiceCloningViewModel _vm;
    private readonly Action _browseHandler;
    private string? _recordedPath;

    public VoiceCloningWindow()
    {
        InitializeComponent();
        _vm = new VoiceCloningViewModel();
        DataContext = _vm;

        _browseHandler = async () => await PickReferenceAsync();
        _vm.RequestClose += Close;
        _vm.RequestBrowse += _browseHandler;

        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? (Avalonia.Media.FlowDirection)1
            : (Avalonia.Media.FlowDirection)0;

        Announce(Localization.Loc.GetString("CloneWindowTitle"));
    }

    private async Task PickReferenceAsync()
    {
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null) return;

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Localization.Loc.GetString("CloneReferenceLabel"),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("WAV audio") { Patterns = new[] { "*.wav" } },
                    new FilePickerFileType("All files") { Patterns = new[] { "*.*" } },
                },
            });

            var file = files.FirstOrDefault();
            if (file?.TryGetLocalPath() is string path)
            {
                DeleteRecording();
                _vm.SetReferencePath(path);
            }
        }
        catch (Exception ex)
        {
            _vm.ErrorText = $"{Loc.GetString("CloneReferenceLabel")}: {ex.Message}";
        }
    }

    private void Announce(string message)
    {
        PageAnnouncer.Text = message;
    }

    private async void RecordReference(object? sender, RoutedEventArgs e)
    {
        string path = Path.Combine(Path.GetTempPath(), $"VoiceGarden-{Guid.NewGuid():N}.wav");
        try
        {
            var stop = new Button { Content = Loc.GetString("CloneStopRecording") };
            var cancel = new Button { Content = Loc.GetString("Cancel") };
            var dialog = new Window
            {
                Title = Loc.GetString("CloneReferenceLabel"),
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                CanResize = false,
                FlowDirection = FlowDirection,
                Content = new StackPanel
                {
                    Margin = new Avalonia.Thickness(20), Spacing = 12,
                    Orientation = Orientation.Horizontal, Children = { stop, cancel }
                }
            };
            stop.Click += (_, _) => dialog.Close(true);
            cancel.Click += (_, _) => dialog.Close(false);
            dialog.Opened += (_, _) => stop.Focus();
            using var microphone = new ReferenceMicrophone();
            if (!await dialog.ShowDialog<bool>(this)) return;
            microphone.Save(path);
            if (new FileInfo(path).Length <= 44) throw new InvalidDataException(Loc.GetString("CloneBadRecording"));
            DeleteRecording();
            _recordedPath = path;
            _vm.SetReferencePath(path);
        }
        catch (Exception ex)
        {
            _vm.ErrorText = $"{Loc.GetString("CloneReferenceLabel")}: {ex.Message}";
        }
        finally
        {
            if (_recordedPath != path && File.Exists(path))
            {
                try { File.Delete(path); }
                catch (Exception ex) { _vm.ErrorText = $"{path}: {ex.Message}"; }
            }
        }
    }

    private void DeleteRecording()
    {
        if (_recordedPath is null) return;
        File.Delete(_recordedPath);
        _recordedPath = null;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _recordedPath == null) return;
        if (!_vm.CanChooseReference)
        {
            e.Cancel = true;
            return;
        }
        try { DeleteRecording(); }
        catch (Exception ex)
        {
            e.Cancel = true;
            _vm.ErrorText = $"{Loc.GetString("CloneReferenceLabel")}: {ex.Message}";
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _vm.RequestClose -= Close;
        _vm.RequestBrowse -= _browseHandler;
        base.OnClosed(e);
    }
}
