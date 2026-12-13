// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>A file's comments, a name and a value on each row.</summary>
internal sealed class TagList : ListBox
{
    // Drawn here rather than by a two-column list, which puts lines between its columns in dark mode.
    private const TextFormatFlags Flags =
        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    private readonly ToolTip tip = new();
    private int tipRow = -1;

    public TagList()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        AccessibleName = "Tags";
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    /// <summary>Shows these comments, or nothing.</summary>
    public void Show(FileTags? tags)
    {
        BeginUpdate();
        Items.Clear();
        foreach (var (name, value) in tags is null ? [] : Texts.TagRows(tags))
        {
            Items.Add(new Row(name, value));
        }

        EndUpdate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ItemHeight = Font.Height + LogicalToDeviceUnits(2);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var selected = (e.State & DrawItemState.Selected) != 0 && Focused;
        using (var back = new SolidBrush(selected ? Theme.Hover : BackColor))
        {
            e.Graphics.FillRectangle(back, e.Bounds);
        }

        if (e.Index < 0 || Items[e.Index] is not Row row)
        {
            return;
        }

        var nameWidth = Math.Min(e.Bounds.Width / 3, LogicalToDeviceUnits(150));
        TextRenderer.DrawText(e.Graphics, row.Name, Font, e.Bounds with { Width = nameWidth }, Theme.Muted, Flags);
        var value = new Rectangle(e.Bounds.X + nameWidth, e.Bounds.Y, e.Bounds.Width - nameWidth, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, row.Value, Font, value, Theme.Text, Flags);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        // A long value is cut off in its row; resting the mouse on it shows more.
        base.OnMouseMove(e);
        var row = IndexFromPoint(e.Location);
        if (row != tipRow)
        {
            tipRow = row;
            tip.SetToolTip(this, row >= 0 && row < Items.Count && Items[row] is Row shown ? shown.Value : null);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tip.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed record Row(string Name, string Value)
    {
        // What a screen reader says.
        public override string ToString() => $"{Name}: {Value}";
    }
}
