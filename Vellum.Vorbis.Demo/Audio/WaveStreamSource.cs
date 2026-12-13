// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Buffers.Binary;
using System.Numerics;
using NAudio.Wave;

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>Any file NAudio opens as a stream of PCM: WAV directly, and what the Windows decoders read.</summary>
internal sealed class WaveStreamSource : IAudioSource
{
    private readonly WaveStream stream;
    private readonly WaveFormat opened;
    private readonly ISampleProvider samples;

    /// <param name="stream">The open file, disposed with this source.</param>
    /// <param name="kind">What kind of file it is, for people to read.</param>
    public WaveStreamSource(WaveStream stream, string kind)
    {
        this.stream = stream;
        opened = stream.WaveFormat;
        samples = stream.ToSampleProvider();
        Kind = kind;
        Format = AudioFormat.WithUsualSpeakers(opened.SampleRate, opened.Channels);
        if (opened.Channels > 2 && SpeakerMask(opened) is var mask && BitOperations.PopCount(mask) == opened.Channels)
        {
            Format = Format with { Speakers = (Speakers)mask };
        }

        Timeline = new Timeline([new TimelinePart(0, opened.SampleRate)], stream.Length / opened.BlockAlign);
    }

    public string Kind { get; }

    public AudioFormat Format { get; }

    public int PartCount => 1;

    public int Part => 0;

    /// <summary>For compressed files the length is Windows' estimate.</summary>
    public Timeline Timeline { get; }

    // Tags and loop points are read from Ogg Vorbis files only.
    public bool Looping { get; set; }

    public FileTags? TagsOf(int part) => null;

    public VorbisLoopPoints? LoopOf(int part) => null;

    public bool SeeksExactly => stream is WaveFileReader;

    public long Position => stream.Position / opened.BlockAlign;

    public void Seek(long frame) => stream.Position = frame * opened.BlockAlign;

    /// <exception cref="InvalidDataException">The decoder changed its output format part way.</exception>
    public int Read(Span<float> destination)
    {
        var read = samples.Read(destination[..(destination.Length / opened.Channels * opened.Channels)]);
        return stream.WaveFormat.Equals(opened)
            ? read / opened.Channels
            : throw new InvalidDataException("The audio changes its format part way, which this player cannot follow.");
    }

    public void Dispose() => stream.Dispose();

    /// <summary>
    /// The speakers an extensible format names, or 0. Its extra bytes are the valid bits per sample (2), the speaker
    /// mask (4) and the sub-format (16).
    /// </summary>
    private static uint SpeakerMask(WaveFormat format) =>
        format is WaveFormatExtraData { Encoding: WaveFormatEncoding.Extensible, ExtraSize: >= 22 } extra
            ? BinaryPrimitives.ReadUInt32LittleEndian(extra.ExtraData.AsSpan(2))
            : 0;
}
