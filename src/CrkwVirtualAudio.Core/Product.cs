namespace CrkwVirtualAudio;

/// <summary>Lo que identifica al dispositivo. Nada que no lleve estos nombres se toca nunca.</summary>
public static class Product
{
    /// <summary>Identificador de hardware del dispositivo.</summary>
    public const string HardwareId = @"ROOT\CrkwVirtualAudio";

    /// <summary>Nombre del dispositivo. Windows lo pone entre paréntesis detrás del de cada extremo.</summary>
    public const string DeviceName = "CroketWorld Virtual Audio";

    /// <summary>Nombre que tuvo el dispositivo en alguna versión de desarrollo. Puede seguir instalado.</summary>
    public const string FormerDeviceName = "CrkwVirtualAudio";

    /// <summary>Nombre del servicio del controlador.</summary>
    public const string ServiceName = "CrkwVirtualAudio";

    /// <summary>Archivo INF del paquete.</summary>
    public const string InfName = "CrkwVirtualAudio.inf";

    /// <summary>Catálogo del paquete, donde va la firma.</summary>
    public const string CatalogName = "CrkwVirtualAudio.cat";

    /// <summary>Binario del controlador.</summary>
    public const string BinaryName = "CrkwVirtualAudio.sys";

    /// <summary>Primera compilación de Windows admitida: Windows 11 21H2.</summary>
    public const int MinimumBuild = 22000;
}
