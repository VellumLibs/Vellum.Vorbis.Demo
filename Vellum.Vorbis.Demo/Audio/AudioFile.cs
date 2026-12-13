// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using NAudio.Wave;

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>A file could not be opened; the message says why and is meant for the user.</summary>
internal sealed class AudioFileException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Opens audio files.</summary>
internal static class AudioFile
{
    // How far to look for an Ogg stream that has something else before it, such as a tag.
    private const int HeadBytes = 64 * 1024;

    /// <summary>
    /// Opens a file for playing. Ogg files are told by their content, whatever their name, and always go to the
    /// Vellum.Vorbis decoder; WAV files are read directly; the rest is left to the decoders Windows has.
    /// </summary>
    /// <exception cref="AudioFileException">The file cannot be read or played.</exception>
    public static IAudioSource Open(string path)
    {
        var name = Path.GetFileName(path);
        if (Directory.Exists(path))
        {
            throw new AudioFileException($"{name} is a folder, not a file.");
        }

        IAudioSource? source = null;
        try
        {
            var head = ReadHead(path);
            if (head.Length == 0)
            {
                throw new AudioFileException($"{name} is empty.");
            }

            source = IsOgg(head) ? new VorbisSource(path)
                : IsWav(head) ? OpenWav(path)
                : OpenWithWindows(path, Path.GetExtension(path).TrimStart('.').ToUpperInvariant());
            RefuseUnplayable(path, source.Format.Channels, (uint)source.Format.SampleRate);
            if (source.Timeline.Length == 0)
            {
                throw new AudioFileException($"{name} holds no audio.");
            }

            return source;
        }
        catch (Exception error)
        {
            source?.Dispose();
            throw error switch
            {
                AudioFileException => error,
                FileNotFoundException or DirectoryNotFoundException => new AudioFileException($"{name} was not found.", error),
                VorbisFormatException => new AudioFileException($"{name} has no Vorbis audio that can be decoded: {error.Message}", error),
                IOException or UnauthorizedAccessException => new AudioFileException($"{name} could not be opened: {error.Message}", error),

                // The readers of other formats have no exception type of their own.
                _ => new AudioFileException($"Windows cannot read {name}: it is damaged or of a kind it has no decoder for.", error),
            };
        }
    }

    /// <exception cref="AudioFileException">No speaker layout or no Windows format exists for this audio.</exception>
    public static void RefuseUnplayable(string path, int channels, uint sampleRate)
    {
        if (channels > AudioFormat.MaxChannels)
        {
            throw new AudioFileException(
                $"{Path.GetFileName(path)} has {channels} channels. Above {AudioFormat.MaxChannels} there is no agreed speaker for each, so it cannot be played.");
        }

        if (sampleRate > int.MaxValue)
        {
            throw new AudioFileException($"{Path.GetFileName(path)} has a sample rate of {sampleRate} Hz, which Windows cannot play.");
        }
    }

    private static byte[] ReadHead(string path)
    {
        using var file = File.OpenRead(path);
        var head = new byte[Math.Min(HeadBytes, file.Length)];
        return head[..file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false)];
    }

    /// <summary>
    /// Whether an Ogg stream begins here: a page's capture pattern and version 0, with the flag for the first page of
    /// a stream (RFC 3533 section 6).
    /// </summary>
    private static bool IsOgg(ReadOnlySpan<byte> head) => head.IndexOf("OggS\0\x02"u8) >= 0;

    private static bool IsWav(ReadOnlySpan<byte> head) =>
        (head.StartsWith("RIFF"u8) || head.StartsWith("RF64"u8)) && head.Length >= 12 && head[8..12].SequenceEqual("WAVE"u8);

    private static WaveStreamSource OpenWav(string path)
    {
        const string Kind = "WAV";
        try
        {
            return Wrap(new WaveFileReader(path), Kind);
        }
        catch (Exception error) when (error is not IOException)
        {
            // A WAV file can also hold compressed audio, which Windows may decode.
            return OpenWithWindows(path, Kind);
        }
    }

    private static WaveStreamSource OpenWithWindows(string path, string kind) => Wrap(
        new MediaFoundationReader(path, new MediaFoundationReader.MediaFoundationReaderSettings { RequestFloatOutput = true }),
        kind);

    private static WaveStreamSource Wrap(WaveStream stream, string kind)
    {
        try
        {
            return new WaveStreamSource(stream, kind);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}
