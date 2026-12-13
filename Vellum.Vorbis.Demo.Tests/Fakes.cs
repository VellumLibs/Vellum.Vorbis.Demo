// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Tests;

/// <summary>A source whose samples are their own frame numbers, counted from 1, on every channel.</summary>
internal sealed class FakeSource(params (int Rate, int Channels, int Frames)[] parts) : IAudioSource
{
    public string Kind => "Fake";

    public AudioFormat Format => new(parts[Part].Rate, parts[Part].Channels, 0);

    public int PartCount => parts.Length;

    public int Part { get; private set; }

    public Timeline Timeline { get; } = new(
        [.. parts.Select((part, i) => new TimelinePart(parts.Take(i).Sum(p => (long)p.Frames), part.Rate))],
        parts.Sum(p => (long)p.Frames));

    public long Position { get; private set; }

    public bool Disposed { get; private set; }

    /// <summary>The frame from which reading fails.</summary>
    public long FailsAt { get; set; } = long.MaxValue;

    /// <summary>Whether moving fails.</summary>
    public bool SeekFails { get; set; }

    /// <summary>The loop of each part, by part number.</summary>
    public Dictionary<int, VorbisLoopPoints> Loops { get; } = [];

    public bool Looping { get; set; }

    public FileTags? TagsOf(int part) => null;

    public VorbisLoopPoints? LoopOf(int part) => Loops.TryGetValue(part, out var loop) ? loop : null;

    public void Seek(long frame)
    {
        if (SeekFails)
        {
            throw new IOException("The disk is gone.");
        }

        Position = frame;
        Part = PartAt(frame);
    }

    public int Read(Span<float> destination)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        if (Position >= FailsAt)
        {
            throw new IOException("The disk is gone.");
        }

        if (Position >= Timeline.Length)
        {
            return 0;
        }

        Part = PartAt(Position);
        var end = parts.Take(Part + 1).Sum(p => (long)p.Frames);
        if (Looping && LoopOf(Part) is { } loop && Position <= loop.End)
        {
            Position = Position == loop.End ? loop.Start : Position;
            end = loop.End;
        }

        var frames = (int)Math.Min(end - Position, destination.Length / Format.Channels);
        for (var i = 0; i < frames * Format.Channels; i++)
        {
            destination[i] = Position + (i / Format.Channels) + 1;
        }

        Position += frames;
        return frames;
    }

    public void Dispose() => Disposed = true;

    private int PartAt(long frame)
    {
        var part = 0;
        for (long end = parts[0].Frames; part < parts.Length - 1 && frame >= end; end += parts[part].Frames)
        {
            part++;
        }

        return part;
    }
}

/// <summary>An output driven by the test: it pulls and "plays" only when told to.</summary>
internal sealed class FakeOutput(IWaveProvider feed) : IAudioOutput
{
    public WaveFormat Format { get; } = feed.WaveFormat;

    public long PlayedFrames { get; private set; }

    public bool Started { get; private set; }

    public bool Disposed { get; private set; }

    public event Action<Exception?>? Stopped;

    public void Start() => Started = true;

    /// <summary>Pulls and plays frames, and gives the first channel's samples.</summary>
    public float[] Play(int frames)
    {
        var bytes = new byte[frames * Format.BlockAlign];
        var read = feed.Read(bytes) / Format.BlockAlign;
        PlayedFrames += read;
        return [.. Enumerable.Range(0, read).Select(i => BitConverter.ToSingle(bytes, i * Format.BlockAlign))];
    }

    /// <summary>Plays until the feed has no more, then reports it, as a real output does.</summary>
    public void PlayOut()
    {
        while (Play(100).Length > 0)
        {
        }

        Stop(null);
    }

    public void Stop(Exception? error) => Stopped?.Invoke(error);

    public void Dispose() => Disposed = true;
}
