// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Window;

/// <summary>
/// A press, drag and release on the progress bar, without the control: places are shares of the bar, 0 to 1. Only the
/// release moves the sound.
/// </summary>
internal sealed class BarDrag
{
    /// <summary>The place under the mouse while the button is held, otherwise null.</summary>
    public double? Place { get; private set; }

    /// <summary>Presses, or moves with the button held, at a distance from the bar's left end.</summary>
    public void Press(int x, int width) => Place = Math.Clamp((double)x / Math.Max(1, width - 1), 0, 1);

    /// <summary>Follows the mouse, if the button was pressed on the bar.</summary>
    public void Move(int x, int width)
    {
        if (Place is not null)
        {
            Press(x, width);
        }
    }

    /// <summary>Lets go: gives the place chosen, or null if nothing was held.</summary>
    public double? Release()
    {
        var chosen = Place;
        Place = null;
        return chosen;
    }

    /// <summary>Lets go without choosing; false if nothing was held.</summary>
    public bool Cancel() => Release() is not null;
}
