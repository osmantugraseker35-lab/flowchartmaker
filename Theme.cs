using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Akis {
// Light or dark interface. The system's setting until the person picks one; the pick is kept for the next start.
// Every dark colour is written here, next to the light one it replaces. Exported pictures and printing stay light.
static class ThemeColors {
    public static bool Dark { get; private set; }
    public static event Action Changed;
    static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "flowchartmakerots", "theme.txt");

    public static void Load(bool systemDark) {
        Dark = systemDark;
        try {
            if (!File.Exists(file)) return;
            string saved = File.ReadAllText(file).Trim();
            if (saved == "dark" || saved == "light") Dark = saved == "dark";
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Toggle() {
        Dark = !Dark;
        try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, Dark ? "dark" : "light"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Changed?.Invoke();
    }
    public static string ButtonText => Dark ? "Açık tema" : "Koyu tema";

    // Each dark value is used once, so a colour can also be turned back to its light one.
    static readonly (int light, int dark)[] backs = {
        (0xFFFFFF, 0x1B2728), // panels, dialogs, text fields
        (0xF9FAF8, 0x131E1F), // canvas
        (0xF8F9FF, 0x172223), // shape rail
        (0xEFF2FC, 0x2A3C3C), // light buttons
        (0xEAEEFA, 0x213031), // status line
        (0xD8E0F4, 0x3A5050), // borders
        (0xF6F8F6, 0x151F20), // run log
        (0xEBF7F4, 0x1F3732), // formula preview
        (0xF0F6F4, 0x203632), // preset preview
        (0xFFD6D6, 0x5A3232), // arrow eraser switched on
        (0xF0F0F0, 0x223233), // Windows control grey
    };
    static readonly (int light, int dark)[] fores = {
        (0x1D2837, 0xE7EEEC), // ink
        (0x000000, 0xE8E8E8), // system text
        (0x536271, 0xA0B2B2), // muted
        (0x126B63, 0x69D6BC), // accent
        (0xB22222, 0xFF8179), // errors
        (0xC63434, 0xFF8078),
        (0xBE7D00, 0xE8B23C), // favourite star
    };
    static readonly Dictionary<int, int> backDark = backs.ToDictionary(p => p.light, p => p.dark), backLight = backs.ToDictionary(p => p.dark, p => p.light);
    static readonly Dictionary<int, int> foreDark = fores.ToDictionary(p => p.light, p => p.dark), foreLight = fores.ToDictionary(p => p.dark, p => p.light);

    static Color Rgb(int v) => Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255);
    static Color Swap(Color c, Dictionary<int, int> map) => c.A == 255 && map.TryGetValue(c.ToArgb() & 0xFFFFFF, out int v) ? Rgb(v) : c;
    // The colour to show in the current theme. A colour that is already right for it comes back unchanged.
    public static Color Back(Color c) => Swap(c, Dark ? backDark : backLight);
    public static Color Fore(Color c) => Swap(c, Dark ? foreDark : foreLight);

    // The canvas. "dark" is false for a picture that leaves the screen.
    static Color Mix(Color a, Color b, float share) => Color.FromArgb(a.A,
        (int)(a.R + (b.R - a.R) * share), (int)(a.G + (b.G - a.G) * share), (int)(a.B + (b.B - a.B) * share));
    public static Color Fill(Color c, bool dark) => dark ? Mix(c, Rgb(0x1B2728), .78f) : c;
    public static Color Line(Color c, bool dark) => dark ? Mix(c, Color.White, .35f) : c;
    public static Color Ink(bool dark) => dark ? Rgb(0xE7EEEC) : Color.FromArgb(29, 40, 55);
    public static Color Wire(bool dark) => dark ? Rgb(0x96ACB2) : Color.FromArgb(83, 99, 110);
    public static Color Accent(bool dark) => dark ? Rgb(0x69D6BC) : Color.FromArgb(18, 107, 99);
    public static Color Running(bool dark) => dark ? Rgb(0x85EFD0) : Color.FromArgb(0, 122, 96);
    public static Color Grid => Dark ? Rgb(0x344444) : Color.FromArgb(212, 219, 217);
    public static Color Handle => Dark ? Rgb(0x1B2728) : Color.White;
}
}
