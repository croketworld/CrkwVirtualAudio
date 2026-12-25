using System.Runtime.InteropServices;
using CrkwVirtualAudio.Installation;
using Microsoft.Win32;

namespace CrkwVirtualAudio.Windows;

/// <summary>Consulta Windows. Aquí no hay nada que escriba.</summary>
internal static partial class WindowsState
{
    private const int CodeIntegrityInformation = 103;
    private const uint TestSigning = 0x2;
    private const uint MemoryIntegrity = 0x400;
    private static readonly string[] Hypervisors = ["Virtual Machine", "VMware", "VirtualBox", "KVM", "QEMU", "Parallels", "Virtual Platform"];

    public static SystemState Read()
    {
        uint integrity = ReadCodeIntegrity();
        return new(
            Environment.IsPrivilegedProcess,
            RuntimeInformation.OSArchitecture,
            Environment.OSVersion.Version.Build,
            (integrity & TestSigning) != 0,
            ReadMachineValue(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled") is 1,
            (integrity & MemoryIntegrity) != 0,
            IsHypervisor($"{ReadMachineValue(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer")} {ReadMachineValue(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName")}"),
            KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")
                || KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"));
    }

    /// <summary>Si el fabricante y el modelo son de una máquina virtual.</summary>
    public static bool IsHypervisor(string model) => Hypervisors.Any(name => model.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static unsafe uint ReadCodeIntegrity()
    {
        // Longitud y opciones, 4 bytes cada una.
        uint* information = stackalloc uint[] { 8, 0 };
        int status = NtQuerySystemInformation(CodeIntegrityInformation, information, 8, out _);
        Marshal.ThrowExceptionForHR(status < 0 ? HResultFromNt(status) : 0);
        return information[1];
    }

    private static int HResultFromNt(int status) => status | 0x10000000;

    private static object? ReadMachineValue(string path, string name)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
        return key?.GetValue(name);
    }

    private static bool KeyExists(string path)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
        return key is not null;
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial int NtQuerySystemInformation(int information, void* buffer, int size, out int required);
}
