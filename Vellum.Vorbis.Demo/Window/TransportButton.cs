// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>The pictures on the transport buttons.</summary>
internal enum Symbol
{
    ToStart,
    Back,
    Play,
    Pause,
    Stop,
    Forward,
    ToEnd,
    Loop,
}

/// <summary>A flat, round transport button that draws its own symbol.</summary>
internal sealed class TransportButton : Button
{
    private readonly bool isMain;
    private bool hovered;
    private bool pressed;

    /// <param name="symbol">The picture on it.</param>
    /// <param name="isMain">Filled with the accent color and larger: the play button.</param>
    public TransportButton(Symbol symbol, bool isMain = false)
    {
        this.isMain = isMain;
        Symbol = symbol;
        Size = isMain ? new Size(56, 56) : new Size(44, 44);
        Anchor = AnchorStyles.None;

        // In dark mode the standard style is painted by WinForms itself, past OnPaint.
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(4);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Symbol Symbol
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

    /// <summary>Whether what the button turns on is on: it is then filled.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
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

    protected override void OnMouseEnter(EventArgs e)
    {
        hovered = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hovered = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = e.Button == MouseButtons.Left;
        base.OnMouseDown(e);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        pressed = false;
        base.OnMouseUp(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Window);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var circle = new RectangleF(1, 1, Width - 3, Height - 3);
        var filled = isMain || (Checked && Enabled);
        var fill = filled ? (Enabled ? Theme.Accent : Theme.Faint) : hovered && Enabled ? Theme.Hover : Color.Empty;
        if (fill != Color.Empty)
        {
            using var brush = new SolidBrush(hovered && filled && Enabled ? ControlPaint.Light(fill, 0.2f) : fill);
            g.FillEllipse(brush, circle);
        }

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Text, Math.Max(1, Width / 28f));
            g.DrawEllipse(pen, circle);
        }

        // The symbols are drawn on a square of 24 by 24, in the middle of the button; a pressed button's is smaller.
        var scale = Width / (isMain ? 44f : 40f) * (pressed ? 0.9f : 1);
        g.TranslateTransform(Width / 2f, Height / 2f);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-12, -12);
        using var ink = new SolidBrush(filled ? (Enabled ? Theme.OnAccent : Theme.Window) : Enabled ? Theme.Text : Theme.Faint);
        Draw(g, ink);
    }

    private void Draw(Graphics g, Brush ink)
    {
        switch (Symbol)
        {
            case Symbol.ToStart:
                g.FillRectangle(ink, 5, 5, 2.5f, 14);
                Triangle(g, ink, 19, 8.5f);
                break;
            case Symbol.Back:
                Triangle(g, ink, 12, 3);
                Triangle(g, ink, 21, 12);
                break;
            case Symbol.Play:
                Triangle(g, ink, 7, 19);
                break;
            case Symbol.Pause:
                g.FillRectangle(ink, 6.5f, 5, 4, 14);
                g.FillRectangle(ink, 13.5f, 5, 4, 14);
                break;
            case Symbol.Stop:
                g.FillRectangle(ink, 6, 6, 12, 12);
                break;
            case Symbol.Forward:
                Triangle(g, ink, 3, 12);
                Triangle(g, ink, 12, 21);
                break;
            case Symbol.ToEnd:
                Triangle(g, ink, 5, 15.5f);
                g.FillRectangle(ink, 16.5f, 5, 2.5f, 14);
                break;
            case Symbol.Loop:
                // Two half rounds that chase each other.
                using (var pen = new Pen(ink, 2.2f))
                {
                    g.DrawArc(pen, 5, 5, 14, 14, 195, 130);
                    g.DrawArc(pen, 5, 5, 14, 14, 15, 130);
                }

                g.FillPolygon(ink, [new PointF(19.8f, 11), new PointF(14.8f, 9), new PointF(20.6f, 5.4f)]);
                g.FillPolygon(ink, [new PointF(4.2f, 13), new PointF(9.2f, 15), new PointF(3.4f, 18.6f)]);
                break;
        }
    }

    /// <summary>A triangle with its flat side at one place and its point at the other.</summary>
    private static void Triangle(Graphics g, Brush ink, float flat, float point) =>
        g.FillPolygon(ink, [new PointF(flat, 5), new PointF(point, 12), new PointF(flat, 19)]);
}
