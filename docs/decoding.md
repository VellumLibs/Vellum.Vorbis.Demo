# Decoding

`VorbisDecoder` reads Ogg Vorbis from any readable `Stream`. It handles any Vorbis I stream: 1 to 255 channels, any sample rate, chained and multiplexed files.

## A whole file at once

`VorbisDecoder.DecodeAll` returns a `VorbisDecodedAudio`: the samples, the stream information (`Info`), the comments, the loop points and the frame count. It suits sound effects and anything else that fits in memory. It disposes the stream unless you pass `leaveOpen: true`. See [getting started](README.md#getting-started).

## Streaming

For music, create a decoder and pull audio in chunks of any size:

<!-- example: read-chunks -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
var channels = decoder.Info.Channels;
var buffer = new float[4096 * channels];

int frames;
while ((frames = decoder.Read(buffer)) > 0)
{
    Play(buffer.AsSpan(0, frames * channels));
}
```

- `Read` returns the number of **frames** written, not samples. It returns 0 only at the end of the stream.
- A read may return fewer frames than the buffer holds.
- The buffer needs room for at least one frame, or `Read` throws `ArgumentException`.
- Steady reading allocates no memory, so it causes no garbage collections. Moving into the next part of a chained file may allocate.

A 16-bit buffer gets 16-bit samples, rounded and clipped, without dither:

<!-- example: read-shorts -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
var pcm = new short[4096 * decoder.Info.Channels];
int frames = decoder.Read(pcm);
```

Float output is not clipped: values may lie slightly beyond -1 and 1.

## Stream information and length

<!-- example: inspect -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));

VorbisStreamInfo info = decoder.Info;
TimeSpan? duration = decoder.Length is long length
    ? TimeSpan.FromSeconds((double)length / info.SampleRate)
    : null; // unknown when the stream cannot seek
```

`VorbisStreamInfo` holds the channel count, the sample rate, the two block sizes and the file's bitrate fields. Those fields are hints: many files leave them 0.

`Length` is exact. A file that starts part way through a longer program reports where in `StartOffset`; positions and lengths count only the frames you actually get.

## Seeking

A seekable stream can be positioned on any frame, and the frames that follow are the same ones a straight read gives:

<!-- example: seek -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));

decoder.Seek(decoder.Info.SampleRate / 2); // half a second in
var buffer = new float[1024 * decoder.Info.Channels];
int frames = decoder.Read(buffer);
long now = decoder.Position; // the frame the next read starts at
```

Setting `Position` does the same as `Seek`. Both throw `NotSupportedException` when the stream cannot seek or its length is unknown.

For looping, see [Tags and loops](tags-and-loops.md#playing-a-loop).

## Chained files

A chained file holds several streams one after another, for example an internet radio recording with one per song. Each is a **link**, with its own channel count, sample rate and comments. Most files have one.

To get each link as its own piece of audio:

<!-- example: chained -->
```csharp
using var stream = File.OpenRead(path);
foreach (VorbisDecodedAudio part in VorbisDecoder.DecodeAllLinks(stream))
{
    Save(part); // each part has its own format, comments and loop
}
```

`DecodeAll` joins the links when they share a channel count and sample rate, and throws `NotSupportedException` when they do not.

A streaming decoder moves into the next link by itself. One `Read` never mixes two links, so check `CurrentLink` after each read and reconfigure your output when it changes:

<!-- example: chained-streaming -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
var buffer = new float[4096 * 255]; // room for a frame of any part
var playing = -1;

int frames;
while ((frames = decoder.Read(buffer)) > 0)
{
    if (decoder.CurrentLink != playing)
    {
        playing = decoder.CurrentLink;
        OpenOutput(decoder.Info.Channels, decoder.Info.SampleRate);
    }

    Play(buffer.AsSpan(0, frames * decoder.Info.Channels));
}
```

`Links` lists them as `VorbisLink` objects, each with its format, comments, loop points, start and length. `Position` and `Length` run over the whole file.

## Streams that cannot seek

A network stream or a pipe decodes from start to end. `Length` is null, seeking and looping are not available, and `Links` holds only the links played so far (at most the last 64).

In a multiplexed file, where Vorbis shares the file with other streams such as video, the first Vorbis stream of each link is decoded and the others are ignored.

## Damaged input

A missing or invalid Vorbis header throws `VorbisFormatException`; a damaged comment header does not. After that, damage never makes a read fail: what cannot be read is skipped, nothing is made up to fill the gap, and `Integrity` counts what was lost.

<!-- example: damage -->
```csharp
try
{
    using var decoder = new VorbisDecoder(File.OpenRead(path));
    var buffer = new float[4096 * decoder.Info.Channels];
    while (decoder.Read(buffer) > 0)
    {
    }

    VorbisIntegrity integrity = decoder.Integrity;
    if (!integrity.IsIntact)
    {
        Report($"Damaged: {integrity.SkippedBytes} bytes skipped, {integrity.PageGaps} gaps.");
    }
}
catch (VorbisFormatException e)
{
    Report($"Not a Vorbis file we can decode: {e.Message}");
}
```

The decoder is built for untrusted files: the sizes a file claims are checked before memory is allocated for them.

## Channel order

Samples come out in the order the Vorbis specification gives (section 4.3.9):

| Channels | Order |
| --- | --- |
| 1 | mono |
| 2 | left, right |
| 3 | left, center, right |
| 4 | front left, front right, rear left, rear right |
| 5 | front left, center, front right, rear left, rear right |
| 6 (5.1) | front left, center, front right, rear left, rear right, LFE |
| 7 (6.1) | front left, center, front right, side left, side right, rear center, LFE |
| 8 (7.1) | front left, center, front right, side left, side right, rear left, rear right, LFE |
| 9 or more | the application's own |

This differs from the order in WAV files and most audio devices from three channels up, so reorder surround audio before playing or saving it.
