// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Tests;

public class AudioFileTests
{
    /// <summary>
    /// Vorbis channel N (from 1) is encoded with N tenths of full scale; the source must give the channels in the
    /// order of the Windows speaker mask (Vorbis specification 4.3.9 gives the order in the file).
    /// </summary>
    [Theory]
    [InlineData(1, 0x0, new[] { 1 })]
    [InlineData(2, 0x0, new[] { 1, 2 })]
    [InlineData(3, 0x7, new[] { 1, 3, 2 })]
    [InlineData(4, 0x33, new[] { 1, 2, 3, 4 })]
    [InlineData(5, 0x37, new[] { 1, 3, 2, 4, 5 })]
    [InlineData(6, 0x3F, new[] { 1, 3, 2, 6, 4, 5 })]
    [InlineData(7, 0x70F, new[] { 1, 3, 2, 7, 6, 4, 5 })]
    [InlineData(8, 0x63F, new[] { 1, 3, 2, 8, 6, 7, 4, 5 })]
    public void VorbisChannelsComeOutInWindowsSpeakerOrder(int channels, int mask, int[] expected)
    {
        var path = TestFiles.PathFor($"{channels}.ogg");
        var amplitudes = Enumerable.Range(1, channels).Select(c => c / 10f).ToArray();
        TestFiles.WriteOgg(path, (channels, 44100, TestFiles.Sine(44100, 22050, amplitudes)));

        using var source = AudioFile.Open(path);
        var samples = ReadAll(source);

        Assert.Equal(new AudioFormat(44100, channels, (Speakers)mask), source.Format);
        Assert.Equal(22050 * channels, samples.Length);
        Assert.Equal(
            expected,
            Enumerable.Range(0, channels).Select(c => (int)Math.Round(Amplitude(samples, channels, c) * 10)));
    }

    [Fact]
    public void AChainedFileTellsItsPartsAndTheirFormats()
    {
        var path = TestFiles.PathFor("chained.ogg");
        TestFiles.WriteOgg(
            path,
            (2, 44100, TestFiles.Sine(44100, 44100, 0.5f, 0.5f)),
            (1, 22050, TestFiles.Sine(22050, 22050, 0.5f)));

        using var source = AudioFile.Open(path);
        var frames = new Dictionary<(int Part, AudioFormat Format), long>();
        var buffer = new float[1000];
        while (source.Read(buffer) is > 0 and var read)
        {
            frames[(source.Part, source.Format)] = frames.GetValueOrDefault((source.Part, source.Format)) + read;
        }

        Assert.Equal(2, source.PartCount);
        Assert.Equal(2, frames.Count);
        Assert.Equal(44100, frames[(0, new AudioFormat(44100, 2, 0))]);
        Assert.Equal(22050, frames[(1, new AudioFormat(22050, 1, 0))]);
        Assert.Equal(TimeSpan.FromSeconds(2), source.Timeline.Duration);

        source.Seek(10);
        Assert.Equal((0, 44100), (source.Part, source.Format.SampleRate));
        source.Seek(44100 + 10);
        Assert.Equal((1, 22050), (source.Part, source.Format.SampleRate));
    }

    [Fact]
    public void AnOggFileWithoutPositionsIsMeasuredAndStillSeeks()
    {
        var path = TestFiles.PathFor("no-granules.ogg");
        TestFiles.WriteOgg(path, (1, 8000, TestFiles.Sine(8000, 20000, 0.5f)));
        TestFiles.RemoveGranulePositions(path);
        using (var decoder = new VorbisDecoder(File.OpenRead(path)))
        {
            Assert.Null(decoder.Length);
        }

        using var source = AudioFile.Open(path);
        Assert.Equal(0, source.Position);
        var straight = ReadAll(source);
        Assert.Equal(straight.Length, source.Timeline.Length);
        Assert.InRange(straight.Length, 20000, 30000);

        foreach (var frame in new[] { 15000, 3000 })
        {
            source.Seek(frame);
            Assert.Equal(frame, source.Position);
            Assert.Equal(straight[frame..], ReadAll(source));
        }
    }

