// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>
/// Plays one file at a time: what the transport buttons, the keys and the progress bar do. Moving never changes
/// whether it plays, except that reaching the end stops. A sound output exists only while playing, so a paused player
/// holds no device. All members belong to one thread, the window's.
/// </summary>
/// <param name="openOutput">Opens a sound output for a feed; throws when there is none.</param>
/// <param name="post">Runs an action on the player's thread, for word from the output's.</param>
internal sealed class Player(Func<IWaveProvider, IAudioOutput> openOutput, Action<Action> post) : IDisposable
{
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(5);

    private PlaybackFeed? feed;
    private IAudioOutput? output;

    /// <summary>Something other than the position has changed.</summary>
    public event Action? Changed;

    /// <summary>The open file, disposed by the player when another is loaded.</summary>
    public IAudioSource? Source { get; private set; }

    public bool IsPlaying => output is not null;

    /// <summary>Whether the part playing has a loop.</summary>
    public bool CanLoop => Source?.LoopOf(Current.Part) is not null;

    public bool IsLooping => Source?.Looping ?? false;

    /// <summary>What went wrong last, for the user; null after the next gesture.</summary>
    public string? Notice { get; private set; }

    /// <summary>The format being played, and the part of the file it belongs to.</summary>
    public (AudioFormat Format, int Part) Current => feed?.Current ?? default;

    /// <summary>The place in the file being heard, or where play would go on.</summary>
    public TimeSpan Position => Source?.Timeline.TimeAt(Frame) ?? TimeSpan.Zero;

    public TimeSpan Duration => Source?.Timeline.Duration ?? TimeSpan.Zero;

    private long Frame => feed is null ? 0 : output is null ? feed.NextFrame : feed.HeardFrame(output.PlayedFrames);

    /// <summary>Closes the file before and takes this one, from where it stands: its start, when just opened.</summary>
    /// <param name="play">Whether to play it at once.</param>
    public void Load(IAudioSource source, bool play = true)
    {
        CloseOutput();
        Source?.Dispose();
        Source = source;
        feed = new PlaybackFeed(source);
        Notice = null;
        if (play)
        {
            OpenOutput();
        }

        Changed?.Invoke();
    }

    /// <summary>Pauses, or plays from here; at the end, from the start.</summary>
    public void PlayOrPause() => Act(() =>
    {
        if (IsPlaying)
        {
            // What the output holds but has not played is read again later, so nothing is lost.
            var heard = Frame;
            CloseOutput();
            MoveTo(heard);
            return;
        }

        if (feed!.Ended)
        {
            MoveTo(0);
        }

        OpenOutput();
    });

    /// <summary>Stops and goes to the start.</summary>
    public void Stop() => Act(() =>
    {
        CloseOutput();
        MoveTo(0);
    });

    public void ToStart() => Act(() => MoveTo(0));

    public void Back() => SeekTo(Position - Step);

    public void Forward() => SeekTo(Position + Step);

    public void ToEnd() => Act(() => MoveTo(long.MaxValue));

    /// <summary>Moves to a time; one outside the file means its nearest end.</summary>
    public void SeekTo(TimeSpan time) => Act(() => MoveTo(Source!.Timeline.FrameAt(time)));

    /// <summary>Turns endless looping on or off, if the part playing has a loop.</summary>
    public void ToggleLoop()
    {
        if (!CanLoop)
        {
            return;
        }

        Act(() =>
        {
            try
            {
                feed!.SetLooping(!Source!.Looping);
            }
            catch (Exception error)
            {
                CannotRead(error);
            }
        });
    }

    public void Dispose()
    {
        CloseOutput();
        Source?.Dispose();
        (Source, feed) = (null, null);
    }

    /// <summary>Carries out a gesture, if there is a file.</summary>
    private void Act(Action gesture)
    {
        if (Source is null)
        {
            return;
        }

        Notice = null;
        gesture();
        Changed?.Invoke();
    }

    private void MoveTo(long frame)
    {
        if (frame >= Source!.Timeline.Length)
        {
            CloseOutput();
            feed!.MoveToEnd();
            return;
        }

        try
        {
            feed!.Seek(frame);
        }
        catch (Exception error)
        {
            CannotRead(error);
        }
    }

    private void CannotRead(Exception error)
    {
        CloseOutput();
        Notice = $"The file could not be read: {error.Message}";
    }

    private void OpenOutput()
    {
        try
        {
            feed!.BeginOutput();
            var opened = openOutput(feed);
            output = opened;
            opened.Stopped += error => post(() => OnStopped(opened, error));
            opened.Start();
        }
        catch (Exception error)
        {
            CloseOutput();
            Notice = $"The sound output could not be opened: {error.Message}";
        }
    }

    private void CloseOutput()
    {
        var closing = output;
        output = null;
        closing?.Dispose();
    }

    private void OnStopped(IAudioOutput stopped, Exception? error)
    {
        // Word from an output already closed comes too late to matter.
        if (stopped != output)
        {
            return;
        }

        var heard = Frame;
        var failure = feed!.Failure;
        CloseOutput();
        if (failure is not null || error is not null)
        {
            MoveTo(heard);
            Notice = failure is not null
                ? $"The file could not be read any further: {failure.Message}"
                : $"The sound output stopped: {error!.Message}";
        }
        else if (!feed.Ended)
        {
            // The file goes on in another format, or was moved while its end was playing out.
            OpenOutput();
        }

        Changed?.Invoke();
    }
}
