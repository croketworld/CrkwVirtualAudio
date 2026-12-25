namespace CrkwVirtualAudio.Audio;

/// <summary>Consultas al sonido que no pueden estropear lo demás: en un servidor, el servicio de audio suele estar parado.</summary>
internal static class AudioQuery
{
    /// <summary>Hace la consulta. Si falla, devuelve una lista vacía y el motivo.</summary>
    public static IReadOnlyList<T> Try<T>(Func<IReadOnlyList<T>> read, out string? problem)
    {
        try
        {
            problem = null;
            return read();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            problem = Localized.Of($"No se puede consultar el sonido de Windows: {error.Message}", $"The sound of Windows cannot be queried: {error.Message}");
            return [];
        }
    }
}
