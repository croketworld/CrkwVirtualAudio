using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace CrkwVirtualAudio.Audio;

/// <summary>El sonido de verdad, con WASAPI.</summary>
public sealed class WindowsAudio : IAudioSystem
{
    private const int AccessDenied = unchecked((int)0x80070005);
    private const int DeviceLost = unchecked((int)0x88890004);
    private const int ServiceStopped = unchecked((int)0x88890010);
    private const int NotFound = unchecked((int)0x80070490);
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(50);
    private static readonly WaveFormat Format = new(48_000, 16, 2);

    /// <summary>Si por el nombre es un extremo de CrkwVirtualAudio.</summary>
    public static bool IsOurs(string name) => 
        name.Contains(Product.DeviceName, StringComparison.OrdinalIgnoreCase) || name.Contains(Product.FormerDeviceName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public IReadOnlyList<AudioEndpoint> List()
    {
        HashSet<string> defaults = [.. Defaults().Where(endpoint => endpoint.Role == nameof(Role.Multimedia)).Select(endpoint => endpoint.Id)];
        using MMDeviceEnumerator enumerator = new();
        List<AudioEndpoint> found = [];
        foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(DataFlow.All, DeviceState.Active))
        {
            using (device)
            {
                found.Add(new(device.ID, device.FriendlyName, KindOf(device), defaults.Contains(device.ID), IsOurs(device.FriendlyName)));
            }
        }

        return found;
    }

    /// <inheritdoc/>
    public IReadOnlyList<DefaultEndpoint> Defaults()
    {
        using MMDeviceEnumerator enumerator = new();
        List<DefaultEndpoint> found = [];
        foreach ((DataFlow flow, Role role) in from flow in new[] { DataFlow.Render, DataFlow.Capture } from role in Enum.GetValues<Role>() select (flow, role))
        {
            if (enumerator.TryGetDefaultAudioEndpoint(flow, role, out MMDevice? device) && device is not null)
            {
                using (device)
                {
                    found.Add(new(KindOf(device), role.ToString(), device.ID, device.FriendlyName));
                }
            }
        }

        return found;
    }

    /// <inheritdoc/>
    public float ReadPeak(string endpointId)
    {
        using MMDeviceEnumerator enumerator = new();
        using MMDevice device = enumerator.GetDevice(endpointId);
        return device.AudioMeterInformation.MasterPeakValue;
    }

    /// <inheritdoc/>
    public async Task PlayToneAsync(string endpointId, ToneOptions tone, CancellationToken cancellationToken)
    {
        try
        {
            await PlayAsync(endpointId, tone, cancellationToken).ConfigureAwait(false);
        }
        catch (COMException error) when (Explain(error) is { } explained)
        {
            throw explained;
        }
    }

