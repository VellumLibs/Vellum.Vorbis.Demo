# Vellum.Vorbis demo

![Vellum.Vorbis logo](icon.png)

A small audio player for Windows that shows how to use the [Vellum.Vorbis](https://www.nuget.org/packages/Vellum.Vorbis) library, a pure managed Ogg Vorbis encoder and decoder for .NET. It uses the library as its NuGet package, as any other program would.

The library's documentation is in [docs/](docs/README.md).

It plays Ogg Vorbis through Vellum.Vorbis, WAV, and what Windows itself can decode: MP3, M4A, WMA and FLAC. Files are read from disk as they play.

The progress bar is the file's waveform. For an Ogg Vorbis file it also marks the loop its `LOOPSTART` and `LOOPLENGTH` tags name, which the Loop button repeats without a gap, and lists every tag below. In a chained file the tags and the button follow the part playing.

Export saves the open file as Ogg Vorbis: quality, sample rate, tags and name. The tags of an Ogg file are carried over, with its loop moved to the new rate, and a chained file stays chained. The tags of other files start as Windows reads them.

Preview, in the export dialog, encodes into memory and shows the size and average bitrate, then plays the original or the encode, switching between them on the same moment. Export writes the previewed bytes while the quality, sample rate and tags are still the same.

## Download

[Releases](https://github.com/VellumLibs/Vellum.Vorbis.Demo/releases) has a zip for Windows x64. Unzip it and run `Vellum.Vorbis.Demo.exe`; .NET does not need to be installed.

## Build and run

It needs Windows and the .NET 10 SDK. From this folder:

```text
dotnet run --project Vellum.Vorbis.Demo
dotnet test --solution Vellum.Vorbis.Demo.slnx
```

The library's package is in `packages/`.

## Keys

| Key | Does |
| --- | --- |
| Ctrl+O | Opens a file (or drop one on the window) |
| Ctrl+E | Exports the open file to Ogg Vorbis |
| Space | Plays or pauses |
| S | Stops and goes to the start |
| Left, Right | 5 seconds back or forward |
| Home, End | To the start or the end |
| L | Repeats the tagged loop, or lets it run on |
| Ctrl+Space | In the export dialog: plays or pauses |
| Ctrl+T | In the export dialog: switches between original and encoded |
| Esc | Cancels a drag on the progress bar |

## Where to look

- `Audio/VorbisSource.cs`: opening, reading and seeking with `VorbisDecoder`, chained files, and the channel order Windows wants.
- `Playback/PlaybackFeed.cs`: handing the decoder's samples to a sound output, and keeping count of the place heard across loop jumps.
- `Audio/WaveformLoader.cs`: reading the same file a second time in the background, with a decoder of its own.
- `Export/Exporter.cs`: writing with `VorbisEncoder` a piece at a time, `PcmResampler` for a new rate, chaining, tags and loop points.

- `Playback/ComparisonSource.cs`: going between a file and its encode on the same frame, also when the sample rates differ.

Sound output and the Windows decoders come from [NAudio](https://github.com/naudio/NAudio) (MIT License).

## License

The demo's source is under the MIT License: see [LICENSE.md](LICENSE.md). Copy what you need.

The Vellum.Vorbis library, in `packages/`, is **not** open source. It is under the Rathinosk Entertainment Split Horizons License, Version 1.0: see [packages/LICENSE.md](packages/LICENSE.md).
