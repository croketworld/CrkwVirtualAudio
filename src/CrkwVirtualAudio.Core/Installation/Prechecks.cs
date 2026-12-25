using System.Runtime.InteropServices;

namespace CrkwVirtualAudio.Installation;

/// <summary>Resultado de una comprobación previa.</summary>
/// <param name="Id">Nombre fijo, para programas.</param>
/// <param name="Passed">Si se cumple.</param>
/// <param name="Message">Explicación.</param>
public sealed record CheckResult(string Id, bool Passed, string Message);

/// <summary>Comprobaciones anteriores a instalar. Si falla una, no se cambia nada.</summary>
public static class Prechecks
{
    /// <summary>Comprobación de permisos.</summary>
    public const string Administrator = "administrator";

    /// <summary>Comprobación de que es una máquina virtual o se ha aceptado el controlador de prueba.</summary>
    public const string Computer = "computer";

    /// <summary>Evalúa todas. Si el paquete no vale, su firma no se mira: el motivo es el paquete.</summary>
    /// <param name="state">Estado de Windows.</param>
    /// <param name="package">Paquete que se quiere instalar.</param>
    /// <param name="installed">Lo que ya hay.</param>
    /// <param name="allowTestDriver">Si se acepta un controlador de prueba fuera de una máquina virtual.</param>
    public static IReadOnlyList<CheckResult> Evaluate(SystemState state, DriverPackage package, InstalledState installed, bool allowTestDriver) =>
    [
        CheckAdministrator(state),
        CheckWindows(state),
        new("package", package.Problem is null, package.Problem ?? Localized.Of($"Paquete completo, versión {package.Version}.", $"Package complete, version {package.Version}.")),
        .. package.Problem is null ? [CheckSignature(state, package), CheckRealComputer(state, package, allowTestDriver)] : Array.Empty<CheckResult>(),
        CheckNotInstalled(installed),
        new("restart", !state.RestartPending, state.RestartPending
            ? Localized.Of("Windows espera un reinicio. Reinicia y vuelve a intentarlo.", "Windows is waiting for a restart. Restart and try again.")
            : Localized.Of("No hay reinicios pendientes.", "No restart is pending.")),
    ];

    private static CheckResult CheckAdministrator(SystemState state) => new(Administrator, state.IsAdministrator, state.IsAdministrator
        ? Localized.Of("Con permisos de administrador.", "Running as administrator.")
        : Localized.Of("Hacen falta permisos de administrador.", "Administrator rights are required."));

    private static CheckResult CheckWindows(SystemState state)
    {
        bool passed = state.Architecture == Architecture.X64 && state.Build >= Product.MinimumBuild;
        return new("windows", passed, passed
            ? Localized.Of($"Windows 11 x64, compilación {state.Build}.", $"Windows 11 x64, build {state.Build}.")
            : Localized.Of($"Hace falta Windows 11 x64. Este es {state.Architecture}, compilación {state.Build}.", $"Windows 11 x64 is required. This is {state.Architecture}, build {state.Build}."));
    }

    private static CheckResult CheckSignature(SystemState state, DriverPackage package)
    {
        (bool passed, string message) = (package.Signature, state.TestMode, package.CertificateTrusted) switch
        {
            (PackageSignature.Microsoft, _, _) => (true, Localized.Of("Firmado por Microsoft.", "Signed by Microsoft.")),
            (PackageSignature.None, _, _) => (false, Localized.Of("El controlador no está firmado y Windows no lo cargaría.", "The driver is not signed and Windows would not load it.")),
            (_, false, _) => (false, Localized.Of("La firma es de prueba y Windows no está en modo de prueba: no cargaría el controlador.", "The signature is a test one and Windows is not in test mode: it would not load the driver.")),
            (_, _, false) => (false, Localized.Of($"Este equipo no confía en el certificado de prueba «{package.Signer}».", $"This computer does not trust the test certificate '{package.Signer}'.")),
            _ => (true, Localized.Of("Firma de prueba, y Windows está en modo de prueba.", "Test signature, and Windows is in test mode.")),
        };
        return new("signature", passed, message);
    }

    private static CheckResult CheckRealComputer(SystemState state, DriverPackage package, bool allowTestDriver)
    {
        if (package.Signature == PackageSignature.Microsoft)
        {
            return new(Computer, true, Localized.Of("La firma vale para cualquier equipo.", "The signature is valid on any computer."));
        }

        return (state.IsVirtualMachine, allowTestDriver) switch
        {
            (true, _) => new(Computer, true, Localized.Of("Es una máquina virtual.", "This is a virtual machine.")),
            (_, true) => new(Computer, true, Localized.Of("Equipo real: has aceptado instalar un controlador de prueba.", "Real computer: you have accepted a test driver.")),
            _ => new(Computer, false, Localized.Of(
                "Es un equipo real y el controlador es de prueba. Pruébalo antes en una máquina virtual, o acéptalo expresamente.",
                "This is a real computer and the driver is a test one. Try it in a virtual machine first, or accept it explicitly.")),
        };
    }

    private static CheckResult CheckNotInstalled(InstalledState installed) => new("installed", installed.IsEmpty, installed.IsEmpty
        ? Localized.Of("No hay ninguna versión instalada.", "No version is installed.")
        : Localized.Of($"Ya hay una instalación o restos: {string.Join(", ", installed.Describe())}. Desinstala primero.", $"There is already an installation or remains: {string.Join(", ", installed.Describe())}. Uninstall first."));
}
