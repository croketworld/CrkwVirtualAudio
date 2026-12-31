namespace CrkwVirtualAudio.Installation;

/// <summary>Códigos de salida de la consola.</summary>
public static class ExitCode
{
    /// <summary>Bien, o no había nada que hacer.</summary>
    public const int Success = 0;

    /// <summary>Error inesperado.</summary>
    public const int Error = 1;

    /// <summary>Orden mal escrita.</summary>
    public const int Usage = 2;

    /// <summary>No está el dispositivo.</summary>
    public const int NoDevice = 3;

    /// <summary>Rechazado antes de cambiar nada.</summary>
    public const int Refused = 4;

    /// <summary>Faltan permisos de administrador.</summary>
    public const int NeedsAdministrator = 5;

    /// <summary>Ha fallado y se ha deshecho todo.</summary>
    public const int RolledBack = 6;

    /// <summary>Ha fallado y quedan restos.</summary>
    public const int Incomplete = 7;

    /// <summary>Hecho, a falta de reiniciar.</summary>
    public const int RestartRequired = 10;

    /// <summary>Código de un resultado.</summary>
    public static int From(Outcome outcome) => outcome switch
    {
        Outcome.Done or Outcome.NothingToDo => Success,
        Outcome.RestartRequired => RestartRequired,
        Outcome.Refused => Refused,
        Outcome.NeedsAdministrator => NeedsAdministrator,
        Outcome.RolledBack => RolledBack,
        Outcome.Incomplete => Incomplete,
        _ => Error,
    };
}
