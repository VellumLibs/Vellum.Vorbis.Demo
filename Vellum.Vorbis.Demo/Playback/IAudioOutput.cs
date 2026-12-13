// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>A sound output that plays one <see cref="PlaybackFeed"/> until it ends.</summary>
internal interface IAudioOutput : IDisposable
{
    /// <summary>Sample frames heard since the output was started.</summary>
    long PlayedFrames { get; }

    /// <summary>
    /// Playing has ended by itself: with no exception when the feed had no more, otherwise with what went wrong. May
    /// be raised on any thread.
    /// </summary>
    event Action<Exception?>? Stopped;

    /// <summary>Begins playing.</summary>
    void Start();
}
