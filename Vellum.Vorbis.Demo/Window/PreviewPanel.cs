// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;
using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>
/// The export dialog's preview: encodes the file into memory, says how large it came out, and plays the original and
/// the encode, switching between them on the same moment.
/// </summary>
internal sealed class PreviewPanel : TableLayoutPanel
{
    private const string Invitation = "Hear the result before saving it.";

    private readonly string path;
    private readonly Func<ExportSettings> settings;
    private readonly TimeSpan start;
    private readonly long originalSize;
    private readonly Player player;
    private readonly Button encode = new() { Text = "Pre&view", AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
    private readonly Label info = new() { AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Left, MaximumSize = new Size(380, 0) };
    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill, Maximum = 1000, Height = 8, Visible = false };
    private readonly PlaybackBar bar = new() { Dock = DockStyle.Fill, Height = 48, Enabled = false };
    private readonly TransportButton playOrPause = new(Symbol.Play) { Enabled = false, AccessibleName = "Play or pause (Ctrl+Space)" };
    private readonly RadioButton original = new() { Text = "&Original", AutoSize = true, Anchor = AnchorStyles.Left, Checked = true, Visible = false };
    // Shown once there is an encode to choose: a disabled one can hardly be read in dark mode.
    private readonly RadioButton encoded = new() { Text = "E&ncoded", AutoSize = true, Anchor = AnchorStyles.Left, Visible = false };
    private readonly Label time = new() { AutoSize = true, Anchor = AnchorStyles.Right };
    private readonly ToolTip tips = new();
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 33 };

    // The player's source, once the file is open.
    private ComparisonSource? source;

    // Set while a preview is being encoded.
    private CancellationTokenSource? running;

    /// <param name="path">The file to export.</param>
    /// <param name="settings">Gives the settings chosen now.</param>
    /// <param name="start">Where listening starts.</param>
    /// <param name="waveform">The file's waveform, or null.</param>
    public PreviewPanel(string path, Func<ExportSettings> settings, TimeSpan start, Waveform? waveform)
    {
        this.path = path;
        this.settings = settings;
        this.start = start;
        originalSize = new FileInfo(path) is { Exists: true } file ? file.Length : 0;
        player = new Player(WasapiOutput.Open, Post);

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 6, 0, 0);
        ColumnCount = 5;
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        encode.Anchor = AnchorStyles.Left;
        Controls.Add(encode, 0, 0);
        Controls.Add(info, 1, 0);
        SetColumnSpan(info, 4);
        Controls.Add(progress, 0, 1);
        SetColumnSpan(progress, 5);
        bar.Waveform = waveform;
        Controls.Add(bar, 0, 2);
        SetColumnSpan(bar, 5);
        Controls.Add(playOrPause, 0, 3);
        Controls.Add(original, 1, 3);
        Controls.Add(encoded, 2, 3);
        Controls.Add(time, 4, 3);
        tips.SetToolTip(playOrPause, "Play or pause (Ctrl+Space)");
        tips.SetToolTip(original, "Hear the file as it is (Ctrl+T switches)");
        tips.SetToolTip(encoded, "Hear the file as it would be saved (Ctrl+T switches)");
        Tell(Invitation, Theme.Muted);

        encode.Click += async (_, _) => await EncodeAsync();
        playOrPause.Click += (_, _) => player.PlayOrPause();
        encoded.CheckedChanged += (_, _) =>
        {
            if (source is not null)
            {
                source.PlayEncoded = encoded.Checked;
            }
        };
        bar.Chosen += place => player.SeekTo(player.Duration * place);
        bar.Dragged += ShowPosition;
        player.Changed += ShowState;
        clock.Tick += (_, _) => ShowPosition();
    }

    /// <summary>Raised when encoding starts and when it has stopped.</summary>
    public event Action? EncodingChanged;

    /// <summary>The last preview encoded, which may be from other settings than those chosen now.</summary>
    public EncodedPreview? Encoded { get; private set; }

    public bool IsEncoding => running is not null;

    /// <summary>Says whether a preview may be asked for.</summary>
    public void AllowEncoding(bool allow) => encode.Enabled = allow;

    /// <summary>Gives up the preview being encoded, if any, and says when what is held no longer matches.</summary>
    public void SettingsChanged()
    {
        CancelEncoding();
        if (Encoded is not null)
        {
            Describe(Encoded);
        }
    }

    public void CancelEncoding() => running?.Cancel();

    /// <summary>Ctrl+Space plays or pauses, Ctrl+T switches between original and encoded.</summary>
    public bool HandleKey(Keys key, bool isRepeat)
    {
        if (key == Keys.Escape)
        {
            return bar.CancelDrag();
        }

        if (key is not (Keys.Control | Keys.Space) and not (Keys.Control | Keys.T))
        {
            return false;
        }

        if (!isRepeat && key == (Keys.Control | Keys.Space))
        {
            player.PlayOrPause();
        }
        else if (!isRepeat && Encoded is not null)
        {
            (encoded.Checked ? original : encoded).Checked = true;
        }

        return true;
    }

    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (source is not null)
        {
            return;
        }

        try
        {
            // Away from the window's thread: finding the place may mean reading up to it.
            var opened = await Task.Run(() =>
            {
                var comparison = new ComparisonSource(() => AudioFile.Open(path));
                try
                {
                    comparison.Seek(comparison.Timeline.FrameAt(start));
                    return comparison;
                }
                catch
                {
                    comparison.Dispose();
                    throw;
                }
            });
            if (IsDisposed)
            {
                opened.Dispose();
                return;
            }

            source = opened;
            source.PlayEncoded = encoded.Checked;
            source.SetPreview(Encoded);
            player.Load(source, play: false);
        }
        // The readers of other formats have no exception type of their own.
        catch (Exception error)
        {
            if (!IsDisposed)
            {
                Tell($"The file cannot be played here: {error.Message}", Theme.Problem);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CancelEncoding();
            clock.Dispose();
            player.Dispose();
            tips.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task EncodeAsync()
    {
        if (running is not null)
        {
            CancelEncoding();
            return;
        }

        var chosen = settings();
        using var cancel = running = new CancellationTokenSource();
        encode.Text = "Cancel pre&view";
        progress.Value = 0;
        progress.Visible = true;
        Tell("Encoding the preview...", Theme.Muted);
        EncodingChanged?.Invoke();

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
            var made = await Task.Run(() => EncodedPreview.Create(AudioFile.Open, path, chosen, report, cancel.Token));
            if (IsDisposed)
            {
                return;
            }

            // A change of settings may have come between the last check for one and here.
            cancel.Token.ThrowIfCancellationRequested();
            Encoded = made;
            source?.SetPreview(made);
            original.Visible = encoded.Visible = true;
            encoded.Checked = true;
            Describe(made);
        }
        catch (OperationCanceledException)
        {
            if (Encoded is not null)
            {
                Describe(Encoded);
            }
            else
            {
                Tell(Invitation, Theme.Muted);
            }
        }
        catch (ExportException error)
        {
            Tell(error.Message, Theme.Problem);
        }
        finally
        {
            running = null;
            if (!IsDisposed)
            {
                encode.Text = "Pre&view";
                progress.Visible = false;
                EncodingChanged?.Invoke();
            }
        }
    }

    private void Describe(EncodedPreview made)
    {
        var size = Texts.Preview(made.Size, made.Duration, originalSize);
        if (made.SoundsLike(settings()))
        {
            Tell(size, Theme.Text);
        }
        else
        {
            Tell($"Out of date, press Preview again. Heard now: {size}", Theme.Muted);
        }
    }

    private void Tell(string text, Color color)
    {
        info.ForeColor = color;
        info.Text = text;
    }

    private void ShowState()
    {
        bar.Enabled = playOrPause.Enabled = player.Source is not null;
        playOrPause.Symbol = player.IsPlaying ? Symbol.Pause : Symbol.Play;
        if (player.Notice is { } notice)
        {
            Tell(notice, Theme.Problem);
        }

        clock.Enabled = player.IsPlaying;
        ShowPosition();
    }

    private void ShowPosition()
    {
        var length = player.Duration;
        var position = player.Position;
        bar.Played = length > TimeSpan.Zero ? position / length : 0;
        time.Text = $"{Texts.Time(bar.Held is { } held ? length * held : position)} / {Texts.Time(length)}";

        // A waveform still being read is drawn as it fills.
        if (bar.Waveform is { Finished: false })
        {
            bar.Invalidate();
        }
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
