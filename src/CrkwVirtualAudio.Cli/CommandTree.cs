using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Cli;

/// <summary>Órdenes de la consola. Cada una tiene nombre en español y en inglés.</summary>
internal sealed class CommandTree(VirtualAudio virtualAudio, TextWriter output, TextWriter errors)
{
    private const string LanguageOption = "--idioma";
    private const string LanguageAlias = "--language";

    private readonly Report _report = new(output);
    private readonly Option<bool> _json = new("--json") { Description = Localized.Of("Escribe el resultado en JSON", "Write the result as JSON"), Recursive = true };
    private readonly Option<bool> _simulate = new("--simular", "--dry-run") { Description = Localized.Of("Enseña lo que haría, sin cambiar nada", "Show what would be done without changing anything") };
    private readonly Option<string?> _device = new("--dispositivo", "--device") { Description = Localized.Of("Nombre o identificador. Si no se indica, el de CrkwVirtualAudio", "Name or identifier. CrkwVirtualAudio's own if omitted") };
    private readonly Option<bool> _microphone = new("--microfono", "--microphone") { Description = Localized.Of("Usa el micrófono en vez del altavoz", "Use the microphone instead of the speaker") };

    /// <summary>Idioma pedido, antes de crear los textos.</summary>
    public static string? ReadLanguage(string[] args)
    {
        int index = Array.FindIndex(args, arg => arg is LanguageOption or LanguageAlias);
        return index >= 0 && index + 1 < args.Length && args[index + 1] is "es" or "en" ? args[index + 1] : null;
    }

