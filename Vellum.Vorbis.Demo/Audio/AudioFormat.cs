// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>The shape of interleaved float samples: rate, channel count and which speaker each channel is for.</summary>
/// <param name="SampleRate">Sample frames per second.</param>
/// <param name="Channels">Samples in a frame.</param>
/// <param name="Speakers">The speakers, in the channels' order; none for mono and stereo, which need no mask.</param>
internal readonly record struct AudioFormat(int SampleRate, int Channels, Speakers Speakers)
{
    /// <summary>The most channels with a known speaker layout, in Vorbis and in Windows.</summary>
    public const int MaxChannels = 8;

    /// <summary>The format with the usual Windows speakers for its channel count, up to <see cref="MaxChannels"/>.</summary>
    public static AudioFormat WithUsualSpeakers(int sampleRate, int channels) => new(sampleRate, channels, channels switch
    {
        3 => Speakers.Stereo | Speakers.FrontCenter,
        4 => Speakers.Quad,
        5 => Speakers.Quad | Speakers.FrontCenter,
        6 => Speakers.Quad | Speakers.FrontCenter | Speakers.LowFrequency,
        7 => Speakers.Stereo | Speakers.FrontCenter | Speakers.LowFrequency
            | Speakers.BackCenter | Speakers.SideLeft | Speakers.SideRight,
        8 => Speakers.Quad | Speakers.FrontCenter | Speakers.LowFrequency | Speakers.SideLeft | Speakers.SideRight,
        _ => Speakers.None,
    });

    /// <summary>The same format as NAudio describes it to Windows.</summary>
    public WaveFormat ToWaveFormat() => Speakers == Speakers.None
        ? WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels)
        : new WaveFormatExtensible(SampleRate, 32, Channels, true, 32, Speakers);
}
