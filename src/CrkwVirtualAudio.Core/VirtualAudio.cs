using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;
using CrkwVirtualAudio.Windows;

namespace CrkwVirtualAudio;

/// <summary>Estado completo, para enseñarlo.</summary>
/// <param name="System">Windows.</param>
/// <param name="Installed">Lo instalado.</param>
/// <param name="Endpoints">Extremos de CrkwVirtualAudio.</param>
public sealed record Status(SystemState System, InstalledState Installed, IReadOnlyList<AudioEndpoint> Endpoints);

/// <summary>Puerta de entrada para la consola, la aplicación y el instalador.</summary>
/// <param name="system">Windows, o un sistema simulado.</param>
/// <param name="audio">Sonido.</param>
/// <param name="openJournal">Abre el registro.</param>
/// <param name="endpointWait">Cuánto se espera a que aparezcan los extremos.</param>
public sealed class VirtualAudio(IDriverSystem system, IAudioSystem audio, Func<IJournal> openJournal, TimeSpan endpointWait)
{
    private const string MutexName = @"Global\CrkwVirtualAudio.Installation";

    /// <summary>Usa el Windows de verdad.</summary>
    public VirtualAudio()
        : this(new WindowsDriverSystem(), new WindowsAudio(), OpenJournal, TimeSpan.FromSeconds(15))
    {
    }

    /// <summary>Carpeta del registro de instalación.</summary>
    public static string JournalFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CrkwVirtualAudio");

    /// <summary>Carpeta del controlador que acompaña a los programas.</summary>
    public static string DefaultPackageFolder => Path.Combine(AppContext.BaseDirectory, "driver");

    /// <summary>Sonido.</summary>
    public IAudioSystem Audio => audio;

    /// <summary>Consulta el estado.</summary>
    public Status ReadStatus() => new(system.ReadState(), system.ReadInstalled(), [.. audio.List().Where(endpoint => endpoint.IsOurs)]);

    /// <summary>Instala.</summary>
    public OperationResult Install(InstallOptions options) =>
        options.Simulate ? Installer().Install(options) : Alone(() => Installer().Install(options));

    /// <summary>Desinstala.</summary>
    public OperationResult Uninstall(bool simulate = false) =>
        simulate ? Installer().Uninstall(simulate) : Alone(() => Installer().Uninstall(simulate));

    /// <summary>Busca un extremo por su nombre o identificador. Sin nombre, el nuestro.</summary>
    /// <returns>El extremo, o <c>null</c> si no hay ninguno o hay varios que encajan.</returns>
    public AudioEndpoint? FindEndpoint(string? name, EndpointKind? kind)
    {
        List<AudioEndpoint> candidates = [.. audio.List().Where(endpoint => kind is null || endpoint.Kind == kind)];
        if (name is null)
        {
            return candidates.FirstOrDefault(endpoint => endpoint.IsOurs);
        }

        List<AudioEndpoint> exact = [.. candidates.Where(endpoint => endpoint.Id == name || endpoint.Name.Equals(name, StringComparison.OrdinalIgnoreCase))];
        List<AudioEndpoint> matches = exact.Count > 0 ? exact : [.. candidates.Where(endpoint => endpoint.Name.Contains(name, StringComparison.OrdinalIgnoreCase))];
        return matches.Count == 1 ? matches[0] : null;
    }

    private static FileJournal OpenJournal() => new(Path.Combine(AdministratorFolder.Ensure(JournalFolder), "journal.json"));

    // Dos instalaciones a la vez se estorbarían.
    private static OperationResult Alone(Func<OperationResult> action)
    {
        using Mutex mutex = new(false, MutexName);
        bool owned;
        try
        {
            owned = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            owned = true;
        }

        if (!owned)
        {
            return new(Outcome.Refused, false, [], [], [], [], Localized.Of("Hay otra instalación en marcha.", "Another installation is running."));
        }

        try
        {
            return action();
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private DriverInstaller Installer() => new(system, audio, openJournal, endpointWait);
}
