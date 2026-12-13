// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Export;

/// <summary>Where an export may be saved.</summary>
internal static class ExportChoices
{
    /// <summary>The name offered: the source's as an Ogg file beside it, never the source's own.</summary>
    public static string DefaultTarget(string sourcePath)
    {
        var target = Path.ChangeExtension(sourcePath, ".ogg");
        return target.Equals(sourcePath, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Path.GetDirectoryName(sourcePath) ?? "", $"{Path.GetFileNameWithoutExtension(sourcePath)} (export).ogg")
            : target;
    }

    /// <summary>Why the export cannot be saved as <paramref name="target"/>, or null when it can.</summary>
    public static string? Refusal(string sourcePath, string target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return "Choose a file name.";
        }

        string full;
        try
        {
            full = Path.GetFullPath(target);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "That is not a file name.";
        }

        if (full.Equals(Path.GetFullPath(sourcePath), StringComparison.OrdinalIgnoreCase))
        {
            return "That is the open file. Choose another name.";
        }

        if (Directory.Exists(full))
        {
            return "That is a folder, not a file.";
        }

        return Directory.Exists(Path.GetDirectoryName(full)) ? null : "That folder does not exist.";
    }
}
