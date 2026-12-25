using System.Globalization;
using System.Text.Json;
using CrkwVirtualAudio.Cli;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

public sealed class ConsoleTests : IDisposable
{
    private readonly FakeSystem _system = new();
    private readonly FakeAudio _audio = new();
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

    private Task<int> Run(string command) => RunArgs(command.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private Task<int> RunArgs(params string[] args)
    {
        _ = _output.GetStringBuilder().Clear();
        return new CommandTree(new VirtualAudio(_system, _audio, () => new FakeJournal(), TimeSpan.Zero), _output, _errors).RunAsync(args);
    }
}
