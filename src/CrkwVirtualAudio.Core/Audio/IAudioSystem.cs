using System.Text.Json.Serialization;

namespace CrkwVirtualAudio.Audio;

/// <summary>Sentido del sonido.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EndpointKind>))]
public enum EndpointKind
{
    /// <summary>Salida: altavoces.</summary>
    Output,

    /// <summary>Entrada: micrófonos.</summary>
    Input,
}

/// <summary>Altavoz o micrófono activo.</summary>
/// <param name="Id">Identificador de Windows.</param>
/// <param name="Name">Nombre que enseña Windows.</param>
/// <param name="Kind">Sentido.</param>
/// <param name="IsDefault">Si es el predeterminado.</param>
/// <param name="IsOurs">Si es de CrkwVirtualAudio.</param>
public sealed record AudioEndpoint(string Id, string Name, EndpointKind Kind, bool IsDefault, bool IsOurs);

/// <summary>Extremo predeterminado para un uso.</summary>
/// <param name="Kind">Sentido.</param>
/// <param name="Role">Uso: Console, Multimedia o Communications.</param>
/// <param name="Id">Identificador de Windows.</param>
/// <param name="Name">Nombre.</param>
public sealed record DefaultEndpoint(EndpointKind Kind, string Role, string Id, string Name);

/// <summary>Grabación terminada.</summary>
/// <param name="Path">Archivo WAV.</param>
/// <param name="Seconds">Duración.</param>
/// <param name="Peak">Volumen máximo, de 0 a 1.</param>
public sealed record RecordingResult(string Path, double Seconds, float Peak);

/// <summary>El sonido de Windows. Se sustituye en las pruebas.</summary>
public interface IAudioSystem
{
    /// <summary>Altavoces y micrófonos activos.</summary>
    IReadOnlyList<AudioEndpoint> List();

    /// <summary>Extremos predeterminados de cada uso.</summary>
    IReadOnlyList<DefaultEndpoint> Defaults();

    /// <summary>Volumen máximo, de 0 a 1, que pasa por un extremo durante un tiempo. Escucha también los micrófonos. Si se cancela, vale lo medido hasta entonces.</summary>
    Task<float> MeasureAsync(string endpointId, TimeSpan duration, CancellationToken cancellationToken);

    /// <summary>Volumen que pasa ahora por un extremo, de 0 a 1. En un micrófono es 0 mientras ningún programa lo escuche.</summary>
    float ReadPeak(string endpointId);

    /// <summary>Reproduce un tono en una salida.</summary>
    Task PlayToneAsync(string endpointId, ToneOptions tone, CancellationToken cancellationToken);

    /// <summary>Graba en un WAV lo que suena por una salida o lo que entra por un micrófono.</summary>
    Task<RecordingResult> RecordAsync(string endpointId, string path, TimeSpan duration, CancellationToken cancellationToken);
}
