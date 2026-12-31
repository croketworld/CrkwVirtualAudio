using System.Text.Json;

namespace CrkwVirtualAudio.App;

/// <summary>Lo que elige el usuario.</summary>
/// <param name="Language">«es», «en» o <c>null</c> para el de Windows.</param>
/// <param name="Theme">«Default», «Light» o «Dark».</param>
internal sealed record Preferences(string? Language = null, string Theme = "Default")
{
    private static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrkwVirtualAudio", "preferences.json");

    /// <summary>Lee lo guardado. Lo que no valga, como un idioma que no existe, se ignora.</summary>
    public static Preferences Load(string? path = null)
    {
        path ??= DefaultPath;
        if (!File.Exists(path))
        {
            return new();
        }

        try
        {
            Preferences saved = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new();
            return new(saved.Language is "es" or "en" ? saved.Language : null, saved.Theme is "Light" or "Dark" ? saved.Theme : "Default");
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    /// <summary>Guarda. Si no se puede, la elección vale igual hasta cerrar la aplicación.</summary>
    /// <returns>El problema, o <c>null</c>.</returns>
    public string? Save(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }
}
