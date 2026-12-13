// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>An export kept in memory: it can be listened to, measured and then saved as it is.</summary>
internal sealed class EncodedPreview
{
    /// <summary>The largest encode kept.</summary>
    public const long DefaultLimit = 256L * 1024 * 1024;

    private readonly MemoryStream bytes;

    private EncodedPreview(MemoryStream bytes, ExportSettings settings)
    {
        this.bytes = bytes;
        Settings = settings;

        using var decoder = new VorbisDecoder(OpenRead());
        Duration = TimeSpan.FromSeconds(decoder.Links.Sum(link => (double)link.Length!.Value / link.Info.SampleRate));
    }

    /// <summary>The settings it was encoded with.</summary>
    public ExportSettings Settings { get; }

    /// <summary>Its size in bytes, headers and tags included.</summary>
    public long Size => bytes.Length;

    /// <summary>How long it plays.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Encodes the file at <paramref name="sourcePath"/> into memory, as an export would.</summary>
    /// <param name="limit">The most bytes to keep.</param>
    /// <exception cref="ExportException">The file could not be read or encoded, or is over the limit.</exception>
    /// <exception cref="OperationCanceledException">Cancelled.</exception>
    public static EncodedPreview Create(Func<string, IAudioSource> open, string sourcePath, ExportSettings settings,
        IProgress<double>? progress, CancellationToken cancel, long limit = DefaultLimit)
    {
        var bytes = new LimitedStream(limit);
        Exporter.Encode(open, sourcePath, bytes, settings, progress, cancel);
        progress?.Report(1);
        return new EncodedPreview(bytes, settings);
    }

    /// <summary>A stream over the encode, of the caller's own.</summary>
    public Stream OpenRead() => new MemoryStream(bytes.GetBuffer(), 0, (int)bytes.Length, writable: false);

    /// <summary>Whether an export with these settings would sound like this one: only the tags may differ.</summary>
    public bool SoundsLike(ExportSettings settings) =>
        settings.Quality == Settings.Quality && settings.SampleRate == Settings.SampleRate;

    /// <summary>Whether an export with these settings would be this one.</summary>
    public bool IsExactly(ExportSettings settings) =>
        SoundsLike(settings) && (settings.Tags, Settings.Tags) switch
        {
            (null, null) => true,
            ({ } wanted, { } held) => wanted.SequenceEqual(held),
            _ => false,
        };

    /// <summary>Saves the encode, as safely as an export saves.</summary>
    /// <exception cref="ExportException">The file could not be saved.</exception>
    public void Save(string target, CancellationToken cancel) =>
        Exporter.Save(target, file => bytes.WriteTo(file), cancel);

    /// <summary>A memory stream that refuses to grow past a size.</summary>
    private sealed class LimitedStream(long limit) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(count);
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Check(buffer.Length);
            base.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            Check(1);
            base.WriteByte(value);
        }

        private void Check(int count)
        {
            if (Position + count > limit)
            {
                throw new ExportException(
                    $"This file is too large to preview (over {limit / (1024 * 1024)} MB encoded). It can still be exported.");
            }
        }
    }
}
