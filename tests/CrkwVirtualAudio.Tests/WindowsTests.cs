using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;
using CrkwVirtualAudio.Windows;
using NAudio.CoreAudioApi;

namespace CrkwVirtualAudio.Tests;

/// <summary>Lo que lee de Windows y del paquete. Nada de aquí cambia el equipo.</summary>
public sealed class WindowsTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("crkwva-");

    private static string Repository => typeof(WindowsTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == "Repository").Value!;

    private static string Inf => File.ReadAllText(Path.Combine(Repository, "driver", "src", "CrkwVirtualAudio.inx"));

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Lee_el_estado_de_este_Windows()
    {
        SystemState state = new WindowsDriverSystem().ReadState();
        Assert.Equal(Environment.OSVersion.Version.Build, state.Build);
        Assert.Equal(Environment.IsPrivilegedProcess, state.IsAdministrator);
    }

    [Fact]
    public void Busca_lo_instalado_sin_fallar() => Assert.NotNull(new WindowsDriverSystem().ReadInstalled().Describe());

    [Fact]
    public void El_controlador_nunca_arranca_con_Windows()
    {
        Assert.Matches(new Regex(@"^\s*StartType\s*=\s*3\b", RegexOptions.Multiline), Inf);
        Assert.Matches(new Regex(@"^\s*ErrorControl\s*=\s*1\b", RegexOptions.Multiline), Inf);
    }

    [Theory]
    [InlineData("D7A5B1C6", "speakertoptable.h")]
    [InlineData("2C91F4E8", "microphonetoptable.h")]
    public void Los_nombres_del_INF_son_los_del_controlador(string name, string table)
    {
        Assert.Contains(name, Inf, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(name, File.ReadAllText(Path.Combine(Repository, "driver", "src", table)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Solo_reconoce_su_INF()
    {
        Assert.True(StorePackages.IsOursText(Inf));
        Assert.True(StorePackages.IsOursText(Inf.Replace($"= \"{Product.DeviceName}\"", $"= \"{Product.FormerDeviceName}\"", StringComparison.Ordinal)));
        Assert.False(StorePackages.IsOursText(Inf.Replace(@"ROOT\CrkwVirtualAudio", @"ROOT\CrkwVirtualAudio2", StringComparison.Ordinal)));
        Assert.False(StorePackages.IsOursText(Inf.Replace("CrkwVirtualAudio.cat", "otro.cat", StringComparison.Ordinal)));
        Assert.False(StorePackages.IsOursText("; CatalogFile = CrkwVirtualAudio.cat\n; x = y, ROOT\\CrkwVirtualAudio"));
    }

    [Fact]
    public void El_INF_esta_en_UTF16_para_que_Windows_lea_las_tildes() =>
        Assert.Equal([0xFF, 0xFE], File.ReadAllBytes(Path.Combine(Repository, "driver", "src", "CrkwVirtualAudio.inx"))[..2]);

    [Fact]
    public void El_INF_llama_al_dispositivo_como_la_libreria()
    {
        Assert.Matches(new Regex($@"^DeviceDesc\s*=\s*""{Regex.Escape(Product.DeviceName)}""\s*$", RegexOptions.Multiline), Inf.ReplaceLineEndings("\n"));
        Assert.Matches(new Regex($@"^ServiceDesc\s*=\s*""{Regex.Escape(Product.DeviceName)}""\s*$", RegexOptions.Multiline), Inf.ReplaceLineEndings("\n"));
    }

    // Los que da Windows: el altavoz siempre lleva el nombre genérico, en el idioma de Windows. Con el nombre anterior, como en Windows 11 y en GitHub.
    [Theory]
    [InlineData("Altavoces (CrkwVirtualAudio)", true)]
    [InlineData("Speakers (2- CrkwVirtualAudio)", true)]
    [InlineData("CrkwVirtualAudio Micrófono (CrkwVirtualAudio)", true)]
    [InlineData("Altavoces (CroketWorld Virtual Audio)", true)]
    [InlineData("Speakers (CroketWorld Virtual Audio)", true)]
    [InlineData("CrkwVirtualAudio Micrófono (CroketWorld Virtual Audio)", true)]
    [InlineData("Altavoces (Realtek(R) Audio)", false)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", false)]
    public void Reconoce_sus_extremos_por_el_nombre(string name, bool ours) => Assert.Equal(ours, WindowsAudio.IsOurs(name));

    [Theory]
    [InlineData("ROOT\\CrkwVirtualAudio\0\0", true)]
    [InlineData("otro\0root\\crkwvirtualaudio\0\0", true)]
    [InlineData("ROOT\\CrkwVirtualAudio2\0\0", false)]
    [InlineData("", false)]
    public void Solo_reconoce_su_dispositivo(string ids, bool ours) => Assert.Equal(ours, DeviceNodes.HasOurHardwareId(Encoding.Unicode.GetBytes(ids)));

    [Theory]
    [InlineData("Microsoft Corporation Virtual Machine", true)]
    [InlineData("VMware, Inc. VMware20,1", true)]
    [InlineData("innotek GmbH VirtualBox", true)]
    [InlineData("Microsoft Corporation Surface Laptop", false)]
    [InlineData("ASUS System Product Name", false)]
    public void Reconoce_las_maquinas_virtuales(string model, bool expected) => Assert.Equal(expected, WindowsState.IsHypervisor(model));

    [Fact]
    public void Un_paquete_incompleto_o_sin_firma_no_vale()
    {
        Assert.NotNull(PackageReader.Read(_folder.FullName).Problem);

        File.WriteAllText(Path.Combine(_folder.FullName, Product.InfName), Inf);
        File.WriteAllText(Path.Combine(_folder.FullName, Product.CatalogName), "esto no es un catálogo");
        File.WriteAllText(Path.Combine(_folder.FullName, Product.BinaryName), "");
        DriverPackage package = PackageReader.Read(_folder.FullName);
        Assert.Null(package.Problem);
        Assert.Equal(new Version(0, 0, 1, 0), package.Version);
        Assert.Equal(PackageSignature.None, package.Signature);
    }

    [Fact]
    public void El_registro_se_guarda_entero()
    {
        string path = Path.Combine(_folder.FullName, "journal.json");
        FileJournal journal = new(path);
        JournalEntry entry = new("install", DateTimeOffset.Now, false, [new("device", "Crear", StepStatus.Started)], [new(EndpointKind.Output, "Console", "id", "Altavoces")]);
        journal.Write(entry);
        journal.Write(entry with { Finished = true });

        JournalEntry read = JsonSerializer.Deserialize<JournalEntry>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        Assert.True(read.Finished);
        Assert.Equal(StepStatus.Started, read.Steps.Single().Status);
        Assert.Equal("Altavoces", read.DefaultsBefore.Single().Name);
        Assert.Single(_folder.GetFiles());
    }

    [Fact]
    public void Un_registro_que_falta_o_esta_roto_no_estorba()
    {
        string path = Path.Combine(_folder.FullName, "journal.json");
        Assert.Null(FileJournal.Read(path));
        File.WriteAllText(path, "{ a medias");
        Assert.Null(FileJournal.Read(path));
        new FileJournal(path).Write(new("install", DateTimeOffset.Now, false, [], [], "motivo"));
        Assert.Equal("motivo", FileJournal.Read(path)?.Error);
    }

    // Lo grabado, en cuadros de 48 kHz, tiene que seguir el reloj aunque Windows no entregue los silencios.
    [Theory]
    [InlineData(1000, 0, 48_000)]
    [InlineData(1000, 24_000, 24_000)]
    [InlineData(1000, 46_000, 0)]
    [InlineData(1000, 48_100, 0)]
    [InlineData(-5, 0, 0)]
    public void Los_silencios_se_rellenan(int elapsed, long written, long expected) =>
        Assert.Equal(expected, WindowsAudio.MissingFrames(TimeSpan.FromMilliseconds(elapsed), written, TimeSpan.FromMilliseconds(50)));

    [Theory]
    [InlineData(19, 1, 0.1)]
    [InlineData(20_001, 1, 0.1)]
    [InlineData(440, 0, 0.1)]
    [InlineData(440, 61, 0.1)]
    [InlineData(440, 1, 0.51)]
    [InlineData(440, 1, -0.1)]
    [InlineData(double.NaN, 1, 0.1)]
    public void Un_tono_fuera_de_los_limites_no_vale(double frequency, double seconds, double volume) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToneOptions(frequency, seconds, volume));

    [Fact]
    public void El_tono_empieza_y_acaba_en_silencio_y_no_pasa_del_volumen()
    {
        byte[] tone = new ToneOptions(1000, 1, 0.5).Render();
        Assert.Equal(192_000, tone.Length);
        Assert.Equal(0, BitConverter.ToInt32(tone, 0));
        Assert.Equal(0, BitConverter.ToInt32(tone, tone.Length - 4));
        Assert.InRange(WindowsAudio.PeakOf(tone), 0.49f, 0.5f);
    }

    [Fact]
    public void Un_micrófono_sin_permiso_se_explica()
    {
        CoreAudioException denied = new(unchecked((int)0x80070005));
        UnauthorizedAccessException explained = Assert.IsType<UnauthorizedAccessException>(WindowsAudio.Explain(denied));
        Assert.Contains(Localized.Of("Micrófono", "Microphone"), explained.Message, StringComparison.Ordinal);
        Assert.Same(denied, explained.InnerException);
    }

    [Theory]
    [InlineData(0x88890004, "desconectado")]
    [InlineData(0x80070490, "desconectado")]
    [InlineData(0x88890010, "parado")]
    public void Un_dispositivo_que_desaparece_se_explica(uint code, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es");
        Assert.Contains(expected, WindowsAudio.Explain(new CoreAudioException(unchecked((int)code)))?.Message, StringComparison.Ordinal);
        Assert.Null(WindowsAudio.Explain(new CoreAudioException(unchecked((int)0x8000FFFF))));
    }

    [Theory]
    [InlineData("es", "No existe la carpeta")]
    [InlineData("en", "does not exist")]
    public void Grabar_en_una_carpeta_que_no_existe_se_explica(string language, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        Exception error = Assert.Throws<DirectoryNotFoundException>(() => WindowsAudio.Create(Path.Combine(_folder.FullName, "no", "a.wav")));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.Contains(_folder.FullName, error.Message, StringComparison.Ordinal);
    }
}
