// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Runtime.InteropServices;
using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Export;

namespace Vellum.Vorbis.Demo.Tests;

/// <summary>Gives a test file tags through Windows' property system, to be read back.</summary>
internal static class WindowsTagWriter
{
    public static bool TryWrite(string path, IReadOnlyList<Tag> tags)
    {
        try
        {
            var store = WindowsTags.Open(path, write: true);
            try
            {
                foreach (var tag in tags)
                {
                    var key = WindowsTags.Keys.Single(k => k.Name == tag.Name).Key;

                    // Given as text (type 31), then turned into the type the property has.
                    var value = new WindowsTags.PropVariant { Type = 31, Value1 = Marshal.StringToCoTaskMemUni(tag.Value) };
                    Marshal.ThrowExceptionForHR(PSCoerceToCanonicalValue(in key, ref value));
                    Marshal.ThrowExceptionForHR(store.SetValue(in key, in value));
                    _ = WindowsTags.PropVariantClear(ref value);
                }

                Marshal.ThrowExceptionForHR(store.Commit());
                return true;
            }
            finally
            {
                Marshal.ReleaseComObject(store);
            }
        }
        catch (Exception error) when (error is COMException or NotImplementedException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [DllImport("propsys.dll")]
    private static extern int PSCoerceToCanonicalValue(in WindowsTags.PropertyKey key, ref WindowsTags.PropVariant value);
}
