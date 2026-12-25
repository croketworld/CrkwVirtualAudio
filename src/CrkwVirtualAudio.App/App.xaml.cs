using System.Globalization;
using Microsoft.UI.Xaml;

namespace CrkwVirtualAudio.App;

/// <summary>La aplicación.</summary>
public sealed partial class VirtualAudioApp : Application
{
    private MainWindow? _window;

    /// <summary>Prepara la aplicación.</summary>
    public VirtualAudioApp() => InitializeComponent();

    /// <inheritdoc/>
    protected override void OnLaunched(LaunchActivatedEventArgs args) => Open(Preferences.Load());

    // Al cambiar de idioma se abre otra ventana: así cambian todos los textos.
    internal void Open(Preferences preferences)
    {
        if (preferences.Language is { } language)
        {
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = new CultureInfo(language);
            CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(language);
        }

        MainWindow? previous = _window;
        _window = new MainWindow(preferences, Open, previous);
        _window.Activate();
        previous?.Close();
    }
}
