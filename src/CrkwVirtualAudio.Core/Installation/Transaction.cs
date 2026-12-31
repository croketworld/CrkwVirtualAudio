using CrkwVirtualAudio.Audio;

namespace CrkwVirtualAudio.Installation;

/// <summary>Ejecuta pasos y deja constancia en disco antes y después de cada uno.</summary>
internal sealed class Transaction(string operation, IJournal journal, IReadOnlyList<DefaultEndpoint> defaults)
{
    private readonly List<StepRecord> _steps = [];
    private readonly DateTimeOffset _startedAt = DateTimeOffset.Now;

    private string? _error;

    public IReadOnlyList<StepRecord> Steps => _steps;

    // Si no se puede anotar que empieza, el paso no se ejecuta.
    public Exception? Run(string id, string description, Func<string?> action)
    {
        _steps.Add(new(id, description, StepStatus.Started));
        string? detail = null;
        Exception? error = Try(Save) ?? Try(() => detail = action());
        _error ??= error?.Message;
        _steps[^1] = _steps[^1] with { Status = error is null ? StepStatus.Done : StepStatus.Failed, Detail = error?.Message ?? detail };
        return error ?? Try(Save);
    }

    // Deshacer sigue adelante aunque el registro falle.
    public void Undo(string id, Action action)
    {
        Exception? error = Try(action);
        int index = _steps.FindIndex(step => step.Id == id);
        _steps[index] = _steps[index] with { Status = error is null ? StepStatus.Undone : StepStatus.UndoFailed, Detail = error?.Message ?? _steps[index].Detail };
        _ = Try(Save);
    }

    public Exception? Finish() => Try(() => Write(finished: true));

    private void Save() => Write(finished: false);

    private void Write(bool finished) => journal.Write(new(operation, _startedAt, finished, [.. _steps], defaults, _error));

    private static Exception? Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return error;
        }

        return null;
    }
}
