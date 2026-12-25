namespace CrkwVirtualAudio.Installation;

/// <summary>Lo que hace falta de Windows para instalar. Se sustituye en las pruebas por un sistema simulado.</summary>
public interface IDriverSystem
{
    /// <summary>Consulta el estado de Windows.</summary>
    SystemState ReadState();

    /// <summary>Consulta el paquete de una carpeta.</summary>
    DriverPackage ReadPackage(string folder);

    /// <summary>Busca lo nuestro en el equipo.</summary>
    InstalledState ReadInstalled();

    /// <summary>Copia el paquete al almacén de controladores y devuelve su nombre, como «oem12.inf».</summary>
    string AddPackage(string infPath);

    /// <summary>Crea el dispositivo.</summary>
    void CreateDevice();

    /// <summary>Asigna el controlador al dispositivo. Devuelve si hay que reiniciar.</summary>
    bool BindDriver(string infPath);

    /// <summary>Quita un dispositivo nuestro. Devuelve si hay que reiniciar.</summary>
    bool RemoveDevice(string instanceId);

    /// <summary>Quita un paquete nuestro del almacén.</summary>
    void RemovePackage(string package);

    /// <summary>Quita el servicio.</summary>
    void RemoveService();
}
