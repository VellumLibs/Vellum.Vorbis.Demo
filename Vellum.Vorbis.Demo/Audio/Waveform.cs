// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>
/// The loudest sample in each of many equal stretches of a file's time, to draw it by. One thread fills it from the
/// start of the file while another draws what is there.
/// </summary>
internal sealed class Waveform
{
    // More stretches than a window has columns, so a resized bar needs no second reading of the file.
    private const int Buckets = 8192;

    private readonly float[] peaks = new float[Buckets];

    // How many buckets, from the first, are complete.
    private int filled;
    private volatile bool finished;

    /// <summary>Whether nothing more is coming.</summary>
    public bool Finished => finished;

    /// <summary>Takes in the frames that start at a place in the file, of one channel count and sample rate.</summary>
    public void Add(long start, ReadOnlySpan<float> samples, int channels, Timeline timeline)
    {
        var frames = samples.Length / channels;
        if (frames == 0 || timeline.Duration <= TimeSpan.Zero)
        {
            return;
        }

        // Evenly spaced between the two ends, since the rate does not change in between.
        var first = timeline.TimeAt(start) / timeline.Duration * Buckets;
        var step = ((timeline.TimeAt(start + frames) / timeline.Duration * Buckets) - first) / frames;
        for (var i = 0; i < frames; i++)
        {
            var peak = 0f;
            foreach (var sample in samples.Slice(i * channels, channels))
            {
                peak = MathF.Max(peak, MathF.Abs(sample));
            }

            // A file with fewer frames than there are buckets gives each frame several.
            var from = Math.Min((int)(first + (i * step)), Buckets - 1);
            var to = Math.Min(Math.Max((int)(first + ((i + 1) * step)), from + 1), Buckets);
            for (var bucket = from; bucket < to; bucket++)
            {
                peaks[bucket] = MathF.Max(peaks[bucket], MathF.Min(peak, 1));
            }
        }

        Volatile.Write(ref filled, Math.Min((int)(first + (frames * step)), Buckets));
    }

    /// <summary>Nothing more is coming.</summary>
    /// <param name="atEnd">
    /// Whether the file's end was reached: what is left of its stated length, if anything, is then silence. Otherwise
    /// it is unknown.
    /// </param>
    public void Finish(bool atEnd = true)
    {
        if (atEnd)
        {
            Volatile.Write(ref filled, Buckets);
        }

        finished = true;
    }

    /// <summary>The peak, 0 to 1, of one of so many equal columns; null if the reading has not got that far.</summary>
    public float? Peak(int column, int columns)
    {
        var from = (int)((long)column * Buckets / columns);
        var to = Math.Max(from + 1, (int)((long)(column + 1) * Buckets / columns));
        if (to > Volatile.Read(ref filled))
        {
            return null;
        }

        var peak = 0f;
        for (var bucket = from; bucket < to; bucket++)
        {
            peak = MathF.Max(peak, peaks[bucket]);
        }

        return peak;
    }
}
