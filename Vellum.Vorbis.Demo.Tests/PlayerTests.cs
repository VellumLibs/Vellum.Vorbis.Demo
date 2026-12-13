// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Tests;

public sealed class PlayerTests : IDisposable
{
    private readonly List<FakeOutput> outputs = [];
    private readonly Player player;
    private Exception? openingFails;

    public PlayerTests() => player = new Player(
        feed =>
        {
            if (openingFails is not null)
            {
                throw openingFails;
            }

            outputs.Add(new FakeOutput(feed));
            return outputs[^1];
        },
        action => action());

    public void Dispose() => player.Dispose();

    /// <summary>A 20 s file, at 8 s when playing or paused: each gesture's new place, and whether it plays on.</summary>
    [Theory]
    [InlineData("playing", "play/pause", 8, false)]
    [InlineData("playing", "stop", 0, false)]
    [InlineData("playing", "to start", 0, true)]
    [InlineData("playing", "back", 3, true)]
    [InlineData("playing", "forward", 13, true)]
    [InlineData("playing", "to end", 20, false)]
    [InlineData("playing", "bar", 10, true)]
    [InlineData("paused", "play/pause", 8, true)]
    [InlineData("paused", "stop", 0, false)]
    [InlineData("paused", "to start", 0, false)]
    [InlineData("paused", "back", 3, false)]
    [InlineData("paused", "forward", 13, false)]
    [InlineData("paused", "to end", 20, false)]
    [InlineData("paused", "bar", 10, false)]
    [InlineData("at end", "play/pause", 0, true)]
    [InlineData("at end", "stop", 0, false)]
    [InlineData("at end", "to start", 0, false)]
    [InlineData("at end", "back", 15, false)]
    [InlineData("at end", "forward", 20, false)]
    [InlineData("at end", "to end", 20, false)]
    [InlineData("at end", "bar", 10, false)]
    public void GesturesFollowTheTable(string state, string gesture, int seconds, bool plays)
    {
        player.Load(new FakeSource((1000, 1, 20_000)));
        if (state == "at end")
        {
            outputs[^1].PlayOut();
        }
        else
        {
            outputs[^1].Play(8000);
        }

        if (state == "paused")
        {
            player.PlayOrPause();
        }

        Gesture(gesture);

        Assert.Equal(TimeSpan.FromSeconds(seconds), player.Position);
        Assert.Equal(plays, player.IsPlaying);
        Assert.Equal(plays, !outputs[^1].Disposed);
        if (plays)
        {
            Assert.Equal((seconds * 1000) + 1, outputs[^1].Play(10)[0]);
        }
    }

    [Theory]
    [InlineData(2, "back", 0, true)]
    [InlineData(18, "forward", 20, false)]
    public void StepsStopAtTheEdges(int from, string gesture, int seconds, bool plays)
    {
        player.Load(new FakeSource((1000, 1, 20_000)));
        outputs[^1].Play(from * 1000);

        Gesture(gesture);

        Assert.Equal((TimeSpan.FromSeconds(seconds), plays), (player.Position, player.IsPlaying));
    }

    [Fact]
    public void WithoutAFileEveryGestureDoesNothing()
    {
        foreach (var gesture in new[] { "play/pause", "stop", "to start", "back", "forward", "to end", "bar" })
        {
            Gesture(gesture);
        }

        Assert.Empty(outputs);
        Assert.Equal((TimeSpan.Zero, TimeSpan.Zero, false), (player.Position, player.Duration, player.IsPlaying));
    }

    [Fact]
    public void OpeningPlaysAtOnceAndClosesTheFileBefore()
    {
        var first = new FakeSource((1000, 1, 20_000));
        player.Load(first);
        outputs[0].Play(5000);

        player.Load(new FakeSource((2000, 2, 20_000)));

        Assert.True(first.Disposed);
        Assert.True(outputs[0].Disposed);
        Assert.True(outputs[1].Started);
        Assert.Equal(
            (TimeSpan.Zero, TimeSpan.FromSeconds(10), true),
            (player.Position, player.Duration, player.IsPlaying));

        // A late word from the output before must not stop the new one.
        outputs[0].Stop(new InvalidOperationException("late"));
        Assert.True(player.IsPlaying);
        Assert.Null(player.Notice);
    }

    [Fact]
    public void AFormatChangePlaysOnThroughANewOutput()
    {
        player.Load(new FakeSource((1000, 2, 3000), (2000, 1, 4000)));

        outputs[0].PlayOut();

        Assert.True(player.IsPlaying);
        Assert.Equal(2, outputs.Count);
        Assert.Equal((2000, 1), (outputs[1].Format.SampleRate, outputs[1].Format.Channels));
        Assert.Equal(TimeSpan.FromSeconds(3), player.Position);
        Assert.Equal(3001, outputs[1].Play(10)[0]);

        outputs[1].PlayOut();
        Assert.Equal((TimeSpan.FromSeconds(5), false), (player.Position, player.IsPlaying));
    }

