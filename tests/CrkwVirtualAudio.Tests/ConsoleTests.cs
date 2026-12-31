using System.Globalization;
using System.Text.Json;
using CrkwVirtualAudio.Cli;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

public sealed class ConsoleTests : IDisposable
{
    private readonly FakeSystem _system = new();
    private readonly FakeAudio _audio = new();
    private readonly FakeJournal _journal = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();

    public void Dispose()
    {
        _output.Dispose();
        _errors.Dispose();
    }

    [Theory]
    [InlineData("estado")]
    [InlineData("status")]
    [InlineData("dispositivos")]
    [InlineData("medir --segundos 0.1")]
    [InlineData("tono")]
    [InlineData("instalar --simular")]
    [InlineData("install --dry-run")]
    [InlineData("desinstalar")]
    public async Task El_JSON_se_puede_leer(string command)
    {
        Assert.Equal(ExitCode.Success, await Run($"{command} --json"));
        using JsonDocument document = JsonDocument.Parse(_output.ToString());
        Assert.NotEqual(JsonValueKind.Undefined, document.RootElement.ValueKind);
    }

    [Fact]
    public async Task Instalar_y_desinstalar()
    {
        Assert.Equal(ExitCode.Success, await Run("instalar"));
        Assert.True(_system.ReadInstalled().IsWorking);
        Assert.Equal(ExitCode.Success, await Run("desinstalar"));
        Assert.True(_system.ReadInstalled().IsEmpty);
    }

