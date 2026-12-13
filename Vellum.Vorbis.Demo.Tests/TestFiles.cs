// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace Vellum.Vorbis.Demo.Tests;

/// <summary>Makes small audio files for the tests, in the demo's scratch folder.</summary>
internal static class TestFiles
{
    /// <summary>A path in a folder of the calling test's own.</summary>
    public static string PathFor(string name, [CallerMemberName] string test = "") =>
        Path.Combine(Directory.CreateDirectory(Path.Combine(Root().FullName, ".scratch", "tests", "demo", test)).FullName, name);

    /// <summary>
    /// The sample files of the machine's own, or none: they are not part of the repository. They are looked for in
    /// <c>.samples/</c> in the demo's folder, or in the folder above it where the demo is part of a larger one.
    /// </summary>
    public static string[] Samples()
    {
        var root = Root();
        var folder = new[] { root, root.Parent }
            .Select(parent => Path.Combine(parent?.FullName ?? root.FullName, ".samples"))
            .FirstOrDefault(Directory.Exists);
        return folder is not null
            ? [.. new[] { "*.ogg", "*.wav" }.SelectMany(type => Directory.GetFiles(folder, type, SearchOption.AllDirectories))]
            : [];
    }

    private static DirectoryInfo Root()
    {
        var demo = new DirectoryInfo(AppContext.BaseDirectory);
        while (demo is not null && !File.Exists(Path.Combine(demo.FullName, "Vellum.Vorbis.Demo.slnx")))
        {
            demo = demo.Parent;
        }

        return demo
            ?? throw new InvalidOperationException("The demo's folder was not found above the test output.");
    }

    /// <summary>A 440 Hz sine on every channel, with an amplitude for each.</summary>
    public static float[] Sine(int sampleRate, int frames, params float[] amplitudes)
    {
        var channels = amplitudes.Length;
        var samples = new float[frames * channels];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = amplitudes[i % channels] * MathF.Sin(2 * MathF.PI * 440 * (i / channels) / sampleRate);
        }

        return samples;
    }

    /// <summary>Writes an Ogg Vorbis file, chained when there is more than one link.</summary>
    public static void WriteOgg(string path, params (int Channels, int Rate, float[] Samples)[] links)
    {
        using var encoder = new VorbisEncoder(File.Create(path), links[0].Channels, (uint)links[0].Rate);
        encoder.Write(links[0].Samples);
        foreach (var (channels, rate, samples) in links.Skip(1))
        {
            encoder.StartNextLink(channels, (uint)rate);
            encoder.Write(samples);
        }
    }

    /// <summary>Writes an Ogg Vorbis file whose links have tags or loop points of their own.</summary>
    public static void WriteTaggedOgg(string path, params (int Channels, int Rate, float[] Samples, VorbisEncoderSettings Settings)[] links)
    {
        using var encoder = new VorbisEncoder(File.Create(path), links[0].Channels, (uint)links[0].Rate, links[0].Settings);
        encoder.Write(links[0].Samples);
        foreach (var (channels, rate, samples, settings) in links.Skip(1))
        {
            encoder.StartNextLink(channels, (uint)rate, settings);
            encoder.Write(samples);
        }
    }

    public static void WriteWav(string path, WaveFormat format, float[] samples)
    {
        using var writer = new WaveFileWriter(path, format);
        if (format.BitsPerSample == 8)
        {
            // Unsigned, with 128 as silence.
            writer.Write([.. samples.Select(s => (byte)Math.Round(128 + (s * 127)))], 0, samples.Length);
            return;
        }

        writer.WriteSamples(samples, 0, samples.Length);
    }

    /// <summary>
    /// Sets every granule position after the headers to "none" (-1), as a damaged file might have, and makes the page
    /// checksums right again (RFC 3533 section 6).
    /// </summary>
    public static void RemoveGranulePositions(string path)
    {
        var file = File.ReadAllBytes(path);
        for (var page = 0; page < file.Length;)
        {
            int segments = file[page + 26];
            var size = 27 + segments;
            for (var i = 0; i < segments; i++)
            {
                size += file[page + 27 + i];
            }

            var bytes = file.AsSpan(page, size);
            if (BinaryPrimitives.ReadInt64LittleEndian(bytes[6..]) != 0)
            {
                BinaryPrimitives.WriteInt64LittleEndian(bytes[6..], -1);
                BinaryPrimitives.WriteUInt32LittleEndian(bytes[22..], 0);
                uint checksum = 0;
                foreach (var value in bytes)
                {
                    checksum ^= (uint)value << 24;
                    for (var bit = 0; bit < 8; bit++)
                    {
                        checksum = (checksum << 1) ^ ((checksum & 0x8000_0000) != 0 ? 0x04C1_1DB7u : 0);
                    }
                }

                BinaryPrimitives.WriteUInt32LittleEndian(bytes[22..], checksum);
            }

            page += size;
        }

        File.WriteAllBytes(path, file);
    }

    /// <summary>Makes an MP3, M4A, WMA or FLAC file with Windows' own encoder; skips where there is none.</summary>
    public static void EncodeWithWindows(string wav, string path, string extension)
    {
        using var reader = new WaveFileReader(wav);
        try
        {
            switch (extension)
            {
                case "mp3":
                    MediaFoundationEncoder.EncodeToMp3(reader, path, 192_000);
                    break;
                case "m4a":
                    MediaFoundationEncoder.EncodeToAac(reader, path, 192_000);
                    break;
                case "wma":
                    MediaFoundationEncoder.EncodeToWma(reader, path, 192_000);
                    break;
                default:
                    MediaFoundationEncoder.EncodeToFlac(reader, path);
                    break;
            }
        }
        catch (Exception error) when (error is InvalidOperationException or COMException)
        {
            Assert.Skip($"This Windows cannot write {extension} files: {error.Message}");
        }
    }
}
