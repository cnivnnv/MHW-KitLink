using System.Runtime.Versioning;
namespace KitLink;

[SupportedOSPlatform("windows")]
internal static class Paths
{
    public static string SavePath()=>SteamFolders.CurrentSave();
    public static string BackupFolder=>Path.Combine(History.Folder,"Backups");
}
