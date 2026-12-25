using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.App;

/// <summary>Lo que se enseña antes de instalar, sacado de una simulación.</summary>
internal sealed class InstallPlan
{
    public InstallPlan(OperationResult preview)
    {
        // Los permisos no cuentan: los pide Windows al empezar.
        List<CheckResult> failed = [.. preview.Checks.Where(check => !check.Passed && check.Id != Prechecks.Administrator)];
        NeedsAcceptance = failed is [{ Id: Prechecks.Computer }];
        IsPossible = failed.Count == 0 || NeedsAcceptance;
        Lines = (string[])[.. failed.Select(check => check.Message), .. IsPossible ? preview.Steps.Select(step => step.Description) : []];
    }

    /// <summary>Si se puede instalar, aunque haya que aceptar algo.</summary>
    public bool IsPossible { get; }

    /// <summary>Si es un equipo real y hay que aceptar un controlador de prueba.</summary>
    public bool NeedsAcceptance { get; }

    /// <summary>Lo que lo impide y lo que se haría.</summary>
    public IReadOnlyList<string> Lines { get; }
}
