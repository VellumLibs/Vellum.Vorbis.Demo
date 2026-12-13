// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>The tags the export dialog edits, one box for each name.</summary>
internal static class TagFields
{
    /// <summary>The names, as the comment header writes them, with what the dialog calls them.</summary>
    public static readonly IReadOnlyList<(string Name, string Label)> All =
    [
        ("TITLE", "Title"),
        ("ARTIST", "Artist"),
        ("ALBUM", "Album"),
        ("DATE", "Date"),
        ("GENRE", "Genre"),
        ("TRACKNUMBER", "Track number"),
        ("DESCRIPTION", "Description"),
    ];

    /// <summary>What a name's box starts with: its values, joined when it is repeated.</summary>
    public static string Shown(IReadOnlyList<Tag> entries, string name) =>
        string.Join("; ", entries.Where(tag => Is(tag, name)).Select(tag => tag.Value));

    /// <summary>
    /// The tags with the changed boxes applied: every entry of a changed name becomes one, where the first of them was,
    /// or none when the box was emptied. Entries of other names, and of boxes left alone, stay as they are.
    /// </summary>
    /// <param name="changed">The new text of each changed box, by name.</param>
    public static List<Tag> Edit(IReadOnlyList<Tag> entries, IReadOnlyDictionary<string, string> changed)
    {
        var edited = new List<Tag>();
        var placed = new HashSet<string>();
        foreach (var tag in entries)
        {
            var name = changed.Keys.FirstOrDefault(name => Is(tag, name));
            if (name is null)
            {
                edited.Add(tag);
            }
            else if (placed.Add(name) && changed[name].Length > 0)
            {
                edited.Add(new Tag(name, changed[name]));
            }
        }

        edited.AddRange(changed.Where(c => !placed.Contains(c.Key) && c.Value.Length > 0).Select(c => new Tag(c.Key, c.Value)));
        return edited;
    }

    private static bool Is(Tag tag, string name) => string.Equals(tag.Name, name, StringComparison.OrdinalIgnoreCase);
}
