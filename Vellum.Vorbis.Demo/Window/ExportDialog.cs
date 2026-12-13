// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>Asks how to export the open file, and does it, staying open to tell how it went.</summary>
internal sealed class ExportDialog : Form
{
    private readonly ExportPlan plan;
    private readonly TrackBar quality = new()
    {
        Minimum = 0,
        Maximum = ExportPlan.Levels.Count - 1,
        Value = ExportPlan.DefaultLevel,
        LargeChange = 1,
        Dock = DockStyle.Fill,
        AccessibleName = "Quality",
    };

    private readonly Label level = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly ComboBox rate = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180, Anchor = AnchorStyles.Left };

    // Each tag's box, with the text it started with as the box itself holds it.
    private readonly List<(string Name, TextBox Box, string Before)> tags = [];
    private readonly TextBox target = new() { Dock = DockStyle.Fill };
    private readonly Button browse = new() { Text = "&Browse...", AutoSize = true };
    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill, Maximum = 1000, Visible = false };
    private readonly Label status = new() { AutoSize = true, UseMnemonic = false, MaximumSize = new Size(480, 0) };
    private readonly Button export = new() { Text = "&Export", AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
    private readonly Button close = new() { Text = "Close", AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
    private readonly TableLayoutPanel layout = new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        ColumnCount = 3,
        Padding = new Padding(14, 12, 14, 10),
    };

    // Set while an export runs.
    private CancellationTokenSource? running;
    private bool closeWhenDone;

    private readonly PreviewPanel preview;
    /// <param name="plan">What the dialog offers for the open file.</param>
    /// <param name="start">Where in the file listening to a preview starts.</param>
    /// <param name="waveform">The file's waveform, for the preview's progress bar.</param>
    public ExportDialog(ExportPlan plan, TimeSpan start, Waveform? waveform)
    {
        this.plan = plan;
        preview = new PreviewPanel(plan.SourcePath, CurrentSettings, start, waveform);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Text = $"Export {Path.GetFileName(plan.SourcePath)}";
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        foreach (var note in plan.Notes)
        {
            Span(Note(note));
        }

        Row("Quality", quality, level);
        quality.ValueChanged += (_, _) => level.Text = ExportPlan.Levels[quality.Value].Name;
        level.Text = ExportPlan.Levels[quality.Value].Name;

        rate.Items.Add("Same as the source");
        rate.Items.AddRange([.. ExportPlan.Rates.Select(hz => (object)$"{hz} Hz")]);
        rate.SelectedIndex = 0;
        Row("Sample rate", rate);

        foreach (var (name, label) in TagFields.All)
        {
            var box = new TextBox { Dock = DockStyle.Fill, Enabled = !plan.IsChained };
            if (name == "DESCRIPTION")
            {
                box.Multiline = true;
                box.Height = 52;
                box.ScrollBars = ScrollBars.Vertical;
            }

            box.Text = plan.IsChained ? "" : TagFields.Shown(plan.Entries, name);
            tags.Add((name, box, box.Text));

            // A disabled box looks much like any other in dark mode: its name is grayed too.
            Row(label, box).Enabled = !plan.IsChained;
        }

        if (plan.IsChained)
        {
            Span(Note("The file has several parts: each keeps its own tags and loop."));
        }

        target.Text = ExportChoices.DefaultTarget(plan.SourcePath);
        Row("Save as", target, browse);
        browse.Click += (_, _) => Browse();

        Span(preview);
        quality.ValueChanged += (_, _) => preview.SettingsChanged();
        rate.SelectedIndexChanged += (_, _) => preview.SettingsChanged();

        // Saving waits for a preview being encoded, which may be what it needs.
        preview.EncodingChanged += () =>
        {
            export.Enabled = !preview.IsEncoding && running is null;
            if (!preview.IsEncoding && closeWhenDone)
            {
                Close();
            }
        };

        Span(progress);
        Span(status);

        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(close);
        buttons.Controls.Add(export);
        Span(buttons);
        Controls.Add(layout);

        export.Click += async (_, _) => await ExportAsync();
        // While an export runs, the button reads Cancel and only cancels it.
        close.Click += (_, _) =>
        {
            if (running is { } current)
            {
                current.Cancel();
            }
            else
            {
                Close();
            }
        };
        AcceptButton = export;
        CancelButton = close;

        // Setting it made the button close the dialog by itself.
        close.DialogResult = DialogResult.None;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ShowNameEnd();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        // Bit 30 of a key message says the key was down already.
        preview.HandleKey(keyData, isRepeat: (msg.LParam & (1 << 30)) != 0) || base.ProcessCmdKey(ref msg, keyData);

    /// <summary>While an export or a preview runs, closing cancels it first and closes when it has stopped.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (running is not null || preview.IsEncoding)
        {
            e.Cancel = true;
            closeWhenDone = true;
            running?.Cancel();
            preview.CancelEncoding();
        }

        base.OnFormClosing(e);
    }

    private static Label Note(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Theme.Muted,
        MaximumSize = new Size(480, 0),
        Margin = new Padding(3, 3, 3, 8),
        UseMnemonic = false,
    };

    private Label Row(string label, Control control, Control? beside = null)
    {
        var row = layout.RowCount++;
        var name = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left };
        layout.Controls.Add(name, 0, row);
        layout.Controls.Add(control, 1, row);
        if (beside is not null)
        {
            layout.Controls.Add(beside, 2, row);
        }

        return name;
    }

    private void Span(Control control)
    {
        var row = layout.RowCount++;
        layout.Controls.Add(control, 0, row);
        layout.SetColumnSpan(control, 3);
    }

    private void Browse()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Export to",
            Filter = "Ogg Vorbis|*.ogg|All files|*.*",
            DefaultExt = "ogg",

            // Asked once, on Export.
            OverwritePrompt = false,
        };
        try
        {
            dialog.InitialDirectory = Path.GetDirectoryName(Path.GetFullPath(target.Text));
            dialog.FileName = Path.GetFileName(target.Text);
        }
        catch (ArgumentException)
        {
            // What is typed is no path: the dialog starts where Windows chooses.
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            target.Text = dialog.FileName;
            ShowNameEnd();
        }
    }

    /// <summary>Scrolls a long path so that the file's name shows.</summary>
    private void ShowNameEnd()
    {
        target.Select(target.TextLength, 0);
        target.ScrollToCaret();
    }

    private async Task ExportAsync()
    {
        if (running is not null)
        {
            return;
        }

        var path = target.Text.Trim();
        if (ExportChoices.Refusal(plan.SourcePath, path) is { } refusal)
        {
            Tell(refusal, Theme.Problem);
            return;
        }

        if (File.Exists(path) && MessageBox.Show(this, $"{Path.GetFileName(path)} exists already. Replace it?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        var settings = CurrentSettings();
        var encoded = preview.Encoded is { } held && held.IsExactly(settings) ? held : null;
        using var cancel = running = new CancellationTokenSource();
        Busy(true);
        Tell("Exporting...", Theme.Muted);

        // Reports are posted to this thread, and the last few may arrive after the end.
        var report = new Progress<double>(done =>
        {
            if (running == cancel)
            {
                progress.Value = (int)(done * progress.Maximum);
            }
        });
        try
        {
            await Task.Run(() =>
            {
                // A preview made with these very settings is the file asked for.
                if (encoded is not null)
                {
                    encoded.Save(path, cancel.Token);
                }
                else
                {
                    Exporter.Export(AudioFile.Open, plan.SourcePath, path, settings, report, cancel.Token);
                }
            });            Tell($"Saved {Path.GetFileName(path)}, {Texts.Size(new FileInfo(path).Length)}.", Theme.Text);
        }
        catch (OperationCanceledException)
        {
            Tell("Cancelled. Nothing was saved.", Theme.Muted);
        }
        catch (ExportException error)
        {
            Tell(error.Message, Theme.Problem);
        }
        finally
        {
            running = null;
            Busy(false);
        }

        if (closeWhenDone)
        {
            Close();
        }
    }

    private ExportSettings CurrentSettings()
    {
        var changed = tags.Where(t => t.Box.Text != t.Before).ToDictionary(t => t.Name, t => t.Box.Text);
        return plan.Settings(quality.Value, rate.SelectedIndex == 0 ? null : ExportPlan.Rates[rate.SelectedIndex - 1], changed);
    }

    private void Busy(bool busy)
    {
        preview.AllowEncoding(!busy);
        foreach (var control in (Control[])[quality, rate, target, browse, export])
        {
            control.Enabled = !busy;
        }

        foreach (var (_, box, _) in tags)
        {
            box.Enabled = !busy && !plan.IsChained;
        }

        progress.Value = 0;
        progress.Visible = busy;
        close.Text = busy ? "Cancel" : "Close";
    }

    private void Tell(string text, Color color)
    {
        status.ForeColor = color;
        status.Text = text;
    }
}
