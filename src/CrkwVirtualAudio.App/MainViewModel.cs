using System.ComponentModel;
using System.Runtime.CompilerServices;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.App;

/// <summary>Estado y acciones de la ventana, sin nada de WinUI para poder probarlo.</summary>
internal sealed class MainViewModel(VirtualAudio virtualAudio, IElevatedConsole console) : INotifyPropertyChanged
{
    private bool _isBusy;
    private string _headline = "";
    private string _message = "";
    private IReadOnlyList<string> _details = [];
    private IReadOnlyList<AudioEndpoint> _outputs = [];
    private AudioEndpoint? _selected;
    private InstalledState _installed = new([], [], false);

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            Set(ref _isBusy, value);
            Raise(nameof(CanInstall), nameof(CanUninstall), nameof(CanPlay));
        }
    }

    public string Headline { get => _headline; private set => Set(ref _headline, value); }

    public string Message
    {
        get => _message;
        private set
        {
            Set(ref _message, value);
            Raise(nameof(HasMessage));
        }
    }

    public bool HasMessage => Message.Length > 0;

    public IReadOnlyList<string> Details { get => _details; private set => Set(ref _details, value); }

    public IReadOnlyList<AudioEndpoint> Outputs { get => _outputs; private set => Set(ref _outputs, value); }

    /// <summary>Altavoz de las pruebas. Empieza en el virtual; si no está, no se elige ninguno.</summary>
    public AudioEndpoint? Selected
    {
        get => _selected;
        set
        {
            Set(ref _selected, value);
            Raise(nameof(CanPlay));
        }
    }

    public bool CanInstall => !IsBusy && _installed.IsEmpty;

    public bool CanUninstall => !IsBusy && !_installed.IsEmpty;

    public bool CanPlay => !IsBusy && Selected is not null;

    public Task RefreshAsync() => WorkAsync(RefreshCoreAsync);

    /// <summary>Lo que se haría y si se puede, para enseñarlo antes de pedir permiso.</summary>
    public Task<OperationResult> PreviewInstallAsync(bool acceptTestDriver) =>
        Task.Run(() => virtualAudio.Install(new(VirtualAudio.DefaultPackageFolder, Simulate: true, acceptTestDriver)));

    public Task InstallAsync(bool acceptTestDriver) =>
        ElevateAsync(["instalar", .. acceptTestDriver ? ["--aceptar-controlador-de-prueba"] : Array.Empty<string>()]);

    public Task UninstallAsync() => ElevateAsync(["desinstalar"]);

    public Task PlayToneAsync() => WorkAsync(async () =>
    {
        if (Selected is { } endpoint)
        {
            await virtualAudio.Audio.PlayToneAsync(endpoint.Id, new ToneOptions(), CancellationToken.None).ConfigureAwait(true);
        }
    });

    public Task RecordAsync(string path) => WorkAsync(async () =>
    {
        if (Selected is { } endpoint)
        {
            RecordingResult result = await virtualAudio.Audio.RecordAsync(endpoint.Id, path, TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(true);
            Message = Localized.Of($"Grabados {result.Seconds:F1} s. Volumen máximo: {result.Peak:P0}.", $"Recorded {result.Seconds:F1} s. Peak level: {result.Peak:P0}.");
        }
    });

    /// <summary>Volumen del altavoz elegido, de 0 a 100. Si acaba de desconectarse, 0.</summary>
    public double ReadLevel()
    {
        if (Selected is not { } endpoint)
        {
            return 0;
        }

        try
        {
            return virtualAudio.Audio.ReadPeak(endpoint.Id) * 100;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return 0;
        }
    }

    private Task ElevateAsync(string[] arguments) => WorkAsync(async () =>
    {
        int? code = await console.RunAsync([.. arguments, "--idioma", Localized.IsSpanish ? "es" : "en"]).ConfigureAwait(true);
        await RefreshCoreAsync().ConfigureAwait(true);
        Message = Describe(code);
    });

    private static string Describe(int? code) => code switch
    {
        null => Localized.Of("No has dado permiso. No se ha cambiado nada.", "You did not give permission. Nothing has been changed."),
        ExitCode.Success => Localized.Of("Hecho.", "Done."),
        ExitCode.RestartRequired => Localized.Of("Hecho. Reinicia Windows para terminar.", "Done. Restart Windows to finish."),
        ExitCode.Refused => Localized.Of("No se puede hacer en este equipo. No se ha cambiado nada.", "It cannot be done on this computer. Nothing has been changed."),
        ExitCode.RolledBack => Localized.Of("Ha fallado y se ha deshecho todo.", "It failed and everything has been undone."),
        ExitCode.Incomplete => Localized.Of("Ha fallado y quedan restos. Pulsa Desinstalar para quitarlos.", "It failed and something is left. Press Uninstall to remove it."),
        _ => Localized.Of($"Ha fallado (código {code}).", $"It failed (code {code})."),
    };

    private async Task RefreshCoreAsync()
    {
        (Status status, IReadOnlyList<AudioEndpoint> endpoints) = await Task.Run(() => (virtualAudio.ReadStatus(), virtualAudio.Audio.List())).ConfigureAwait(true);
        _installed = status.Installed;
        Headline = (_installed.IsEmpty, _installed.IsWorking) switch
        {
            (true, _) => Localized.Of("No instalado", "Not installed"),
            (_, true) => Localized.Of("Instalado y funcionando", "Installed and working"),
            _ => Localized.Of("Instalación incompleta", "Incomplete installation"),
        };
        Details = (string[])
        [
            Line("Modo de prueba de Windows", "Windows test mode", status.System.TestMode),
            Line("Arranque seguro", "Secure Boot", status.System.SecureBoot),
            Line("Integridad de memoria", "Memory integrity", status.System.MemoryIntegrity),
            Line("Reinicio pendiente", "Restart pending", status.System.RestartPending),
        ];
        string? previous = Selected?.Id;
        Outputs = (AudioEndpoint[])[.. endpoints.Where(endpoint => endpoint.Kind == EndpointKind.Output)];
        Selected = Outputs.FirstOrDefault(endpoint => endpoint.Id == previous) ?? Outputs.FirstOrDefault(endpoint => endpoint.IsOurs);
    }

    private static string Line(string spanish, string english, bool value) => $"{Localized.Of(spanish, english)}: {(value ? Localized.Of("sí", "yes") : "no")}";

    private async Task WorkAsync(Func<Task> work)
    {
        if (IsBusy)
        {
            return;
        }

        (IsBusy, Message) = (true, "");
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Message = error.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        field = value;
        Raise(name);
    }

    private void Raise(params string[] names)
    {
        foreach (string name in names)
        {
            PropertyChanged?.Invoke(this, new(name));
        }
    }
}
