using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using VoiceGarden.UI;

// How a test session starts: with the application's own styles, and with nothing else.
// The framework attribute is xUnit's hook; the application one names what builds the session.
[assembly: AvaloniaTestFramework]
[assembly: AvaloniaTestApplication(typeof(VoiceGarden.UI.UITests.UITestApp))]

namespace VoiceGarden.UI.UITests;

/// <summary>The entry point the session is built from.</summary>
public static class UITestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>
/// The application's own styles, resources and converters, without its start-up. <see cref="App"/>'s
/// builds the main view model, reads the registry and saved keys, sends an analytics event, opens a
/// window, and may write the registry: none of which a test may do.
/// </summary>
public sealed class HeadlessApp : App
{
    public override void OnFrameworkInitializationCompleted()
    {
        // Nothing, and not the base: see the class.
    }
}
