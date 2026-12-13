// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Runtime.InteropServices;
using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>
/// Stands between a source, which the window moves, and a sound output, which pulls samples on a thread of its own:
/// every member may be called from either. One feed serves several outputs, one after the other, because an output
/// has one format and a chained file may have more.
/// </summary>
internal sealed class PlaybackFeed : IWaveProvider
{
    /// <summary>
    /// Silence given after the last frame. An output stops as soon as it gets nothing, and drops what it still holds,
    /// so this must be longer than that.
    /// </summary>
    private const double TailSeconds = 0.25;

    private readonly Lock gate = new();
    private readonly IAudioSource source;

    // Samples read but not yet handed over, all of chunkFormat.
    private readonly float[] chunk = new float[8192];
    private int chunkFrames;
    private int chunkUsed;
    private AudioFormat chunkFormat;
    private long chunkStart;

    private AudioFormat outputFormat;
    private int tailLeft;

    // The frame handed over next, and the frames given to this output so far, silence included.
    private long nextFrame;
    private long handed;

    // Where the output's count and the file's met: at the output's start or the last move, then at each jump back to
    // a loop's start. Oldest first.
    private readonly List<(long Handed, long Frame)> anchors = [];

    private bool ended;
    private Exception? failure;
    private int part;

    /// <param name="source">The file to play; the feed does not dispose it.</param>
    public PlaybackFeed(IAudioSource source)
    {
        this.source = source;
        Restart();
        BeginOutput();
    }

    /// <summary>The format for the output begun last.</summary>
    public WaveFormat WaveFormat { get; private set; } = null!;

    /// <summary>The format being handed over, and the part of the file it belongs to.</summary>
    public (AudioFormat Format, int Part) Current
    {
        get
        {
            lock (gate)
            {
                return (chunkFormat, part);
            }
        }
    }

    /// <summary>The frame handed over next, or the file's length once it has ended.</summary>
    public long NextFrame
    {
        get
        {
            lock (gate)
            {
                return ended ? source.Timeline.Length : nextFrame;
            }
        }
    }

    /// <summary>Whether the file has been read to its end, or moved there.</summary>
    public bool Ended
    {
        get
        {
            lock (gate)
            {
                return ended;
            }
        }
    }

    /// <summary>Why reading stopped before the end, if it did. Moving clears it, so play can be tried again.</summary>
    public Exception? Failure
    {
        get
        {
            lock (gate)
            {
                return failure;
            }
        }
    }

    /// <summary>Takes on the format of the next frame, for a new output that starts counting from 0.</summary>
    public void BeginOutput()
    {
        lock (gate)
        {
            outputFormat = chunkFormat;
            WaveFormat = outputFormat.ToWaveFormat();
            tailLeft = TailFrames();
            handed = 0;
            AnchorHere();
        }
    }

    /// <summary>The frame of the file being heard when the output has played this many frames.</summary>
    public long HeardFrame(long playedFrames)
    {
        lock (gate)
        {
            // What has been heard is never asked for again.
            while (anchors.Count > 1 && anchors[1].Handed <= playedFrames)
            {
                anchors.RemoveAt(0);
            }

            var (from, frame) = anchors[0];
            var length = anchors.Count > 1 ? anchors[1].Handed - from : nextFrame - frame;
            return frame + Math.Clamp(playedFrames - from, 0, length);
        }
    }

    /// <summary>Moves to a frame. An output keeps playing: what it already holds is heard first.</summary>
    public void Seek(long frame)
    {
        lock (gate)
        {
            source.Seek(frame);
            Restart();
        }
    }

    /// <summary>
    /// Turns the source's loop on or off. What was read ahead is read again, so the change applies from the next frame
    /// handed over.
    /// </summary>
    public void SetLooping(bool looping)
    {
        lock (gate)
        {
            source.Looping = looping;
            if (!ended)
            {
                source.Seek(nextFrame);
                (chunkFrames, chunkUsed) = (0, 0);
            }
        }
    }

    /// <summary>Moves to the end, where there is nothing more to read.</summary>
    public void MoveToEnd()
    {
        lock (gate)
        {
            ended = true;
        }
    }

    /// <summary>
    /// Fills the buffer: with the file, then with the silent tail. Gives 0 after that, when the file has ended, cannot
    /// be read on, or goes on in another format.
    /// </summary>
    public int Read(Span<byte> buffer)
    {
        lock (gate)
        {
            var channels = outputFormat.Channels;
            var samples = MemoryMarshal.Cast<byte, float>(buffer);
            var wanted = samples.Length / channels;
            var done = 0;
            while (done < wanted && HasFrames() && chunkFormat == outputFormat)
            {
                if (chunkStart + chunkUsed != nextFrame)
                {
                    // The loop went back to its start.
                    nextFrame = chunkStart + chunkUsed;
                    anchors.Add((handed + done, nextFrame));
                }

                var frames = Math.Min(wanted - done, chunkFrames - chunkUsed);
                chunk.AsSpan(chunkUsed * channels, frames * channels).CopyTo(samples[(done * channels)..]);
                chunkUsed += frames;
                nextFrame += frames;
                done += frames;
            }

            var silent = Math.Min(wanted - done, tailLeft);
            samples.Slice(done * channels, silent * channels).Clear();
            tailLeft -= silent;
            done += silent;
            handed += done;
            return done * channels * sizeof(float);
        }
    }

    /// <summary>Whether a frame is waiting, reading more from the file if needed.</summary>
    private bool HasFrames()
    {
        if (ended || failure is not null)
        {
            return false;
        }

        if (chunkUsed < chunkFrames)
        {
            return true;
        }

        try
        {
            (chunkFrames, chunkUsed) = (source.Read(chunk), 0);
        }
        catch (Exception error)
        {
            // Told to the user by the player. Thrown from here it would look like a fault of the sound device.
            failure = error;
            return false;
        }

        (chunkFormat, part) = (source.Format, source.Part);

        // Only a loop moves the source by itself. Otherwise the frames follow on, whatever a reader says its place is.
        chunkStart = source.Looping ? source.Position - chunkFrames : nextFrame;
        ended = chunkFrames == 0;
        return !ended;
    }

    /// <summary>Forgets everything read, after the source has moved.</summary>
    private void Restart()
    {
        (chunkFrames, chunkUsed) = (0, 0);
        (chunkFormat, part) = (source.Format, source.Part);
        (ended, failure) = (false, null);
        nextFrame = source.Position;
        AnchorHere();
        tailLeft = TailFrames();
    }

    /// <summary>Starts counting from the frame handed over next.</summary>
    private void AnchorHere()
    {
        anchors.Clear();
        anchors.Add((handed, nextFrame));
    }

    private int TailFrames() => (int)(outputFormat.SampleRate * TailSeconds);
}
