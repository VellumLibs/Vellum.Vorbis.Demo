// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>
/// An open audio file that gives interleaved float samples, read from disk as they are asked for. Positions are
/// sample frames over the whole file. Not safe for concurrent calls.
/// </summary>
internal interface IAudioSource : IDisposable
{
    /// <summary>What kind of file it is, for people to read: "Ogg Vorbis", "WAV", "MP3".</summary>
    string Kind { get; }

    /// <summary>
    /// The format of the frames the last read returned, or of the next ones after a seek. A chained Ogg file may
    /// change it.
    /// </summary>
    AudioFormat Format { get; }

    /// <summary>How many parts the file is made of: the links of a chained Ogg file, otherwise 1.</summary>
    int PartCount { get; }

    /// <summary>The part that <see cref="Format"/> belongs to, from 0.</summary>
    int Part { get; }

    /// <summary>The file's length and its times.</summary>
    Timeline Timeline { get; }

    /// <summary>The tags of a part, or null for a kind of file whose tags are not read.</summary>
    FileTags? TagsOf(int part);

    /// <summary>The loop a part's tags name, in whole-file frames; null when it has none that can be played.</summary>
    VorbisLoopPoints? LoopOf(int part);

    /// <summary>
    /// Whether reading goes back to the loop's start on reaching its end, endlessly. Off when the file is opened. A
    /// read never runs across the end: the next one starts at the loop start.
    /// </summary>
    bool Looping { get; set; }

    /// <summary>The frame the next read starts at.</summary>
    long Position { get; }

    /// <summary>
    /// Whether <see cref="Seek"/> lands on the very frame that reading through would give there. Windows finds a
    /// place in a compressed file only roughly.
    /// </summary>
    bool SeeksExactly => true;

    /// <summary>Moves to a frame from 0 to the length; <see cref="Position"/> then tells the exact place reached.</summary>
    void Seek(long frame);

    /// <summary>
    /// Fills the buffer with whole frames, all of one format, and returns how many; 0 only at the end. The buffer
    /// must have room for at least one frame of <see cref="AudioFormat.MaxChannels"/> channels.
    /// </summary>
    int Read(Span<float> destination);
}
