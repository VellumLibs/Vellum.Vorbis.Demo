// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Window;

namespace Vellum.Vorbis.Demo;

/// <summary>A small audio player, as an example of using the Vellum.Vorbis library.</summary>
internal static class Program
{
    /// <param name="args">Optionally, a file to open at once.</param>
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetColorMode(SystemColorMode.System);
        ApplicationConfiguration.Initialize();
        using var form = new MainForm(args.Length > 0 ? args[0] : null);
        Application.Run(form);
    }
}
