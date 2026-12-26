using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace VoiceGarden.UI.Views;

public partial class VoicesView : UserControl
{
    public VoicesView()
    {
        InitializeComponent();
        AvaloniaXamlLoader.Load(this);

        // Ahead of the list's own key handling: a row's Space is its check box's.
        AddHandler(KeyDownEvent, OnVoiceKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Space on a row ticks its check box. The voices are a list, and in a list a row takes the focus:
    /// Space would be the list's own "select this row", where the check box inside the row is what a
    /// user means by it (issue #8). So Space is taken here, before the list sees it. The arrow keys
    /// still move from row to row, and the mouse is untouched.
    /// </summary>
    private void OnVoiceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Source is not ListBoxItem { DataContext: ViewModels.VoiceEntry voice }) return;
        voice.IsSelected = !voice.IsSelected;
        e.Handled = true;
    }

    /// <summary>
    /// Opens the voice-cloning dialog. Cloned voices install as SAPI tokens
    /// behind this tab, so the installed state is re-read afterwards.
    /// </summary>
    private async void OnCloneVoiceClick(object? sender, RoutedEventArgs e)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        var dialog = new VoiceCloningWindow();
        if (owner is not null)
            await dialog.ShowDialog(owner);
        else
            dialog.Show();

        if (DataContext is ViewModels.VoicesViewModel vm && vm.RefreshInstalledCommand.CanExecute(null))
            await vm.RefreshInstalledCommand.ExecuteAsync(null);
    }
}
