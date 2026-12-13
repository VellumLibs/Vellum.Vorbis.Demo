// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Window;

/// <summary>
/// The colors of what the window draws itself, for the light or dark mode WinForms took from Windows at the start.
/// Everything else keeps the system colors, which follow the same mode.
/// </summary>
internal static class Theme
{
    /// <summary>The one color that stands out: what is played, and the play button.</summary>
    public static Color Accent { get; } = Pick(light: Color.FromArgb(0x6B, 0x4E, 0xE6), dark: Color.FromArgb(0x9D, 0x86, 0xFF));

    /// <summary>Drawn on top of <see cref="Accent"/>.</summary>
    public static Color OnAccent { get; } = Pick(light: Color.White, dark: Color.FromArgb(0x1B, 0x14, 0x33));

    public static Color Window { get; } = Pick(light: Color.FromArgb(0xFA, 0xFA, 0xFC), dark: Color.FromArgb(0x20, 0x20, 0x24));

    public static Color Text { get; } = Pick(light: Color.FromArgb(0x22, 0x22, 0x28), dark: Color.FromArgb(0xEC, 0xEC, 0xF0));

    /// <summary>Less important text.</summary>
    public static Color Muted { get; } = Pick(light: Color.FromArgb(0x63, 0x63, 0x6E), dark: Color.FromArgb(0xA6, 0xA6, 0xB2));

    /// <summary>What has not been played yet, and buttons that do nothing now.</summary>
    public static Color Faint { get; } = Pick(light: Color.FromArgb(0xD3, 0xD3, 0xDC), dark: Color.FromArgb(0x47, 0x47, 0x50));

    /// <summary>The part of the waveform not played yet.</summary>
    public static Color Unplayed { get; } = Pick(light: Color.FromArgb(0xAD, 0xAD, 0xBA), dark: Color.FromArgb(0x70, 0x70, 0x7C));

    /// <summary>Behind the waveform, where a loop is.</summary>
    public static Color Loop { get; } = Pick(light: Color.FromArgb(0xE4, 0xDF, 0xFA), dark: Color.FromArgb(0x36, 0x30, 0x52));

    /// <summary>Behind a button under the mouse.</summary>
    public static Color Hover { get; } = Pick(light: Color.FromArgb(0xEA, 0xE8, 0xF4), dark: Color.FromArgb(0x33, 0x32, 0x3C));

    /// <summary>What went wrong.</summary>
    public static Color Problem { get; } = Pick(light: Color.FromArgb(0xB3, 0x26, 0x1E), dark: Color.FromArgb(0xFF, 0x9A, 0x8F));

    private static Color Pick(Color light, Color dark) => Application.IsDarkModeEnabled ? dark : light;
}
