using System.Runtime.InteropServices;
using CrkwVirtualAudio.Installation;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.Graphics;

namespace CrkwVirtualAudio.App;

/// <summary>La ventana.</summary>
internal sealed partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly Action<Preferences> _reopen;
    private readonly MainWindow? _previous;
    private Preferences _preferences;
    private bool _closed;

    /// <summary>Si sustituye a otra ventana, sigue en su sitio y con lo que se había escrito y elegido.</summary>
    public MainWindow(Preferences preferences, Action<Preferences> reopen, MainWindow? previous = null)
    {
        (_preferences, _reopen, _previous) = (preferences, reopen, previous);
        Model = previous?.Model ?? new(new VirtualAudio(), new ElevatedConsole());
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        SetSize();
        SetTexts();
        SetChoices();
        _timer.Tick += OnTick;
        _timer.Start();
        Closed += OnClosed;
        Root.Loaded += OnLoaded;
    }

    internal MainViewModel Model { get; }

    internal static InfoBarSeverity SeverityOf(MessageKind kind) => kind switch
    {
        MessageKind.Success => InfoBarSeverity.Success,
        MessageKind.Warning => InfoBarSeverity.Warning,
        MessageKind.Error => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Informational,
    };

    private void SetTexts()
    {
        DriverTitle.Text = Localized.Of("Controlador", "Driver");
        SoundTitle.Text = Localized.Of("Probar el sonido", "Test the sound");
        DeviceBox.Header = Localized.Of("Altavoz o micrófono", "Speaker or microphone");
        PackageBox.Header = Localized.Of("Carpeta del controlador", "Driver folder");

        // En el XAML, 0,1 se guarda con menos precisión y el lector de pantalla leería 0,10000000149.
        (ToneSecondsBox.Minimum, ListenSecondsBox.Minimum) = (0.1, 0.1);
        FrequencyBox.Header = Localized.Of("Frecuencia del tono (Hz)", "Tone frequency (Hz)");
        VolumeBox.Header = Localized.Of("Volumen del tono (%)", "Tone volume (%)");
        ToneSecondsBox.Header = Localized.Of("Duración del tono (s)", "Tone length (s)");
        ListenSecondsBox.Header = Localized.Of("Grabar o medir (s)", "Record or measure (s)");
        FolderBox.Header = Localized.Of("Carpeta de las grabaciones", "Recordings folder");

        // Con Alt y la letra se pulsa cada botón sin el ratón.
        SetButton(InstallButton, Localized.Of("Instalar…", "Install…"), "I");
        SetButton(UninstallButton, Localized.Of("Desinstalar…", "Uninstall…"), Localized.Of("D", "U"));
        SetButton(RefreshButton, Localized.Of("Actualizar", "Refresh"), Localized.Of("A", "F"));
        SetButton(PackageButton, Localized.Of("Cambiar…", "Change…"), "C", Localized.Of("Cambiar la carpeta del controlador", "Change the driver folder"));
        SetButton(ToneButton, Localized.Of("Tono de prueba", "Test tone"), "T");
        SetButton(RecordButton, Localized.Of("Grabar", "Record"), Localized.Of("G", "R"));
        SetButton(MeasureButton, Localized.Of("Medir el volumen", "Measure the level"), "M");
        SetButton(StopButton, Localized.Of("Parar", "Stop"), Localized.Of("P", "S"));
        SetButton(FolderButton, Localized.Of("Elegir…", "Choose…"), "E", Localized.Of("Elegir la carpeta de las grabaciones", "Choose the recordings folder"));
        LanguageBox.Header = Localized.Of("Idioma", "Language");
        ThemeBox.Header = Localized.Of("Tema", "Theme");
        LevelTitle.Text = Localized.Of("Volumen actual", "Current level");
        AutomationProperties.SetLabeledBy(Level, LevelTitle);
        AutomationProperties.SetName(Busy, Localized.Of("Trabajando", "Working"));
    }

    // Donde el texto del botón no basta por sí solo, el lector de pantalla lee el nombre completo.
    private static void SetButton(Button button, string text, string key, string? name = null)
    {
        button.Content = text;
        button.AccessKey = key;
        AutomationProperties.SetName(button, name ?? text);
    }

    private void SetChoices()
    {
        LanguageBox.SelectedIndex = Localized.IsSpanish ? 0 : 1;
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Sistema", "System"), Tag = nameof(ElementTheme.Default) });
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Claro", "Light"), Tag = nameof(ElementTheme.Light) });
        ThemeBox.Items.Add(new ComboBoxItem { Content = Localized.Of("Oscuro", "Dark"), Tag = nameof(ElementTheme.Dark) });
        ElementTheme theme = Enum.Parse<ElementTheme>(_preferences.Theme);
        ThemeBox.SelectedIndex = (int)theme;
        SetTheme(theme);
    }

    // La barra del título es de Windows y no sigue sola al tema elegido.
    private void SetTheme(ElementTheme theme)
    {
        Root.RequestedTheme = theme;
        AppWindow.TitleBar.PreferredTheme = theme switch
        {
            ElementTheme.Light => TitleBarTheme.Light,
            ElementTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
    }

    private void SetSize()
    {
        // Las ventanas se miden en píxeles: sin la escala, a 150 % saldría pequeña.
        double scale = GetDpiForWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id)) / 96.0;
        RectInt32 screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;

        // Centrada: donde la pone Windows, en una pantalla pequeña se saldría por abajo.
        (int width, int height) = (Math.Min((int)(800 * scale), screen.Width), Math.Min((int)(980 * scale), screen.Height));
        AppWindow.MoveAndResize(_previous is null
            ? new RectInt32(screen.X + ((screen.Width - width) / 2), screen.Y + ((screen.Height - height) / 2), width, height)
            : new RectInt32(_previous.AppWindow.Position.X, _previous.AppWindow.Position.Y, _previous.AppWindow.Size.Width, _previous.AppWindow.Size.Height));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min((int)(600 * scale), screen.Width);
            presenter.PreferredMinimumHeight = Math.Min((int)(400 * scale), screen.Height);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Root.Loaded -= OnLoaded;
        await Model.RefreshAsync().ConfigureAwait(true);
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _closed = true;
        _timer.Stop();
        Model.Stop();
    }

    // Fuera del hilo de la ventana: si el servicio de sonido tarda, la ventana no se para.
    private async void OnTick(object? sender, object e)
    {
        _timer.Stop();
        double level = await Task.Run(Model.ReadLevel).ConfigureAwait(true);
        if (!_closed)
        {
            Level.Value = level;
            _timer.Start();
        }
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        string language = (string)((ComboBoxItem)LanguageBox.SelectedItem).Tag;
        if (language == (Localized.IsSpanish ? "es" : "en"))
        {
            return;
        }

        _preferences = _preferences with { Language = language };
        _ = _preferences.Save();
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
        SetTheme(Enum.Parse<ElementTheme>(theme));
        if (_preferences.Save() is { } problem)
        {
            Model.Tell(MessageKind.Warning, problem);
        }
    }

    private void OnDeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DeviceBox.SelectedItem is DeviceChoice choice && choice != Model.Selected)
        {
            Model.Selected = choice;
        }
    }

    private async void OnRefresh(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, Model.RefreshAsync()).ConfigureAwait(true);

    private async void OnTone(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, Model.PlayToneAsync()).ConfigureAwait(true);

    private async void OnMeasure(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, Model.MeasureAsync()).ConfigureAwait(true);

    private async void OnRecord(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, Model.RecordAsync(DateTime.Now)).ConfigureAwait(true);

    // Mientras trabaja, el botón se apaga y el foco saltaría a otro sitio: va a Parar, si se puede, y luego vuelve.
    private async Task KeepFocusAsync(object sender, Task work)
    {
        if (Model.CanStop)
        {
            _ = StopButton.Focus(FocusState.Programmatic);
        }

        await work.ConfigureAwait(true);
        Control control = (Control)sender;
        _ = control.Focus(FocusState.Programmatic);

        // El aviso quita sitio a lo demás: sin esto, taparía el botón que se acaba de pulsar.
        Root.UpdateLayout();
        control.StartBringIntoView();
    }

    private void OnStop(object sender, RoutedEventArgs e) => Model.Stop();

    private async void OnPackageFolder(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, ChooseFolderAsync(folder => Model.PackageFolder = folder)).ConfigureAwait(true);

    private async void OnRecordingFolder(object sender, RoutedEventArgs e) => await KeepFocusAsync(sender, ChooseFolderAsync(folder => Model.RecordingFolder = folder)).ConfigureAwait(true);

    private Task ChooseFolderAsync(Action<string> use) => Model.WorkAsync(async () =>
    {
        if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is { } folder)
        {
            use(folder.Path);
        }
    });

    private async void OnInstall(object sender, RoutedEventArgs e)
    {
        Task<OperationResult?> work = Model.PreviewInstallAsync();
        await KeepFocusAsync(sender, work).ConfigureAwait(true);
        if (await work.ConfigureAwait(true) is not { } preview)
        {
            return;
        }

        InstallPlan plan = new(preview);
        CheckBox accept = new() { Content = Localized.Of("Acepto instalar un controlador de prueba en este equipo", "I accept installing a test driver on this computer") };
        StackPanel content = Lines(plan.Lines);
        if (plan.NeedsAcceptance)
        {
            content.Children.Add(accept);
        }

        if (plan.IsPossible)
        {
            content.Children.Add(Line(Localized.Of("Windows pedirá permisos de administrador. Si algo falla, se deshace todo.", "Windows will ask for administrator rights. If anything fails, everything is undone.")));
        }
        else
        {
            content.Children.Add(Line(Localized.Of("El README explica cada caso en «Problemas».", "The README explains every case under 'Troubleshooting'.")));
        }

        ContentDialog dialog = Dialog(plan.IsPossible ? Localized.Of("Instalar el controlador", "Install the driver") : Localized.Of("No se puede instalar", "It cannot be installed"), content, plan.IsPossible ? Localized.Of("Instalar", "Install") : null);
        dialog.IsPrimaryButtonEnabled = !plan.NeedsAcceptance;
        accept.Click += (_, _) => dialog.IsPrimaryButtonEnabled = accept.IsChecked == true;
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await Model.InstallAsync(accept.IsChecked == true).ConfigureAwait(true);
            FocusDriver();
        }
    }

    private async void OnUninstall(object sender, RoutedEventArgs e)
    {
        Task<OperationResult?> work = Model.PreviewUninstallAsync();
        await KeepFocusAsync(sender, work).ConfigureAwait(true);
        if (await work.ConfigureAwait(true) is not { } preview)
        {
            return;
        }

        StackPanel content = Lines(preview.Steps.Select(step => step.Description));
        content.Children.Add(Line(Localized.Of("Windows pedirá permisos de administrador.", "Windows will ask for administrator rights.")));
        if (await Dialog(Localized.Of("Desinstalar el controlador", "Uninstall the driver"), content, Localized.Of("Desinstalar", "Uninstall")).ShowAsync() == ContentDialogResult.Primary)
        {
            await Model.UninstallAsync().ConfigureAwait(true);
            FocusDriver();
        }
    }

    // Tras instalar, el botón que sirve es el otro.
    private void FocusDriver() => _ = (Model.CanUninstall ? UninstallButton : InstallButton).Focus(FocusState.Programmatic);

    private static StackPanel Lines(IEnumerable<string> lines)
    {
        StackPanel panel = new() { Spacing = 8 };
        foreach (string line in lines)
        {
            panel.Children.Add(Line($"• {line}"));
        }

        return panel;
    }

    private static TextBlock Line(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetDpiForWindow(nint window);

    private ContentDialog Dialog(string title, UIElement content, string? action) => new()
    {
        Title = title,
        Content = new ScrollViewer { Content = content },
        PrimaryButtonText = action ?? "",
        CloseButtonText = action is null ? Localized.Of("Cerrar", "Close") : Localized.Of("Cancelar", "Cancel"),
        DefaultButton = ContentDialogButton.Close,
        XamlRoot = Root.XamlRoot,
        RequestedTheme = Root.RequestedTheme,
    };
}
