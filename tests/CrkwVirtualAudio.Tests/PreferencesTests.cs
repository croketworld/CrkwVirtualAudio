using CrkwVirtualAudio.App;

namespace CrkwVirtualAudio.Tests;

public sealed class PreferencesTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("crkwva-");

    private string FilePath => Path.Combine(_folder.FullName, "carpeta", "preferences.json");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Se_guardan_y_se_recuperan()
    {
        Assert.Equal(new Preferences(), Preferences.Load(FilePath));
        Preferences chosen = new("en", "Dark");
        Assert.Null(chosen.Save(FilePath));
        Assert.Equal(chosen, Preferences.Load(FilePath));
    }

    [Theory]
    [InlineData("{ a medias")]
    [InlineData("null")]
    [InlineData("""{"Language":"xx","Theme":"7"}""")]
    public void Lo_que_no_vale_se_ignora(string content)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        Assert.Equal(new Preferences(), Preferences.Load(FilePath));
    }

    [Fact]
    public void Si_no_se_pueden_guardar_lo_dice()
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "carpeta"), "un archivo donde iría la carpeta");
        Assert.NotNull(new Preferences().Save(FilePath));
    }
}
