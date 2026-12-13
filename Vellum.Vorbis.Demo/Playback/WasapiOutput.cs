// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;

namespace Vellum.Vorbis.Demo.Playback;

/// <summary>
/// The Windows sound output, in shared mode: Windows converts the sample rate and mixes surround down to the speakers
/// there are. It follows the default device when that changes or is unplugged.
/// </summary>
internal sealed class WasapiOutput : IAudioOutput
{
    private const int LatencyMilliseconds = 100;

    private readonly WasapiPlayer player;
    private long played;

    private WasapiOutput(WasapiPlayer player)
    {
        this.player = player;
        player.PlaybackStopped += (_, e) => Stopped?.Invoke(e.Exception);
    }

    /// <summary>
    /// Raised on the output's own thread.
    /// </summary>
    public event Action<Exception?>? Stopped;

    public long PlayedFrames
    {
        get
        {
            try
            {
                // A stopped player counts from 0 again: keep the furthest place seen.
                played = Math.Max(played, player.GetPosition() / player.OutputWaveFormat.BlockAlign);
            }
            catch (Exception)
            {
                // The device has gone; Stopped tells why.
            }

            return played;
        }
    }

    /// <summary>Opens the default device for a feed's format.</summary>
    public static WasapiOutput Open(IWaveProvider feed) =>
        // Away from the window's thread, which must not wait for itself, and whose context the player would capture.
        Task.Run(async () =>
        {
            var player = await new WasapiPlayerBuilder()
                .WithSharedMode()
                .WithDefaultDeviceStreamRouting()
                .WithLatency(LatencyMilliseconds)
                .BuildAsync()
                .ConfigureAwait(false);
            try
            {
                player.Init(feed);
                return new WasapiOutput(player);
            }
            catch
            {
                player.Dispose();
                throw;
            }
        }).GetAwaiter().GetResult();

    public void Start() => player.Play();

    public void Dispose() => player.Dispose();
}
