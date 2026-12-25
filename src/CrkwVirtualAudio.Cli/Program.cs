using System.Globalization;
using System.Text;
using CrkwVirtualAudio;
using CrkwVirtualAudio.Cli;

Console.OutputEncoding = Encoding.UTF8;
if (CommandTree.ReadLanguage(args) is { } language)
{
    // También los números: si no, un texto en inglés llevaría comas decimales.
    CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = new CultureInfo(language);
    CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(language);
}

return await new CommandTree(new VirtualAudio(), Console.Out, Console.Error).RunAsync(args).ConfigureAwait(false);
