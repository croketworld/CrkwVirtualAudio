using System.Text.Json;

namespace CrkwVirtualAudio.App;

/// <summary>Lo que elige el usuario.</summary>
/// <param name="Language">«es», «en» o <c>null</c> para el de Windows.</param>
/// <param name="Theme">«Default», «Light» o «Dark».</param>
internal sealed record Preferences(string? Language = null, string Theme = "Default")
{
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrkwVirtualAudio", "preferences.json");

    public static Preferences Load()
    {
        if (!File.Exists(FilePath))
        {
            return new();
        }

        try
        {
            return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
    }
}
