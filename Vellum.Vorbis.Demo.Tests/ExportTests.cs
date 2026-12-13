// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Tests;

public class ExportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void AnOggFileKeepsItsLengthTagsAndLoop()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteTaggedOgg(source, (2, 22050, TestFiles.Sine(22050, 10000, 0.5f, 0.25f), new VorbisEncoderSettings
        {
            Tags = [new("ARTIST", "One"), new("ARTIST", "Two"), new("MOOD", "calm")],
            LoopPoints = new VorbisLoopPoints(1000, 2000),
        }));
        var progress = new Reports();

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.Medium), progress, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        Assert.Equal(10000, decoder.Length);
        Assert.Equal(22050u, decoder.Info.SampleRate);
        Assert.Equal(["One", "Two"], decoder.Links[0].Comments.GetValues("ARTIST"));
        Assert.Equal("calm", decoder.Links[0].Comments.GetFirstValue("MOOD"));
        Assert.Equal(new VorbisLoopPoints(1000, 2000), decoder.Links[0].LoopPoints);
        Assert.Equal(1, progress.Values[^1]);
        Assert.Equal(progress.Values.Order(), progress.Values);
    }

    [Fact]
    public void TheExportNamesThisEncoderNotTheSourcesOne()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteTaggedOgg(source, (1, 22050, TestFiles.Sine(22050, 3000, 0.5f), new VorbisEncoderSettings
        {
            Tags = [new("encoder", "Another encoder"), new("ENCODED_BY", "A person")],
        }));

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.Medium), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        var comments = decoder.Links[0].Comments;
        Assert.StartsWith("Vellum.Vorbis", comments.Vendor);
        Assert.Equal([comments.Vendor], comments.GetValues("ENCODER"));
        Assert.Equal("A person", comments.GetFirstValue("ENCODED_BY"));
    }

    [Fact]
    public void GivenTagsReplaceTheFilesOwnButNotItsLoop()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteTaggedOgg(source, (1, 22050, TestFiles.Sine(22050, 5000, 0.5f), new VorbisEncoderSettings
        {
            Tags = [new("TITLE", "Old")],
            LoopPoints = new VorbisLoopPoints(10, 20),
        }));

        Exporter.Export(AudioFile.Open, source, target,
            new ExportSettings(VorbisQuality.Low, Tags: [new("TITLE", "New"), new(null, "nameless"), new("loopstart", "99")]), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        Assert.Equal(["New"], decoder.Links[0].Comments.GetValues("TITLE"));
        Assert.Equal(["10"], decoder.Links[0].Comments.GetValues("LOOPSTART"));
        Assert.Equal(new VorbisLoopPoints(10, 20), decoder.Links[0].LoopPoints);
    }

    [Fact]
    public void ANewSampleRateMovesTheLengthAndTheLoopWithIt()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteTaggedOgg(source, (1, 22050, TestFiles.Sine(22050, 10000, 0.5f), new VorbisEncoderSettings
        {
            LoopPoints = new VorbisLoopPoints(1000, 2000),
        }));

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.Medium, 44100), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        Assert.Equal(44100u, decoder.Info.SampleRate);
        Assert.Equal(20000, decoder.Length);
        Assert.Equal(new VorbisLoopPoints(2000, 4000), decoder.Links[0].LoopPoints);
    }

    [Fact]
    public void ALoopThatEndsWithTheAudioDoesNotFadeThereWhenTheRateChanges()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");

        // A whole number of waves, at their peak where the loop joins.
        var wave = Enumerable.Range(0, 22050).Select(i => 0.5f * MathF.Cos(2 * MathF.PI * 440 * i / 22050)).ToArray();
        TestFiles.WriteTaggedOgg(source, (1, 22050, wave, new VorbisEncoderSettings
        {
            Quality = VorbisQuality.NearLossless,
            LoopPoints = new VorbisLoopPoints(0, 22050),
        }));

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.NearLossless, 44100), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        Assert.Equal(44100, decoder.Length);
        decoder.Seek(44099);
        var last = new float[1];
        Assert.Equal(1, decoder.Read(last));
        Assert.InRange(last[0], 0.46f, 0.52f);
    }

    [Fact]
    public void AChainedFileStaysChainedWithEachPartsOwnTagsAndLoop()
    {
        var source = TestFiles.PathFor("source.ogg");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteTaggedOgg(source,
            (1, 22050, TestFiles.Sine(22050, 3000, 0.5f), new VorbisEncoderSettings { Tags = [new("TITLE", "First")] }),
            (2, 44100, TestFiles.Sine(44100, 4000, 0.5f, 0.5f), new VorbisEncoderSettings
            {
                Tags = [new("TITLE", "Second")],
                LoopPoints = new VorbisLoopPoints(500, 1000),
            }));

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.Medium, 44100), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        Assert.Equal(2, decoder.Links.Count);
        Assert.Equal([1, 2], decoder.Links.Select(l => l.Info.Channels));
        Assert.Equal([44100u, 44100u], decoder.Links.Select(l => l.Info.SampleRate));
        Assert.Equal(["First", "Second"], decoder.Links.Select(l => l.Comments.GetFirstValue("TITLE")));
        Assert.Null(decoder.Links[0].LoopPoints);
        // The second link starts at frame 6000, and the decoder counts its loop over the whole file.
        Assert.Equal(new VorbisLoopPoints(6500, 1000), decoder.Links[1].LoopPoints);
        Assert.Equal(10000, decoder.Length);
    }

    [Fact]
    public void SurroundChannelsAreWrittenInVorbisOrder()
    {
        var source = TestFiles.PathFor("source.wav");
        var target = TestFiles.PathFor("target.ogg");

        // FL, FR, FC, LFE, SL, SR: the order of the mask's bits.
        TestFiles.WriteWav(source,
            new WaveFormatExtensible(48000, 32, 6, true, 32,
                Speakers.FrontLeft | Speakers.FrontRight | Speakers.FrontCenter | Speakers.LowFrequency
                | Speakers.SideLeft | Speakers.SideRight),
            TestFiles.Sine(48000, 24000, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f));

        Exporter.Export(AudioFile.Open, source, target, new ExportSettings(VorbisQuality.High), null, Ct);

        using var decoder = new VorbisDecoder(File.OpenRead(target));
        var samples = new float[24000 * 6];
        var filled = 0;
        while (decoder.Read(samples.AsSpan(filled)) is > 0 and var frames)
        {
            filled += frames * 6;
        }

        // FL, C, FR, rear (here side) left and right, LFE (Vorbis specification 4.3.9).
        float[] expected = [0.1f, 0.3f, 0.2f, 0.5f, 0.6f, 0.4f];
        for (var channel = 0; channel < 6; channel++)
        {
            var power = Enumerable.Range(1000, 20000).Average(frame => (double)samples[(frame * 6) + channel] * samples[(frame * 6) + channel]);
            Assert.InRange(Math.Sqrt(2 * power), expected[channel] - 0.04, expected[channel] + 0.04);
        }
    }

    [Fact]
    public void CancellingLeavesNoFileAndAnExistingOneAsItWas()
    {
        var target = TestFiles.PathFor("target.ogg");
        File.WriteAllText(target, "old");
        using var cancel = new CancellationTokenSource();
        var progress = new Reports { Then = cancel.Cancel };

        Assert.ThrowsAny<OperationCanceledException>(() => Exporter.Export(
            _ => new FakeSource((8000, 1, 100_000)), "in", target, new ExportSettings(VorbisQuality.Low), progress, cancel.Token));

        Assert.Equal("old", File.ReadAllText(target));
        Assert.Equal([target], Directory.GetFiles(Path.GetDirectoryName(target)!));
    }

    [Fact]
    public void AReadThatFailsLeavesNoFileAndSaysSo()
    {
        var target = TestFiles.PathFor("target.ogg");
        File.Delete(target);

        var error = Assert.Throws<ExportException>(() => Exporter.Export(
            _ => new FakeSource((8000, 1, 100_000)) { FailsAt = 20_000 }, "in", target,
            new ExportSettings(VorbisQuality.Low), null, Ct));

        Assert.Contains("The disk is gone.", error.Message);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(target)!));
    }

    [Fact]
    public void ARateTheResamplerRefusesIsToldAsAFailure()
    {
        var target = TestFiles.PathFor("target.ogg");

        Assert.Throws<ExportException>(() => Exporter.Export(
            _ => new FakeSource((1, 1, 10)), "in", target, new ExportSettings(VorbisQuality.Low, 48000), null, Ct));
    }

    [Theory]
    [InlineData("same.ogg", "same.ogg", false)]
    [InlineData("same.ogg", "SAME.OGG", false)]
    [InlineData("same.ogg", "other.ogg", true)]
    [InlineData("same.ogg", "", false)]
    [InlineData("same.ogg", "missing/other.ogg", false)]
    public void ATargetIsRefusedWhenItCannotBeSavedThere(string source, string target, bool allowed)
    {
        var folder = Path.GetDirectoryName(TestFiles.PathFor(source))!;

        var refusal = ExportChoices.Refusal(Path.Combine(folder, source), target.Length == 0 ? "" : Path.Combine(folder, target));

        Assert.Equal(allowed, refusal is null);
    }

    [Theory]
    [InlineData("song.wav", "song.ogg")]
    [InlineData("song.ogg", "song (export).ogg")]
    [InlineData("song.OGG", "song (export).ogg")]
    public void TheNameOfferedIsNeverTheOpenFiles(string source, string offered) =>
        Assert.Equal(Path.Combine("C:\\music", offered), ExportChoices.DefaultTarget(Path.Combine("C:\\music", source)));

    [Theory]
    [InlineData(3, 0x7, "0,2,1")]
    [InlineData(4, 0x33, "0,1,2,3")]
    [InlineData(4, 0x603, "0,1,2,3")]
    [InlineData(5, 0x37, "0,2,1,3,4")]
    [InlineData(6, 0x3F, "0,2,1,4,5,3")]
    [InlineData(6, 0x60F, "0,2,1,4,5,3")]
    [InlineData(7, 0x70F, "0,2,1,5,6,4,3")]
    [InlineData(8, 0x63F, "0,2,1,6,7,4,5,3")]
    [InlineData(2, 0, "0,1")]
    public void EachVorbisChannelIsTakenFromItsSpeaker(int channels, int mask, string expected) =>
        Assert.Equal(expected, string.Join(',', ChannelOrder.FromWindows(new AudioFormat(48000, channels, (Speakers)mask))!));

    [Theory]
    [InlineData(4, 0x107)]
    [InlineData(6, 0x63F)]
    [InlineData(3, 0xB)]
    public void SpeakersVorbisHasNoLayoutForGiveNoOrder(int channels, int mask) =>
        Assert.Null(ChannelOrder.FromWindows(new AudioFormat(48000, channels, (Speakers)mask)));

    [Fact]
    public void ATagFieldShowsEveryValueOfItsName()
    {
        List<Tag> entries = [new("artist", "One"), new("TITLE", "Song"), new("ARTIST", "Two")];

        Assert.Equal("One; Two", TagFields.Shown(entries, "ARTIST"));
        Assert.Equal("", TagFields.Shown(entries, "ALBUM"));
    }

    [Fact]
    public void OnlyChangedFieldsChangeTheTags()
    {
        List<Tag> entries = [new("artist", "One"), new("GENRE", "Old"), new("MOOD", "calm"), new("ARTIST", "Two"), new("DATE", "1999")];
        var changed = new Dictionary<string, string> { ["GENRE"] = "New", ["DATE"] = "", ["ALBUM"] = "Added" };

        var edited = TagFields.Edit(entries, changed);

        Assert.Equal([new("artist", "One"), new("GENRE", "New"), new("MOOD", "calm"), new("ARTIST", "Two"), new("ALBUM", "Added")], edited);
    }

    [Theory]
    [InlineData("mp3")]
    [InlineData("m4a")]
    [InlineData("wma")]
    [InlineData("flac")]
    public void TagsOfOtherFormatsAreReadThroughWindows(string extension)
    {
        var path = TestFiles.PathFor($"tagged.{extension}");
        Assert.SkipUnless(AudioFileTests.TryEncode(path, extension), "Windows has no encoder for this here.");
        List<Tag> written = [new("TITLE", "A song"), new("ARTIST", "Someone"), new("ALBUM", "A record"),
            new("DATE", "1999"), new("GENRE", "Folk"), new("TRACKNUMBER", "7"), new("DESCRIPTION", "Told")];
        Assert.SkipUnless(WindowsTagWriter.TryWrite(path, written), "Windows cannot write tags to this kind here.");

        var read = WindowsTags.Read(path);

        Assert.Equal(written.OrderBy(t => t.Name), read.OrderBy(t => t.Name));
    }

    [Fact]
    public void AFileWithoutTagsOrUnknownToWindowsGivesNone()
    {
        Assert.Empty(WindowsTags.Read(TestFiles.PathFor("missing.mp3")));
    }

    /// <summary>Keeps what was reported, on the thread that reported it.</summary>
    private sealed class Reports : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public Action? Then { get; init; }

        public void Report(double value)
        {
            Values.Add(value);
            Then?.Invoke();
        }
    }
}