    [Theory]
    [InlineData("music.mp3", 0)]
    [InlineData("junk-first.ogg", 3000)]
    public void OggIsToldByItsContent(string name, int junk)
    {
        var path = TestFiles.PathFor(name);
        TestFiles.WriteOgg(path, (1, 44100, TestFiles.Sine(44100, 4410, 0.5f)));
        File.WriteAllBytes(path, [.. new byte[junk], .. File.ReadAllBytes(path)]);

        using var source = AudioFile.Open(path);

        Assert.Equal("Ogg Vorbis", source.Kind);
        Assert.Equal(4410, ReadAll(source).Length);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void WavIsReadAndSoughtExactly(int bits)
    {
        var path = TestFiles.PathFor($"{bits}.wav");
        var samples = TestFiles.Sine(48000, 4800, 0.5f, 0.25f);
        var format = bits == 32 ? WaveFormat.CreateIeeeFloatWaveFormat(48000, 2) : new WaveFormat(48000, bits, 2);
        TestFiles.WriteWav(path, format, samples);

        using var source = AudioFile.Open(path);
        var read = ReadAll(source);

        Assert.Equal(("WAV", 4800L, new AudioFormat(48000, 2, 0)), (source.Kind, source.Timeline.Length, source.Format));
        Assert.Equal(samples.Length, read.Length);
        Assert.All(samples.Zip(read), pair => Assert.Equal(pair.First, pair.Second, bits == 8 ? 0.02 : 0.0001));

        source.Seek(1234);
        Assert.Equal(1234, source.Position);
        Assert.Equal(read[(1234 * 2)..], ReadAll(source));
    }

    [Fact]
    public void ACompressedWavIsLeftToWindows()
    {
        // Mu-law, where 0xFF is silence.
        var path = TestFiles.PathFor("mu-law.wav");
        using (var writer = new WaveFileWriter(path, WaveFormat.CreateMuLawFormat(8000, 1)))
        {
            writer.Write([.. Enumerable.Repeat((byte)0xFF, 8000)], 0, 8000);
        }

        using var source = AudioFile.Open(path);

        Assert.Equal(("WAV", 8000), (source.Kind, source.Format.SampleRate));
        Assert.InRange(ReadAll(source).Length, 7900, 8100);
    }

    [Fact]
    public void AFormatThatChangesUnderwayIsAFailureNotNoise()
    {
        using var source = new WaveStreamSource(new ChangingStream(), "Test");
        Assert.Equal(100, source.Read(new float[200]));

        Assert.Throws<InvalidDataException>(() => source.Read(new float[200]));
    }

    [Fact]
    public void ASurroundWavKeepsItsSpeakers()
    {
        // 5.1 with side speakers, not the usual back ones; and one that names no speakers.
        const Speakers Side = Speakers.FrontLeft | Speakers.FrontRight | Speakers.FrontCenter
            | Speakers.LowFrequency | Speakers.SideLeft | Speakers.SideRight;
        var samples = TestFiles.Sine(48000, 480, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f);
        var named = TestFiles.PathFor("side.wav");
        TestFiles.WriteWav(named, new WaveFormatExtensible(48000, 32, 6, true, 32, Side), samples);
        var unnamed = TestFiles.PathFor("unnamed.wav");
        TestFiles.WriteWav(unnamed, WaveFormat.CreateIeeeFloatWaveFormat(48000, 6), samples);

        using var first = AudioFile.Open(named);
        using var second = AudioFile.Open(unnamed);

        Assert.Equal(Side, first.Format.Speakers);
        Assert.Equal((Speakers)0x3F, second.Format.Speakers);
        Assert.Equal(samples, ReadAll(first));
    }

    [Theory]
    [InlineData("mp3", "MP3")]
    [InlineData("m4a", "M4A")]
    [InlineData("wma", "WMA")]
    [InlineData("flac", "FLAC")]
    public void WhatWindowsDecodesOpensPlaysAndSeeks(string extension, string kind)
    {
        // The name has characters that mean something in a URL. Two seconds of silence, then two of tone.
        var path = TestFiles.PathFor($"tone #1 100%25.{extension}");
        var samples = TestFiles.Sine(44100, 44100 * 4, 0.5f, 0.5f);
        samples.AsSpan(0, 44100 * 2 * 2).Clear();
        var wav = TestFiles.PathFor($"{extension}.wav");
        TestFiles.WriteWav(wav, new WaveFormat(44100, 16, 2), samples);
        TestFiles.EncodeWithWindows(wav, path, extension);

        using var source = AudioFile.Open(path);

        Assert.Equal((kind, new AudioFormat(44100, 2, 0), 1), (source.Kind, source.Format, source.PartCount));
        Assert.InRange(source.Timeline.Duration.TotalSeconds, 3.9, 4.2);

        var read = ReadAll(source);
        Assert.InRange(read.Length / 2 / 44100.0, 3.9, 4.2);
        Assert.InRange(Amplitude(read.AsSpan(44100 * 2 * 3, 44100), 2, 0), 0.45, 0.55);

        // The tone starts half a second after the place moved to.
        source.Seek((long)(44100 * 1.5));
        read = ReadAll(source);
        Assert.InRange(Array.FindIndex(read, s => Math.Abs(s) > 0.1f) / 2 / 44100.0, 0.4, 0.6);
    }

    [Fact]
    public void WhatCannotBePlayedIsRefusedWithAReason()
    {
        var empty = TestFiles.PathFor("empty.wav");
        File.WriteAllBytes(empty, []);
        var noise = TestFiles.PathFor("noise.mp3");
        var bytes = new byte[5000];
        new Random(1).NextBytes(bytes);
        File.WriteAllBytes(noise, bytes);
        var silent = TestFiles.PathFor("no-frames.wav");
        TestFiles.WriteWav(silent, new WaveFormat(44100, 16, 2), []);
        var oggSilent = TestFiles.PathFor("no-frames.ogg");
        TestFiles.WriteOgg(oggSilent, (1, 44100, []));
        var wide = TestFiles.PathFor("nine.ogg");
        TestFiles.WriteOgg(wide, (2, 44100, new float[2000]), (9, 44100, new float[9000]));
        var wideWav = TestFiles.PathFor("nine.wav");
        TestFiles.WriteWav(wideWav, new WaveFormat(44100, 16, 9), new float[9000]);
        var cut = TestFiles.PathFor("cut.ogg");
        TestFiles.WriteOgg(cut, (1, 44100, new float[2000]));
        File.WriteAllBytes(cut, File.ReadAllBytes(cut)[..200]);

        Assert.Contains("not found", Refusal(TestFiles.PathFor("missing.ogg")));
        Assert.Contains("is empty", Refusal(empty));
        Assert.Contains("cannot read", Refusal(noise));
        Assert.Contains("no audio", Refusal(silent));
        Assert.Contains("no audio", Refusal(oggSilent));
        Assert.Contains("9 channels", Refusal(wide));
        Assert.Contains("9 channels", Refusal(wideWav));
        Assert.Contains("Vorbis", Refusal(cut));
        Assert.Contains("folder", Refusal(Path.GetDirectoryName(empty)!));

        // A refused file is closed again.
        File.Delete(wide);
        File.Delete(wideWav);

        static string Refusal(string path) => Assert.Throws<AudioFileException>(() => AudioFile.Open(path)).Message;
    }

    [Fact]
    public void ADamagedOggFilePlaysWhatIsLeft()
    {
        var path = TestFiles.PathFor("damaged.ogg");
        TestFiles.WriteOgg(path, (1, 44100, TestFiles.Sine(44100, 44100 * 5, 0.5f)));
        var bytes = File.ReadAllBytes(path);
        bytes.AsSpan(bytes.Length / 2, 500).Clear();
        File.WriteAllBytes(path, bytes);

        using var source = AudioFile.Open(path);

        Assert.InRange(ReadAll(source).Length, 44100, 44100 * 5);
    }

    [Fact]
    public void EverySampleReadsToTheLengthItGives()
    {
        var samples = TestFiles.Samples();
        Assert.SkipWhen(samples.Length == 0, "No files under .samples/.");
        foreach (var path in samples)
        {
            IAudioSource source;
            try
            {
                source = AudioFile.Open(path);
            }
            catch (AudioFileException error)
            {
                // Some samples have 16 or 255 channels.
                Assert.Contains("channels. Above 8", error.Message);
                continue;
            }

            using (source)
            {
                long frames = 0;
                var buffer = new float[8192];
                while (source.Read(buffer) is > 0 and var read)
                {
                    frames += read;
                }

                Assert.True(frames == source.Timeline.Length, $"{path}: {frames} frames of {source.Timeline.Length}");
            }
        }
    }

    /// <summary>A second of silence in a kind of file Windows can write, or false where it cannot.</summary>
    internal static bool TryEncode(string path, string extension)
    {
        var wav = TestFiles.PathFor($"{extension}.wav", Path.GetFileName(Path.GetDirectoryName(path))!);
        TestFiles.WriteWav(wav, new WaveFormat(44100, 16, 2), new float[88200]);
        try
        {
            TestFiles.EncodeWithWindows(wav, path, extension);
            return true;
        }
        catch (Xunit.Sdk.SkipException)
        {
            return false;
        }
    }

    /// <summary>Makes a file with Windows' own encoders; a Windows without one skips the test.</summary>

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

    /// <summary>The amplitude of a steady sine on one channel, from its power.</summary>
    private static double Amplitude(ReadOnlySpan<float> samples, int channels, int channel)
    {
        double sum = 0;
        for (var i = channel; i < samples.Length; i += channels)
        {
            sum += samples[i] * samples[i];
        }

        return Math.Sqrt(2 * sum / (samples.Length / channels));
    }

    /// <summary>A decoder whose output turns from stereo to mono at the second read.</summary>
    private sealed class ChangingStream : WaveStream
    {
        private int reads;

        public override WaveFormat WaveFormat => WaveFormat.CreateIeeeFloatWaveFormat(48000, reads > 1 ? 1 : 2);

        public override long Length => 1_000_000;

        public override long Position { get; set; }

        public override int Read(Span<byte> buffer)
        {
            reads++;
            return buffer.Length;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
    }
}
