using System.Globalization;

namespace CrkwVirtualAudio;

/// <summary>Textos en español y en inglés, según el idioma de la interfaz.</summary>
public static class Localized
{
    /// <summary>Si la interfaz está en español.</summary>
    public static bool IsSpanish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";

    /// <summary>Devuelve el texto del idioma activo.</summary>
    public static string Of(string spanish, string english) => IsSpanish ? spanish : english;
}
