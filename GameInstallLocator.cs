using Microsoft.Win32;

namespace VanaportalPatcher;

internal static class GameInstallLocator
{
    public static (string Path, GameRegion Region)? FindFromRegistry()
    {
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var candidate in new[] { GameRegion.UnitedStates, GameRegion.Europe, GameRegion.Japan })
        {
            var subkey = candidate switch
            {
                GameRegion.Japan => @"SOFTWARE\PlayOnline\InstallFolder",
                GameRegion.UnitedStates => @"SOFTWARE\PlayOnlineUS\InstallFolder",
                GameRegion.Europe => @"SOFTWARE\PlayOnlineEU\InstallFolder",
                _ => ""
            };
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var key = root.OpenSubKey(subkey);
                    var path = key?.GetValue("0001") as string ?? key?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(Path.Combine(path, "USER")) && Directory.Exists(Path.Combine(path, "ROM"))) return (Path.GetFullPath(path), candidate);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
            }
        }
        return null;
    }
}
