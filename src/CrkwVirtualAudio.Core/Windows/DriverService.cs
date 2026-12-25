using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CrkwVirtualAudio.Windows;

/// <summary>Servicio del controlador.</summary>
internal static partial class DriverService
{
    private const uint Connect = 1;
    private const uint Delete = 0x10000;
    private const int DoesNotExist = 1060;
    private const int MarkedForDelete = 1072;

    public static bool Exists()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{Product.ServiceName}");
        return key is not null;
    }

    public static void Remove()
    {
        nint manager = OpenSCManager(null, null, Connect);
        DeviceNodes.Require(manager != 0);
        try
        {
            RemoveFrom(manager);
        }
        finally
        {
            _ = CloseServiceHandle(manager);
        }
    }

    private static void RemoveFrom(nint manager)
    {
        nint service = OpenService(manager, Product.ServiceName, Delete);
        if (service == 0 && Marshal.GetLastPInvokeError() == DoesNotExist)
        {
            return;
        }

        DeviceNodes.Require(service != 0);
        bool deleted = DeleteService(service) || Marshal.GetLastPInvokeError() == MarkedForDelete;
        int error = Marshal.GetLastPInvokeError();
        _ = CloseServiceHandle(service);
        Marshal.SetLastPInvokeError(error);
        DeviceNodes.Require(deleted);
    }

    [LibraryImport("advapi32.dll", EntryPoint = "OpenSCManagerW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenSCManager(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", EntryPoint = "OpenServiceW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenService(nint manager, string name, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteService(nint service);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseServiceHandle(nint handle);
}
