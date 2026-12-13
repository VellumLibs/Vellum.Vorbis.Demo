// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.ComponentModel;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>
/// The progress bar, drawn as the file's waveform with its loop regions behind it. Pressing and dragging on it shows a
/// place; letting go chooses it.
/// </summary>
internal sealed class PlaybackBar : Control
{
    private readonly BarDrag drag = new();
    public PlaybackBar()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        SetStyle(ControlStyles.Selectable, false);
        AccessibleRole = AccessibleRole.ProgressBar;
        AccessibleName = "Position";
    }

    /// <summary>A place on the bar was chosen, from 0 to 1.</summary>
    public event Action<double>? Chosen;

    /// <summary>The place under the mouse has changed, or is no longer held.</summary>
    public event Action? Dragged;

    /// <summary>How much has been played, from 0 to 1.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Played
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Invalidate();
            }
        }
    }

    /// <summary>The picture of the file, or null while there is none. Invalidate the bar as it fills.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Waveform? Waveform
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    }

    /// <summary>The loop regions, their ends from 0 to 1.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<(double Start, double End)> Loops
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = [];

    /// <summary>Whether a loop is being repeated, which marks the regions' edges.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Looping
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Invalidate();
            }
        }
    }

    /// <summary>The place under the mouse while the button is held, otherwise null.</summary>
    public double? Held => drag.Place;

    /// <summary>Ends a drag without choosing; false if there was none.</summary>
    public bool CancelDrag()
    {
        if (!drag.Cancel())
        {
            return false;
        }

        Follow();
        return true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            drag.Press(e.X, Width);
            Follow();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Held is not null)
        {
            drag.Move(e.X, Width);
            Follow();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && drag.Release() is { } place)
        {
            Chosen?.Invoke(place);
            Follow();
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        // Something else took the mouse, such as a message or another window.
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            CancelDrag();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Window);
        var middle = Height / 2;
        if (!Enabled)
        {
            using var idle = new SolidBrush(Theme.Faint);
            g.FillRectangle(idle, 0, middle, Width, 1);
            return;
        }

        DrawLoops(g);
        var x = (int)Math.Round((Held ?? Played) * (Width - 1));
        using var played = new SolidBrush(Theme.Accent);
        using var unplayed = new SolidBrush(Theme.Unplayed);
        for (var column = 0; column < Width; column++)
        {
            // A column not read yet is a flat line, as silence is.
            var height = Math.Max(1, (int)((Waveform?.Peak(column, Width) ?? 0) * (Height - 2)));
            g.FillRectangle(column <= x ? played : unplayed, column, middle - (height / 2), 1, height);
        }

        using var head = new SolidBrush(Theme.Text);
        g.FillRectangle(head, Math.Clamp(x - 1, 0, Math.Max(0, Width - 2)), 0, 2, Height);
    }

    private void DrawLoops(Graphics g)
    {
        using var region = new SolidBrush(Theme.Loop);
        using var edge = new SolidBrush(Theme.Accent);
        foreach (var (start, end) in Loops)
        {
            // A loop of a few frames is still seen.
            var left = (int)(start * (Width - 1));
            var width = Math.Max(2, (int)Math.Ceiling((end - start) * (Width - 1)));
            g.FillRectangle(region, left, 0, width, Height);
            if (Looping)
            {
                g.FillRectangle(edge, left, 0, width, 3);
                g.FillRectangle(edge, left, Height - 3, width, 3);
            }
        }
    }

    private void Follow()
    {
        Invalidate();
        Dragged?.Invoke();
    }
}