    private static async Task PlayAsync(string endpointId, ToneOptions tone, CancellationToken cancellationToken)
    {
        using MMDeviceEnumerator enumerator = new();
        using MMDevice device = enumerator.GetDevice(endpointId);
        using MemoryStream samples = new(tone.Render());
        using RawSourceWaveStream source = new(samples, Format);
        using WasapiPlayer output = await new WasapiPlayerBuilder().WithDevice(device).WithLatency(100).BuildAsync().ConfigureAwait(false);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        output.PlaybackStopped += (_, e) => Complete(stopped, e.Exception);
        output.Init(source);
        output.Play();
        await using (cancellationToken.Register(output.Stop).ConfigureAwait(false))
        {
            await stopped.Task.ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <inheritdoc/>
    public async Task<float> MeasureAsync(string endpointId, TimeSpan duration, CancellationToken cancellationToken)
    {
        try
        {
            using WasapiRecorder capture = await OpenAsync(endpointId).ConfigureAwait(false);
            float peak = 0;
            _ = await ListenAsync(capture, (buffer, _) => peak = Math.Max(peak, PeakOf(buffer)), duration, cancellationToken).ConfigureAwait(false);
            return peak;
        }
        catch (COMException error) when (Explain(error) is { } explained)
        {
            throw explained;
        }
    }

    /// <inheritdoc/>
    public async Task<RecordingResult> RecordAsync(string endpointId, string path, TimeSpan duration, CancellationToken cancellationToken)
    {
        bool created = false;
        try
        {
            using WasapiRecorder capture = await OpenAsync(endpointId).ConfigureAwait(false);
            using FileStream file = Create(path);
            created = true;
            using WaveFileWriter writer = new(file, Format);
            float peak = 0;
            TimeSpan elapsed = await ListenAsync(
                capture,
                (buffer, at) =>
                {
                    WriteSilence(writer, MissingFrames(at, writer.Length / Format.BlockAlign, Tolerance));
                    writer.Write(buffer);
                    peak = Math.Max(peak, PeakOf(buffer));
                },
                duration,
                cancellationToken).ConfigureAwait(false);
            WriteSilence(writer, MissingFrames(elapsed, writer.Length / Format.BlockAlign, TimeSpan.Zero));
            return new(path, writer.TotalTime.TotalSeconds, peak);
        }
        catch (COMException error) when (Explain(error) is { } explained)
        {
            // Windows lo deniega al empezar, con el archivo recién creado y vacío: se quita para poder repetir.
            if (created && error.HResult == AccessDenied)
            {
                File.Delete(path);
            }

            throw explained;
        }
    }

    /// <summary>
    /// Cuadros de silencio que faltan para que lo grabado siga el reloj: cuando no suena nada, Windows no entrega datos.
    /// Por debajo de la tolerancia es solo que los bloques no llegan a la vez.
    /// </summary>
    internal static long MissingFrames(TimeSpan elapsed, long written, TimeSpan tolerance)
    {
        long missing = (long)(elapsed.TotalSeconds * Format.SampleRate) - written;
        return missing > tolerance.TotalSeconds * Format.SampleRate ? missing : 0;
    }

    private static async Task<WasapiRecorder> OpenAsync(string endpointId)
    {
        using MMDeviceEnumerator enumerator = new();
        using MMDevice device = enumerator.GetDevice(endpointId);
        WasapiRecorderBuilder builder = new WasapiRecorderBuilder().WithDevice(device).WithFormat(Format);
        return await (device.DataFlow == DataFlow.Render ? builder.WithLoopbackCapture() : builder).BuildAsync().ConfigureAwait(false);
    }

    // Entrega cada bloque con el momento en que empieza. Devuelve cuánto ha durado: menos de lo pedido si se cancela.
    private static async Task<TimeSpan> ListenAsync(WasapiRecorder capture, Action<ReadOnlySpan<byte>, TimeSpan> receive, TimeSpan duration, CancellationToken cancellationToken)
    {
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TimeSpan start = Now();
        capture.DataAvailable += (buffer, flags, _, position) =>
        {
            // Con esta señal, lo que hay en el búfer no vale: es silencio.
            if (flags.HasFlag(AudioClientBufferFlags.Silent))
            {
                buffer = new byte[buffer.Length];
            }

            receive(buffer, (position > 0 ? TimeSpan.FromTicks(position) : Now()) - start);
        };
        capture.RecordingStopped += (_, e) => Complete(stopped, e.Exception);
        capture.StartRecording();
        await Task.WhenAny(Task.Delay(duration, cancellationToken), stopped.Task).ConfigureAwait(false);
        TimeSpan elapsed = cancellationToken.IsCancellationRequested ? Now() - start : duration;
        capture.StopRecording();
        await stopped.Task.ConfigureAwait(false);
        return elapsed < duration ? elapsed : duration;
    }

    // El mismo reloj, en las mismas unidades de 100 ns, con el que Windows marca cada bloque.
    private static TimeSpan Now() => Stopwatch.GetElapsedTime(0);

    private static void WriteSilence(WaveFileWriter writer, long frames)
    {
        byte[] silence = new byte[Format.AverageBytesPerSecond];
        for (long left = frames * Format.BlockAlign; left > 0; left -= silence.Length)
        {
            writer.Write(silence, 0, (int)Math.Min(left, silence.Length));
        }
    }

    /// <summary>Volumen máximo de un bloque de muestras de 16 bits.</summary>
    internal static float PeakOf(ReadOnlySpan<byte> bytes)
    {
        float peak = 0;
        foreach (short sample in MemoryMarshal.Cast<byte, short>(bytes))
        {
            peak = Math.Max(peak, Math.Abs(sample / 32768f));
        }

        return peak;
    }

    /// <summary>Crea el archivo. Los dos fallos más corrientes se explican en el idioma de la interfaz.</summary>
    internal static FileStream Create(string path)
    {
        try
        {
            return new(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        }
        catch (DirectoryNotFoundException error)
        {
            throw new DirectoryNotFoundException(Localized.Of($"No existe la carpeta «{Path.GetDirectoryName(path)}».", $"The folder '{Path.GetDirectoryName(path)}' does not exist."), error);
        }
        catch (UnauthorizedAccessException error)
        {
            throw new UnauthorizedAccessException(Localized.Of($"No tienes permiso para guardar en «{Path.GetDirectoryName(path)}».", $"You do not have permission to save in '{Path.GetDirectoryName(path)}'."), error);
        }
    }

    /// <summary>Explica los fallos corrientes en el idioma de la interfaz. De los demás, <c>null</c>.</summary>
    internal static Exception? Explain(COMException error) => error.HResult switch
    {
        AccessDenied => new UnauthorizedAccessException(
            Localized.Of(
                "Windows no deja usar el micrófono. Permítelo en Configuración > Privacidad y seguridad > Micrófono, también para las aplicaciones de escritorio.",
                "Windows does not allow the microphone to be used. Allow it in Settings > Privacy & security > Microphone, for desktop apps too."),
            error),
        DeviceLost or NotFound => new InvalidOperationException(Localized.Of("El dispositivo se ha desconectado o ha cambiado. Actualiza la lista y vuelve a elegirlo.", "The device has been disconnected or has changed. Refresh the list and choose it again."), error),
        ServiceStopped => new InvalidOperationException(Localized.Of("El servicio de sonido de Windows está parado.", "The Windows audio service is stopped."), error),
        _ => null,
    };
    private static void Complete(TaskCompletionSource source, Exception? error)
    {
        if (error is null)
        {
            _ = source.TrySetResult();
            return;
        }

        _ = source.TrySetException(error);
    }

    private static EndpointKind KindOf(MMDevice device) => device.DataFlow == DataFlow.Render ? EndpointKind.Output : EndpointKind.Input;
}