    public async Task<int> RunAsync(string[] args)
    {
        ParseResult parsed = Build().Parse(args);
        if (parsed.Errors.Count > 0)
        {
            foreach (ParseError error in parsed.Errors)
            {
                await errors.WriteLineAsync(error.Message).ConfigureAwait(false);
            }

            await errors.WriteLineAsync(Localized.Of("Para ver las órdenes y sus opciones: crkwaudio --help", "To see the commands and their options: crkwaudio --help")).ConfigureAwait(false);
            return ExitCode.Usage;
        }

        try
        {
            return await parsed.InvokeAsync(new InvocationConfiguration { Output = output, Error = errors, EnableDefaultExceptionHandler = false }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ExitCode.Error;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            await errors.WriteLineAsync(error.Message).ConfigureAwait(false);
            return ExitCode.Error;
        }
    }

    private RootCommand Build()
    {
        Option<string> language = new(LanguageOption, LanguageAlias) { Description = Localized.Of("Idioma de los textos: es o en", "Language of the messages: es or en"), Recursive = true };
        language.AcceptOnlyFromAmong("es", "en");
        return new RootCommand(Localized.Of("Instala, quita y prueba el cable de audio virtual CrkwVirtualAudio.", "Installs, removes and tests the CrkwVirtualAudio virtual audio cable."))
        {
            _json, language, StatusCommand(), InstallCommand(), UninstallCommand(), DevicesCommand(), ToneCommand(), MeterCommand(), RecordCommand(),
        };
    }

    private Command StatusCommand()
    {
        Command command = Create("estado", "status", "Enseña el estado de Windows y del dispositivo", "Show the state of Windows and of the device");
        command.SetAction(parsed => _report.Write(virtualAudio.ReadStatus(), parsed.GetValue(_json)));
        return command;
    }

    private Command InstallCommand()
    {
        Option<string> package = new("--paquete", "--package") { Description = Localized.Of("Carpeta del controlador", "Folder of the driver"), DefaultValueFactory = _ => VirtualAudio.DefaultPackageFolder };
        Option<bool> accept = new("--aceptar-controlador-de-prueba", "--accept-test-driver") { Description = Localized.Of("Permite instalar un controlador con firma de prueba en un equipo real", "Allow a test-signed driver on a real computer") };
        Command command = Create("instalar", "install", "Instala el controlador. Si algo falla, deshace todo", "Install the driver. If anything fails, undo everything");
        command.Add(package);
        command.Add(_simulate);
        command.Add(accept);
        command.SetAction(parsed => RunWithoutInterruption(() => _report.Write(
            virtualAudio.Install(new(parsed.GetValue(package)!, parsed.GetValue(_simulate), parsed.GetValue(accept))),
            parsed.GetValue(_json))));
        return command;
    }

    private Command UninstallCommand()
    {
        Command command = Create("desinstalar", "uninstall", "Quita el controlador y comprueba que no quedan restos", "Remove the driver and check that nothing is left");
        command.Add(_simulate);
        command.SetAction(parsed => RunWithoutInterruption(() => _report.Write(virtualAudio.Uninstall(parsed.GetValue(_simulate)), parsed.GetValue(_json))));
        return command;
    }

    private Command DevicesCommand()
    {
        Command command = Create("dispositivos", "devices", "Lista los altavoces y micrófonos activos", "List the active speakers and microphones");
        command.SetAction(parsed => _report.Write(virtualAudio.Audio.List(), parsed.GetValue(_json)));
        return command;
    }

    private Command ToneCommand()
    {
        Option<double> frequency = Number("--frecuencia", "--frequency", Localized.Of("Hercios", "Hertz"), 440, 20, 20_000);
        Option<double> seconds = Seconds(2, 60);
        Option<double> volume = Number("--volumen", "--volume", Localized.Of("Volumen", "Volume"), 0.1, 0, ToneOptions.MaximumVolume);
        Command command = Create("tono", "tone", "Reproduce un tono de prueba", "Play a test tone");
        command.Add(_device);
        command.Add(frequency);
        command.Add(seconds);
        command.Add(volume);
        command.SetAction(async (parsed, cancellationToken) =>
        {
            if (Find(parsed, EndpointKind.Output) is not { } endpoint)
            {
                return ExitCode.NoDevice;
            }

            ToneOptions tone = new(parsed.GetValue(frequency), parsed.GetValue(seconds), parsed.GetValue(volume));
            await virtualAudio.Audio.PlayToneAsync(endpoint.Id, tone, cancellationToken).ConfigureAwait(false);
            return _report.Write(new ToneReport(endpoint.Name, tone.Frequency, tone.Seconds, tone.Volume), parsed.GetValue(_json));
        });
        return command;
    }

    private Command MeterCommand()
    {
        Option<double> seconds = Seconds(3);
        Command command = Create("medir", "meter", "Mide el volumen que pasa por un dispositivo", "Measure the level going through a device");
        command.Add(_device);
        command.Add(_microphone);
        command.Add(seconds);
        command.SetAction(async (parsed, cancellationToken) =>
        {
            if (Find(parsed, KindFrom(parsed)) is not { } endpoint)
            {
                return ExitCode.NoDevice;
            }

            float peak = await virtualAudio.Audio.MeasureAsync(endpoint.Id, TimeSpan.FromSeconds(parsed.GetValue(seconds)), cancellationToken).ConfigureAwait(false);
            return _report.Write(new MeterReport(endpoint.Name, peak), parsed.GetValue(_json));
        });
        return command;
    }

    private Command RecordCommand()
    {
        Argument<string> file = new("archivo") { Description = Localized.Of("Archivo WAV que se crea. No sobrescribe", "WAV file to create. Never overwrites") };
        Option<double> seconds = Seconds(5);
        Command command = Create("grabar", "record", "Graba lo que suena por un altavoz, o lo que entra por un micrófono", "Record what a speaker is playing, or what a microphone hears");
        command.Add(file);
        command.Add(_device);
        command.Add(_microphone);
        command.Add(seconds);
        command.SetAction(async (parsed, cancellationToken) =>
        {
            string path = Path.GetFullPath(parsed.GetValue(file)!);
            if (File.Exists(path))
            {
                await errors.WriteLineAsync(Localized.Of($"Ya existe «{path}».", $"'{path}' already exists.").AsMemory(), cancellationToken).ConfigureAwait(false);
                return ExitCode.Usage;
            }

            if (Find(parsed, KindFrom(parsed)) is not { } endpoint)
            {
                return ExitCode.NoDevice;
            }

            RecordingResult result = await virtualAudio.Audio.RecordAsync(endpoint.Id, path, TimeSpan.FromSeconds(parsed.GetValue(seconds)), cancellationToken).ConfigureAwait(false);
            return _report.Write(result, parsed.GetValue(_json));
        });
        return command;
    }

    private static Command Create(string spanish, string english, string descriptionSpanish, string descriptionEnglish)
    {
        Command command = new(spanish, Localized.Of(descriptionSpanish, descriptionEnglish));
        command.Aliases.Add(english);
        return command;
    }

    private static Option<double> Seconds(double value, double maximum = 3600) =>
        Number("--segundos", "--seconds", Localized.Of("Duración en segundos", "Length in seconds"), value, 0.1, maximum);

    // Vale el punto y la coma en cualquier idioma. Con las reglas de Windows en español, 0.25 se leería como 25.
    private static Option<double> Number(string name, string alias, string description, double value, double minimum, double maximum)
    {
        string range = Localized.Of(FormattableString.Invariant($"de {minimum} a {maximum}"), FormattableString.Invariant($"from {minimum} to {maximum}"));
        return new(name, alias)
        {
            Description = $"{description}, {range}",
            DefaultValueFactory = _ => value,
            CustomParser = result =>
            {
                if (double.TryParse(result.Tokens[0].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    && number >= minimum && number <= maximum)
                {
                    return number;
                }

                result.AddError(Localized.Of($"{name} va {range}.", $"{alias} goes {range}."));
                return value;
            },
        };
    }

    private EndpointKind KindFrom(ParseResult parsed) => parsed.GetValue(_microphone) ? EndpointKind.Input : EndpointKind.Output;

    private AudioEndpoint? Find(ParseResult parsed, EndpointKind kind)
    {
        string? name = parsed.GetValue(_device);
        AudioEndpoint? endpoint = virtualAudio.FindEndpoint(name, kind);
        if (endpoint is null)
        {
            errors.WriteLine(name is null
                ? Localized.Of("CrkwVirtualAudio no está instalado. Indica otro con --dispositivo.", "CrkwVirtualAudio is not installed. Choose another one with --device.")
                : Localized.Of($"No hay ningún dispositivo, o hay varios, que se llame «{name}».", $"There is no device, or more than one, called '{name}'."));
            errors.WriteLine(Localized.Of("Para ver los que hay: crkwaudio dispositivos", "To see them all: crkwaudio devices"));
        }

        return endpoint;
    }

    // Con Ctrl+C a media instalación quedarían restos: se termina antes.
    private static int RunWithoutInterruption(Func<int> action)
    {
        static void Ignore(object? sender, ConsoleCancelEventArgs e) => e.Cancel = true;
        Console.CancelKeyPress += Ignore;
        try
        {
            return action();
        }
        finally
        {
            Console.CancelKeyPress -= Ignore;
        }
    }
}
