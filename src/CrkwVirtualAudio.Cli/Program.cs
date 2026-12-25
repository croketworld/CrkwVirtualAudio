using System.Globalization;
using System.Text;
using CrkwVirtualAudio;
using CrkwVirtualAudio.Cli;

Console.OutputEncoding = Encoding.UTF8;
if (CommandTree.ReadLanguage(args) is { } language)
{
    CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(language);
}

return await new CommandTree(new VirtualAudio(), Console.Out, Console.Error).RunAsync(args).ConfigureAwait(false);
