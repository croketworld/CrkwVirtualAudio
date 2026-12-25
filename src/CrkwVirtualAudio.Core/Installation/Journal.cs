using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrkwVirtualAudio.Installation;

/// <summary>Punto en el que está un paso.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StepStatus>))]
public enum StepStatus
{
    /// <summary>Se haría: es una simulación.</summary>
    Planned,

    /// <summary>Se ha empezado.</summary>
    Started,

    /// <summary>Terminado.</summary>
    Done,

    /// <summary>Ha fallado.</summary>
    Failed,

    /// <summary>Deshecho.</summary>
    Undone,

    /// <summary>No se ha podido deshacer.</summary>
    UndoFailed,
}

/// <summary>Un paso y cómo ha quedado.</summary>
/// <param name="Id">Nombre fijo, para programas.</param>
/// <param name="Description">Qué hace.</param>
/// <param name="Status">Cómo está.</param>
/// <param name="Detail">Dato útil: el paquete creado o el error.</param>
public sealed record StepRecord(string Id, string Description, StepStatus Status, string? Detail = null);

/// <summary>Registro en disco de una operación. Se escribe antes y después de cada paso.</summary>
public interface IJournal
{
    /// <summary>Guarda el estado completo.</summary>
    void Write(JournalEntry entry);
}

/// <summary>Contenido del registro.</summary>
/// <param name="Operation">«install» o «uninstall».</param>
/// <param name="StartedAt">Cuándo empezó.</param>
/// <param name="Finished">Si terminó, bien o deshecha.</param>
/// <param name="Steps">Pasos.</param>
/// <param name="DefaultsBefore">Extremos predeterminados antes de empezar.</param>
public sealed record JournalEntry(string Operation, DateTimeOffset StartedAt, bool Finished, IReadOnlyList<StepRecord> Steps, IReadOnlyList<Audio.DefaultEndpoint> DefaultsBefore);

/// <summary>Registro en un archivo JSON.</summary>
/// <param name="path">Ruta del archivo. Su carpeta debe existir.</param>
public sealed class FileJournal(string path) : IJournal
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <inheritdoc/>
    public void Write(JournalEntry entry)
    {
        // Primero entero en otro archivo y en el disco: un corte de luz no puede dejarlo a medias.
        string temporary = path + ".tmp";
        using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, entry, Options);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
