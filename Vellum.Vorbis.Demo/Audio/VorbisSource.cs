// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>
/// An Ogg Vorbis file, read through <see cref="VorbisDecoder"/>. The links of a chained file are its parts.
/// </summary>
internal sealed class VorbisSource : IAudioSource
{
    private readonly string path;
    private readonly FileTags[] tags;
    private readonly VorbisLoopPoints?[] loops;
    private VorbisDecoder decoder;

    /// <exception cref="VorbisFormatException">The file has no Vorbis stream that can be decoded.</exception>
    /// <exception cref="AudioFileException">The file has more channels than have a speaker layout.</exception>
    public VorbisSource(string path)
    {
        this.path = path;
        decoder = OpenDecoder();
        try
        {
            foreach (var link in decoder.Links)
            {
                AudioFile.RefuseUnplayable(path, link.Info.Channels, link.Info.SampleRate);
            }

            tags = [.. decoder.Links.Select(link => ToTags(link.Comments))];

            // The decoder cannot loop in a file it cannot seek in.
            loops = [.. decoder.Links.Select(link => decoder.Length is null ? null : link.LoopPoints)];

            Timeline = decoder.Length is { } length
                ? new Timeline([.. decoder.Links.Select(link => new TimelinePart(link.Start, (int)link.Info.SampleRate))], length)
                : Measure();
        }
        catch
        {
            decoder.Dispose();
            throw;
        }
    }

    public string Kind => "Ogg Vorbis";

    public AudioFormat Format => AudioFormat.WithUsualSpeakers((int)decoder.Info.SampleRate, decoder.Info.Channels);

    public int PartCount => decoder.Links.Count;

    public int Part => decoder.CurrentLink;

    public Timeline Timeline { get; }

    public bool Looping { get; set; }

    public long Position => decoder.Position;

    public FileTags? TagsOf(int part) => tags[part];

    public VorbisLoopPoints? LoopOf(int part) => loops[part];

    public void Seek(long frame)
    {
        if (decoder.Length is not null)
        {
            decoder.Seek(frame);
            return;
        }

        // The decoder cannot seek in a file with no positions: read up to the frame, from the start if it lies behind.
        if (frame < decoder.Position)
        {
            Rewind();
        }

        // One sample per frame wanted is never too much room, whatever the channel count. The last few frames need room
        // for the widest one, and may land up to seven frames late.
        var skipped = new float[4096];
        while (decoder.Position < frame
            && decoder.Read(skipped.AsSpan(0, (int)Math.Clamp(frame - decoder.Position, AudioFormat.MaxChannels, skipped.Length))) > 0)
        {
        }
    }

    public int Read(Span<float> destination)
    {
        destination = ApplyLooping(destination);
        var frames = decoder.Read(destination);
        ToWindowsOrder(destination[..(frames * decoder.Info.Channels)], decoder.Info.Channels);
        return frames;
    }

    public void Dispose() => decoder.Dispose();

    /// <summary>
    /// Tells the decoder whether to loop, and cuts the buffer so that the read ends where the loop does: each read is
    /// then one unbroken stretch of the file, which is what the player needs to tell where it is.
    /// </summary>
    private Span<float> ApplyLooping(Span<float> destination)
    {
        if (!Looping)
        {
            if (decoder.LoopCount != 0)
            {
                decoder.LoopCount = 0;
            }

            return destination;
        }

        // A part with no loop plays through; the decoder's loop region follows the part it is in.
        if (decoder.LoopRegion is not { } loop)
        {
            return destination;
        }

        decoder.LoopCount = VorbisDecoder.LoopForever;

        // At the end exactly, this read starts over from the loop start.
        var ahead = decoder.Position < loop.End ? loop.End - decoder.Position
            : decoder.Position == loop.End ? loop.Length
            : long.MaxValue;
        var channels = decoder.Info.Channels;
        return ahead < destination.Length / channels ? destination[..(int)(ahead * channels)] : destination;
    }

    private static FileTags ToTags(VorbisComments comments) => new(
        comments.Vendor,
        [.. comments.Entries.Select(entry => entry.IsValid ? new Tag(entry.Name, entry.Value!) : new Tag(null, entry.Text))]);

    /// <summary>
    /// Puts each frame's channels from the order in a Vorbis stream (Vorbis specification 4.3.9) into the order of
    /// the Windows speaker mask. Both start front left; Windows then wants front right, center, LFE, back, side.
    /// </summary>
    private static void ToWindowsOrder(Span<float> samples, int channels)
    {
        // For each Windows channel, the Vorbis channel it comes from.
        ReadOnlySpan<int> from = channels switch
        {
            3 => [0, 2, 1],
            5 => [0, 2, 1, 3, 4],
            6 => [0, 2, 1, 5, 3, 4],
            7 => [0, 2, 1, 6, 5, 3, 4],
            8 => [0, 2, 1, 7, 5, 6, 3, 4],
            _ => [],
        };
        if (from.IsEmpty)
        {
            return;
        }

        Span<float> frame = stackalloc float[channels];
        for (; samples.Length >= channels; samples = samples[channels..])
        {
            samples[..channels].CopyTo(frame);
            for (var c = 0; c < channels; c++)
            {
                samples[c] = frame[from[c]];
            }
        }
    }

    private VorbisDecoder OpenDecoder() => new(File.OpenRead(path));

    private void Rewind()
    {
        decoder.Dispose();
        decoder = OpenDecoder();
    }

    /// <summary>The length of a file that does not give it, found by decoding it all once.</summary>
    private Timeline Measure()
    {
        var parts = new List<TimelinePart>();
        var buffer = new float[4096];
        long length = 0;
        var part = -1;
        while (decoder.Read(buffer) is > 0 and var frames)
        {
            if (decoder.CurrentLink != part)
            {
                part = decoder.CurrentLink;
                parts.Add(new TimelinePart(length, (int)decoder.Info.SampleRate));
            }

            length += frames;
        }

        if (parts.Count == 0)
        {
            parts.Add(new TimelinePart(0, (int)decoder.Info.SampleRate));
        }

        Rewind();
        return new Timeline(parts, length);
    }
}
