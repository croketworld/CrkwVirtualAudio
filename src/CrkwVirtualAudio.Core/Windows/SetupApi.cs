using System.Runtime.InteropServices;

namespace CrkwVirtualAudio.Windows;

/// <summary>Funciones de Windows para dispositivos y controladores.</summary>
internal static unsafe partial class SetupApi
{
    public const int DeviceDescription = 0;
    public const int HardwareIds = 1;
    public const uint RegisterDevice = 0x19;
    public const uint GenerateId = 1;
    public const uint OnlyPresentOrNot = 0;
    public const uint ForcePackageRemoval = 1;
    public const uint SourceIsPath = 1;
    public const uint ForceDriver = 1;
    public const uint NonInteractive = 4;
    public const int InsufficientBuffer = 122;
    public const int NoMoreItems = 259;

    public static readonly Guid MediaClass = new("4d36e96c-e325-11ce-bfc1-08002be10318");

    [StructLayout(LayoutKind.Sequential)]
    public struct DeviceInfo
    {
        public int Size;
        public Guid Class;
        public uint DevInst;
        public nint Reserved;

        public static DeviceInfo Create() => new() { Size = sizeof(DeviceInfo) };
    }

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint SetupDiCreateDeviceInfoList(in Guid classGuid, nint window);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiCreateDeviceInfoW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiCreateDeviceInfo(nint set, string name, in Guid classGuid, string? description, nint window, uint flags, ref DeviceInfo device);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiSetDeviceRegistryPropertyW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiSetDeviceRegistryProperty(nint set, ref DeviceInfo device, int property, ReadOnlySpan<byte> value, int size);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiCallClassInstaller(uint function, nint set, ref DeviceInfo device);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint SetupDiGetClassDevs(in Guid classGuid, string? enumerator, nint window, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiEnumDeviceInfo(nint set, uint index, ref DeviceInfo device);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceRegistryPropertyW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiGetDeviceRegistryProperty(nint set, ref DeviceInfo device, int property, out uint type, Span<byte> buffer, int size, out int required);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInstanceIdW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiGetDeviceInstanceId(nint set, ref DeviceInfo device, Span<char> buffer, int size, out int required);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiDestroyDeviceInfoList(nint set);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupCopyOEMInfW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupCopyOEMInf(string source, string? location, uint locationType, uint style, Span<char> destination, int size, nint required, nint component);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupUninstallOEMInfW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupUninstallOEMInf(string name, uint flags, nint reserved);

    [LibraryImport("setupapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupSetNonInteractiveMode([MarshalAs(UnmanagedType.Bool)] bool nonInteractive);

    [LibraryImport("newdev.dll", EntryPoint = "UpdateDriverForPlugAndPlayDevicesW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UpdateDriverForPlugAndPlayDevices(nint window, string hardwareId, string infPath, uint flags, [MarshalAs(UnmanagedType.Bool)] out bool restart);

    [LibraryImport("newdev.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DiUninstallDevice(nint window, nint set, ref DeviceInfo device, uint flags, [MarshalAs(UnmanagedType.Bool)] out bool restart);

    [LibraryImport("cfgmgr32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int CM_Get_DevNode_Status(out uint status, out uint problem, uint device, uint flags);
}
