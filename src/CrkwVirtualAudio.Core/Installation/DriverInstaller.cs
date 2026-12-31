using CrkwVirtualAudio.Audio;

namespace CrkwVirtualAudio.Installation;

/// <summary>Opciones para instalar.</summary>
/// <param name="PackageFolder">Carpeta del paquete.</param>
/// <param name="Simulate">Enseña lo que haría sin cambiar nada.</param>
/// <param name="AllowTestDriver">Acepta un controlador de prueba fuera de una máquina virtual.</param>
public sealed record InstallOptions(string PackageFolder, bool Simulate = false, bool AllowTestDriver = false);

/// <summary>Instala y desinstala. Instalar es todo o nada: si falla un paso, se deshacen los anteriores.</summary>
/// <param name="system">Windows, o un sistema simulado.</param>
/// <param name="audio">Extremos de sonido.</param>
/// <param name="openJournal">Abre el registro. Solo se llama cuando se va a cambiar algo.</param>
/// <param name="endpointWait">Cuánto se espera a que aparezcan los extremos.</param>
public sealed class DriverInstaller(IDriverSystem system, IAudioSystem audio, Func<IJournal> openJournal, TimeSpan endpointWait)
{
    private sealed record Step(string Id, string Description, Func<string?> Do, Action Undo);

    /// <summary>Comprobaciones previas, sin cambiar nada.</summary>
    public IReadOnlyList<CheckResult> Check(InstallOptions options) =>
        Prechecks.Evaluate(system.ReadState(), system.ReadPackage(options.PackageFolder), system.ReadInstalled(), options.AllowTestDriver);

    /// <summary>Instala el controlador.</summary>
    public OperationResult Install(InstallOptions options)
    {
        DriverPackage package = system.ReadPackage(options.PackageFolder);
        IReadOnlyList<CheckResult> checks = Prechecks.Evaluate(system.ReadState(), package, system.ReadInstalled(), options.AllowTestDriver);
        bool restart = false;
        Step[] steps =
        [
            new("package", Localized.Of("Copiar el paquete al almacén de controladores", "Copy the package to the driver store"), () => system.AddPackage(package.InfPath), RemovePackages),
            new("device", Localized.Of($"Crear el dispositivo {Product.HardwareId}", $"Create the device {Product.HardwareId}"), () => { system.CreateDevice(); return null; }, () => restart |= RemoveDevices()),
            new("driver", Localized.Of("Asignar el controlador al dispositivo", "Bind the driver to the device"), () => { restart = system.BindDriver(package.InfPath); return null; }, () => { }),
            new("verify", Localized.Of("Comprobar que el dispositivo funciona", "Check that the device works"), () => { VerifyWorking(restart); return null; }, () => { }),
        ];

        if (checks.Any(check => !check.Passed) || options.Simulate)
        {
            return new(Decide(checks), options.Simulate, checks, options.Simulate ? Plan(steps) : [], [], [], null);
        }

        IReadOnlyList<DefaultEndpoint> before = AudioQuery.Try(audio.Defaults, out string? silent);
        Transaction transaction = new("install", openJournal(), before);
        foreach (Step step in steps)
        {
            Exception? error = transaction.Run(step.Id, step.Description, step.Do);
            if (error is not null)
            {
                return RollBack(transaction, steps, checks, error);
            }
        }

        Exception? unsaved = transaction.Finish();
        IReadOnlyList<string> warnings = [.. silent is null ? CompareDefaults(before, waitForOurs: !restart) : [silent], .. unsaved is null ? Array.Empty<string>() : [unsaved.Message]];
        return new(restart ? Outcome.RestartRequired : Outcome.Done, false, checks, transaction.Steps, warnings, [], null);
    }

    /// <summary>Quita todo lo nuestro y comprueba que no queda nada. Se puede repetir sin peligro.</summary>
    public OperationResult Uninstall(bool simulate = false)
    {
        InstalledState installed = system.ReadInstalled();
        if (installed.IsEmpty)
        {
            return new(Outcome.NothingToDo, simulate, [], [], [], [], null);
        }

        bool restart = false;
        Step[] steps =
        [
            new("device", Localized.Of("Quitar el dispositivo", "Remove the device"), () => { restart = RemoveDevices(); return null; }, () => { }),
            new("package", Localized.Of("Quitar el paquete del almacén de controladores", "Remove the package from the driver store"), () => { RemovePackages(); return string.Join(", ", installed.Packages); }, () => { }),
            new("service", Localized.Of("Quitar el servicio", "Remove the service"), () => { RemoveService(); return null; }, () => { }),
        ];
        bool administrator = system.ReadState().IsAdministrator;
        if (simulate || !administrator)
        {
            return new(administrator ? Outcome.Done : Outcome.NeedsAdministrator, simulate, [], simulate ? Plan(steps) : [], [], simulate ? [] : installed.Describe(), null);
        }

        // Aquí un fallo no detiene el resto: cuanto más se quite, mejor.
        Transaction transaction = new("uninstall", openJournal(), AudioQuery.Try(audio.Defaults, out _));
        List<Exception> errors = [.. steps.Select(step => transaction.Run(step.Id, step.Description, step.Do)).OfType<Exception>()];
        InstalledState left = system.ReadInstalled();
        Exception? unsaved = left.IsEmpty ? transaction.Finish() : null;
        Outcome outcome = (left.IsEmpty, restart) switch
        {
            (true, false) => Outcome.Done,
            (_, true) => Outcome.RestartRequired,
            _ => Outcome.Incomplete,
        };
        return new(outcome, false, [], transaction.Steps, unsaved is null ? [] : [unsaved.Message], left.Describe(), errors.FirstOrDefault()?.Message);
    }

