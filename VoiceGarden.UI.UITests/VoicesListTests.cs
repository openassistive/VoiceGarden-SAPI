using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using VoiceGarden.UI.ViewModels;
using VoiceGarden.UI.Views;
using Xunit;

namespace VoiceGarden.UI.UITests;

/// <summary>
/// The Voices tab with a keyboard (issue #8: "when selecting voices in the manage models screen, space
/// cannot be used to select checkboxes"). A voice is a row of a list, and in a list the row itself takes
/// the focus: Space means "select this row", where the check box inside it is what a user means to tick.
/// </summary>
public class VoicesListTests
{
    private static VoiceEntry AVoice(string name) => new() { Name = name, Language = "English", EngineName = "Piper" };

    /// <summary>The tab as the main window shows it, with these voices loaded and nothing else run.</summary>
    private static (Window Window, ListBox List) ShowVoicesTab(params VoiceEntry[] voices)
    {
        var viewModel = new VoicesViewModel(AnUnstartedMain());
        foreach (var voice in voices) viewModel.AllVoices.Add(voice);
        // ApplyFilter is private; a filter touched twice, as a user might, brings every voice through it.
        viewModel.InstalledOnly = true;
        viewModel.InstalledOnly = false;
        var view = new VoicesView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        window.UpdateLayout();
        return (window, view.GetVisualDescendants().OfType<ListBox>().Single());
    }

    /// <summary>
    /// A MainViewModel that was never started. Its constructor reads the registry and saved keys, sends
    /// an analytics event and begins loading voices; none of that belongs in a test. The tab's view
    /// model needs it only as the holder of its siblings, and only once voices are loaded.
    /// </summary>
    private static MainViewModel AnUnstartedMain() =>
        (MainViewModel)RuntimeHelpers.GetUninitializedObject(typeof(MainViewModel));

    [AvaloniaFact]
    public void The_app_loads_its_styles_and_builds_its_views()
    {
        var (_, list) = ShowVoicesTab(AVoice("Piper Amy"), AVoice("Piper Ryan"));
        Assert.Equal(2, list.ItemCount);
        Assert.NotNull(list.ContainerFromIndex(1));
    }

    [AvaloniaFact]
    public void Space_on_a_focused_voice_ticks_its_check_box()
    {
        var voice = AVoice("Piper Amy");
        var (window, list) = ShowVoicesTab(voice, AVoice("Piper Ryan"));
        var row = list.ContainerFromIndex(0) as ListBoxItem;
        Assert.NotNull(row);
        row!.Focus();
        Assert.True(row.IsFocused, "the first row should be able to take the focus");

        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

        Assert.True(voice.IsSelected, "Space on the focused row should tick its check box");
    }

    [AvaloniaFact]
    public void Space_again_unticks_it()
    {
        var voice = AVoice("Piper Amy");
        voice.IsSelected = true;
        var (window, list) = ShowVoicesTab(voice);
        var row = list.ContainerFromIndex(0) as ListBoxItem;
        Assert.NotNull(row);
        row!.Focus();

        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

        Assert.False(voice.IsSelected, "Space on a ticked row should untick its check box");
    }

    [AvaloniaFact]
    public void The_check_box_tells_a_screen_reader_which_voice_it_selects()
    {
        var voice = AVoice("Piper Amy");
        var (_, list) = ShowVoicesTab(voice);
        var checkBox = list.ContainerFromIndex(0)!.GetVisualDescendants().OfType<CheckBox>().Single();
        var name = Avalonia.Automation.AutomationProperties.GetName(checkBox);
        Assert.False(string.IsNullOrWhiteSpace(name), "the check box should be named for a screen reader");
        Assert.Contains("Piper Amy", name);
    }
}
