using System.ComponentModel;
using System.Runtime.CompilerServices;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.App;

/// <summary>Estado y acciones de la ventana, sin nada de WinUI para poder probarlo.</summary>
internal sealed class MainViewModel(VirtualAudio virtualAudio, IElevatedConsole console) : INotifyPropertyChanged
{
    private CancellationTokenSource? _sound;
    private InstalledState _installed = new([], [], false);

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy
    {
        get;
        private set
        {
            Set(ref field, value);
            Raise(nameof(IsIdle), nameof(CanInstall), nameof(CanUninstall), nameof(CanPlay), nameof(CanListen));
        }
    }

    public bool IsIdle => !IsBusy;

    public string Headline { get; private set => Set(ref field, value); } = "";

    public string Message
    {
        get;
        private set
        {
            Set(ref field, value);
            Raise(nameof(HasMessage));
        }
    } = "";

    public MessageKind Kind { get; private set => Set(ref field, value); }

    public bool HasMessage => Message.Length > 0;

    /// <summary>Estado de Windows y del dispositivo.</summary>
    public IReadOnlyList<string> Details { get; private set => Set(ref field, value); } = [];

    /// <summary>Lo que hizo la última instalación o desinstalación, paso a paso.</summary>
    public IReadOnlyList<string> Results
    {
        get;
        private set
        {
            Set(ref field, value);
            Raise(nameof(HasResults));
        }
    } = [];

    public bool HasResults => Results.Count > 0;

    public IReadOnlyList<DeviceChoice> Devices
    {
        get;
        private set
        {
            Set(ref field, value);
            Raise(nameof(DevicesHint));
        }
    } = [];

    /// <summary>Lo que se lee en la lista mientras no hay nada elegido.</summary>
    public string DevicesHint => Devices.Count > 0
        ? Localized.Of("Elige uno", "Choose one")
        : Localized.Of("No hay altavoces ni micrófonos activos", "No active speakers or microphones");

    /// <summary>Dispositivo de las pruebas. Empieza en el altavoz virtual; si no está, no se elige ninguno.</summary>
    public DeviceChoice? Selected
    {
        get;
        set
        {
            Set(ref field, value);
            Raise(nameof(CanPlay), nameof(CanListen));
        }
    }

    /// <summary>Carpeta del controlador que se instala.</summary>
    public string PackageFolder { get; set => Set(ref field, value); } = VirtualAudio.DefaultPackageFolder;

    /// <summary>Carpeta de las grabaciones.</summary>
    public string RecordingFolder { get; set => Set(ref field, value); } = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

    /// <summary>Frecuencia del tono, en hercios.</summary>
    public double Frequency { get; set => SetNumber(ref field, value); } = 440;

    /// <summary>Volumen del tono, de 0 a 50 por ciento.</summary>
    public double Volume { get; set => SetNumber(ref field, value); } = 10;

    /// <summary>Duración del tono.</summary>
    public double ToneSeconds { get; set => SetNumber(ref field, value); } = 2;

    /// <summary>Duración de la grabación o de la medida.</summary>
    public double ListenSeconds { get; set => SetNumber(ref field, value); } = 5;

    public bool CanInstall => IsIdle && _installed.IsEmpty;

    public bool CanUninstall => IsIdle && !_installed.IsEmpty;

    public bool CanPlay => IsIdle && Selected is { IsOutput: true };

    public bool CanListen => IsIdle && Selected is not null;

    /// <summary>Si hay un tono, una medida o una grabación que se pueda parar.</summary>
    public bool CanStop => _sound is not null;

    public Task RefreshAsync() => WorkAsync(RefreshCoreAsync);

    /// <summary>Lo que se haría y si se puede, para enseñarlo antes de pedir permiso. Si no se puede saber, <c>null</c>.</summary>
    public Task<OperationResult?> PreviewInstallAsync() => PreviewAsync(() => virtualAudio.Install(new(PackageFolder, Simulate: true)));

    /// <inheritdoc cref="PreviewInstallAsync"/>
    public Task<OperationResult?> PreviewUninstallAsync() => PreviewAsync(() => virtualAudio.Uninstall(simulate: true));

    public Task InstallAsync(bool acceptTestDriver) =>
        ElevateAsync(["instalar", "--paquete", PackageFolder, .. acceptTestDriver ? ["--aceptar-controlador-de-prueba"] : Array.Empty<string>()]);

