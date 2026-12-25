using System.Globalization;
using CrkwVirtualAudio.App;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

public sealed class MainViewModelTests
{
    private readonly FakeSystem _system = new();
    private readonly FakeAudio _audio = new();
    private readonly FakeConsole _console = new();
    private readonly FakeJournal _journal = new();
    private readonly VirtualAudio _virtualAudio;
    private readonly MainViewModel _model;

    public MainViewModelTests()
    {
        _virtualAudio = new(_system, _audio, () => _journal, TimeSpan.Zero, () => _journal.Entries.LastOrDefault());
        _model = new(_virtualAudio, _console);
    }

    [Theory]
    [InlineData("es", "No instalado", "Arranque seguro: no")]
    [InlineData("en", "Not installed", "Secure Boot: no")]
    public async Task Sin_instalar_solo_se_puede_instalar(string language, string headline, string detail)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        await _model.RefreshAsync();
        Assert.True(_model.CanInstall);
        Assert.False(_model.CanUninstall);
        Assert.Equal(headline, _model.Headline);
        Assert.Contains(detail, _model.Details);
    }

    [Fact]
    public async Task Elige_el_altavoz_virtual_y_nunca_uno_real()
    {
        await _model.RefreshAsync();
        Assert.Equal(FakeAudio.OurSpeaker, _model.Selected?.Endpoint);
        Assert.Equal(25, _model.ReadLevel());

        _ = _audio.Endpoints.RemoveAll(endpoint => endpoint.IsOurs);
        await _model.RefreshAsync();
        Assert.Null(_model.Selected);
        Assert.False(_model.CanPlay);
        Assert.False(_model.CanListen);
        await _model.PlayToneAsync();
        Assert.Empty(_audio.Tones);
        Assert.Equal(0, _model.ReadLevel());
    }

    [Fact]
    public async Task Sin_dispositivos_la_lista_lo_dice()
    {
        await _model.RefreshAsync();
        Assert.Equal(Localized.Of("Elige uno", "Choose one"), _model.DevicesHint);
        _audio.Endpoints.Clear();
        await _model.RefreshAsync();
        Assert.Equal(Localized.Of("No hay altavoces ni micrófonos activos", "No active speakers or microphones"), _model.DevicesHint);
    }

    [Fact]
    public async Task Conserva_el_dispositivo_elegido_al_actualizar()
    {
        await _model.RefreshAsync();
        _model.Selected = _model.Devices.Single(choice => choice.Endpoint == FakeAudio.Speaker);
        await _model.RefreshAsync();
        Assert.Equal(FakeAudio.Speaker, _model.Selected.Endpoint);
    }

    [Theory]
    [InlineData("es", "Altavoz: Altavoces (Realtek) (predeterminado)")]
    [InlineData("en", "Speaker: Altavoces (Realtek) (default)")]
    public void La_lista_dice_que_es_cada_dispositivo(string language, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        Assert.Equal(expected, new DeviceChoice(FakeAudio.Speaker).ToString());
    }

    [Fact]
    public async Task Con_un_microfono_se_mide_y_se_graba_pero_no_suena_el_tono()
    {
        await _model.RefreshAsync();
        _model.Selected = _model.Devices.Single(choice => !choice.IsOutput);
        Assert.False(_model.CanPlay);
        Assert.True(_model.CanListen);
        await _model.PlayToneAsync();
        Assert.Empty(_audio.Tones);

        (_model.ListenSeconds, _model.RecordingFolder) = (7, @"C:\sonidos");
        await _model.MeasureAsync();
        Assert.Equal(("ours-in", 7), Assert.Single(_audio.Measures));
        Assert.Contains("25", _model.Message, StringComparison.Ordinal);
        await _model.RecordAsync(new(2026, 12, 25, 9, 5, 7));
        Assert.Equal(("ours-in", @"C:\sonidos\CrkwVirtualAudio 2026-12-25 09-05-07.wav", 7), Assert.Single(_audio.Recordings));
        Assert.Contains(@"C:\sonidos", _model.Message, StringComparison.Ordinal);
        Assert.Equal(MessageKind.Success, _model.Kind);
    }

    [Fact]
    public async Task El_tono_usa_lo_elegido_y_una_casilla_vacia_no_lo_cambia()
    {
        await _model.RefreshAsync();
        (_model.Frequency, _model.Volume, _model.ToneSeconds) = (1000, 25, 3);
        _model.Frequency = double.NaN;
        await _model.PlayToneAsync();
        Assert.Equal(("ours-out", new ToneOptions(1000, 3, 0.25)), Assert.Single(_audio.Tones));
    }

    [Fact]
    public async Task Un_tono_se_puede_parar()
    {
        _audio.Endless = true;
        await _model.RefreshAsync();
        Task tone = _model.PlayToneAsync();
        Assert.True(_model.CanStop);
        Assert.False(_model.CanListen);
        await _model.MeasureAsync();
        Assert.Empty(_audio.Measures);

        _model.Stop();
        await tone;
        Assert.False(_model.CanStop);
        Assert.True(_model.CanPlay);
        Assert.Equal(MessageKind.Information, _model.Kind);
    }

    [Fact]
    public async Task Al_parar_una_grabacion_vale_lo_grabado()
    {
        _audio.Endless = true;
        await _model.RefreshAsync();
        Task recording = _model.RecordAsync(DateTime.Now);
        _model.Stop();
        await recording;
        Assert.Equal(MessageKind.Success, _model.Kind);
        Assert.True(_model.HasMessage);
    }

    [Fact]
    public async Task Instala_con_la_consola_y_ensena_cada_paso()
    {
        _model.PackageFolder = @"C:\otra carpeta";
        _console.Run = arguments =>
        {
            Assert.Equal(["instalar", "--paquete", @"C:\otra carpeta", "--aceptar-controlador-de-prueba", "--idioma"], arguments[..5]);
            _ = _virtualAudio.Install(new("paquete"));
            return ExitCode.Success;
        };
        await _model.InstallAsync(acceptTestDriver: true);
        Assert.True(_model.CanUninstall);
        Assert.Contains("0.0.1.0", _model.Headline, StringComparison.Ordinal);
        Assert.Equal(MessageKind.Success, _model.Kind);
        Assert.Equal(4, _model.Results.Count);
    }

    [Fact]
    public async Task Avisa_si_Windows_cambia_el_predeterminado()
    {
        _audio.SwitchesDefault = true;
        _console.Run = _ => (int?)ExitCode.From(_virtualAudio.Install(new("paquete")).Outcome);
        await _model.InstallAsync(acceptTestDriver: false);
        Assert.Equal(MessageKind.Warning, _model.Kind);
        Assert.Contains(FakeAudio.Speaker.Name, _model.Results[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_falla_ensena_el_paso_y_el_motivo()
    {
        _system.FailAt = "BindDriver";
        _console.Run = _ => (int?)ExitCode.From(_virtualAudio.Install(new("paquete")).Outcome);
        await _model.InstallAsync(acceptTestDriver: false);
        Assert.Equal(MessageKind.Error, _model.Kind);
        Assert.Contains(_model.Results, line => line.Contains("fallo en BindDriver", StringComparison.Ordinal));
    }

    [Fact]
    public async Task No_ensena_los_pasos_de_otra_vez()
    {
        _ = _virtualAudio.Install(new("paquete"));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        _console.Run = _ => null;
        await _model.UninstallAsync();
        Assert.Empty(_model.Results);
    }

    [Theory]
    [InlineData(null, MessageKind.Information)]
    [InlineData(ExitCode.Success, MessageKind.Success)]
    [InlineData(ExitCode.RestartRequired, MessageKind.Warning)]
    [InlineData(ExitCode.Refused, MessageKind.Error)]
    [InlineData(ExitCode.NeedsAdministrator, MessageKind.Error)]
    [InlineData(ExitCode.RolledBack, MessageKind.Error)]
    [InlineData(ExitCode.Incomplete, MessageKind.Error)]
    [InlineData(99, MessageKind.Error)]
    public async Task Cuenta_lo_que_ha_pasado(int? code, object kind)
    {
        _console.Run = _ => code;
        List<string> messages = [];
        foreach (string language in new[] { "es", "en" })
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await _model.UninstallAsync();
            Assert.Equal(kind, _model.Kind);
            Assert.False(_model.IsBusy);
            messages.Add(_model.Message);
        }

        Assert.NotEqual(messages[0], messages[1]);
    }

    [Fact]
    public async Task Un_error_se_ensena_y_no_bloquea()
    {
        _console.Run = _ => throw new FileNotFoundException("falta crkwaudio.exe");
        await _model.UninstallAsync();
        Assert.Contains("crkwaudio", _model.Message, StringComparison.Ordinal);
        Assert.Equal(MessageKind.Error, _model.Kind);
        Assert.False(_model.IsBusy);
    }

    [Fact]
    public async Task Sin_servicio_de_sonido_se_ensena_el_estado()
    {
        _audio.Broken = true;
        await _model.RefreshAsync();
        Assert.Empty(_model.Devices);
        Assert.True(_model.CanInstall);
        Assert.Contains(_model.Details, line => line.Contains("sin servicio", StringComparison.Ordinal));
        Assert.Equal(0, _model.ReadLevel());
    }

    [Fact]
    public async Task Ensena_los_restos_de_una_instalacion_a_medias()
    {
        _system.FailAt = "BindDriver";
        _ = _system.AlwaysFail.Add("RemoveDevice");
        _ = _virtualAudio.Install(new("paquete"));
        await _model.RefreshAsync();
        Assert.True(_model.CanUninstall);
        Assert.Contains(_model.Details, line => line.Contains(@"ROOT\MEDIA\0007", StringComparison.Ordinal));
        Assert.Contains(_model.Details, line => line.Contains(Localized.Of("a medias", "unfinished"), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Antes_de_instalar_o_desinstalar_se_ensena_lo_que_se_haria()
    {
        InstallPlan plan = new((await _model.PreviewInstallAsync())!);
        Assert.Equal((true, false), (plan.IsPossible, plan.NeedsAcceptance));
        Assert.Equal(4, plan.Lines.Count);
        Assert.Empty(_system.Changes);

        _ = _virtualAudio.Install(new("paquete"));
        Assert.Equal(3, (await _model.PreviewUninstallAsync())!.Steps.Count);
        Assert.False(_system.ReadInstalled().IsEmpty);
    }

    [Fact]
    public async Task En_un_equipo_real_hay_que_aceptar_y_los_permisos_se_piden_luego()
    {
        _system.State = _system.State with { IsVirtualMachine = false, IsAdministrator = false };
        InstallPlan plan = new((await _model.PreviewInstallAsync())!);
        Assert.Equal((true, true), (plan.IsPossible, plan.NeedsAcceptance));
        Assert.Equal(5, plan.Lines.Count);

        _system.State = _system.State with { TestMode = false };
        plan = new((await _model.PreviewInstallAsync())!);
        Assert.Equal((false, false), (plan.IsPossible, plan.NeedsAcceptance));
        Assert.Equal(2, plan.Lines.Count);
    }

    private sealed class FakeConsole : IElevatedConsole
    {
        public Func<string[], int?> Run { get; set; } = _ => ExitCode.Success;

        public Task<int?> RunAsync(params string[] arguments) => Task.FromResult(Run(arguments));
    }
}
