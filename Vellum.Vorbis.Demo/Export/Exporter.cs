// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;

namespace Vellum.Vorbis.Demo.Export;

/// <summary>How a file is to be exported.</summary>
/// <param name="Quality">The encoder's quality, 0 to 1.</param>
/// <param name="SampleRate">The rate to convert to, or null to keep the source's.</param>
/// <param name="Tags">The tags to write in place of the file's own, or null to keep those. A chained file always keeps
/// each part's own.</param>
internal sealed record ExportSettings(double Quality, int? SampleRate = null, IReadOnlyList<Tag>? Tags = null);

/// <summary>A file could not be exported; the message says why and is meant for the user.</summary>
internal sealed class ExportException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Writes a file the player can open as Ogg Vorbis, a piece at a time.</summary>
internal static class Exporter
{
    // Samples read at a time.
    private const int BufferSamples = 16384;

    /// <summary>
    /// Encodes the file at <paramref name="sourcePath"/> to <paramref name="target"/>, from a source of its own. It is
    /// written beside the target under another name and moved into place when complete, so that a failed or
    /// cancelled export leaves nothing behind and an existing target untouched.
    /// </summary>
    /// <param name="open">Opens a source for a path.</param>
    /// <param name="progress">Told the share done, 0 to 1, on the calling thread.</param>
    /// <exception cref="ExportException">The file could not be read, encoded or saved.</exception>
    /// <exception cref="OperationCanceledException">Cancelled.</exception>
    public static void Export(Func<string, IAudioSource> open, string sourcePath, string target, ExportSettings settings,
        IProgress<double>? progress, CancellationToken cancel)
    {
        Save(target, file => Encode(open, sourcePath, file, settings, progress, cancel), cancel);
        progress?.Report(1);
    }

    /// <summary>Encodes the file at <paramref name="sourcePath"/> into a stream, from a source of its own.</summary>
    /// <exception cref="ExportException">The file could not be read or encoded.</exception>
    /// <exception cref="OperationCanceledException">Cancelled.</exception>
    public static void Encode(Func<string, IAudioSource> open, string sourcePath, Stream file, ExportSettings settings,
        IProgress<double>? progress, CancellationToken cancel)
    {
        try
        {
            using var source = open(sourcePath);
            Encode(source, file, settings, progress, cancel);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ExportException))
        {
            throw Failed(error);
        }
    }

    /// <summary>Has a file written under another name beside the target, then moves it into place.</summary>
    /// <exception cref="ExportException">The file could not be written or moved.</exception>
    /// <exception cref="OperationCanceledException">Cancelled; nothing was saved.</exception>
    public static void Save(string target, Action<Stream> write, CancellationToken cancel)
    {
        var temporary = $"{target}.{Path.GetRandomFileName()}.tmp";
        var created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                created = true;
                write(file);
            }

            cancel.ThrowIfCancellationRequested();
            File.Move(temporary, target, overwrite: true);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ExportException))
        {
            throw Failed(error);
        }
        finally
        {
            // Gone already when the file was moved.
            if (created)
            {
                File.Delete(temporary);
            }
        }
    }

    private static ExportException Failed(Exception error) => new($"The export failed: {error.Message}", error);

    private static void Encode(IAudioSource source, Stream file, ExportSettings settings, IProgress<double>? progress,
        CancellationToken cancel)
    {
        VorbisEncoder? encoder = null;
        PartWriter? writer = null;
        int[]? order = null;
        var part = -1;
        var buffer = new float[BufferSamples];
        var ordered = new float[BufferSamples];
        long done = 0;
        try
        {
            while (true)
            {
                cancel.ThrowIfCancellationRequested();
                var frames = source.Read(buffer);
                if (frames == 0)
                {
                    break;
                }

                // Each part of a chained file becomes a link of its own, with its format, tags and loop.
                var format = source.Format;
                if (source.Part != part)
                {
                    writer?.Finish();
                    part = source.Part;
                    var rate = settings.SampleRate ?? format.SampleRate;
                    var link = Settings(source, part, format.SampleRate, rate, settings);
                    if (encoder is null)
                    {
                        encoder = new VorbisEncoder(file, format.Channels, (uint)rate, link, leaveOpen: true);
                    }
                    else
                    {
                        encoder.StartNextLink(format.Channels, (uint)rate, link);
                    }

                    // A loop that ends where its part does goes on into its own start.
                    var end = part + 1 < source.PartCount ? source.Timeline.StartOf(part + 1) : source.Timeline.Length;
                    long? wrapsTo = source.LoopOf(part) is { } loop && loop.End == end
                        ? loop.Start - source.Timeline.StartOf(part)
                        : null;
                    writer = new PartWriter(encoder, format.Channels, format.SampleRate, rate, wrapsTo);
                    order = ChannelOrder.FromWindows(format);
                }

                var samples = buffer.AsSpan(0, frames * format.Channels);
                if (order is not null)
                {
                    for (var i = 0; i < samples.Length; i++)
                    {
                        ordered[i] = samples[i - (i % order.Length) + order[i % order.Length]];
                    }

                    samples = ordered.AsSpan(0, samples.Length);
                }

                writer!.Write(samples);

                // The length of a compressed file may be an estimate, and only the finished file counts as all done.
                done += frames;
                progress?.Report(Math.Min(0.999, (double)done / source.Timeline.Length));
            }

            if (encoder is null)
            {
                throw new ExportException("There is no audio to export.");
            }

            writer!.Finish();
            encoder.Finish();
        }
        finally
        {
            encoder?.Dispose();
        }
    }

    /// <summary>The encoder's settings for one part: its tags, and its loop counted from the part's start.</summary>
    private static VorbisEncoderSettings Settings(IAudioSource source, int part, int sourceRate, int rate, ExportSettings settings)
    {
        var tags = (source.PartCount == 1 ? settings.Tags : null) ?? source.TagsOf(part)?.Entries ?? [];

        VorbisLoopPoints? loop = null;
        if (source.LoopOf(part) is { } whole)
        {
            loop = new VorbisLoopPoints(whole.Start - source.Timeline.StartOf(part), whole.Length);
            if (rate != sourceRate)
            {
                loop = loop.Value.ConvertRate((uint)sourceRate, (uint)rate);
            }
        }

        // Loop tags are written from the loop itself. Where none could be read from them, they are kept as they are,
        // unless a new rate would make their numbers wrong.
        var keepsLoopTags = loop is null && rate == sourceRate;
        return new VorbisEncoderSettings
        {
            Quality = settings.Quality,
            LoopPoints = loop,
            Tags =
            [
                .. tags
                    .Where(tag => tag.Name is not null && (keepsLoopTags || !IsLoopTag(tag.Name)))
                    .Select(tag => KeyValuePair.Create(tag.Name!, tag.Value)),
            ],
        };

        static bool IsLoopTag(string name) =>
            name.Equals("LOOPSTART", StringComparison.OrdinalIgnoreCase)
            || name.Equals("LOOPLENGTH", StringComparison.OrdinalIgnoreCase);
    }
}
