using System.ComponentModel;
using System.Diagnostics;

namespace CrkwVirtualAudio.App;

/// <summary>La consola que va al lado de la aplicación. Windows pregunta al usuario cada vez.</summary>
internal sealed class ElevatedConsole : IElevatedConsole
{
    private const int CancelledByUser = 1223;

    public async Task<int?> RunAsync(params string[] arguments)
    {
        ProcessStartInfo start = new(Path.Combine(AppContext.BaseDirectory, "crkwaudio.exe"), arguments)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (Win32Exception error) when (error.NativeErrorCode == CancelledByUser)
        {
            return null;
        }

        using (process)
        {
            await process!.WaitForExitAsync().ConfigureAwait(false);
            return process.ExitCode;
        }
    }
}
