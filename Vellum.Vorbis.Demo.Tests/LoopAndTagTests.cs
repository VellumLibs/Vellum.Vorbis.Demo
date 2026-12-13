// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Tests;

public class LoopAndTagTests
{
    private static readonly float[] Second = TestFiles.Sine(8000, 8000, 0.5f);

    [Fact]
    public void TagsAreGivenInOrderWithRepeatsForEachPart()
    {
        var path = TestFiles.PathFor("tags.ogg");
        TestFiles.WriteTaggedOgg(
            path,
            (1, 8000, Second, new VorbisEncoderSettings { Tags = [new("ARTIST", "one"), new("artist", "two")] }),
            (1, 8000, Second, new VorbisEncoderSettings { Tags = [new("TITLE", "next")] }));

        using var source = AudioFile.Open(path);

        var vendor = source.TagsOf(0)!.Vendor;
        Assert.Equal([new Tag("ARTIST", "one"), new Tag("artist", "two"), new Tag("ENCODER", vendor)], source.TagsOf(0)!.Entries);
        Assert.Equal([new Tag("TITLE", "next"), new Tag("ENCODER", vendor)], source.TagsOf(1)!.Entries);
        Assert.NotEmpty(vendor);
    }

    [Fact]
    public void LoopsAreGivenInWholeFileFrames()
    {
        var path = TestFiles.PathFor("loops.ogg");
        TestFiles.WriteTaggedOgg(
            path,
            (1, 8000, Second, new VorbisEncoderSettings()),
            (1, 8000, Second, new VorbisEncoderSettings { LoopPoints = new VorbisLoopPoints(1000, 2000) }));

        using var source = AudioFile.Open(path);

        Assert.Null(source.LoopOf(0));
        Assert.Equal(new VorbisLoopPoints(9000, 2000), source.LoopOf(1));
    }

    [Fact]
    public void AFileOfAnotherKindHasNeitherTagsNorALoop()
    {
        var path = TestFiles.PathFor("plain.wav");
        TestFiles.WriteWav(path, WaveFormat.CreateIeeeFloatWaveFormat(8000, 1), Second);

        using var source = AudioFile.Open(path);

        Assert.Null(source.TagsOf(0));
        Assert.Null(source.LoopOf(0));
    }

    [Theory]
    [InlineData(1000, 3000)] // longer than one read
    [InlineData(100, 50)] // much shorter than one read
    public void ALoopingSourceRepeatsTheRegionAndNoReadCrossesItsEnd(int start, int length)
    {
        var path = TestFiles.PathFor($"looping-{length}.ogg");
        TestFiles.WriteTaggedOgg(path, (1, 8000, Second, new VorbisEncoderSettings { LoopPoints = new VorbisLoopPoints(start, length) }));
        using var source = AudioFile.Open(path);
        var straight = Read(source, 8000);
        source.Seek(0);
        source.Looping = true;

        var looped = new List<float>();
        var buffer = new float[1024];
        while (looped.Count < start + (3 * length))
        {
            var frames = source.Read(buffer);
            Assert.True(frames > 0);

            // Each read is one unbroken stretch, ending where the position says.
            var from = source.Position - frames;
            Assert.Equal(straight[(int)from..(int)source.Position], buffer[..frames]);
            Assert.True(source.Position <= start + length);
            looped.AddRange(buffer[..frames]);
        }

        var region = straight[start..(start + length)];
        Assert.Equal([.. straight[..start], .. region, .. region, .. region], looped[..(start + (3 * length))]);
    }

    [Fact]
    public void ALoopTurnedOffRunsIntoTheTail()
    {
        var path = TestFiles.PathFor("tail.ogg");
        TestFiles.WriteTaggedOgg(path, (1, 8000, Second, new VorbisEncoderSettings { LoopPoints = new VorbisLoopPoints(1000, 2000) }));
        using var source = AudioFile.Open(path);
        source.Looping = true;
        Read(source, 4000);
        Assert.Equal(2000, source.Position);

        source.Looping = false;

        Assert.Equal(6000, Read(source, int.MaxValue).Length);
        Assert.Equal(8000, source.Position);
    }

    /// <summary>Reads until that many frames are read or the source ends.</summary>
    private static float[] Read(IAudioSource source, int frames)
    {
        var all = new List<float>();
        var buffer = new float[512];
        while (all.Count < frames && source.Read(buffer.AsSpan(0, Math.Min(buffer.Length, Math.Max(AudioFormat.MaxChannels, frames - all.Count)))) is > 0 and var read)
        {
            all.AddRange(buffer[..read]);
        }

        return [.. all];
    }
}
