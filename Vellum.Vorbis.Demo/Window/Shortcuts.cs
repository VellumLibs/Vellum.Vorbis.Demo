// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Window;

/// <summary>What the buttons and keys of the window do.</summary>
internal enum Command
{
    Open,
    PlayOrPause,
    Stop,
    ToStart,
    Back,
    Forward,
    ToEnd,
    Loop,
    Export,
}

/// <summary>The window's keys.</summary>
internal static class Shortcuts
{
    /// <summary>The command for a key, or null. A held key repeats only the steps: the others act once per press.</summary>
    public static Command? For(Keys key, bool isRepeat) => key switch
    {
        Keys.Left => Command.Back,
        Keys.Right => Command.Forward,
        _ when isRepeat => null,
        Keys.Space => Command.PlayOrPause,
        Keys.S => Command.Stop,
        Keys.Home => Command.ToStart,
        Keys.End => Command.ToEnd,
        Keys.L => Command.Loop,
        Keys.Control | Keys.O => Command.Open,
        Keys.Control | Keys.E => Command.Export,
        _ => null,
    };
}
