using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Windows;

/// <summary>Windows de verdad. No cambia el modo de prueba, el arranque seguro ni la integridad de memoria.</summary>
public sealed class WindowsDriverSystem : IDriverSystem
{
    /// <inheritdoc/>
    public SystemState ReadState() => WindowsState.Read();

    /// <inheritdoc/>
    public DriverPackage ReadPackage(string folder) => PackageReader.Read(folder);

    /// <inheritdoc/>
    public InstalledState ReadInstalled() => new(
        DeviceNodes.Find(),
        StorePackages.Find(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF")),
        DriverService.Exists());

    /// <inheritdoc/>
    public string AddPackage(string infPath)
    {
        // Si algo no es de confianza, falla. Nunca abre una ventana para pedir que se acepte.
        _ = SetupApi.SetupSetNonInteractiveMode(true);
        return StorePackages.Add(infPath);
    }

    /// <inheritdoc/>
    public void CreateDevice() => DeviceNodes.Create();

    /// <inheritdoc/>
    public bool BindDriver(string infPath)
    {
        DeviceNodes.Require(SetupApi.UpdateDriverForPlugAndPlayDevices(0, Product.HardwareId, infPath, SetupApi.ForceDriver | SetupApi.NonInteractive, out bool restart));
        return restart;
    }

    /// <inheritdoc/>
    public bool RemoveDevice(string instanceId) => DeviceNodes.Remove(instanceId);

    /// <inheritdoc/>
    public void RemovePackage(string package) => StorePackages.Remove(package);

    /// <inheritdoc/>
    public void RemoveService() => DriverService.Remove();
}
