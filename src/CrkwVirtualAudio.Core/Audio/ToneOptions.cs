namespace CrkwVirtualAudio.Audio;

/// <summary>Tono de prueba. Los valores se limitan para no dañar oídos ni altavoces.</summary>
public sealed record ToneOptions
{
    /// <summary>Volumen máximo admitido.</summary>
    public const double MaximumVolume = 0.5;

    /// <summary>Crea el tono.</summary>
    /// <param name="frequency">Frecuencia, de 20 a 20 000 Hz.</param>
    /// <param name="seconds">Duración, de 0,1 a 60 segundos.</param>
    /// <param name="volume">Volumen, de 0 a 0,5.</param>
    public ToneOptions(double frequency = 440, double seconds = 2, double volume = 0.1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frequency, 20);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frequency, 20_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 0.1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(seconds, 60);
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, MaximumVolume);
        (Frequency, Seconds, Volume) = (frequency, seconds, volume);
    }

    /// <summary>Frecuencia en hercios.</summary>
    public double Frequency { get; }

    /// <summary>Duración en segundos.</summary>
    public double Seconds { get; }

    /// <summary>Volumen.</summary>
    public double Volume { get; }

    /// <summary>Genera las muestras: 48 kHz, 16 bits, estéreo, con entrada y salida suaves de 10 ms.</summary>
    public byte[] Render()
    {
        const int rate = 48_000;
        const int fade = rate / 100;
        int frames = (int)(Seconds * rate);
        byte[] bytes = new byte[frames * 4];
        for (int i = 0; i < frames; i++)
        {
            double envelope = Math.Min(1, Math.Min(i, frames - 1 - i) / (double)fade);
            short sample = (short)(Math.Sin(2 * Math.PI * Frequency * i / rate) * Volume * envelope * short.MaxValue);
            _ = BitConverter.TryWriteBytes(bytes.AsSpan(i * 4), sample);
            _ = BitConverter.TryWriteBytes(bytes.AsSpan((i * 4) + 2), sample);
        }

        return bytes;
    }
}
