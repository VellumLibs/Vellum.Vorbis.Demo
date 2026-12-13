// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Tests;

public class ExportPlanTests
{
    private static readonly AudioFormat Stereo = new(44100, 2, 0);

    private static readonly Dictionary<string, string> NewTitle = new() { ["TITLE"] = "New" };

    [Fact]
    public void AnOggFileStartsWithItsOwnTagsAndWarnsOfTheLoss()
    {
        var plan = new ExportPlan("a.ogg", isVorbis: true, Stereo, partCount: 1,
            new FileTags("x", [new("TITLE", "Old"), new("MOOD", "calm")]), _ => [new("TITLE", "Windows")]);

        var settings = plan.Settings(level: 3, sampleRate: 48000, NewTitle);

        Assert.Equal("Old", TagFields.Shown(plan.Entries, "TITLE"));
        Assert.Contains("loses some quality", Assert.Single(plan.Notes));
        Assert.Equal((VorbisQuality.High, 48000), (settings.Quality, settings.SampleRate));
        Assert.Equal([new("TITLE", "New"), new("MOOD", "calm")], settings.Tags!);
    }

    [Fact]
    public void AnotherKindOfFileStartsWithTheTagsWindowsGives()
    {
        var plan = new ExportPlan("a.mp3", isVorbis: false, Stereo, partCount: 1, null, _ => [new("TITLE", "Windows")]);

        Assert.Equal("Windows", TagFields.Shown(plan.Entries, "TITLE"));
        Assert.Empty(plan.Notes);
    }

    [Fact]
    public void AChainedFileKeepsEveryPartsTags()
    {
        var plan = new ExportPlan("a.ogg", isVorbis: true, Stereo, partCount: 2, new FileTags("x", []), _ => []);

        Assert.True(plan.IsChained);
        Assert.Null(plan.Settings(level: 2, sampleRate: null, NewTitle).Tags);
    }

    [Fact]
    public void SpeakersWithNoVorbisLayoutAreSaidToKeepTheirOrder()
    {
        var odd = new AudioFormat(48000, 3, Speakers.FrontLeft | Speakers.FrontRight | Speakers.LowFrequency);

        var plan = new ExportPlan("a.wav", isVorbis: false, odd, partCount: 1, null, _ => []);

        Assert.Contains("channels are written in the file's order", Assert.Single(plan.Notes));
    }
}
