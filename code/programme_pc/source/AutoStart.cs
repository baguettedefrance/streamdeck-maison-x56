using Microsoft.Win32;

namespace StreamdeckMaison;

/// <summary>Lancement au démarrage via HKCU\...\Run (pas besoin d'être administrateur).</summary>
public static class AutoStart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "StreamdeckMaison";
    static string Cmd => $"\"{Environment.ProcessPath}\" --demarrage";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue(Name) != null;
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (on) k.SetValue(Name, Cmd);
            else k.DeleteValue(Name, false);
        }
        catch { }
    }

    /// <summary>Si l'exe a été déplacé, on corrige le chemin enregistré.</summary>
    public static void FixPath()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key, true);
            if (k?.GetValue(Name) is string v && v != Cmd) k.SetValue(Name, Cmd);
        }
        catch { }
    }
}
