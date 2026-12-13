// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>
/// Reads a file's waveform in the background, from a source of its own: the one that plays belongs to the sound
/// output's thread. Loading another file stops reading the one before.
/// </summary>
/// <param name="open">Opens a source for a path.</param>
internal sealed class WaveformLoader(Func<string, IAudioSource> open) : IDisposable
{
    private CancellationTokenSource? current;

    /// <summary>The reading started last; it never fails.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <summary>Gives a waveform that fills as the file is read.</summary>
    public Waveform Load(string path)
    {
        current?.Cancel();
        var cancel = (current = new CancellationTokenSource()).Token;
        var waveform = new Waveform();
        Loading = Task.Run(() => Read(path, waveform, cancel), CancellationToken.None);
        return waveform;
    }

    public void Dispose() => current?.Cancel();

    private void Read(string path, Waveform waveform, CancellationToken cancel)
    {
        try
        {
            using var source = open(path);
            var buffer = new float[16384];
            while (!cancel.IsCancellationRequested)
            {
                var start = source.Position;
                var frames = source.Read(buffer);
                if (frames == 0)
                {
                    waveform.Finish();
                    break;
                }

                var channels = source.Format.Channels;
                waveform.Add(start, buffer.AsSpan(0, frames * channels), channels, source.Timeline);
            }
        }
        catch (Exception)
        {
            // Playing the file tells the user what is wrong with it; the picture just stops where the reading did.
            waveform.Finish(atEnd: false);
        }
    }
}
