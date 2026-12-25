using System.Runtime.InteropServices;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

/// <summary>Windows simulado. Puede fallar en cualquier paso, antes o después de hacer el cambio.</summary>
internal sealed class FakeSystem : IDriverSystem
{
    private bool _bound;

    public SystemState State { get; set; } = new(true, Architecture.X64, 26200, TestMode: true, SecureBoot: false, MemoryIntegrity: true, IsVirtualMachine: true, RestartPending: false);

    public DriverPackage Package { get; set; } = new(@"C:\paquete\CrkwVirtualAudio.inf", new(0, 0, 1, 0), PackageSignature.Test, "Prueba", CertificateTrusted: true, Problem: null);

    public string? FailAt { get; set; }

    public bool FailAfterDoing { get; set; }

    public HashSet<string> AlwaysFail { get; } = [];

    public bool NeedsRestart { get; set; }

    public int ProblemCode { get; set; }

    public List<string> Changes { get; } = [];

    public List<string> Devices { get; } = [];

    public List<string> Packages { get; } = [];

    public bool Service { get; set; }

    public SystemState ReadState() => State;

    public DriverPackage ReadPackage(string folder) => Package;

    public InstalledState ReadInstalled() => new([.. Devices.Select(id => new InstalledDevice(id, _bound ? new(0, 0, 1, 0) : null, _bound ? ProblemCode : 28))], [.. Packages], Service);

    public string AddPackage(string infPath)
    {
        Change(nameof(AddPackage), () => Packages.Add("oem42.inf"));
        return "oem42.inf";
    }

    public void CreateDevice() => Change(nameof(CreateDevice), () => Devices.Add(@"ROOT\MEDIA\0007"));

    public bool BindDriver(string infPath)
    {
        Change(nameof(BindDriver), () => (_bound, Service) = (true, true));
        return NeedsRestart;
    }

    public bool RemoveDevice(string instanceId)
    {
        Change(nameof(RemoveDevice), () => Devices.Remove(instanceId));
        return false;
    }

    public void RemovePackage(string package) => Change(nameof(RemovePackage), () => Packages.Remove(package));

    public void RemoveService() => Change(nameof(RemoveService), () => Service = false);

    private void Change(string name, Action change)
    {
        Changes.Add(name);
        bool fails = FailAt == name || AlwaysFail.Contains(name);
        if (fails && !FailAfterDoing)
        {
            throw new InvalidOperationException($"fallo en {name}");
        }

        change();
        if (fails)
        {
            throw new InvalidOperationException($"fallo tras {name}");
        }
    }
}

internal sealed class FakeAudio : IAudioSystem
{
    public static readonly AudioEndpoint Speaker = new("real", "Altavoces (Realtek)", EndpointKind.Output, true, false);
    public static readonly AudioEndpoint OurSpeaker = new("ours-out", "CrkwVirtualAudio (CroketWorld Virtual Audio)", EndpointKind.Output, false, true);
    public static readonly AudioEndpoint OurMicrophone = new("ours-in", "CrkwVirtualAudio Micrófono (CroketWorld Virtual Audio)", EndpointKind.Input, false, true);

    private int _defaultReads;

    public List<AudioEndpoint> Endpoints { get; } = [Speaker, OurSpeaker, OurMicrophone];

    /// <summary>Si Windows se cambia solo al dispositivo nuevo.</summary>
    public bool SwitchesDefault { get; set; }

    public List<(string Id, ToneOptions Tone)> Tones { get; } = [];

    /// <summary>Si el servicio de sonido de Windows está parado.</summary>
    public bool Broken { get; set; }

    /// <summary>Si el sonido no acaba hasta que se para.</summary>
    public bool Endless { get; set; }

    public List<(string Id, double Seconds)> Measures { get; } = [];

    public List<(string Id, string Path, double Seconds)> Recordings { get; } = [];

    public IReadOnlyList<AudioEndpoint> List() => Broken ? throw new InvalidOperationException("sin servicio") : Endpoints;

    public IReadOnlyList<DefaultEndpoint> Defaults()
    {
        if (Broken)
        {
            throw new InvalidOperationException("sin servicio");
        }

        AudioEndpoint current = SwitchesDefault && _defaultReads++ > 0 ? OurSpeaker : Speaker;
        return [new(EndpointKind.Output, "Multimedia", current.Id, current.Name)];
    }

    public float ReadPeak(string endpointId) => 0.25f;

    public async Task PlayToneAsync(string endpointId, ToneOptions tone, CancellationToken cancellationToken)
    {
        Tones.Add((endpointId, tone));
        await WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    public async Task<float> MeasureAsync(string endpointId, TimeSpan duration, CancellationToken cancellationToken)
    {
        Measures.Add((endpointId, duration.TotalSeconds));
        await WaitAsync(cancellationToken);
        return 0.25f;
    }

    // Como el de verdad: si se para, vale lo grabado hasta entonces.
    public async Task<RecordingResult> RecordAsync(string endpointId, string path, TimeSpan duration, CancellationToken cancellationToken)
    {
        Recordings.Add((endpointId, path, duration.TotalSeconds));
        await WaitAsync(cancellationToken);
        return new(path, cancellationToken.IsCancellationRequested ? 1 : duration.TotalSeconds, 0.5f);
    }

    private Task WaitAsync(CancellationToken cancellationToken) =>
        Endless ? Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default) : Task.CompletedTask;
}

internal sealed class FakeJournal : IJournal
{
    /// <summary>Escritura que falla, contando desde 1.</summary>
    public int FailAtWrite { get; set; }

    public List<JournalEntry> Entries { get; } = [];

    public void Write(JournalEntry entry)
    {
        Entries.Add(entry);
        if (Entries.Count == FailAtWrite)
        {
            throw new IOException("disco lleno");
        }
    }
}
