using System.Text.RegularExpressions;
using static CrkwVirtualAudio.Windows.SetupApi;

namespace CrkwVirtualAudio.Windows;

/// <summary>Paquetes nuestros en el almacén de controladores.</summary>
internal static partial class StorePackages
{
    public static IReadOnlyList<string> Find(string infFolder) =>
        [.. Directory.EnumerateFiles(infFolder, "oem*.inf").Where(IsOurs).Select(path => Path.GetFileName(path))];

    public static string Add(string infPath)
    {
        char[] name = new char[260];
        DeviceNodes.Require(SetupCopyOEMInf(infPath, null, SourceIsPath, 0, name, name.Length, 0, 0));
        string stored = new(name, 0, Array.IndexOf(name, '\0'));
        return Path.GetFileName(stored);
    }

    public static void Remove(string package) => DeviceNodes.Require(SetupUninstallOEMInf(package, ForcePackageRemoval, 0));

    /// <summary>Exige las dos señas, catálogo e identificador, para no confundirlo con otro.</summary>
    public static bool IsOursText(string inf) => Catalog().IsMatch(inf) && Hardware().IsMatch(inf);

    private static bool IsOurs(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (FileNotFoundException)
        {
            return false;
        }

        return IsOursText(text);
    }

    [GeneratedRegex(@"^\s*CatalogFile\s*=\s*CrkwVirtualAudio\.cat\s*(;.*)?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex Catalog();

    [GeneratedRegex(@"^[^;\r\n]*,\s*ROOT\\CrkwVirtualAudio\s*(;.*)?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex Hardware();
}
