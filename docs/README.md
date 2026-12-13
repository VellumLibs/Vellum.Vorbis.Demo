# Vellum.Vorbis documentation

Vellum.Vorbis reads and writes Ogg Vorbis audio in pure .NET, with no native libraries and no other packages. It works on streams and arrays of samples; it does not play sound.

## Pages

| Page | What it covers |
| --- | --- |
| [Decoding](decoding.md) | Whole files and streaming, seeking, chained files, damaged input, channel order |
| [Encoding](encoding.md) | Writing files, quality and bitrate, the settings, chained output |
| [Tags and loops](tags-and-loops.md) | Comments such as title and artist, and seamless loops for game music |
| [Resampling](resampling.md) | Converting audio to another sample rate |
| [Packets](packets.md) | Vorbis packets without Ogg files, for your own container or transport |

## Getting started

The library targets .NET 10. Add the package to a project:

```sh
dotnet add package Vellum.Vorbis
```

Everything is in one namespace:

<!-- example: using -->
```csharp
using Vellum.Vorbis;
```

Decode a whole file into memory:

<!-- example: decode-file -->
```csharp
VorbisDecodedAudio audio = VorbisDecoder.DecodeAll(File.OpenRead(path));

Console.WriteLine($"{audio.Info.Channels} channels at {audio.Info.SampleRate} Hz, {audio.Frames} frames");
float[] samples = audio.Samples; // interleaved, full scale -1 to 1
```

Write samples to a new file:

<!-- example: encode-file -->
```csharp
using (var encoder = new VorbisEncoder(File.Create(outputPath), channels: 2, sampleRate: 44100))
{
    encoder.Write(samples); // interleaved float or short, in as many calls as you like
    encoder.Finish();
}
```

## Conventions

These hold everywhere in the library.

- **Samples** are interleaved: one sample per channel, then the next instant's. They are 32-bit float with full scale -1 to 1, or 16-bit integers.
- **A frame** is one sample for every channel. Lengths, positions and loop points are counted in sample frames, so they do not depend on the channel count. A buffer's length in samples is frames times channels.
- **Streams** given to the library are disposed with the object that uses them, unless you pass `leaveOpen: true`.
- **Threads:** one instance must not be used by two threads at once. Separate instances may run on separate threads.
- **Exceptions:** a stream that cannot be decoded at all raises `VorbisFormatException` (a `FormatException`). Damage further in is skipped, not thrown: see [Decoding](decoding.md#damaged-input).
- **Trimming and AOT:** the library is compatible with both.

The XML comments, which your editor shows, describe each member and the exceptions it throws.
