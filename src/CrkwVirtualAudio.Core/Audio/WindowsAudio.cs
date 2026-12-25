using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace CrkwVirtualAudio.Audio;

/// <summary>El sonido de verdad, con WASAPI.</summary>
public sealed class WindowsAudio : IAudioSystem
{
    private const int AccessDenied = unchecked((int)0x80070005);

    /// <summary>Si por el nombre es un extremo de CrkwVirtualAudio.</summary>
    public static bool IsOurs(string name) => name.Contains(Product.DeviceName, StringComparison.OrdinalIgnoreCase);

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
        using MMDeviceEnumerator enumerator = new();
        using MMDevice device = enumerator.GetDevice(endpointId);
        using MemoryStream samples = new(tone.Render());
        using RawSourceWaveStream source = new(samples, new WaveFormat(48_000, 16, 2));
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
    public async Task<RecordingResult> RecordAsync(string endpointId, string path, TimeSpan duration, CancellationToken cancellationToken)
    {
        using MMDeviceEnumerator enumerator = new();
        using MMDevice device = enumerator.GetDevice(endpointId);
        WasapiRecorderBuilder builder = new WasapiRecorderBuilder().WithDevice(device).WithFormat(new WaveFormat(48_000, 16, 2));
        using WasapiRecorder capture = await (device.DataFlow == DataFlow.Render ? builder.WithLoopbackCapture() : builder).BuildAsync().ConfigureAwait(false);
        try
        {
            return await CaptureAsync(capture, path, duration, cancellationToken).ConfigureAwait(false);
        }
        catch (CoreAudioException error) when (error.HResult == AccessDenied)
        {
            // Windows lo deniega al empezar, con el archivo recién creado y vacío: se quita para poder repetir.
            File.Delete(path);
            throw Explain(error);
        }
    }

    private static async Task<RecordingResult> CaptureAsync(WasapiRecorder capture, string path, TimeSpan duration, CancellationToken cancellationToken)
    {
        using FileStream file = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using WaveFileWriter writer = new(file, capture.WaveFormat);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        float peak = 0;
        capture.DataAvailable += (buffer, flags, _, _) =>
        {
            // Con esta señal, lo que hay en el búfer no vale: es silencio.
            if (flags.HasFlag(AudioClientBufferFlags.Silent))
            {
                buffer = new byte[buffer.Length];
            }

            writer.Write(buffer);
            peak = Math.Max(peak, PeakOf(buffer));
        };
        capture.RecordingStopped += (_, e) => Complete(stopped, e.Exception);
        capture.StartRecording();
        await Task.WhenAny(Task.Delay(duration, cancellationToken), stopped.Task).ConfigureAwait(false);
        capture.StopRecording();
        await stopped.Task.ConfigureAwait(false);

        // Sin nada sonando, Windows no entrega datos: ese tiempo es silencio.
        PadWithSilence(writer, duration, cancellationToken);
        return new(path, writer.TotalTime.TotalSeconds, peak);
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

    /// <summary>Explica cómo permitir el micrófono cuando Windows lo deniega.</summary>
    internal static UnauthorizedAccessException Explain(CoreAudioException denied) => new(
        Localized.Of(
            "Windows no deja usar el micrófono. Permítelo en Configuración > Privacidad y seguridad > Micrófono, también para las aplicaciones de escritorio.",
            "Windows does not allow the microphone to be used. Allow it in Settings > Privacy & security > Microphone, for desktop apps too."),
        denied);

    private static void PadWithSilence(WaveFileWriter writer, TimeSpan duration, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        long missing = (long)((duration - writer.TotalTime).TotalSeconds * writer.WaveFormat.SampleRate) * writer.WaveFormat.BlockAlign;
        byte[] silence = new byte[writer.WaveFormat.AverageBytesPerSecond];
        for (; missing > 0; missing -= silence.Length)
        {
            writer.Write(silence, 0, (int)Math.Min(missing, silence.Length));
        }
    }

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
