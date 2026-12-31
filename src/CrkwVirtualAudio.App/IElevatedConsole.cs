namespace CrkwVirtualAudio.App;

/// <summary>Ejecuta la consola con permisos de administrador.</summary>
internal interface IElevatedConsole
{
    /// <summary>Devuelve el código de salida, o <c>null</c> si el usuario no da permiso.</summary>
    Task<int?> RunAsync(params string[] arguments);
}