    [Fact]
    public async Task Cada_final_tiene_su_codigo()
    {
        _system.FailAt = "BindDriver";
        Assert.Equal(ExitCode.RolledBack, await Run("instalar"));
        _system.State = _system.State with { IsAdministrator = false };
        Assert.Equal(ExitCode.NeedsAdministrator, await Run("instalar"));
        _system.State = _system.State with { IsVirtualMachine = false };
        Assert.Equal(ExitCode.Refused, await Run("instalar"));
        Assert.Equal(ExitCode.NeedsAdministrator, await Run("instalar --aceptar-controlador-de-prueba"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("volar")]
    [InlineData("tono --volumen 0.9")]
    [InlineData("tono --frecuencia 5")]
    [InlineData("tono --volumen 1.000,5")]
    [InlineData("tono --volumen NaN")]
    [InlineData("tono --segundos 61")]
    [InlineData("medir --segundos 0")]
    [InlineData("grabar")]
    public async Task Una_orden_mal_escrita_devuelve_2(string command)
    {
        Assert.Equal(ExitCode.Usage, await Run(command));
        Assert.NotEmpty(_errors.ToString());
    }

    [Fact]
    public async Task El_tono_suena_en_el_dispositivo_virtual_salvo_que_se_pida_otro()
    {
        _ = await Run("tono");
        _ = await Run("tono --dispositivo Realtek");
        Assert.Equal(["ours-out", "real"], _audio.Tones.Select(tone => tone.Id));
    }

    [Theory]
    [InlineData("es-ES", "0.25")]
    [InlineData("es-ES", "0,25")]
    [InlineData("en-GB", "0.25")]
    [InlineData("en-GB", "0,25")]
    public async Task Los_decimales_se_leen_igual_en_cualquier_idioma(string culture, string volume)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        Assert.Equal(ExitCode.Success, await Run($"tono --volumen {volume}"));
        Assert.Equal(0.25, Assert.Single(_audio.Tones).Tone.Volume);
    }

    [Fact]
    public async Task Sin_el_dispositivo_el_tono_no_suena_en_otro()
    {
        _ = _audio.Endpoints.RemoveAll(endpoint => endpoint.IsOurs);
        Assert.Equal(ExitCode.NoDevice, await Run("tono"));
        Assert.Empty(_audio.Tones);
    }

    [Fact]
    public async Task Un_nombre_ambiguo_no_vale() => Assert.Equal(ExitCode.NoDevice, await Run("medir --dispositivo a --segundos 0.1"));

    [Theory]
    [InlineData("es", "No hay altavoces ni micrófonos activos.")]
    [InlineData("en", "No active speakers or microphones.")]
    public async Task Sin_dispositivos_lo_dice(string language, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        _audio.Endpoints.Clear();
        Assert.Equal(ExitCode.Success, await Run("dispositivos"));
        Assert.Contains(expected, _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "--help")]
    [InlineData("tono --dispositivo nadie", "crkwaudio d")]
    public async Task Un_error_dice_como_seguir(string command, string expected)
    {
        _ = await Run(command);
        Assert.Contains(expected, _errors.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Grabar_no_sobrescribe()
    {
        string path = Path.GetTempFileName();
        Assert.Equal(ExitCode.Usage, await RunArgs("grabar", path));
        File.Delete(path);
        Assert.Equal(ExitCode.Success, await RunArgs("grabar", path, "--microfono"));
    }

    [Theory]
    [InlineData("estado --idioma en", "en")]
    [InlineData("--language es estado", "es")]
    [InlineData("estado --idioma fr", null)]
    [InlineData("estado --idioma", null)]
    public void Lee_el_idioma(string command, string? language) => Assert.Equal(language, CommandTree.ReadLanguage(command.Split(' ')));

    [Theory]
    [InlineData("es", "medir", "Volumen máximo")]
    [InlineData("en", "meter", "Peak level")]
    [InlineData("es", "tono", "Tono de 440 Hz")]
    [InlineData("en", "tone", "440 Hz tone")]
    [InlineData("es", "dispositivos", "Altavoces (Realtek) (predeterminado)")]
    [InlineData("en", "devices", "Microphones")]
    [InlineData("es", "estado", "no instalado")]
    [InlineData("en", "status", "not installed")]
    [InlineData("es", "instalar --simular", "[se haría] Crear el dispositivo")]
    [InlineData("en", "install --dry-run", "[planned] Create the device")]
    [InlineData("es", "desinstalar", "No hay nada instalado.")]
    [InlineData("en", "uninstall", "Nothing is installed.")]
    public async Task Cada_orden_se_explica_en_los_dos_idiomas(string language, string command, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        Assert.Equal(ExitCode.Success, await Run(command));
        Assert.Contains(expected, _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("es", "instalado, versión 0.0.1.0")]
    [InlineData("en", "installed, version 0.0.1.0")]
    public async Task El_estado_dice_la_version_instalada(string language, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        _ = await Run("instalar");
        _ = await Run("estado");
        Assert.Contains(expected, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(FakeAudio.OurMicrophone.Name, _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_estado_ensena_lo_que_quedo_a_medias()
    {
        _system.FailAt = "BindDriver";
        _ = _system.AlwaysFail.Add("RemoveDevice");
        Assert.Equal(ExitCode.Incomplete, await Run("instalar"));
        Assert.Equal(ExitCode.Success, await Run("estado"));
        Assert.Contains(Localized.Of("se quedó a medias", "left unfinished"), _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("fallo en RemoveDevice", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_servicio_de_sonido_el_estado_lo_dice_y_las_demas_devuelven_1()
    {
        _audio.Broken = true;
        Assert.Equal(ExitCode.Success, await Run("estado"));
        Assert.Contains("sin servicio", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(ExitCode.Error, await Run("dispositivos"));
        Assert.Contains("sin servicio", _errors.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_hay_que_reiniciar_devuelve_10()
    {
        _system.NeedsRestart = true;
        Assert.Equal(ExitCode.RestartRequired, await Run("instalar"));
    }

    [Fact]
    public async Task Medir_y_grabar_usan_el_altavoz_o_el_microfono_y_el_tiempo_pedido()
    {
        _ = await Run("medir --segundos 0,5");
        _ = await Run("medir --microfono");
        Assert.Equal([("ours-out", 0.5), ("ours-in", 3)], _audio.Measures);

        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Assert.Equal(ExitCode.Success, await RunArgs("grabar", path, "--microfono", "--segundos", "7"));
        Assert.Equal(("ours-in", path, 7), Assert.Single(_audio.Recordings));
    }

    [Theory]
    [InlineData("")]
    [InlineData("estado")]
    [InlineData("instalar")]
    [InlineData("desinstalar")]
    [InlineData("dispositivos")]
    [InlineData("tono")]
    [InlineData("medir")]
    [InlineData("grabar")]
    public async Task Cada_orden_tiene_ayuda(string command)
    {
        Assert.Equal(ExitCode.Success, await Run($"{command} --help"));
        Assert.Contains("--json", _output.ToString(), StringComparison.Ordinal);
    }

    private Task<int> Run(string command) => RunArgs(command.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private Task<int> RunArgs(params string[] args)
    {
        _ = _output.GetStringBuilder().Clear();
        return new CommandTree(new VirtualAudio(_system, _audio, () => _journal, TimeSpan.Zero, () => _journal.Entries.LastOrDefault()), _output, _errors).RunAsync(args);
    }
}
