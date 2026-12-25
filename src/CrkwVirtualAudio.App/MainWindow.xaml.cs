using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace CrkwVirtualAudio.App;

/// <summary>La ventana.</summary>
internal sealed partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly Action<Preferences> _reopen;
    private Preferences _preferences;

    public MainWindow(Preferences preferences, Action<Preferences> reopen)
    {
        (_preferences, _reopen) = (preferences, reopen);
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        AppWindow.Resize(new SizeInt32(900, 860));
        SetTexts();
        SetChoices();
        _timer.Tick += (_, _) => Level.Value = Model.ReadLevel();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Root.Loaded += async (_, _) => await Model.RefreshAsync().ConfigureAwait(true);
    }

    internal MainViewModel Model { get; } = new(new VirtualAudio(), new ElevatedConsole());

    private void SetTexts()
    {
        DriverTitle.Text = Localized.Of("Controlador", "Driver");
        InstallButton.Content = Localized.Of("Instalar…", "Install…");
        UninstallButton.Content = Localized.Of("Desinstalar…", "Uninstall…");
        RefreshButton.Content = Localized.Of("Actualizar", "Refresh");
        SoundTitle.Text = Localized.Of("Probar el sonido", "Test the sound");
        OutputBox.PlaceholderText = Localized.Of("Elige un altavoz", "Choose a speaker");
        ToneButton.Content = Localized.Of("Tono de prueba", "Test tone");
        RecordButton.Content = Localized.Of("Grabar 5 segundos", "Record 5 seconds");
        AutomationProperties.SetName(LanguageBox, Localized.Of("Idioma", "Language"));
        AutomationProperties.SetName(ThemeBox, Localized.Of("Tema", "Theme"));
        AutomationProperties.SetName(OutputBox, Localized.Of("Altavoz", "Speaker"));
        AutomationProperties.SetName(Level, Localized.Of("Volumen", "Level"));
    }

    private void SetChoices()
    {
        LanguageBox.SelectedIndex = Localized.IsSpanish ? 0 : 1;
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Sistema", "System"), Tag = nameof(ElementTheme.Default) });
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Claro", "Light"), Tag = nameof(ElementTheme.Light) });
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Oscuro", "Dark"), Tag = nameof(ElementTheme.Dark) });
        ElementTheme theme = Enum.TryParse(_preferences.Theme, out ElementTheme saved) ? saved : ElementTheme.Default;
        ThemeBox.SelectedIndex = (int)theme;
        Root.RequestedTheme = theme;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        string language = (string)((ComboBoxItem)LanguageBox.SelectedItem).Tag;
        if (language == (Localized.IsSpanish ? "es" : "en"))
        {
            return;
        }

        _preferences = _preferences with { Language = language };
        _preferences.Save();
        _reopen(_preferences);
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        string theme = (string)((ComboBoxItem)ThemeBox.SelectedItem).Tag;
        if (theme == _preferences.Theme)
        {
            return;
        }

        _preferences = _preferences with { Theme = theme };
        _preferences.Save();
        Root.RequestedTheme = Enum.Parse<ElementTheme>(theme);
    }

    private void OnOutputChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OutputBox.SelectedItem is AudioEndpoint endpoint && endpoint != Model.Selected)
        {
            Model.Selected = endpoint;
        }
    }

    private async void OnRefresh(object sender, RoutedEventArgs e) => await Model.RefreshAsync().ConfigureAwait(true);

    private async void OnTone(object sender, RoutedEventArgs e) => await Model.PlayToneAsync().ConfigureAwait(true);

    private async void OnRecord(object sender, RoutedEventArgs e)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        await Model.RecordAsync(Path.Combine(folder, $"CrkwVirtualAudio {DateTime.Now:yyyy-MM-dd HH-mm-ss}.wav")).ConfigureAwait(true);
    }

    private async void OnInstall(object sender, RoutedEventArgs e)
    {
        CheckBox accept = new() { Content = Localized.Of("Acepto instalar un controlador de prueba en este equipo", "I accept installing a test driver on this computer") };
        OperationResult preview = await Model.PreviewInstallAsync(acceptTestDriver: false).ConfigureAwait(true);
        List<CheckResult> failed = [.. preview.Checks.Where(check => !check.Passed && check.Id != Prechecks.Administrator)];
        bool onlyAcceptance = failed is [{ Id: "computer" }];
        StackPanel content = new() { Spacing = 8 };
        foreach (string line in failed.Count > 0 ? failed.Select(check => check.Message) : preview.Steps.Select(step => step.Description))
        {
            content.Children.Add(new TextBlock { Text = $"• {line}", TextWrapping = TextWrapping.Wrap });
        }

        bool possible = failed.Count == 0 || onlyAcceptance;
        if (onlyAcceptance)
        {
            content.Children.Add(accept);
        }

        if (possible)
        {
            content.Children.Add(new TextBlock { Text = Localized.Of("Windows pedirá permisos de administrador. Si algo falla, se deshace todo.", "Windows will ask for administrator rights. If anything fails, everything is undone."), TextWrapping = TextWrapping.Wrap });
        }

        ContentDialog dialog = Dialog(possible ? Localized.Of("Instalar el controlador", "Install the driver") : Localized.Of("No se puede instalar", "It cannot be installed"), content, possible ? Localized.Of("Instalar", "Install") : null);
        dialog.IsPrimaryButtonEnabled = !onlyAcceptance;
        accept.Click += (_, _) => dialog.IsPrimaryButtonEnabled = accept.IsChecked == true;
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await Model.InstallAsync(accept.IsChecked == true).ConfigureAwait(true);
        }
    }

    private async void OnUninstall(object sender, RoutedEventArgs e)
    {
        TextBlock content = new() { Text = Localized.Of("Se quitarán el dispositivo, su paquete y su servicio. Windows pedirá permisos de administrador.", "The device, its package and its service will be removed. Windows will ask for administrator rights."), TextWrapping = TextWrapping.Wrap };
        if (await Dialog(Localized.Of("Desinstalar el controlador", "Uninstall the driver"), content, Localized.Of("Desinstalar", "Uninstall")).ShowAsync() == ContentDialogResult.Primary)
        {
            await Model.UninstallAsync().ConfigureAwait(true);
        }
    }

    private ContentDialog Dialog(string title, UIElement content, string? action) => new()
    {
        Title = title,
        Content = content,
        PrimaryButtonText = action ?? "",
        CloseButtonText = action is null ? Localized.Of("Cerrar", "Close") : Localized.Of("Cancelar", "Cancel"),
        DefaultButton = ContentDialogButton.Close,
        XamlRoot = Root.XamlRoot,
        RequestedTheme = Root.RequestedTheme,
    };
}
