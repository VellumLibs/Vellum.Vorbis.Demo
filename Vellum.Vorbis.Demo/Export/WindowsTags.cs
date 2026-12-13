// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using System.Runtime.InteropServices;
using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>
/// The tags of a file Vorbis comments are not read from, such as MP3 or FLAC, as Windows' property system gives them.
/// What it knows depends on the Windows installation.
/// </summary>
internal static class WindowsTags
{
    private static readonly Guid Summary = new("F29F85E0-4FF9-1068-AB91-08002B27B3D9");
    private static readonly Guid Music = new("56A3372E-CE9C-11D2-9F0E-006097C686F6");

    /// <summary>The Windows property behind each comment name.</summary>
    public static readonly IReadOnlyList<(string Name, PropertyKey Key)> Keys =
    [
        ("TITLE", new(Summary, 2)),
        ("ARTIST", new(Music, 2)),
        ("ALBUM", new(Music, 4)),
        ("DATE", new(Music, 5)),
        ("GENRE", new(Music, 11)),
        ("TRACKNUMBER", new(Music, 7)),
        ("DESCRIPTION", new(Summary, 6)),
    ];

    /// <summary>The file's tags, one for each value; none when Windows cannot tell.</summary>
    public static List<Tag> Read(string path)
    {
        var tags = new List<Tag>();
        try
        {
            var store = Open(path, write: false);
            try
            {
                foreach (var (name, key) in Keys)
                {
                    tags.AddRange(Values(store, key).Select(value => new Tag(name, value)));
                }
            }
            finally
            {
                Marshal.ReleaseComObject(store);
            }
        }
        catch (Exception)
        {
            // Tags are a convenience: a file Windows cannot read them from starts with empty boxes.
        }

        return tags;
    }

    /// <summary>The file's property store. The caller releases it.</summary>
    public static IPropertyStore Open(string path, bool write)
    {
        var iid = typeof(IPropertyStore).GUID;
        SHGetPropertyStoreFromParsingName(Path.GetFullPath(path), IntPtr.Zero, write ? 2 : 0, in iid, out var store);
        return store;
    }

    private static List<string> Values(IPropertyStore store, PropertyKey key)
    {
        var values = new List<string>();
        if (store.GetValue(in key, out var value) < 0)
        {
            return values;
        }

        try
        {
            // Type 0 is no value at all; 0x1000 marks a list, as of artists. Numbers, such as a year, are given as text.
            if (value.Type == 0)
            {
                return values;
            }

            if ((value.Type & 0x1000) == 0)
            {
                if (PropVariantToStringAlloc(in value, out var single) >= 0)
                {
                    Take(single);
                }
            }
            else if (PropVariantToStringVectorAlloc(in value, out var strings, out var count) >= 0)
            {
                for (var i = 0; i < count; i++)
                {
                    Take(Marshal.ReadIntPtr(strings, i * IntPtr.Size));
                }

                Marshal.FreeCoTaskMem(strings);
            }

            return values;
        }
        finally
        {
            _ = PropVariantClear(ref value);
        }

        void Take(IntPtr text)
        {
            if (Marshal.PtrToStringUni(text) is { Length: > 0 } read)
            {
                values.Add(read);
            }

            Marshal.FreeCoTaskMem(text);
        }
    }

    [DllImport("propsys.dll")]
    private static extern int PropVariantToStringAlloc(in PropVariant value, out IntPtr text);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHGetPropertyStoreFromParsingName(
        string path, IntPtr context, int flags, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    [DllImport("propsys.dll")]
    private static extern int PropVariantToStringVectorAlloc(in PropVariant value, out IntPtr strings, out uint count);

    [DllImport("ole32.dll")]
    public static extern int PropVariantClear(ref PropVariant value);

    /// <summary>Names a property: a set and a number in it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct PropertyKey(Guid Set, uint Id);

    /// <summary>A value of any type, as Windows passes it: the type, then room for the largest.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PropVariant
    {
        public ushort Type;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public IntPtr Value1;
        public IntPtr Value2;
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out uint count);

        [PreserveSig]
        int GetAt(uint index, out PropertyKey key);

        [PreserveSig]
        int GetValue(in PropertyKey key, out PropVariant value);

        [PreserveSig]
        int SetValue(in PropertyKey key, in PropVariant value);

        [PreserveSig]
        int Commit();
    }
}
