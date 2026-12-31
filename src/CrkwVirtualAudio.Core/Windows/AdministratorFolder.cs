using System.Security.AccessControl;
using System.Security.Principal;

namespace CrkwVirtualAudio.Windows;

/// <summary>Carpeta del registro: solo la escriben los administradores.</summary>
internal static class AdministratorFolder
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    /// <summary>La crea, o comprueba que la que hay no la haya preparado otro usuario.</summary>
    public static string Ensure(string path)
    {
        DirectoryInfo folder = new(path);
        if (!folder.Exists)
        {
            folder.Create(Security());
            folder.Refresh();
        }

        IdentityReference? owner = folder.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
        bool safe = !folder.Attributes.HasFlag(FileAttributes.ReparsePoint) && (Administrators.Equals(owner) || LocalSystem.Equals(owner));
        return safe ? path : throw new UnauthorizedAccessException(Localized.Of($"La carpeta «{path}» no es de los administradores. Bórrala y vuelve a intentarlo.", $"The folder '{path}' does not belong to the administrators. Delete it and try again."));
    }

    private static DirectorySecurity Security()
    {
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        DirectorySecurity security = new();
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new(Administrators, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new(LocalSystem, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
        return security;
    }
}
