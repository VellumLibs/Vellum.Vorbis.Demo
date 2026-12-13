// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>What the export dialog offers for the open file, and the settings its choices make.</summary>
internal sealed class ExportPlan
{
    /// <summary>The quality slider's stops, from smallest to best.</summary>
    public static readonly IReadOnlyList<(string Name, double Quality)> Levels =
    [
        ("Lowest", VorbisQuality.Lowest),
        ("Low", VorbisQuality.Low),
        ("Medium", VorbisQuality.Medium),
        ("High", VorbisQuality.High),
        ("Maximum", VorbisQuality.Maximum),
        ("Near-lossless", VorbisQuality.NearLossless),
    ];

    /// <summary>The stop the slider starts on.</summary>
    public const int DefaultLevel = 2;

    /// <summary>The sample rates offered besides the source's own.</summary>
    public static readonly IReadOnlyList<int> Rates = [8000, 11025, 16000, 22050, 32000, 44100, 48000, 88200, 96000];

    /// <param name="path">The open file.</param>
    /// <param name="isVorbis">Whether it is Ogg Vorbis.</param>
    /// <param name="format">Its format.</param>
    /// <param name="partCount">The links of a chained file, otherwise 1.</param>
    /// <param name="tags">The first part's tags, or null for a kind whose tags the player does not read.</param>
    /// <param name="windowsTags">Gives the tags of a file of such a kind.</param>
    public ExportPlan(string path, bool isVorbis, AudioFormat format, int partCount, FileTags? tags,
        Func<string, List<Tag>> windowsTags)
    {
        SourcePath = path;
        IsChained = partCount > 1;
        Entries = tags?.Entries ?? windowsTags(path);
        var notes = new List<string>();
        if (isVorbis)
        {
            notes.Add("This is an Ogg Vorbis file already: encoding it again loses some quality.");
        }

        // Vorbis files have the Vorbis layouts already.
        else if (ChannelOrder.FromWindows(format) is null)
        {
            notes.Add("Vorbis has no layout for these speakers: the channels are written in the file's order.");
        }

        Notes = notes;
    }

    public string SourcePath { get; }

    /// <summary>Whether the file has several parts, each keeping its own tags.</summary>
    public bool IsChained { get; }

    /// <summary>The tags the boxes start with.</summary>
    public IReadOnlyList<Tag> Entries { get; }

    /// <summary>What the user should know before exporting.</summary>
    public IReadOnlyList<string> Notes { get; }

    /// <param name="level">A stop of <see cref="Levels"/>.</param>
    /// <param name="sampleRate">The rate chosen, or null for the source's.</param>
    /// <param name="changed">The new text of each changed tag box, by name.</param>
    public ExportSettings Settings(int level, int? sampleRate, IReadOnlyDictionary<string, string> changed) =>
        new(Levels[level].Quality, sampleRate, IsChained ? null : TagFields.Edit(Entries, changed));
}
