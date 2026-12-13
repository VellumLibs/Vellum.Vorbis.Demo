// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>A stretch of a file with one sample rate.</summary>
/// <param name="Start">Its first sample frame, counted over the whole file.</param>
/// <param name="SampleRate">Its sample frames per second.</param>
internal readonly record struct TimelinePart(long Start, int SampleRate);

/// <summary>
/// Converts between sample frames and time. A chained Ogg file may change its sample rate from link to link, so one
/// rate is not enough.
/// </summary>
internal sealed class Timeline
{
    private readonly TimelinePart[] parts;

    // When each part starts.
    private readonly TimeSpan[] times;

    /// <param name="parts">The file's parts in order, the first at frame 0.</param>
    /// <param name="length">Sample frames in the whole file.</param>
    public Timeline(IReadOnlyList<TimelinePart> parts, long length)
    {
        this.parts = [.. parts];
        Length = length;
        times = new TimeSpan[this.parts.Length];
        for (var i = 1; i < times.Length; i++)
        {
            times[i] = times[i - 1] + Time(this.parts[i].Start - this.parts[i - 1].Start, this.parts[i - 1].SampleRate);
        }

        Duration = TimeAt(length);
    }

    /// <summary>Sample frames in the whole file.</summary>
    public long Length { get; }

    /// <summary>How long the whole file plays.</summary>
    public TimeSpan Duration { get; }

    /// <summary>The first frame of a part.</summary>
    public long StartOf(int part) => parts[part].Start;

    /// <summary>When a frame is heard; a frame outside the file counts as its nearest end.</summary>
    public TimeSpan TimeAt(long frame)
    {
        frame = Math.Clamp(frame, 0, Length);
        var part = Array.FindLastIndex(parts, p => p.Start <= frame);
        return times[part] + Time(frame - parts[part].Start, parts[part].SampleRate);
    }

    /// <summary>The frame nearest to a time; a time outside the file gives its nearest end.</summary>
    public long FrameAt(TimeSpan time)
    {
        if (time <= TimeSpan.Zero)
        {
            return 0;
        }

        var part = Array.FindLastIndex(times, t => t <= time);
        var frames = (decimal)(time - times[part]).Ticks * parts[part].SampleRate / TimeSpan.TicksPerSecond;
        return (long)Math.Min(parts[part].Start + Math.Round(frames), Length);
    }

    private static TimeSpan Time(long frames, int sampleRate) =>
        TimeSpan.FromTicks((long)Math.Round((decimal)frames * TimeSpan.TicksPerSecond / sampleRate));
}