    public Task UninstallAsync() => ElevateAsync(["desinstalar"]);

    public Task PlayToneAsync() => SoundAsync(async (endpoint, cancellationToken) =>
    {
        if (endpoint.Kind == EndpointKind.Output)
        {
            await virtualAudio.Audio.PlayToneAsync(endpoint.Id, new ToneOptions(Frequency, ToneSeconds, Volume / 100), cancellationToken).ConfigureAwait(true);
            Tell(MessageKind.Success, Localized.Of("Tono terminado.", "Tone finished."));
        }
    });

    public Task MeasureAsync() => SoundAsync(async (endpoint, cancellationToken) =>
    {
        float peak = await virtualAudio.Audio.MeasureAsync(endpoint.Id, TimeSpan.FromSeconds(ListenSeconds), cancellationToken).ConfigureAwait(true);
        Tell(MessageKind.Success, Localized.Of($"Volumen máximo: {peak:P0}.", $"Peak level: {peak:P0}."));
    });

    /// <summary>Graba en un archivo nuevo de la carpeta elegida. Si se para, vale lo grabado hasta entonces.</summary>
    public Task RecordAsync(DateTime now) => SoundAsync(async (endpoint, cancellationToken) =>
    {
        string path = Path.Combine(RecordingFolder, FormattableString.Invariant($"CrkwVirtualAudio {now:yyyy-MM-dd HH-mm-ss}.wav"));
        RecordingResult result = await virtualAudio.Audio.RecordAsync(endpoint.Id, path, TimeSpan.FromSeconds(ListenSeconds), cancellationToken).ConfigureAwait(true);
        Tell(MessageKind.Success, Localized.Of($"Grabados {result.Seconds:F1} s en «{result.Path}». Volumen máximo: {result.Peak:P0}.", $"Recorded {result.Seconds:F1} s to '{result.Path}'. Peak level: {result.Peak:P0}."));
    });

    /// <summary>Para el tono, la medida o la grabación.</summary>
    public void Stop() => _sound?.Cancel();

    /// <summary>Volumen del dispositivo elegido, de 0 a 100. Si acaba de desconectarse, 0.</summary>
    public double ReadLevel()
    {
        if (Selected is not { } choice)
        {
            return 0;
        }

        try
        {
            return virtualAudio.Audio.ReadPeak(choice.Endpoint.Id) * 100;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return 0;
        }
    }

