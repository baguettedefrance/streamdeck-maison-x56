using System.Runtime.InteropServices;

namespace StreamdeckMaison;

/// <summary>Envoie un raccourci clavier écrit en texte, ex. "Ctrl+Shift+M", "Alt+F10", "Win+G".</summary>
public static class Hotkeys
{
    public static bool Send(string combo)
    {
        if (string.IsNullOrWhiteSpace(combo)) return false;
        var mods = new List<byte>();
        byte key = 0;
        foreach (var raw in combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string p = raw.ToLowerInvariant();
            switch (p)
            {
                case "ctrl": case "control": case "ctl": mods.Add(0x11); continue;
                case "shift": case "maj": mods.Add(0x10); continue;
                case "alt": mods.Add(0x12); continue;
                case "altgr": mods.Add(0x11); mods.Add(0x12); continue;
                case "win": case "windows": mods.Add(0x5B); continue;
            }
            if (key != 0) return false;
            key = KeyCode(p);
            if (key == 0) return false;
        }
        if (key == 0) return false;
        foreach (var m in mods) keybd_event(m, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, Extended(key) ? 1u : 0u, UIntPtr.Zero);
        keybd_event(key, 0, (Extended(key) ? 1u : 0u) | 2, UIntPtr.Zero);
        for (int i = mods.Count - 1; i >= 0; i--) keybd_event(mods[i], 0, 2, UIntPtr.Zero);
        return true;
    }

    static byte KeyCode(string p)
    {
        if (p.Length == 1)
        {
            char c = char.ToUpperInvariant(p[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return (byte)c;
            short vk = VkKeyScanW(p[0]);
            return vk == -1 ? (byte)0 : (byte)(vk & 0xFF);
        }
        if (p[0] == 'f' && int.TryParse(p[1..], out int f) && f is >= 1 and <= 24) return (byte)(0x70 + f - 1);
        return p switch
        {
            "espace" or "space" => 0x20,
            "entrée" or "entree" or "enter" => 0x0D,
            "tab" => 0x09,
            "echap" or "échap" or "esc" or "escape" => 0x1B,
            "suppr" or "del" or "delete" => 0x2E,
            "retour" or "backspace" => 0x08,
            "haut" or "up" => 0x26,
            "bas" or "down" => 0x28,
            "gauche" or "left" => 0x25,
            "droite" or "right" => 0x27,
            "début" or "debut" or "home" => 0x24,
            "fin" or "end" => 0x23,
            "pageup" => 0x21,
            "pagedown" => 0x22,
            "inser" or "insert" => 0x2D,
            "impr" or "printscreen" => 0x2C,
            _ => 0
        };
    }

    static bool Extended(byte k) => k is >= 0x21 and <= 0x2E;

    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern short VkKeyScanW(char ch);
}