    [Fact]
    public void AMoveMadeWhileTheEndWasPlayingOutPlaysOn()
    {
        player.Load(new FakeSource((1000, 1, 3000)));
        while (outputs[0].Play(100).Length > 0)
        {
        }

        player.ToStart();
        outputs[0].Stop(null);

        Assert.True(player.IsPlaying);
        Assert.Equal(1, outputs[^1].Play(10)[0]);
    }

    [Fact]
    public void ALostDeviceKeepsThePlaceAndSaysSo()
    {
        player.Load(new FakeSource((1000, 1, 20_000)));
        outputs[0].Play(6000);

        outputs[0].Stop(new InvalidOperationException("device gone"));

        Assert.Equal((TimeSpan.FromSeconds(6), false), (player.Position, player.IsPlaying));
        Assert.Contains("device gone", player.Notice);

        player.PlayOrPause();
        Assert.Null(player.Notice);
        Assert.Equal(6001, outputs[1].Play(10)[0]);
    }

    [Fact]
    public void WithoutADeviceTheFileStaysOpenAndSilent()
    {
        openingFails = new InvalidOperationException("no device");

        player.Load(new FakeSource((1000, 1, 20_000)));

        Assert.False(player.IsPlaying);
        Assert.NotNull(player.Source);
        Assert.Contains("no device", player.Notice);

        openingFails = null;
        player.PlayOrPause();
        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void AFileThatFailsWhilePlayingStopsWithAReason()
    {
        player.Load(new FakeSource((1000, 1, 100_000)) { FailsAt = 30_000 });

        outputs[0].PlayOut();

        Assert.False(player.IsPlaying);
        Assert.Contains("The disk is gone.", player.Notice);
    }

    [Fact]
    public void AMoveThatFailsStopsWithAReason()
    {
        var source = new FakeSource((1000, 1, 20_000));
        player.Load(source);
        source.SeekFails = true;

        player.Forward();

        Assert.False(player.IsPlaying);
        Assert.Contains("The disk is gone.", player.Notice);
    }

    [Fact]
    public void TheLoopIsOffOnOpeningAndTurnsOnAndOff()
    {
        var source = Looped();
        player.Load(source);
        Assert.True(player.CanLoop);
        Assert.False(player.IsLooping);

        player.ToggleLoop();
        outputs[0].Play(5000);

        // 0 to 3999, then 1000 frames of the loop from 1000 on.
        Assert.True(player.IsLooping);
        Assert.Equal(TimeSpan.FromSeconds(2), player.Position);

        player.PlayOrPause();
        player.PlayOrPause();
        Assert.Equal(2001, outputs[^1].Play(10)[0]);

        player.ToggleLoop();
        outputs[^1].PlayOut();
        Assert.Equal((TimeSpan.FromSeconds(10), false, false), (player.Position, player.IsPlaying, player.IsLooping));

        player.Load(Looped());
        Assert.False(player.IsLooping);
    }

    [Fact]
    public void WithoutALoopTheLoopButtonDoesNothing()
    {
        player.ToggleLoop();
        Assert.False(player.CanLoop);

        var source = new FakeSource((1000, 1, 20_000));
        player.Load(source);
        player.ToggleLoop();

        Assert.False(player.CanLoop);
        Assert.False(source.Looping);
    }

    [Fact]
    public void TheLoopButtonFollowsThePartPlaying()
    {
        var source = new FakeSource((1000, 1, 3000), (1000, 1, 3000));
        source.Loops[1] = new VorbisLoopPoints(4000, 1000);
        player.Load(source);
        Assert.False(player.CanLoop);

        player.SeekTo(TimeSpan.FromSeconds(4));

        Assert.True(player.CanLoop);
    }

    private static FakeSource Looped()
    {
        var source = new FakeSource((1000, 1, 10_000));
        source.Loops[0] = new VorbisLoopPoints(1000, 3000);
        return source;
    }

    private void Gesture(string name)
    {
        Action act = name switch
        {
            "play/pause" => player.PlayOrPause,
            "stop" => player.Stop,
            "to start" => player.ToStart,
            "back" => player.Back,
            "forward" => player.Forward,
            "to end" => player.ToEnd,
            _ => () => player.SeekTo(TimeSpan.FromSeconds(10)),
        };
        act();
    }

    [Fact]
    public void AFileCanBeLoadedWithoutPlayingIt()
    {
        var source = new FakeSource((8000, 1, 80000));
        source.Seek(16000);

        player.Load(source, play: false);

        Assert.False(player.IsPlaying);
        Assert.Empty(outputs);
        Assert.Equal(TimeSpan.FromSeconds(2), player.Position);
    }
}
