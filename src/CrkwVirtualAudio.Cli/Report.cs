using System.Text.Encodings.Web;
using System.Text.Json;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Cli;

internal sealed record ToneReport(string Device, double Frequency, double Seconds, double Volume);

internal sealed record MeterReport(string Device, float Peak);

/// <summary>Escribe los resultados como texto o como JSON y devuelve el código de salida.</summary>
internal sealed class Report(TextWriter output)
{
    // La consola no es una página web: las tildes y las comillas se dejan legibles.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public int Write(Status status, bool json)
    {
        if (json)
        {
            return WriteJson(status);
        }

        SystemState system = status.System;
        output.WriteLine($"CrkwVirtualAudio: {DescribeInstallation(status.Installed)}");
        WriteList(status.Endpoints.Select(endpoint => $"{KindName(endpoint.Kind)}: {endpoint.Name}"));
        if (status.AudioProblem is not null)
        {
            output.WriteLine($"  {status.AudioProblem}");
        }

        if (status.Unfinished is { } unfinished)
        {
            output.WriteLine(Localized.Of($"Aviso: una operación empezada el {unfinished.StartedAt:g} sigue en marcha o se quedó a medias. Si no hay otra en marcha, ejecuta «crkwaudio desinstalar».", $"Warning: an operation started on {unfinished.StartedAt:g} is still running or was left unfinished. If no other one is running, run 'crkwaudio uninstall'."));
            WriteList(unfinished.Steps.Select(step => step.Describe()));
        }

        output.WriteLine();
        output.WriteLine($"Windows: {Localized.Of("compilación", "build")} {system.Build}, {system.Architecture}");
        WriteList(
        [
            $"{Localized.Of("Administrador", "Administrator")}: {YesNo(system.IsAdministrator)}",
            $"{Localized.Of("Modo de prueba", "Test mode")}: {YesNo(system.TestMode)}",
            $"{Localized.Of("Arranque seguro", "Secure Boot")}: {YesNo(system.SecureBoot)}",
            $"{Localized.Of("Integridad de memoria", "Memory integrity")}: {YesNo(system.MemoryIntegrity)}",
            $"{Localized.Of("Máquina virtual", "Virtual machine")}: {YesNo(system.IsVirtualMachine)}",
            $"{Localized.Of("Reinicio pendiente", "Restart pending")}: {YesNo(system.RestartPending)}",
        ]);
        return ExitCode.Success;
    }

    public int Write(OperationResult result, bool json)
    {
        if (json)
        {
            _ = WriteJson(result);
            return ExitCode.From(result.Outcome);
        }

        if (result.Simulated)
        {
            output.WriteLine(Localized.Of("SIMULACIÓN: no se cambia nada.", "DRY RUN: nothing is changed."));
        }

        WriteList(result.Checks.Select(check => $"[{(check.Passed ? Localized.Of("bien", "pass") : Localized.Of("no", "fail"))}] {check.Message}"));
        WriteList(result.Steps.Select(step => step.Describe()));
        WriteList(result.Warnings.Select(warning => $"{Localized.Of("Aviso", "Warning")}: {warning}"));
        WriteList(result.Remains.Select(remain => $"{Localized.Of("Queda", "Left")}: {remain}"));
        if (result.Error is not null)
        {
            output.WriteLine($"{Localized.Of("Error", "Error")}: {result.Error}");
        }

        output.WriteLine(DescribeOutcome(result));
        return ExitCode.From(result.Outcome);
    }

    public int Write(IReadOnlyList<AudioEndpoint> endpoints, bool json)
    {
        if (json)
        {
            return WriteJson(endpoints);
        }

        if (endpoints.Count == 0)
        {
            return WriteLine(Localized.Of("No hay altavoces ni micrófonos activos.", "No active speakers or microphones."));
        }

        foreach (IGrouping<EndpointKind, AudioEndpoint> group in endpoints.GroupBy(endpoint => endpoint.Kind))
        {
            output.WriteLine(group.Key == EndpointKind.Output ? Localized.Of("Altavoces", "Speakers") : Localized.Of("Micrófonos", "Microphones"));
            WriteList(group.Select(endpoint => $"{endpoint.Name}{(endpoint.IsDefault ? Localized.Of(" (predeterminado)", " (default)") : "")}"));
        }

        return ExitCode.Success;
    }

    public int Write(ToneReport tone, bool json) =>
        json ? WriteJson(tone) : WriteLine(Localized.Of($"Tono de {tone.Frequency} Hz durante {tone.Seconds} s en «{tone.Device}».", $"{tone.Frequency} Hz tone for {tone.Seconds} s on '{tone.Device}'."));

    public int Write(MeterReport meter, bool json) =>
        json ? WriteJson(meter) : WriteLine(Localized.Of($"Volumen máximo en «{meter.Device}»: {meter.Peak:P1}", $"Peak level on '{meter.Device}': {meter.Peak:P1}"));

    public int Write(RecordingResult recording, bool json) =>
        json ? WriteJson(recording) : WriteLine(Localized.Of($"Grabados {recording.Seconds:F1} s en «{recording.Path}». Volumen máximo: {recording.Peak:P1}", $"Recorded {recording.Seconds:F1} s to '{recording.Path}'. Peak level: {recording.Peak:P1}"));

    private static string DescribeInstallation(InstalledState installed) => (installed.IsEmpty, installed.IsWorking) switch
    {
        (true, _) => Localized.Of("no instalado", "not installed"),
        (_, true) => Localized.Of($"instalado, versión {installed.Devices[0].Version}", $"installed, version {installed.Devices[0].Version}"),
        _ => Localized.Of($"incompleto ({string.Join(", ", installed.Describe())})", $"incomplete ({string.Join(", ", installed.Describe())})"),
    };

    private static string DescribeOutcome(OperationResult result) => (result.Outcome, result.Simulated) switch
    {
        (Outcome.Done, true) => Localized.Of("Se podría hacer.", "It could be done."),
        (Outcome.Refused, _) => Localized.Of("No se puede hacer. No se ha cambiado nada.", "It cannot be done. Nothing has been changed."),
        (Outcome.NeedsAdministrator, _) => Localized.Of("Abre la consola como administrador y repítelo. No se ha cambiado nada.", "Open the console as administrator and try again. Nothing has been changed."),
        (Outcome.Done, _) => Localized.Of("Hecho.", "Done."),
        (Outcome.NothingToDo, _) => Localized.Of("No hay nada instalado.", "Nothing is installed."),
        (Outcome.RestartRequired, _) => Localized.Of("Hecho. Reinicia Windows para terminar.", "Done. Restart Windows to finish."),
        (Outcome.RolledBack, _) => Localized.Of("Ha fallado y se ha deshecho todo.", "It failed and everything has been undone."),
        _ => Localized.Of("Ha fallado y quedan restos. Ejecuta «crkwaudio desinstalar» o sigue docs/ROLLBACK.md.", "It failed and something is left. Run 'crkwaudio uninstall' or follow docs/ROLLBACK.md."),
    };

    private static string KindName(EndpointKind kind) => kind == EndpointKind.Output ? Localized.Of("Altavoz", "Speaker") : Localized.Of("Micrófono", "Microphone");

    private static string YesNo(bool value) => value ? Localized.Of("sí", "yes") : "no";

    private void WriteList(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            output.WriteLine($"  {line}");
        }
    }

    private int WriteLine(string line)
    {
        output.WriteLine(line);
        return ExitCode.Success;
    }

    private int WriteJson<T>(T value)
    {
        output.WriteLine(JsonSerializer.Serialize(value, Options));
        return ExitCode.Success;
    }
}
