# Encoding

`VorbisEncoder` writes Ogg Vorbis to any writable `Stream`, which need not seek. It takes 1 to 255 channels at any sample rate up to 768 kHz.

## Writing a file

Push samples in as many calls as you like, each a whole number of frames, then call `Finish`:

<!-- example: encode-chunks -->
```csharp
using var output = File.Create(path);
using var encoder = new VorbisEncoder(output, channels: 2, sampleRate: 44100, leaveOpen: true);
var buffer = new float[4096 * 2];

int frames;
while ((frames = Capture(buffer)) > 0)
{
    encoder.Write(buffer.AsSpan(0, frames * 2)); // whole frames only
}

encoder.Finish();
```

- The decoded file is exactly as long as the audio written.
- Samples are taken in [Vorbis channel order](decoding.md#channel-order). The encoder does not reorder them, so reorder surround audio read from a WAV file first.
- Float input is nominally -1 to 1. NaN and infinite samples are encoded as 0.
- The encoder does not change the sample rate: see [Resampling](resampling.md).
- Disposing an unfinished encoder finishes the file.
- If encoding or writing fails, the encoder is faulted and writes nothing more, so the output is left visibly truncated rather than looking like a complete, shorter file.

## Quality

Without other settings the encoder writes at variable bitrate, `VorbisQuality.Medium`. Settings are given when the encoder is made, in a `VorbisEncoderSettings`:

<!-- example: quality -->
```csharp
var settings = new VorbisEncoderSettings { Quality = VorbisQuality.High };
using var encoder = new VorbisEncoder(File.Create(path), 2, 44100, settings);
```

Quality runs from 0.0 to 1.0, and any value in between works.

| `VorbisQuality` | Value | What to expect |
| --- | --- | --- |
| `Lowest` | 0.1 | The smallest files, with the most noise and the top of the band cut |
| `Low` | 0.3 | Small files, with the top of the band cut |
| `Medium` | 0.5 | The default: the full band |
| `High` | 0.7 | Larger and cleaner |
| `Maximum` | 0.9 | Very clean |
| `NearLossless` | 1.0 | Close to lossless, and large |

If you have a quality on the scale of the Xiph.Org encoder, libvorbis (-1 to 10), or text from a user:

<!-- example: quality-values -->
```csharp
double fromLibvorbis = VorbisQuality.FromLibvorbis(6); // libvorbis's -1 to 10
bool read = VorbisQuality.TryParse("near-lossless", out double quality); // or "0.65"
```

The mapping from libvorbis is approximate: the files are of similar size, not identical.

## Bitrate

To aim for a size instead, set `Bitrate`. `MinBitrate` and `MaxBitrate` are optional limits:

<!-- example: bitrate -->
```csharp
var settings = new VorbisEncoderSettings
{
    Bitrate = 128_000,    // the average to aim for, in bits per second
    MaxBitrate = 160_000, // optional, as is MinBitrate
};
```

- Over a file of some seconds the average lands within about 5% of `Bitrate`, in one pass.
- The limits hold over any one second of audio. Where both cannot hold, the maximum wins.
- The encoder never pads, so silence may fall short of a minimum.
- `Quality` then sets where the encoder starts.

## Deep mode

`VorbisEncodingMode.Deep` builds codebooks for the file being written. The result decodes to the same audio as the default `Fast` mode and is never larger.

<!-- example: deep -->
```csharp
var settings = new VorbisEncoderSettings { Mode = VorbisEncodingMode.Deep };
```

Nothing is written until the file is finished, and data for the whole file is kept in memory, usually a few bytes per sample. Use `Fast` to stream.

## Other settings

| Setting | Default | What it does |
| --- | --- | --- |
| `Tags` | none | The file's comments: see [Tags and loops](tags-and-loops.md) |
| `LoopPoints` | none | A loop to record in the file: see [Tags and loops](tags-and-loops.md#writing-a-loop) |
| `BlockSwitching` | on | Uses short blocks around sharp sounds, so that noise does not spread ahead of them |
| `PointStereo` | on | Stereo only, up to `High`: codes the high frequencies as one value with a level per channel. Smaller files, with less stereo detail up there |
| `ChannelCoupling` | off | Codes stereo and surround pairs together, losslessly. It makes files with closely matched channels smaller and many others larger |
| `LfeCutoff` | none | 5.1, 6.1 and 7.1 only: stops coding the LFE channel above this frequency in Hz |
| `MaxCodewordLength` | 24 | 20, 24 or 32 bits: see below |
| `SerialNumber` | random | The Ogg stream's serial number. Fix it to make output repeatable |

**Codeword length.** The Vorbis specification allows codewords of 32 bits, but the widely used libvorbis decoder misreads them, which is heard as pops and dropouts in players built on it. Keep the default unless every player of your files is known to handle 32.

Invalid settings are refused when the encoder is constructed.

## Chained output

Several pieces can go into one file, each with its own format, settings and tags:

<!-- example: encode-chained -->
```csharp
using (var encoder = new VorbisEncoder(File.Create(path), 2, 44100, new() { Tags = [new("TITLE", "One")] }))
{
    encoder.Write(first);
    encoder.StartNextLink(2, 44100, new() { Tags = [new("TITLE", "Two")] });
    encoder.Write(second);
}
```

Not every player supports chained files; some play only the first link. `LinkCount` says how many have been started, and `FramesWritten` counts the frames of the current one.

## Without Ogg

`VorbisPacketEncoder` gives you the Vorbis packets themselves: see [Packets](packets.md).
