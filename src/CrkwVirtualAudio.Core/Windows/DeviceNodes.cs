using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using CrkwVirtualAudio.Installation;
using Microsoft.Win32;
using static CrkwVirtualAudio.Windows.SetupApi;

namespace CrkwVirtualAudio.Windows;

/// <summary>Dispositivos con nuestro identificador de hardware. Los demás ni se miran.</summary>
internal static class DeviceNodes
{
    private const int NotPresent = 13;
    private const int PhantomDevice = 45;

    public static IReadOnlyList<InstalledDevice> Find()
    {
        List<InstalledDevice> found = [];
        VisitOurs((_, device, id) => found.Add(new(id, ReadVersion(id), ReadProblem(device))));
        return found;
    }

    public static void Create()
    {
        nint set = Require(SetupDiCreateDeviceInfoList(MediaClass, 0));
        try
        {
            DeviceInfo device = DeviceInfo.Create();
            Require(SetupDiCreateDeviceInfo(set, "MEDIA", MediaClass, Product.DeviceName, 0, GenerateId, ref device));
            byte[] ids = Encoding.Unicode.GetBytes(Product.HardwareId + "\0\0");
            Require(SetupDiSetDeviceRegistryProperty(set, ref device, HardwareIds, ids, ids.Length));
            Require(SetupDiCallClassInstaller(RegisterDevice, set, ref device));
        }
        finally
        {
            _ = SetupDiDestroyDeviceInfoList(set);
        }
    }

    public static bool Remove(string instanceId)
    {
        bool restart = false;
        VisitOurs((set, device, id) =>
        {
            if (id.Equals(instanceId, StringComparison.OrdinalIgnoreCase))
            {
                Require(DiUninstallDevice(0, set, ref device, 0, out restart));
            }
        });
        return restart;
    }

    public static bool HasOurHardwareId(ReadOnlySpan<byte> value) =>
        MemoryMarshal.Cast<byte, char>(value).ToString().Split('\0').Contains(Product.HardwareId, StringComparer.OrdinalIgnoreCase);

    public static void Require(bool ok)
    {
        if (!ok)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    private static nint Require(nint handle)
    {
        Require(handle != -1);
        return handle;
    }

    private static void VisitOurs(Action<nint, DeviceInfo, string> action)
    {
        nint set = Require(SetupDiGetClassDevs(MediaClass, "ROOT", 0, OnlyPresentOrNot));
        try
        {
            DeviceInfo device = DeviceInfo.Create();
            for (uint index = 0; SetupDiEnumDeviceInfo(set, index, ref device); index++)
            {
                if (HasOurHardwareId(ReadHardwareIds(set, ref device)))
                {
                    action(set, device, ReadInstanceId(set, ref device));
                }
            }

            Require(Marshal.GetLastPInvokeError() == NoMoreItems);
        }
        finally
        {
            _ = SetupDiDestroyDeviceInfoList(set);
        }
    }

    private static byte[] ReadHardwareIds(nint set, ref DeviceInfo device)
    {
        byte[] buffer = new byte[4096];
        return SetupDiGetDeviceRegistryProperty(set, ref device, HardwareIds, out _, buffer, buffer.Length, out int size) ? buffer[..size] : [];
    }

    private static string ReadInstanceId(nint set, ref DeviceInfo device)
    {
        char[] buffer = new char[512];
        Require(SetupDiGetDeviceInstanceId(set, ref device, buffer, buffer.Length, out int size));
        return new string(buffer, 0, size - 1);
    }

    private static int ReadProblem(DeviceInfo device)
    {
        int result = CM_Get_DevNode_Status(out _, out uint problem, device.DevInst, 0);
        return result == NotPresent ? PhantomDevice : (int)problem;
    }

    private static Version? ReadVersion(string instanceId)
    {
        using RegistryKey? node = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{instanceId}");
        if (node?.GetValue("Driver") is not string driver)
        {
            return null;
        }

        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Class\{driver}");
        return Version.TryParse(key?.GetValue("DriverVersion") as string, out Version? version) ? version : null;
    }
}
