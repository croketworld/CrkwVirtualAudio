using CrkwVirtualAudio.Audio;

namespace CrkwVirtualAudio.App;

/// <summary>Altavoz o micrófono de la lista. Su texto es el que se ve y el que lee un lector de pantalla.</summary>
/// <param name="Endpoint">Extremo.</param>
internal sealed record DeviceChoice(AudioEndpoint Endpoint)
{
    public bool IsOutput => Endpoint.Kind == EndpointKind.Output;

    public override string ToString() =>
        $"{(IsOutput ? Localized.Of("Altavoz", "Speaker") : Localized.Of("Micrófono", "Microphone"))}: {Endpoint.Name}{(Endpoint.IsDefault ? Localized.Of(" (predeterminado)", " (default)") : "")}";
}
