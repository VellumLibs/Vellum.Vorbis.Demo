// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Tests;

public class TimelineTests
{
    [Fact]
    public void TimeFollowsEachPartsOwnRate()
    {
        // One second at 8 kHz, then two at 48 kHz.
        var timeline = new Timeline([new(0, 8000), new(8000, 48000)], 8000 + 96000);

        Assert.Equal(TimeSpan.FromSeconds(3), timeline.Duration);
        Assert.Equal(TimeSpan.FromSeconds(0.5), timeline.TimeAt(4000));
        Assert.Equal(TimeSpan.FromSeconds(1), timeline.TimeAt(8000));
        Assert.Equal(TimeSpan.FromSeconds(2), timeline.TimeAt(8000 + 48000));
        Assert.Equal(4000, timeline.FrameAt(TimeSpan.FromSeconds(0.5)));
        Assert.Equal(8000 + 48000, timeline.FrameAt(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void EveryFrameSurvivesTheWayToTimeAndBack()
    {
        var timeline = new Timeline([new(0, 44100), new(1000, 192000)], 3000);

        for (var frame = 0; frame <= 3000; frame++)
        {
            Assert.Equal(frame, timeline.FrameAt(timeline.TimeAt(frame)));
        }
    }

    [Fact]
    public void OutsideTheFileGivesItsNearestEnd()
    {
        var timeline = new Timeline([new(0, 1000)], 2000);

        Assert.Equal(TimeSpan.Zero, timeline.TimeAt(-5));
        Assert.Equal(TimeSpan.FromSeconds(2), timeline.TimeAt(5000));
        Assert.Equal(0, timeline.FrameAt(TimeSpan.FromSeconds(-1)));
        Assert.Equal(2000, timeline.FrameAt(TimeSpan.FromSeconds(9)));
    }
}
