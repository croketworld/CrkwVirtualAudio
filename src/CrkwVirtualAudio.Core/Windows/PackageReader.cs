using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Windows;

/// <summary>Lee un paquete: archivos, versión y firma.</summary>
internal static partial class PackageReader
{
    public static DriverPackage Read(string folder)
    {
        string inf = Path.GetFullPath(Path.Combine(folder, Product.InfName));
        string? missing = new[] { Product.InfName, Product.CatalogName, Product.BinaryName }.FirstOrDefault(name => !File.Exists(Path.Combine(folder, name)));
        if (missing is not null)
        {
            return new(inf, null, PackageSignature.None, null, false, Localized.Of($"Falta {missing} en «{folder}».", $"{missing} is missing from '{folder}'."));
        }

        string text = File.ReadAllText(inf);
        Version? version = Version.TryParse(DriverVersion().Match(text).Groups[1].Value, out Version? parsed) ? parsed : null;
        string? problem = StorePackages.IsOursText(text) && version is not null ? null : Localized.Of("El INF no es el de CrkwVirtualAudio.", "The INF is not the CrkwVirtualAudio one.");
        string catalog = Path.Combine(folder, Product.CatalogName);
        using X509Certificate2? signer = ReadSigner(catalog);
        PackageSignature signature = signer is null ? PackageSignature.None : IsMicrosoftDriver(catalog) ? PackageSignature.Microsoft : PackageSignature.Test;
        return new(inf, version, signature, signer?.GetNameInfo(X509NameType.SimpleName, false), signer is not null && IsTrusted(signer), problem);
    }

    private static X509Certificate2? ReadSigner(string catalog)
    {
        SignedCms message = new();
        byte[] content = File.ReadAllBytes(catalog);
        try
        {
            message.Decode(content);
        }
        catch (CryptographicException)
        {
            return null;
        }

        return message.SignerInfos.Count == 0 ? null : message.SignerInfos[0].Certificate;
    }

    // Lo mismo que exige Windows para instalar sin preguntar: raíz y editor de confianza en el equipo.
    private static bool IsTrusted(X509Certificate2 signer)
    {
        using X509Store publishers = new(StoreName.TrustedPublisher, StoreLocation.LocalMachine);
        publishers.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        if (publishers.Certificates.Find(X509FindType.FindByThumbprint, signer.Thumbprint, validOnly: false).Count == 0)
        {
            return false;
        }

        using X509Chain chain = new(useMachineContext: true);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain.Build(signer);
    }

    private static unsafe bool IsMicrosoftDriver(string catalog)
    {
        fixed (char* path = catalog)
        {
            TrustFile file = new() { Size = sizeof(TrustFile), Path = path };
            TrustData data = new() { Size = sizeof(TrustData), NoInterface = 2, FileChoice = 1, File = &file, NoNetwork = 0x1000 };
            Guid action = new("F750E6C3-38EE-11d1-85E5-00C04FC295EE");
            return WinVerifyTrust(-1, action, &data) == 0;
        }
    }

    [GeneratedRegex(@"^\s*DriverVer\s*=\s*[\d/]+\s*,\s*([\d.]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DriverVersion();

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct TrustFile
    {
        public int Size;
        public char* Path;
        public nint Handle;
        public Guid* Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct TrustData
    {
        public int Size;
        public nint PolicyData;
        public nint SipData;
        public uint NoInterface;
        public uint Revocation;
        public uint FileChoice;
        public TrustFile* File;
        public uint StateAction;
        public nint State;
        public nint Url;
        public uint NoNetwork;
        public uint Context;
        public nint SignatureSettings;
    }

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial int WinVerifyTrust(nint window, in Guid action, TrustData* data);
}
