// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;
using Vellum.Vorbis.Demo.Playback;

namespace Vellum.Vorbis.Demo.Tests;

public class PreviewTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void SavingAPreviewWritesTheBytesItPlays()
    {
        var source = TestFiles.PathFor("source.wav");
        var target = TestFiles.PathFor("target.ogg");
        TestFiles.WriteWav(source, new WaveFormat(22050, 16, 1), TestFiles.Sine(22050, 10000, 0.5f));

        var preview = Preview(source, new ExportSettings(VorbisQuality.Medium));
        preview.Save(target, Ct);

        using var bytes = new MemoryStream();
        using (var played = preview.OpenRead())
        {
            played.CopyTo(bytes);
        }

        Assert.Equal(bytes.ToArray(), File.ReadAllBytes(target));
        Assert.Equal(bytes.Length, preview.Size);
        Assert.Equal(10000 / 22050.0, preview.Duration.TotalSeconds, 6);
    }

    [Fact]
    public void APreviewOverTheLimitIsRefusedWithAReason()
    {
        var source = TestFiles.PathFor("source.wav");
        TestFiles.WriteWav(source, new WaveFormat(22050, 16, 1), TestFiles.Sine(22050, 44100, 0.5f));

        var error = Assert.Throws<ExportException>(() => EncodedPreview.Create(AudioFile.Open, source,
            new ExportSettings(VorbisQuality.Medium), null, Ct, limit: 2000));

        Assert.Contains("too large to preview", error.Message);
    }

    [Theory]
    [InlineData(0.5, null, "A", true, true)]
    [InlineData(0.5, null, "B", true, false)]
    [InlineData(0.6, null, "A", false, false)]
    [InlineData(0.5, 16000, "A", false, false)]
    public void OnlyQualityAndRateChangeHowItSounds(double quality, int? rate, string title, bool sounds, bool exactly)
    {
        var source = TestFiles.PathFor("source.wav");
        TestFiles.WriteWav(source, new WaveFormat(8000, 16, 1), TestFiles.Sine(8000, 800, 0.5f));
        var preview = Preview(source, new ExportSettings(0.5, null, [new Tag("TITLE", "A")]));

        var wanted = new ExportSettings(quality, rate, [new Tag("TITLE", title)]);

        Assert.Equal(sounds, preview.SoundsLike(wanted));
        Assert.Equal(exactly, preview.IsExactly(wanted));
    }

    [Fact]
    public void SwitchingGivesTheSameMomentOfTheEncode()
    {
        var path = TestFiles.PathFor("source.wav");
        TestFiles.WriteWav(path, new WaveFormat(44100, 16, 2), TestFiles.Sine(44100, 30000, 0.5f, 0.25f));
        var preview = Preview(path, new ExportSettings(VorbisQuality.Lowest));
        var original = ReadAll(AudioFile.Open(path));
        var encoded = Decode(preview);
        using var source = new ComparisonSource(() => AudioFile.Open(path));
        source.SetPreview(preview);

        source.Seek(12345);
        Assert.Equal(original[(12345 * 2)..(12445 * 2)], ReadFrames(source, 100));

        source.PlayEncoded = true;
        source.Seek(12345);
        Assert.Equal(encoded[(12345 * 2)..(12445 * 2)], ReadFrames(source, 100));
        Assert.Equal(12445, source.Position);
    }

    [Fact]
    public void SwitchingWhilePlayingFadesAcross()
    {
        var path = TestFiles.PathFor("source.wav");
        var samples = TestFiles.Sine(44100, 30000, 0.5f);
        TestFiles.WriteWav(path, new WaveFormat(44100, 16, 1), samples);
        var preview = Preview(path, new ExportSettings(VorbisQuality.Lowest));
        var original = ReadAll(AudioFile.Open(path));
        var encoded = Decode(preview);
        using var source = new ComparisonSource(() => AudioFile.Open(path));
        source.SetPreview(preview);
        ReadFrames(source, 1000);

        source.PlayEncoded = true;
        var read = ReadFrames(source, 2000);

        // 10 ms at 44.1 kHz: the first frame is nearly all original, and the fade is over within 441 frames.
        Assert.Equal(original[1000], read[0], 0.001f);
        Assert.Equal(encoded[1500..3000], read[500..]);
    }

    [Theory]
    [InlineData(44100, 48000)]
    [InlineData(48000, 8000)]
    public void APreviewAtAnotherRateStaysInStepAfterAMove(int sourceRate, int rate)
    {
        var path = TestFiles.PathFor($"source-{rate}.wav");
        TestFiles.WriteWav(path, new WaveFormat(sourceRate, 16, 2), TestFiles.Sine(sourceRate, 60000, 0.5f, 0.25f));
        var preview = Preview(path, new ExportSettings(VorbisQuality.Medium, rate));

        // The encode converted back in one piece, cut to the original's length.
        var expected = PcmResampler.ConvertAll(Decode(preview), 2, (uint)rate, (uint)sourceRate)[..(60000 * 2)];
        using var source = new ComparisonSource(() => AudioFile.Open(path)) { PlayEncoded = true };
        source.SetPreview(preview);

        Assert.Equal(expected, ReadAll(source));
        source.Seek(31234);
        Assert.Equal(expected[(31234 * 2)..], ReadAll(source));
        source.Seek(5);
        Assert.Equal(expected[10..210], ReadFrames(source, 100));
    }

    [Fact]
    public void EachPartOfAChainedFileIsComparedWithItsOwnEncode()
    {
        var path = TestFiles.PathFor("source.ogg");
        TestFiles.WriteOgg(path,
            (1, 44100, TestFiles.Sine(44100, 9000, 0.5f)),
            (2, 22050, TestFiles.Sine(22050, 7000, 0.5f, 0.25f)));
        var preview = Preview(path, new ExportSettings(VorbisQuality.Lowest));
        using var bytes = preview.OpenRead();
        var links = VorbisDecoder.DecodeAllLinks(bytes);
        using var source = new ComparisonSource(() => AudioFile.Open(path)) { PlayEncoded = true };
        source.SetPreview(preview);

        source.Seek(9000 + 100);

        Assert.Equal(links[1].Samples[200..400], ReadFrames(source, 100));
        source.Seek(200);
        Assert.Equal(links[0].Samples[200..300], ReadFrames(source, 100));
    }

    [Fact]
    public void SurroundChannelsKeepTheirPlacesInTheEncodedSide()
    {
        // Each speaker louder than the one before, in Windows order.
        var path = TestFiles.PathFor("surround.wav");
        float[] amplitudes = [0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f];
        TestFiles.WriteWav(path, new WaveFormatExtensible(44100, 16, 6), TestFiles.Sine(44100, 44100, amplitudes));
        var preview = Preview(path, new ExportSettings(VorbisQuality.High));
        using var source = new ComparisonSource(() => AudioFile.Open(path)) { PlayEncoded = true };
        source.SetPreview(preview);

        var read = ReadAll(source);

        for (var channel = 0; channel < 6; channel++)
        {
            var peak = Enumerable.Range(1000, 40000).Max(frame => Math.Abs(read[(frame * 6) + channel]));

            // The low-frequency channel is a full-band tone here, which the encoder may treat more roughly.
            Assert.InRange(peak, amplitudes[channel] - 0.07f, amplitudes[channel] + 0.07f);
        }
    }

    [Fact]
    public void WithoutAPreviewTheOriginalPlays()
    {
        var path = TestFiles.PathFor("source.wav");
        TestFiles.WriteWav(path, new WaveFormat(8000, 16, 1), TestFiles.Sine(8000, 800, 0.5f));
        var original = ReadAll(AudioFile.Open(path));

        using var source = new ComparisonSource(() => AudioFile.Open(path)) { PlayEncoded = true };

        Assert.Equal(original, ReadAll(source));
        Assert.Equal(800, source.Position);
    }

    // Windows finds a place in a compressed file only roughly, and the two sides must stay on the same moment.
    [Theory]
    [InlineData("mp3")]
    [InlineData("m4a")]
    [InlineData("wma")]
    [InlineData("flac")]
    public void AfterAMoveACompressedOriginalGivesWhatReadingThroughGives(string extension)
    {
        var random = new Random(1);
        var samples = new float[44100 * 4 * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)(random.NextDouble() - 0.5) * 0.5f;
        }

        var wav = TestFiles.PathFor($"{extension}.wav");
        TestFiles.WriteWav(wav, new WaveFormat(44100, 16, 2), samples);
        var path = TestFiles.PathFor($"noise.{extension}");
        TestFiles.EncodeWithWindows(wav, path, extension);
        var straight = ReadAll(AudioFile.Open(path));
        using var source = new ComparisonSource(() => AudioFile.Open(path));

        // Forward, then back.
        foreach (var frame in new[] { 100_001, 30_003 })
        {
            source.Seek(frame);
            Assert.Equal(frame, source.Position);
            Assert.Equal(straight[(frame * 2)..((frame + 1000) * 2)], ReadFrames(source, 1000));
        }
    }

    private static EncodedPreview Preview(string path, ExportSettings settings) =>
        EncodedPreview.Create(AudioFile.Open, path, settings, null, Ct);

    private static float[] Decode(EncodedPreview preview)
    {
        using var bytes = preview.OpenRead();
        return VorbisDecoder.DecodeAllLinks(bytes)[0].Samples;
    }

    private static float[] ReadFrames(IAudioSource source, int frames)
    {
        var samples = new List<float>();
        var buffer = new float[4096];
        while (frames > 0)
        {
            var channels = source.Format.Channels;
            var read = source.Read(buffer.AsSpan(0, Math.Min(buffer.Length, Math.Max(8, frames * channels))));
            if (read == 0)
            {
                break;
            }

            var take = Math.Min(read, frames);
            samples.AddRange(buffer.AsSpan(0, take * source.Format.Channels));
            frames -= take;
        }

        return [.. samples];
    }

    private static float[] ReadAll(IAudioSource source)
    {
        var samples = new List<float>();
        var buffer = new float[4096];
        while (source.Read(buffer) is > 0 and var frames)
        {
            samples.AddRange(buffer.AsSpan(0, frames * source.Format.Channels));
        }

        return [.. samples];
    }
}