    private OperationResult RollBack(Transaction transaction, Step[] steps, IReadOnlyList<CheckResult> checks, Exception error)
    {
        // Incluye el paso que ha fallado: puede haberse quedado a medias.
        foreach (Step step in steps.Take(transaction.Steps.Count).Reverse())
        {
            transaction.Undo(step.Id, step.Undo);
        }

        InstalledState left = system.ReadInstalled();
        if (left.IsEmpty)
        {
            _ = transaction.Finish();
        }

        return new(left.IsEmpty ? Outcome.RolledBack : Outcome.Incomplete, false, checks, transaction.Steps, [], left.Describe(), error.Message);
    }

    private static Outcome Decide(IReadOnlyList<CheckResult> checks)
    {
        List<CheckResult> failed = [.. checks.Where(check => !check.Passed)];
        return failed switch
        {
            [] => Outcome.Done,
            [{ Id: Prechecks.Administrator }] => Outcome.NeedsAdministrator,
            _ => Outcome.Refused,
        };
    }

    private static IReadOnlyList<StepRecord> Plan(Step[] steps) => [.. steps.Select(step => new StepRecord(step.Id, step.Description, StepStatus.Planned))];

    // Antes de instalar no había nada nuestro, así que deshacer es quitar todo lo nuestro que haya.
    private bool RemoveDevices()
    {
        bool restart = false;
        foreach (InstalledDevice device in system.ReadInstalled().Devices)
        {
            restart |= system.RemoveDevice(device.InstanceId);
        }

        return restart;
    }

    private void RemovePackages()
    {
        foreach (string package in system.ReadInstalled().Packages)
        {
            system.RemovePackage(package);
        }

        RemoveService();
    }

    private void RemoveService()
    {
        if (system.ReadInstalled().ServicePresent)
        {
            system.RemoveService();
        }
    }

    private void VerifyWorking(bool restart)
    {
        InstalledState installed = system.ReadInstalled();
        if (restart || installed.IsWorking)
        {
            return;
        }

        int code = installed.Devices.Select(device => device.ProblemCode).FirstOrDefault();
        throw new InvalidOperationException(Localized.Of($"Windows no ha podido iniciar el dispositivo (código {code}).", $"Windows could not start the device (code {code})."));
    }

    private IEnumerable<string> CompareDefaults(IReadOnlyList<DefaultEndpoint> before, bool waitForOurs)
    {
        if (waitForOurs && !SpinWait.SpinUntil(HasBothEndpoints, endpointWait))
        {
            yield return Localized.Of("El dispositivo funciona, pero sus extremos de sonido aún no aparecen.", "The device works, but its audio endpoints have not appeared yet.");
        }

        foreach (string change in DefaultChanges(before, AudioQuery.Try(audio.Defaults, out _)))
        {
            yield return change;
        }
    }

    // Windows no ofrece una API pública para elegir el predeterminado: se avisa y se explica.
    internal static IEnumerable<string> DefaultChanges(IReadOnlyList<DefaultEndpoint> before, IReadOnlyList<DefaultEndpoint> after)
    {
        foreach (DefaultEndpoint now in after)
        {
            DefaultEndpoint? old = before.FirstOrDefault(endpoint => endpoint.Kind == now.Kind && endpoint.Role == now.Role);
            if (old is not null && old.Id != now.Id)
            {
                yield return Localized.Of(
                    $"Windows ha cambiado un dispositivo predeterminado de «{old.Name}» a «{now.Name}». Para volver: Configuración > Sistema > Sonido, y elige «{old.Name}».",
                    $"Windows has changed a default device from '{old.Name}' to '{now.Name}'. To go back: Settings > System > Sound, and choose '{old.Name}'.");
            }
        }
    }

    private bool HasBothEndpoints()
    {
        Thread.Sleep(100);
        return AudioQuery.Try(audio.List, out _).Where(endpoint => endpoint.IsOurs).Select(endpoint => endpoint.Kind).Distinct().Count() == 2;
    }
}
