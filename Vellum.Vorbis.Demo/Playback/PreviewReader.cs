// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Numerics;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>
/// Reads an encode in the original file's terms: by the original's parts and frames, at its sample rates and in its
/// channel order.
/// </summary>
internal sealed class PreviewReader : IDisposable
{
    // Encoded frames converted before a place moved to: far more than the resampler looks around a frame.
    private const int PreRoll = 8192;

    private const int ChunkFrames = 4096;

    private readonly VorbisDecoder decoder;
    private readonly Timeline original;

    // The place the next read goes on from.
    private int part = -1;
    private long next;

    private PcmResampler? resampler;
    private int channels;

    // Frames of the link not yet read from the decoder.
    private long remaining;

    // Decoded samples the resampler has not yet taken.
    private float[] decoded = [];
    private int decodedUsed;
    private int decodedCount;

    /// <param name="preview">The encode of the original file.</param>
    /// <param name="original">The original's parts and length.</param>
    public PreviewReader(EncodedPreview preview, Timeline original)
    {
        this.original = original;
        decoder = new VorbisDecoder(preview.OpenRead());
    }

    /// <summary>
    /// Fills the buffer with the encode of one part of the original, from a frame counted from that part's start;
    /// with silence where the encode has nothing.
    /// </summary>
    /// <param name="format">The original's format in that part.</param>
    public void Read(int originalPart, long frame, AudioFormat format, Span<float> destination)
    {
        if (originalPart != part || frame != next)
        {
            Move(originalPart, frame, format);
        }

        var done = 0;
        while (done < destination.Length && Pull(destination[done..]) is > 0 and var frames)
        {
            done += frames * channels;
        }

        destination[done..].Clear();
        next = frame + (destination.Length / format.Channels);
        ToOriginalOrder(destination, format);
    }

    public void Dispose() => decoder.Dispose();

    private void Move(int originalPart, long frame, AudioFormat format)
    {
        part = originalPart;
        channels = format.Channels;
        resampler = null;
        (decodedUsed, decodedCount) = (0, 0);
        remaining = 0;

        // Parts with no audio are left out of an export, so the links count only those with some.
        var index = 0;
        for (var i = 0; i < originalPart; i++)
        {
            index += original.StartOf(i + 1) > original.StartOf(i) ? 1 : 0;
        }

        if (index >= decoder.Links.Count || decoder.Links[index].Info.Channels != channels)
        {
            return;
        }

        var link = decoder.Links[index];
        var (rate, encodedRate) = (format.SampleRate, (int)link.Info.SampleRate);
        var length = link.Length!.Value;
        if (decoded.Length < ChunkFrames * channels)
        {
            decoded = new float[ChunkFrames * channels];
        }

        if (rate == encodedRate)
        {
            var from = Math.Min(frame, length);
            decoder.Seek(link.Start + from);
            remaining = length - from;
            return;
        }

        // The two rates have a frame at the same time every so often. Converting from such a place gives the same
        // samples as converting from the start, once the filter has what it looks back on.
        var common = (int)BigInteger.GreatestCommonDivisor(rate, encodedRate);
        var (step, encodedStep) = (rate / common, encodedRate / common);
        var block = Math.Max(0, (frame * encodedRate / rate) - PreRoll) / encodedStep;
        block = Math.Min(block, length / encodedStep);
        decoder.Seek(link.Start + (block * encodedStep));
        remaining = length - (block * encodedStep);
        resampler = new PcmResampler(channels, (uint)encodedRate, (uint)rate);
        Skip(frame - (block * step));
    }

    private void Skip(long frames)
    {
        var skipped = new float[ChunkFrames * channels];
        while (frames > 0 && Pull(skipped.AsSpan(0, (int)Math.Min(frames, ChunkFrames) * channels)) is > 0 and var got)
        {
            frames -= got;
        }
    }

    /// <summary>Gives the next frames at the original's rate, or 0 at the end of the link.</summary>
    private int Pull(Span<float> destination)
    {
        if (resampler is null)
        {
            return Decode(destination);
        }

        while (true)
        {
            if (decodedUsed == decodedCount)
            {
                (decodedUsed, decodedCount) = (0, Decode(decoded) * channels);
                if (decodedCount == 0)
                {
                    return resampler.Finish(destination);
                }
            }

            resampler.Convert(decoded.AsSpan(decodedUsed, decodedCount - decodedUsed), destination, out var read, out var written);
            decodedUsed += read * channels;
            if (written > 0)
            {
                return written;
            }
        }
    }

    private int Decode(Span<float> destination)
    {
        var wanted = (int)Math.Min(destination.Length / Math.Max(1, channels), remaining);
        if (wanted == 0)
        {
            return 0;
        }

        var frames = decoder.Read(destination[..(wanted * channels)]);
        remaining -= frames;
        return frames;
    }

    /// <summary>Undoes the channel order the export wrote (Vorbis specification 4.3.9).</summary>
    private static void ToOriginalOrder(Span<float> samples, AudioFormat format)
    {
        if (format.Channels <= 2 || ChannelOrder.FromWindows(format) is not { } order)
        {
            return;
        }

        Span<float> frame = stackalloc float[order.Length];
        for (; samples.Length >= order.Length; samples = samples[order.Length..])
        {
            samples[..order.Length].CopyTo(frame);
            for (var c = 0; c < order.Length; c++)
            {
                samples[order[c]] = frame[c];
            }
        }
    }
}
