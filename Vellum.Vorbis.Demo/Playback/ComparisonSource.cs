// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>
/// A file and an encode of it behind one source, so that a player can go back and forth between them on the same
/// moment. Positions, format and parts are the original's. <see cref="SetPreview"/> and <see cref="PlayEncoded"/>
/// may be used while another thread reads.
/// </summary>
internal sealed class ComparisonSource : IAudioSource
{
    private const double FadeSeconds = 0.01;

    private readonly Lock gate = new();
    private readonly Func<IAudioSource> open;
    private IAudioSource original;
    private PreviewReader? preview;
    private float[] encoded = [];

    // How much of the encode is in what is read: it moves to 0 or 1 over the fade.
    private float share;
    private long position;

    /// <param name="open">Opens the original file.</param>
    public ComparisonSource(Func<IAudioSource> open)
    {
        this.open = open;
        original = open();
        position = original.Position;
    }

    /// <summary>Whether the encode is heard, when there is one.</summary>
    public bool PlayEncoded { get; set; }

    public string Kind => original.Kind;

    public AudioFormat Format => original.Format;

    public int PartCount => original.PartCount;

    public int Part => original.Part;

    public Timeline Timeline => original.Timeline;

    public FileTags? TagsOf(int part) => original.TagsOf(part);

    // A comparison plays straight through.
    public VorbisLoopPoints? LoopOf(int part) => null;

    public bool Looping { get; set; }

    public long Position => position;

    /// <summary>Takes an encode of the file to compare with, or none.</summary>
    public void SetPreview(EncodedPreview? encode)
    {
        lock (gate)
        {
            preview?.Dispose();
            preview = encode is null ? null : new PreviewReader(encode, original.Timeline);
            share = Target;
        }
    }

    public void Seek(long frame)
    {
        lock (gate)
        {
            if (original.SeeksExactly)
            {
                original.Seek(frame);
                position = original.Position;
            }
            else
            {
                ReadUpTo(frame);
            }

            // Nothing is playing across a move, so there is nothing to fade from.
            share = Target;
        }
    }

    public int Read(Span<float> destination)
    {
        lock (gate)
        {
            // A short read, so that a switch is soon heard; never less than one frame of any channel count.
            var most = Math.Max(AudioFormat.MaxChannels, original.Format.SampleRate / 50 * original.Format.Channels);
            var frames = original.Read(destination[..Math.Min(destination.Length, most)]);
            if (frames == 0)
            {
                return 0;
            }

            var target = Target;
            if (preview is not null && (share > 0 || target > 0))
            {
                Mix(destination[..(frames * original.Format.Channels)], target);
            }

            position += frames;
            return frames;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            preview?.Dispose();
            preview = null;
            original.Dispose();
        }
    }

    /// <summary>
    /// Reaches a frame by reading to it, from the start when it lies behind: what the export did, so that both sides
    /// are on the same moment.
    /// </summary>
    private void ReadUpTo(long frame)
    {
        if (frame < position)
        {
            var reopened = open();
            original.Dispose();
            (original, position) = (reopened, 0);
        }

        var channels = original.Format.Channels;
        var skipped = new float[4096 * channels];
        while (position < frame)
        {
            var wanted = (int)Math.Min(skipped.Length, (frame - position) * channels);
            var frames = original.Read(skipped.AsSpan(0, wanted));
            if (frames == 0)
            {
                // The length was an estimate, and the file ends before the frame: there is nothing more to read.
                position = frame;
                return;
            }

            position += frames;
        }
    }

    private float Target => PlayEncoded && preview is not null ? 1 : 0;

    private void Mix(Span<float> samples, float target)
    {
        var format = original.Format;
        if (encoded.Length < samples.Length)
        {
            encoded = new float[samples.Length];
        }

        var other = encoded.AsSpan(0, samples.Length);
        preview!.Read(original.Part, position - original.Timeline.StartOf(original.Part), format, other);

        var step = (float)(1 / (format.SampleRate * FadeSeconds));
        for (var i = 0; i < samples.Length; i += format.Channels)
        {
            share = share < target ? Math.Min(target, share + step) : Math.Max(target, share - step);
            for (var c = i; c < i + format.Channels; c++)
            {
                // Exactly one side outside the fade, not a sum that rounds.
                samples[c] = share >= 1 ? other[c]
                    : share <= 0 ? samples[c]
                    : samples[c] + ((other[c] - samples[c]) * share);
            }
        }
    }
}
