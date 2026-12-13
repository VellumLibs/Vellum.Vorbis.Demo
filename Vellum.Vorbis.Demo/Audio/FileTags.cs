// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

namespace Vellum.Vorbis.Demo.Audio;

/// <summary>One comment of a file, as stored.</summary>
/// <param name="Name">The field name, or null for an entry that has none.</param>
/// <param name="Value">Its value, or the whole entry when it has no name.</param>
internal sealed record Tag(string? Name, string Value);

/// <summary>The comments of one part of a file.</summary>
/// <param name="Vendor">What wrote the file.</param>
/// <param name="Entries">Every comment in its stored order, names repeated as often as they are.</param>
internal sealed record FileTags(string Vendor, IReadOnlyList<Tag> Entries);
