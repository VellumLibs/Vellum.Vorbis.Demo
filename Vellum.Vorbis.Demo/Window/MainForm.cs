// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;
using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>The player's window: it shows what the <see cref="Player"/> does and passes gestures on to it.</summary>
internal sealed class MainForm : Form
{
    private const string AppName = "Vellum.Vorbis Demo";
    private const string FileTypes =
        "Audio files|*.ogg;*.oga;*.wav;*.mp3;*.m4a;*.aac;*.wma;*.flac|Ogg Vorbis|*.ogg;*.oga|All files|*.*";

    private readonly Player player;
    private readonly string? firstFile;
    private readonly Label title = Line(Theme.Text, size: 13);
    private readonly Label details = Line(Theme.Muted);
    private readonly Label notice = Line(Theme.Problem);
    private readonly Label elapsed = Line(Theme.Muted);
    private readonly Label duration = Line(Theme.Muted, ContentAlignment.MiddleRight);
    private readonly PlaybackBar bar = new() { Dock = DockStyle.Fill, Height = 72, Margin = new Padding(3, 8, 3, 0) };
    private readonly TransportButton playOrPause = new(Symbol.Play, isMain: true);
    private readonly TransportButton loop = new(Symbol.Loop) { Anchor = AnchorStyles.Right, Enabled = false };
    private readonly Label tagsHeading = Line(Theme.Muted);
    private readonly TagList tags = new() { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
    private readonly WaveformLoader waveforms = new(AudioFile.Open);

    // Draws the waveform as it fills, playing or not.
    private readonly System.Windows.Forms.Timer drawing = new() { Interval = 100 };

    // What the tags panel shows: the file and its part.
    private (IAudioSource Source, int Part)? tagged;
    private readonly Button open = new() { Text = "&Open...", AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(8, 3, 8, 3) };
    private readonly Button export = new() { Text = "&Export...", AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(8, 3, 8, 3), Enabled = false };

    // The open file.
    private string? openPath;
    private readonly ToolTip tips = new();
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 33 };
    private bool opening;

