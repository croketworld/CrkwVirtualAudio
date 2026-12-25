using System.Text.Json.Serialization;

namespace CrkwVirtualAudio.Installation;

/// <summary>Cómo ha terminado una operación.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Outcome>))]
public enum Outcome
{
    /// <summary>Hecha.</summary>
    Done,

    /// <summary>No había nada que hacer.</summary>
    NothingToDo,

    /// <summary>Hecha, pero hay que reiniciar.</summary>
    RestartRequired,

    /// <summary>Rechazada antes de cambiar nada.</summary>
    Refused,

    /// <summary>Faltan permisos de administrador. No se ha cambiado nada.</summary>
    NeedsAdministrator,

    /// <summary>Ha fallado y se ha deshecho todo.</summary>
    RolledBack,

    /// <summary>Ha fallado y quedan restos.</summary>
    Incomplete,
}

/// <summary>Resultado de instalar o desinstalar.</summary>
/// <param name="Outcome">Cómo ha terminado.</param>
/// <param name="Simulated">Si era una simulación.</param>
/// <param name="Checks">Comprobaciones previas.</param>
/// <param name="Steps">Pasos.</param>
/// <param name="Warnings">Avisos.</param>
/// <param name="Remains">Lo que ha quedado sin quitar.</param>
/// <param name="Error">Error, si lo hay.</param>
public sealed record OperationResult(
    Outcome Outcome,
    bool Simulated,
    IReadOnlyList<CheckResult> Checks,
    IReadOnlyList<StepRecord> Steps,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Remains,
    string? Error);
