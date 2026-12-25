using System.Runtime.InteropServices;

namespace CrkwVirtualAudio.Installation;

/// <summary>Lo que importa de Windows para cargar el controlador. Solo se consulta: nunca se cambia.</summary>
/// <param name="IsAdministrator">Si el programa tiene permisos de administrador.</param>
/// <param name="Architecture">Arquitectura de Windows.</param>
/// <param name="Build">Compilación de Windows.</param>
/// <param name="TestMode">Si Windows ha arrancado en modo de prueba.</param>
/// <param name="SecureBoot">Si el arranque seguro está activo.</param>
/// <param name="MemoryIntegrity">Si la integridad de memoria está funcionando.</param>
/// <param name="IsVirtualMachine">Si es una máquina virtual.</param>
/// <param name="RestartPending">Si Windows espera un reinicio.</param>
public sealed record SystemState(
    bool IsAdministrator,
    Architecture Architecture,
    int Build,
    bool TestMode,
    bool SecureBoot,
    bool MemoryIntegrity,
    bool IsVirtualMachine,
    bool RestartPending);

/// <summary>Quién firma el paquete.</summary>
public enum PackageSignature
{
    /// <summary>Nadie: Windows no lo carga.</summary>
    None,

    /// <summary>Un certificado de prueba: solo vale en modo de prueba.</summary>
    Test,

    /// <summary>Microsoft: vale en cualquier Windows.</summary>
    Microsoft,
}

/// <summary>Paquete del controlador que se va a instalar.</summary>
/// <param name="InfPath">Ruta del INF.</param>
/// <param name="Version">Versión, o <c>null</c> si no se puede leer.</param>
/// <param name="Signature">Firma.</param>
/// <param name="Signer">Nombre del certificado, si lo hay.</param>
/// <param name="CertificateTrusted">Si este equipo confía ya en ese certificado.</param>
/// <param name="Problem">Por qué no sirve, o <c>null</c> si está completo.</param>
public sealed record DriverPackage(
    string InfPath,
    Version? Version,
    PackageSignature Signature,
    string? Signer,
    bool CertificateTrusted,
    string? Problem);

/// <summary>Dispositivo instalado.</summary>
/// <param name="InstanceId">Identificador que le da Windows.</param>
/// <param name="Version">Versión del controlador, o <c>null</c> si no tiene.</param>
/// <param name="ProblemCode">Código de problema del Administrador de dispositivos; 0 si funciona.</param>
public sealed record InstalledDevice(string InstanceId, Version? Version, int ProblemCode);

/// <summary>Todo lo nuestro que hay en el equipo.</summary>
/// <param name="Devices">Dispositivos.</param>
/// <param name="Packages">Paquetes del almacén de controladores, como «oem12.inf».</param>
/// <param name="ServicePresent">Si está el servicio.</param>
public sealed record InstalledState(IReadOnlyList<InstalledDevice> Devices, IReadOnlyList<string> Packages, bool ServicePresent)
{
    /// <summary>Si no hay nada.</summary>
    public bool IsEmpty => Devices.Count == 0 && Packages.Count == 0 && !ServicePresent;

    /// <summary>Si está instalado y funcionando.</summary>
    public bool IsWorking => Devices.Any(device => device.ProblemCode == 0 && device.Version is not null);

    /// <summary>Lista legible de lo que hay.</summary>
    public IReadOnlyList<string> Describe() =>
    [
        .. Devices.Select(device => Localized.Of($"dispositivo {device.InstanceId}", $"device {device.InstanceId}")),
        .. Packages.Select(package => Localized.Of($"paquete {package}", $"package {package}")),
        .. ServicePresent ? [Localized.Of($"servicio {Product.ServiceName}", $"service {Product.ServiceName}")] : Array.Empty<string>(),
    ];
}
