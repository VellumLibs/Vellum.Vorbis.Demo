// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>Turns the Windows order of channels, by speaker, into the order a Vorbis stream holds them in.</summary>
internal static class ChannelOrder
{
    private const Speakers FrontLeft = Speakers.FrontLeft;
    private const Speakers Center = Speakers.FrontCenter;
    private const Speakers FrontRight = Speakers.FrontRight;
    private const Speakers Lfe = Speakers.LowFrequency;
    private const Speakers BackLeft = Speakers.BackLeft;
    private const Speakers BackRight = Speakers.BackRight;
    private const Speakers BackCenter = Speakers.BackCenter;
    private const Speakers SideLeft = Speakers.SideLeft;
    private const Speakers SideRight = Speakers.SideRight;

    /// <summary>
    /// For each Vorbis channel, the channel of the format's frames it comes from; null when the format's speakers fit
    /// no layout of the Vorbis specification 4.3.9, and the channels are best left in their own order.
    /// </summary>
    public static int[]? FromWindows(AudioFormat format)
    {
        if (format.Channels <= 2)
        {
            return [.. Enumerable.Range(0, format.Channels)];
        }

        Speakers[] layout = format.Channels switch
        {
            3 => [FrontLeft, Center, FrontRight],
            4 => [FrontLeft, FrontRight, BackLeft, BackRight],
            5 => [FrontLeft, Center, FrontRight, BackLeft, BackRight],
            6 => [FrontLeft, Center, FrontRight, BackLeft, BackRight, Lfe],
            7 => [FrontLeft, Center, FrontRight, SideLeft, SideRight, BackCenter, Lfe],
            8 => [FrontLeft, Center, FrontRight, SideLeft, SideRight, BackLeft, BackRight, Lfe],
            _ => [],
        };

        // Up to 5.1 there is one rear pair, which Windows may call the back or the side speakers.
        var speakers = format.Speakers;
        if (format.Channels <= 6 && (speakers & (BackLeft | BackRight)) == 0
            && (speakers & (SideLeft | SideRight)) == (SideLeft | SideRight))
        {
            speakers = (speakers & ~(SideLeft | SideRight)) | BackLeft | BackRight;
        }

        // Windows holds the channels in the order of the mask's bits.
        var present = Enumerable.Range(0, 32).Select(bit => (Speakers)(1 << bit)).Where(s => speakers.HasFlag(s)).ToList();
        if (layout.Length == 0 || present.Count != layout.Length || layout.Any(s => !present.Contains(s)))
        {
            return null;
        }

        return [.. layout.Select(speaker => present.IndexOf(speaker))];
    }
}
