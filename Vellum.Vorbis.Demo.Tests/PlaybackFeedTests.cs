// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Runtime.InteropServices;
using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Tests;

public class PlaybackFeedTests
{
    [Fact]
    public void TheEndIsFollowedByEnoughSilenceToBeHeard()
    {
        // The output stops at once when its feed runs dry and drops what it still holds, about 150 ms.
        var feed = new PlaybackFeed(new FakeSource((1000, 2, 10)));
        feed.BeginOutput();

        var samples = ReadAll(feed);

        Assert.Equal([1, 1, 2, 2], samples[..4]);
        Assert.Equal(10, samples[19]);
        Assert.Equal((10 + 250) * 2, samples.Length);
        Assert.All(samples[20..], s => Assert.Equal(0, s));
        Assert.True(feed.Ended);
    }

    [Fact]
    public void AFormatChangeEndsTheOutputButNotTheFeed()
    {
        var feed = new PlaybackFeed(new FakeSource((1000, 2, 10), (2000, 1, 5)));
        feed.BeginOutput();
        Assert.Equal((1000, 2), (feed.WaveFormat.SampleRate, feed.WaveFormat.Channels));
        Assert.Equal((10 + 250) * 2, ReadAll(feed).Length);
        Assert.False(feed.Ended);

        feed.BeginOutput();
        Assert.Equal((2000, 1), (feed.WaveFormat.SampleRate, feed.WaveFormat.Channels));
        Assert.Equal([11, 12, 13, 14, 15, 0], ReadAll(feed)[..6]);
        Assert.True(feed.Ended);
    }

    [Fact]
    public void PartsOfTheSameFormatPlayWithoutAGap()
    {
        var feed = new PlaybackFeed(new FakeSource((1000, 1, 3), (1000, 1, 3)));
        feed.BeginOutput();

        Assert.Equal([1, 2, 3, 4, 5, 6, 0], ReadAll(feed)[..7]);
    }

    [Fact]
    public void TheFrameHeardFollowsTheOutputNotTheReading()
    {
        var feed = new PlaybackFeed(new FakeSource((1000, 1, 5000)));
        feed.BeginOutput();
        feed.Read(new byte[300 * 4]);
        Assert.Equal(200, feed.HeardFrame(200));

        // Moved with 300 frames handed over and 200 heard: the place is the new one until those are through.
        feed.Seek(4000);
        Assert.Equal(4000, feed.HeardFrame(250));
        feed.Read(new byte[300 * 4]);
        Assert.Equal(4100, feed.HeardFrame(400));

        // Silence after the end does not count.
        ReadAll(feed);
        Assert.Equal(5000, feed.HeardFrame(100_000));
    }

    [Fact]
    public void AReadingFailureEndsTheOutputAndIsKept()
    {
        var feed = new PlaybackFeed(new FakeSource((1000, 1, 100_000)) { FailsAt = 20_000 });
        feed.BeginOutput();

        Assert.True(ReadAll(feed).Length >= 20_000);
        Assert.IsType<IOException>(feed.Failure);
        Assert.False(feed.Ended);

        feed.Seek(0);
        Assert.Null(feed.Failure);
    }

    [Fact]
    public void TheFrameHeardJumpsBackWithEachWrapOfALoop()
    {
        var source = new FakeSource((1000, 1, 5000)) { Looping = true };
        source.Loops[0] = new VorbisLoopPoints(100, 200);
        var feed = new PlaybackFeed(source);
        feed.BeginOutput();

        // 750 frames handed over: 0 to 299, then 100 to 299 twice, then 100 to 149.
        var buffer = new byte[750 * 4];
        feed.Read(buffer);
        var samples = MemoryMarshal.Cast<byte, float>(buffer.AsSpan()).ToArray();

        Assert.Equal([300, 101, 300, 101], [samples[299], samples[300], samples[499], samples[500]]);
        Assert.Equal(150, feed.NextFrame);
        Assert.Equal(50, feed.HeardFrame(50));
        Assert.Equal(299, feed.HeardFrame(299));
        Assert.Equal(100, feed.HeardFrame(300));
        Assert.Equal(250, feed.HeardFrame(650));
        Assert.Equal(120, feed.HeardFrame(720));
        Assert.Equal(150, feed.HeardFrame(100_000));
    }

    [Fact]
    public void TurningALoopOnOrOffGoesOnFromTheNextFrame()
    {
        var source = new FakeSource((1000, 1, 100_000));
        source.Loops[0] = new VorbisLoopPoints(0, 20_000);
        var feed = new PlaybackFeed(source);
        feed.BeginOutput();
        var buffer = new byte[100 * 4];
        feed.Read(buffer);

        // The source is thousands of frames ahead of what was handed over: nothing of that may be skipped.
        feed.SetLooping(true);
        feed.Read(buffer);

        Assert.True(source.Looping);
        Assert.Equal(101, MemoryMarshal.Cast<byte, float>(buffer.AsSpan())[0]);
        Assert.Equal(150, feed.HeardFrame(150));

        feed.SetLooping(false);
        feed.Read(buffer);

        Assert.False(source.Looping);
        Assert.Equal(201, MemoryMarshal.Cast<byte, float>(buffer.AsSpan())[0]);
        Assert.Equal(300, feed.NextFrame);
    }

    private static float[] ReadAll(PlaybackFeed feed)
    {
        var samples = new List<float>();
        var buffer = new byte[7 * 8];
        while (feed.Read(buffer) is > 0 and var bytes)
        {
            samples.AddRange(MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, bytes)));
        }

        return [.. samples];
    }
}