    /// <param name="firstFile">A file to open at once, or null.</param>
    public MainForm(string? firstFile)
    {
        this.firstFile = firstFile;
        player = new Player(WasapiOutput.Open, Post);

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Text = AppName;
        using (var icon = typeof(MainForm).Assembly.GetManifestResourceStream("icon.ico")!)
        {
            Icon = new Icon(icon);
        }

        BackColor = Theme.Window;
        ClientSize = new Size(640, 480);
        MinimumSize = new Size(560, 420);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        // A larger font leaves more room before its first letter.
        title.Margin = details.Margin with { Left = 1 };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 8), ColumnCount = 1, RowCount = 8 };
        layout.Controls.Add(title);
        layout.Controls.Add(details);
        layout.Controls.Add(bar);
        layout.Controls.Add(Columns(elapsed, duration));
        layout.Controls.Add(BuildButtons());
        layout.Controls.Add(tagsHeading);
        layout.Controls.Add(tags);
        layout.Controls.Add(notice);
        for (var row = 0; row < layout.RowCount; row++)
        {
            // The buttons have a fixed height and the tags take what is left.
            layout.RowStyles.Add(row switch
            {
                4 => new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(72)),
                6 => new RowStyle(SizeType.Percent, 100),
                _ => new RowStyle(SizeType.AutoSize),
            });
        }

        Controls.Add(layout);

        bar.Chosen += place => player.SeekTo(player.Duration * place);
        bar.Dragged += ShowPosition;
        player.Changed += ShowState;
        clock.Tick += (_, _) => ShowPosition();
        drawing.Tick += (_, _) =>
        {
            drawing.Enabled = bar.Waveform is { Finished: false };
            bar.Invalidate();
        };
        ShowState();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (firstFile is not null)
        {
            await OpenAsync(firstFile);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && bar.CancelDrag())
        {
            return true;
        }

        // Bit 30 of a key message says the key was down already.
        if (Shortcuts.For(keyData, isRepeat: (msg.LParam & (1 << 30)) != 0) is { } command)
        {
            Do(command);
            return true;
        }

        // A held key does nothing more, rather than pressing the button that has the focus.
        return Shortcuts.For(keyData, isRepeat: false) is not null || base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override async void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
        {
            await OpenAsync(files[0]);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clock.Dispose();
            drawing.Dispose();
            waveforms.Dispose();
            player.Dispose();
            tips.Dispose();
        }

        base.Dispose(disposing);
    }

    private static Label Line(Color color, ContentAlignment align = ContentAlignment.MiddleLeft, float size = 9) => new()
    {
        AutoEllipsis = true,
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", size),
        ForeColor = color,
        Height = (int)(size * 2.2f),
        TextAlign = align,
        UseMnemonic = false,
    };

    private static TableLayoutPanel Columns(params Control[] controls)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = controls.Length, RowCount = 1, Margin = Padding.Empty };
        foreach (var control in controls)
        {
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / controls.Length));
            panel.Controls.Add(control);
        }

        return panel;
    }

    private TableLayoutPanel BuildButtons()
    {
        var transport = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, WrapContents = false, Margin = Padding.Empty };
        Add(new TransportButton(Symbol.ToStart), Command.ToStart, "To start (Home)");
        Add(new TransportButton(Symbol.Back), Command.Back, "Back 5 seconds (Left)");
        Add(playOrPause, Command.PlayOrPause, "Play or pause (Space)");
        Add(new TransportButton(Symbol.Stop), Command.Stop, "Stop (S)");
        Add(new TransportButton(Symbol.Forward), Command.Forward, "Forward 5 seconds (Right)");
        Add(new TransportButton(Symbol.ToEnd), Command.ToEnd, "To end (End)");
        player.Changed += () => transport.Enabled = player.Source is not null;
        transport.Enabled = false;

        open.Click += (_, _) => Do(Command.Open);
        tips.SetToolTip(open, "Open an audio file (Ctrl+O), or drop one on the window");

        loop.Click += (_, _) => Do(Command.Loop);
        loop.AccessibleName = "Loop (L)";
        tips.SetToolTip(loop, "Repeat the file's tagged loop (L)");

        // The two sides are equal, which keeps the transport in the middle.
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        export.Click += (_, _) => Do(Command.Export);
        tips.SetToolTip(export, "Save the file as Ogg Vorbis (Ctrl+E)");
        player.Changed += () => export.Enabled = player.Source is not null;

        // Opening and exporting, one above the other.
        var files = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Left, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        files.Controls.Add(open);
        files.Controls.Add(export);
        panel.Controls.Add(files, 0, 0);
        panel.Controls.Add(transport, 1, 0);
        panel.Controls.Add(loop, 2, 0);
        return panel;

        void Add(TransportButton button, Command command, string tip)
        {
            button.Click += (_, _) => Do(command);
            button.AccessibleName = tip;
            tips.SetToolTip(button, tip);
            transport.Controls.Add(button);
        }
    }

    private async void Do(Command command)
    {
        switch (command)
        {
            case Command.Open:
                await AskForFileAsync();
                break;
            case Command.PlayOrPause:
                player.PlayOrPause();
                break;
            case Command.Stop:
                player.Stop();
                break;
            case Command.ToStart:
                player.ToStart();
                break;
            case Command.Back:
                player.Back();
                break;
            case Command.Forward:
                player.Forward();
                break;
            case Command.ToEnd:
                player.ToEnd();
                break;
            case Command.Loop:
                player.ToggleLoop();
                break;
            case Command.Export:
                ShowExport();
                break;
        }
    }

    private void ShowExport()
    {
        // Also while a file is opening: the one to export would change underneath.
        if (opening || player.Source is not { } source || openPath is not { } path)
        {
            return;
        }

        var plan = new ExportPlan(path, source is VorbisSource, player.Current.Format, source.PartCount, source.TagsOf(0), WindowsTags.Read);
        // The dialog plays its preview itself.
        if (player.IsPlaying)
        {
            player.PlayOrPause();
        }

        using var dialog = new ExportDialog(plan, player.Position, bar.Waveform);
        dialog.ShowDialog(this);
    }

    private async Task AskForFileAsync()
    {
        using var dialog = new OpenFileDialog { Title = "Open an audio file", Filter = FileTypes };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            await OpenAsync(dialog.FileName);
        }
    }

    /// <summary>
    /// Opens a file and plays it. One that cannot be opened is named, and the file before stays open and plays on.
    /// </summary>
    private async Task OpenAsync(string path)
    {
        if (opening)
        {
            return;
        }

        opening = true;
        open.Enabled = false;
        try
        {
            // Away from the window's thread: a disk may be slow, and some files must be read through to be measured.
            var source = await Task.Run(() => AudioFile.Open(path));
            if (IsDisposed)
            {
                source.Dispose();
                return;
            }

            player.Load(source);
            openPath = path;
            bar.Loops = LoopPlaces(source);
            bar.Waveform = waveforms.Load(path);
            drawing.Start();
            title.Text = Path.GetFileName(path);
            Text = $"{title.Text} - {AppName}";
        }
        catch (AudioFileException error) when (!IsDisposed)
        {
            notice.Text = error.Message;
        }
        catch (AudioFileException)
        {
            // The window was closed meanwhile.
        }
        finally
        {
            opening = false;
            open.Enabled = true;
        }
    }

    /// <summary>Where on the bar each part's loop lies.</summary>
    private static List<(double Start, double End)> LoopPlaces(IAudioSource source)
    {
        var places = new List<(double, double)>();
        var timeline = source.Timeline;
        for (var part = 0; part < source.PartCount; part++)
        {
            if (source.LoopOf(part) is { } region && timeline.Duration > TimeSpan.Zero)
            {
                places.Add((timeline.TimeAt(region.Start) / timeline.Duration, timeline.TimeAt(region.End) / timeline.Duration));
            }
        }

        return places;
    }

    private void ShowState()
    {
        var hasFile = player.Source is not null;
        if (!hasFile)
        {
            title.Text = "Open an audio file, or drop one here";
        }

        bar.Enabled = hasFile;
        playOrPause.Symbol = player.IsPlaying ? Symbol.Pause : Symbol.Play;
        notice.Text = player.Notice ?? "";
        clock.Enabled = player.IsPlaying;
        ShowPosition();
    }

    private void ShowPosition()
    {
        if (player.Source is not { } source)
        {
            return;
        }

        var (format, part) = player.Current;
        loop.Enabled = player.CanLoop;
        loop.Checked = bar.Looping = player.IsLooping;
        if (tagged != (source, part))
        {
            tagged = (source, part);
            var shown = source.TagsOf(part);
            tagsHeading.Text = Texts.TagsHeading(shown);
            tags.Show(shown);
        }

        details.Text = Texts.Details(source.Kind, format, part, source.PartCount);
        var length = player.Duration;
        var position = player.Position;
        bar.Played = length > TimeSpan.Zero ? position / length : 0;
        elapsed.Text = Texts.Time(bar.Held is { } held ? length * held : position);
        duration.Text = Texts.Time(length);
    }

    /// <summary>Runs an action on the window's thread, unless the window has gone.</summary>
    private void Post(Action action)
    {
        try
        {
            BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // Closed: nobody is left to tell.
        }
    }
}