    /// <summary>Hace algo de una en una. Si falla, lo enseña en vez de cerrar la aplicación.</summary>
    public async Task WorkAsync(Func<Task> work)
    {
        if (IsBusy)
        {
            return;
        }

        (IsBusy, Message, Results) = (true, "", []);
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            Tell(MessageKind.Information, Localized.Of("Parado.", "Stopped."));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Tell(MessageKind.Error, error.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Enseña un mensaje.</summary>
    public void Tell(MessageKind kind, string message) => (Kind, Message) = (kind, message);

    private Task SoundAsync(Func<AudioEndpoint, CancellationToken, Task> action) => WorkAsync(async () =>
    {
        if (Selected is not { } choice)
        {
            return;
        }

        using CancellationTokenSource sound = new();
        _sound = sound;
        Raise(nameof(CanStop));
        try
        {
            await action(choice.Endpoint, sound.Token).ConfigureAwait(true);
        }
        finally
        {
            _sound = null;
            Raise(nameof(CanStop));
        }
    });

    private async Task<OperationResult?> PreviewAsync(Func<OperationResult> preview)
    {
        OperationResult? result = null;
        await WorkAsync(async () => result = await Task.Run(preview).ConfigureAwait(true)).ConfigureAwait(true);
        return result;
    }

    private Task ElevateAsync(string[] arguments) => WorkAsync(async () =>
    {
        DateTimeOffset start = DateTimeOffset.Now;
        int? code = await console.RunAsync([.. arguments, "--idioma", Localized.IsSpanish ? "es" : "en"]).ConfigureAwait(true);
        await RefreshCoreAsync().ConfigureAwait(true);

        // La consola trabaja sin ventana: lo que ha hecho se sabe por su registro.
        IReadOnlyList<string> changes = [];
        if (virtualAudio.ReadLastOperation() is { } last && last.StartedAt >= start)
        {
            changes = virtualAudio.ReadDefaultChanges(last);
            Results = (string[])[.. last.Steps.Select(step => step.Describe()), .. changes];
        }

        (MessageKind kind, string message) = Describe(code);
        Tell(kind == MessageKind.Success && changes.Count > 0 ? MessageKind.Warning : kind, message);
    });

    private static (MessageKind Kind, string Message) Describe(int? code) => code switch
    {
        null => (MessageKind.Information, Localized.Of("No has dado permiso. No se ha cambiado nada.", "You did not give permission. Nothing has been changed.")),
        ExitCode.Success => (MessageKind.Success, Localized.Of("Hecho.", "Done.")),
        ExitCode.RestartRequired => (MessageKind.Warning, Localized.Of("Hecho. Reinicia Windows para terminar.", "Done. Restart Windows to finish.")),
        ExitCode.Refused => (MessageKind.Error, Localized.Of("No se puede hacer en este equipo. No se ha cambiado nada.", "It cannot be done on this computer. Nothing has been changed.")),
        ExitCode.NeedsAdministrator => (MessageKind.Error, Localized.Of("Tu usuario no tiene permisos de administrador. No se ha cambiado nada.", "Your user does not have administrator rights. Nothing has been changed.")),
        ExitCode.RolledBack => (MessageKind.Error, Localized.Of("Ha fallado y se ha deshecho todo.", "It failed and everything has been undone.")),
        ExitCode.Incomplete => (MessageKind.Error, Localized.Of("Ha fallado y quedan restos. Pulsa Desinstalar para quitarlos.", "It failed and something is left. Press Uninstall to remove it.")),
        _ => (MessageKind.Error, Localized.Of($"Ha fallado (código {code}).", $"It failed (code {code}).")),
    };

    private async Task RefreshCoreAsync()
    {
        (Status status, IReadOnlyList<AudioEndpoint> endpoints) = await Task.Run(() =>
        {
            Status read = virtualAudio.ReadStatus();
            return (read, read.AudioProblem is null ? virtualAudio.Audio.List() : []);
        }).ConfigureAwait(true);
        _installed = status.Installed;
        Headline = (_installed.IsEmpty, _installed.IsWorking) switch
        {
            (true, _) => Localized.Of("No instalado", "Not installed"),
            (_, true) => Localized.Of($"Instalado y funcionando, versión {_installed.Devices[0].Version}", $"Installed and working, version {_installed.Devices[0].Version}"),
            _ => Localized.Of("Instalación incompleta", "Incomplete installation"),
        };
        Details = (string[])
        [
            .. _installed.IsEmpty || _installed.IsWorking ? [] : _installed.Describe(),
            .. status.Unfinished is null ? Array.Empty<string>() : [Localized.Of("Una operación sigue en marcha o se quedó a medias. Si no hay otra en marcha, pulsa Desinstalar.", "An operation is still running or was left unfinished. If no other one is running, press Uninstall.")],
            .. status.AudioProblem is null ? Array.Empty<string>() : [status.AudioProblem],
            $"Windows: {Localized.Of("compilación", "build")} {status.System.Build}, {status.System.Architecture}",
            Line("Modo de prueba de Windows", "Windows test mode", status.System.TestMode),
            Line("Arranque seguro", "Secure Boot", status.System.SecureBoot),
            Line("Integridad de memoria", "Memory integrity", status.System.MemoryIntegrity),
            Line("Máquina virtual", "Virtual machine", status.System.IsVirtualMachine),
            Line("Reinicio pendiente", "Restart pending", status.System.RestartPending),
        ];
        string? previous = Selected?.Endpoint.Id;
        Devices = (DeviceChoice[])[.. endpoints.OrderBy(endpoint => endpoint.Kind).Select(endpoint => new DeviceChoice(endpoint))];
        Selected = Devices.FirstOrDefault(choice => choice.Endpoint.Id == previous) ?? Devices.FirstOrDefault(choice => choice.IsOutput && choice.Endpoint.IsOurs);
    }

    private static string Line(string spanish, string english, bool value) => $"{Localized.Of(spanish, english)}: {(value ? Localized.Of("sí", "yes") : "no")}";

    // Una casilla vacía da NaN: se queda el número que había.
    private void SetNumber(ref double field, double value, [CallerMemberName] string name = "") => Set(ref field, double.IsNaN(value) ? field : value, name);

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
