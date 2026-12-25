using CrkwVirtualAudio.App;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

public sealed class MainViewModelTests
{
    private readonly FakeSystem _system = new();
    private readonly FakeAudio _audio = new();
    private readonly FakeConsole _console = new();
    private readonly VirtualAudio _virtualAudio;
    private readonly MainViewModel _model;

    public MainViewModelTests()
    {
        _virtualAudio = new(_system, _audio, () => new FakeJournal(), TimeSpan.Zero);
        _model = new(_virtualAudio, _console);
    }

    [Fact]
    public async Task Sin_instalar_solo_se_puede_instalar()
    {
        await _model.RefreshAsync();
        Assert.True(_model.CanInstall);
        Assert.False(_model.CanUninstall);
        Assert.Equal(4, _model.Details.Count);
    }

    [Fact]
    public async Task Elige_el_altavoz_virtual_y_nunca_uno_real()
    {
        await _model.RefreshAsync();
        Assert.Equal(FakeAudio.OurSpeaker, _model.Selected);
        Assert.Equal(25, _model.ReadLevel());

        _ = _audio.Endpoints.RemoveAll(endpoint => endpoint.IsOurs);
        await _model.RefreshAsync();
        Assert.Null(_model.Selected);
        Assert.False(_model.CanPlay);
        await _model.PlayToneAsync();
        Assert.Empty(_audio.Tones);
        Assert.Equal(0, _model.ReadLevel());
    }

    [Fact]
    public async Task Instala_con_la_consola_y_actualiza_el_estado()
    {
        _console.Run = arguments =>
        {
            Assert.Equal(["instalar", "--aceptar-controlador-de-prueba", "--idioma"], arguments[..3]);
            _ = _virtualAudio.Install(new("paquete"));
            return ExitCode.Success;
        };
        await _model.InstallAsync(acceptTestDriver: true);
        Assert.True(_model.CanUninstall);
        Assert.True(_model.HasMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ExitCode.Refused)]
    [InlineData(ExitCode.RolledBack)]
    [InlineData(ExitCode.Incomplete)]
    [InlineData(99)]
    public async Task Cuenta_lo_que_ha_pasado(int? code)
    {
        _console.Run = _ => code;
        await _model.UninstallAsync();
        Assert.True(_model.HasMessage);
        Assert.False(_model.IsBusy);
    }

    [Fact]
    public async Task Un_error_se_ensena_y_no_bloquea()
    {
        _console.Run = _ => throw new FileNotFoundException("falta crkwaudio.exe");
        await _model.UninstallAsync();
        Assert.Contains("crkwaudio", _model.Message, StringComparison.Ordinal);
        Assert.False(_model.IsBusy);
    }

    [Fact]
    public async Task Antes_de_instalar_se_ensena_lo_que_se_haria()
    {
        Assert.Equal(4, (await _model.PreviewInstallAsync(acceptTestDriver: false)).Steps.Count);
        Assert.Empty(_system.Changes);
    }

    private sealed class FakeConsole : IElevatedConsole
    {
        public Func<string[], int?> Run { get; set; } = _ => ExitCode.Success;

        public Task<int?> RunAsync(params string[] arguments) => Task.FromResult(Run(arguments));
    }
}
