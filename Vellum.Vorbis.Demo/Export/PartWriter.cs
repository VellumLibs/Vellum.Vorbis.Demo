// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Export;

/// <summary>
/// Hands one part's samples to the encoder, through a resampler when the rate changes. Give it the part in pieces,
/// then call <see cref="Finish"/>.
/// </summary>
internal sealed class PartWriter
{
    // Input frames of the loop's start that are played on past its end: more than the resampler looks ahead.
    private const int HeadFrames = 8192;

    private readonly VorbisEncoder encoder;
    private readonly PcmResampler? resampler;
    private readonly int channels;
    private readonly float[] converted;
    private readonly float[] head;

    // Where in the part the kept frames start, and how many samples of them there are so far.
    private readonly long headStart;
    private int headCount;

    private long framesIn;
    private long framesOut;

    /// <param name="encoder">The encoder, with the part's link already started.</param>
    /// <param name="wrapsTo">
    /// The frame, counted from the part's start, that a loop ending with the part goes back to; null when there is
    /// none. A resampler treats what follows the end as silence, which would fade the loop's last frames, so it is
    /// given the loop's first frames there and what they become is dropped.
    /// </param>
    public PartWriter(VorbisEncoder encoder, int channels, int inputRate, int outputRate, long? wrapsTo)
    {
        this.encoder = encoder;
        this.channels = channels;
        resampler = inputRate == outputRate ? null : new PcmResampler(channels, (uint)inputRate, (uint)outputRate);
        converted = resampler is null ? [] : new float[4096 * channels];
        headStart = wrapsTo ?? 0;
        head = resampler is null || wrapsTo is null ? [] : new float[HeadFrames * channels];
    }

    /// <summary>Writes the next whole frames of the part.</summary>
    public void Write(ReadOnlySpan<float> samples)
    {
        if (resampler is null)
        {
            encoder.Write(samples);
            return;
        }

        Keep(samples);
        framesIn += samples.Length / channels;
        Convert(samples, long.MaxValue);
    }

    /// <summary>Writes what the resampler still holds of the part.</summary>
    public void Finish()
    {
        if (resampler is null)
        {
            return;
        }

        var length = PcmResampler.GetOutputLength(framesIn, resampler.InputRate, resampler.OutputRate);
        Convert(head.AsSpan(0, headCount), length);
        while (resampler.Finish(converted) is > 0 and var frames)
        {
            Take(frames, length);
        }
    }

    private void Keep(ReadOnlySpan<float> samples)
    {
        var from = (headStart * channels) + headCount - (framesIn * channels);
        if (headCount < head.Length && from >= 0 && from < samples.Length)
        {
            var take = Math.Min(head.Length - headCount, samples.Length - (int)from);
            samples.Slice((int)from, take).CopyTo(head.AsSpan(headCount));
            headCount += take;
        }
    }

    private void Convert(ReadOnlySpan<float> samples, long length)
    {
        while (!samples.IsEmpty)
        {
            resampler!.Convert(samples, converted, out var read, out var written);
            Take(written, length);
            samples = samples[(read * channels)..];
        }
    }

    /// <summary>Encodes converted frames, up to the part's length.</summary>
    private void Take(int frames, long length)
    {
        var wanted = (int)Math.Min(frames, length - framesOut);
        encoder.Write(converted.AsSpan(0, wanted * channels));
        framesOut += wanted;
    }
}
