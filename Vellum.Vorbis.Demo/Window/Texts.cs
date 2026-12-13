// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Globalization;
using System.Text;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Window;

/// <summary>The words and numbers the window shows about a file.</summary>
internal static class Texts
{
    // A comment may be megabytes long (a picture, say), and there may be any number of them.
    private const int MaxTextLength = 500;
    private const int MaxTagRows = 1000;

    /// <summary>Minutes and seconds, with hours only when there are some.</summary>
    public static string Time(TimeSpan time) => time.TotalHours >= 1
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}")
        : string.Create(CultureInfo.InvariantCulture, $"{time.Minutes}:{time.Seconds:00}");

    /// <summary>A file size in the unit that keeps it short, counted in thousands.</summary>
    public static string Size(long bytes) => bytes switch
    {
        < 1000 => string.Create(CultureInfo.InvariantCulture, $"{bytes} bytes"),
        < 1_000_000 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1000.0:0} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1_000_000.0:0.#} MB"),
    };

    /// <summary>The size of an encode, its average bitrate and its size beside the original file's.</summary>
    public static string Preview(long size, TimeSpan duration, long originalSize) => string.Create(CultureInfo.InvariantCulture,
        $"{Size(size)} · {size * 8 / duration.TotalSeconds / 1000:0} kbit/s on average · {100.0 * size / originalSize:0.#}% of the original file");

    /// <summary>One line about the file, or about the part of a chained file that is playing.</summary>
    public static string Details(string kind, AudioFormat format, int part, int partCount)
    {
        var channels = format.Channels switch
        {
            1 => "mono",
            2 => "stereo",
            _ => $"{format.Channels} channels",
        };
        var rate = (format.SampleRate / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        var details = $"{kind} · {rate} kHz · {channels}";
        return partCount > 1 ? $"{details} · part {part + 1} of {partCount}" : details;
    }

    /// <summary>The line above the tags: whether there are any, and what wrote the file.</summary>
    public static string TagsHeading(FileTags? tags) => tags is null
        ? "Tags are shown for Ogg Vorbis files."
        : $"{(tags.Entries.Count == 0 ? "No tags" : "Tags")} · written by {Safe(tags.Vendor)}";

    /// <summary>A name and a value for each comment, safe to show; an entry without a name has an empty one.</summary>
    public static List<(string Name, string Value)> TagRows(FileTags tags)
    {
        var rows = tags.Entries.Take(MaxTagRows).Select(tag => (Safe(tag.Name ?? ""), Safe(tag.Value))).ToList();
        if (tags.Entries.Count > MaxTagRows)
        {
            rows.Add(("…", $"{tags.Entries.Count - MaxTagRows} more comments"));
        }

        return rows;
    }

    /// <summary>
    /// Text from a file, made harmless to show: control characters become their pictures, those that would reorder
    /// or break the text around them become a replacement mark, and very long text is cut.
    /// </summary>
    public static string Safe(string text)
    {
        var safe = new StringBuilder(Math.Min(text.Length, MaxTextLength) + 1);
        foreach (var rune in text.EnumerateRunes())
        {
            if (safe.Length + rune.Utf16SequenceLength > MaxTextLength)
            {
                return safe.Append('…').ToString();
            }

            _ = rune.Value switch
            {
                < 0x20 => safe.Append((char)(0x2400 + rune.Value)),
                0x7F => safe.Append('␡'),

                // The other controls, the line and paragraph separators, and the marks that set text direction.
                (>= 0x80 and <= 0x9F) or 0x061C or 0x200E or 0x200F or (>= 0x2028 and <= 0x202E) or (>= 0x2066 and <= 0x2069)
                    => safe.Append('�'),
                _ => safe.Append(rune.ToString()),
            };
        }

        return safe.ToString();
    }
}
