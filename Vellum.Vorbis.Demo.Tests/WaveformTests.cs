// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Tests;

public class WaveformTests
{
    [Fact]
    public void EachColumnIsTheLoudestSampleOfAnyChannel()
    {
        var waveform = new Waveform();
        var timeline = new Timeline([new TimelinePart(0, 1000)], 4);

        // Four stereo frames: the second channel is the louder one in the third, and negative.
        waveform.Add(0, [0.1f, 0, 0.2f, 0, 0.1f, -0.9f, 2f, 0], 2, timeline);
        waveform.Finish();

        Assert.Equal([0.1f, 0.2f, 0.9f, 1f], Columns(waveform, 4));
        Assert.Equal([0.2f, 1f], Columns(waveform, 2));
    }

    [Fact]
    public void ColumnsAreTimeNotFrames()
    {
        // One second at 1 kHz, then one second at 2 kHz: each is half of the bar.
        var waveform = new Waveform();
        var timeline = new Timeline([new TimelinePart(0, 1000), new TimelinePart(1000, 2000)], 3000);

        waveform.Add(0, Enumerable.Repeat(0.25f, 1000).ToArray(), 1, timeline);
        waveform.Add(1000, Enumerable.Repeat(0.75f, 2000).ToArray(), 1, timeline);
        waveform.Finish();

        Assert.Equal([0.25f, 0.25f, 0.75f, 0.75f], Columns(waveform, 4));
    }

    [Fact]
    public void ColumnsNotReachedYetHaveNoPeak()
    {
        var waveform = new Waveform();
        var timeline = new Timeline([new TimelinePart(0, 1000)], 1000);

        waveform.Add(0, Enumerable.Repeat(0.5f, 500).ToArray(), 1, timeline);

        Assert.Equal([0.5f, null, null], [waveform.Peak(0, 4), waveform.Peak(2, 4), waveform.Peak(3, 4)]);
        Assert.False(waveform.Finished);
    }

    [Fact]
    public async Task TheFileIsReadFromASecondSourceThatIsClosedAfter()
    {
        var source = new FakeSource((1000, 1, 5000));
        using var loader = new WaveformLoader(_ => source);

        var waveform = loader.Load("any");
        await loader.Loading;

        Assert.True(waveform.Finished);
        Assert.True(source.Disposed);
        Assert.Equal(1f, waveform.Peak(3, 4));
    }

    [Fact]
    public async Task OpeningAnotherFileStopsReadingTheOneBefore()
    {
        using var release = new ManualResetEventSlim();
        var first = new FakeSource((1000, 1, 1_000_000));
        var second = new FakeSource((1000, 1, 100));
        using var loader = new WaveformLoader(path =>
        {
            if (path == "first")
            {
                release.Wait();
                return first;
            }

            return second;
        });

        var stale = loader.Load("first");
        var reading = loader.Loading;
        loader.Load("second");
        release.Set();
        await reading;
        await loader.Loading;

        Assert.True(first.Disposed);
        Assert.Equal(0, first.Position);
        Assert.False(stale.Finished);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFileThatCannotBeReadKeepsWhatWasDrawn(bool opens)
    {
        using var loader = new WaveformLoader(_ => opens
            ? new FakeSource((1000, 1, 100_000)) { FailsAt = 50_000 }
            : throw new AudioFileException("gone"));

        var waveform = loader.Load("any");
        await loader.Loading;

        Assert.True(waveform.Finished);
        Assert.Equal(opens ? 1f : null, waveform.Peak(0, 4));
    }

    private static float?[] Columns(Waveform waveform, int columns) =>
        [.. Enumerable.Range(0, columns).Select(column => waveform.Peak(column, columns))];
}
