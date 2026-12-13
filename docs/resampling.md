# Resampling

The decoder and the encoder keep the sample rate they are given. `PcmResampler` converts interleaved float samples between any two whole-number rates, for example after decoding to match an audio device, or before encoding. It does not depend on Vorbis, so it works on any PCM audio.

## All at once

<!-- example: resample-all -->
```csharp
VorbisDecodedAudio audio = VorbisDecoder.DecodeAll(File.OpenRead(path));

float[] converted = PcmResampler.ConvertAll(
    audio.Samples, audio.Info.Channels, audio.Info.SampleRate, outputRate: 48000);
VorbisLoopPoints? loop = audio.LoopPoints?.ConvertRate(audio.Info.SampleRate, 48000);
```

## As a stream

`Convert` takes as much input as the output has room for, and says how much it used. When the input ends, call `Finish` until it returns 0:

<!-- example: resample-stream -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
var channels = decoder.Info.Channels;
var resampler = new PcmResampler(channels, decoder.Info.SampleRate, 48000, PcmResamplerQuality.High);
var input = new float[4096 * channels];
var output = new float[4096 * channels];

int frames;
while ((frames = decoder.Read(input)) > 0)
{
    var pending = input.AsSpan(0, frames * channels);
    while (!pending.IsEmpty)
    {
        resampler.Convert(pending, output, out int read, out int written);
        Play(output.AsSpan(0, written * channels));
        pending = pending[(read * channels)..];
    }
}

while ((frames = resampler.Finish(output)) > 0)
{
    Play(output.AsSpan(0, frames * channels));
}
```

- The first output frame is at the time of the first input frame, and the output lasts as long as the input: `PcmResampler.GetOutputLength` gives the frame count.
- Output comes slightly behind the input, so an early call may write nothing.
- Input and output must not be the same memory.
- Converting allocates nothing once the resampler exists. Call `Reset` to start over, for example after a seek.
- Output is not clipped: near full scale it may pass -1 or 1 slightly.

## Quality

| `PcmResamplerQuality` | Aliases and images | Flat up to (at 44.1 kHz) | Cost |
| --- | --- | --- | --- |
| `High` (default) | at least 120 dB down | 20 kHz | |
| `Fast` | at least 80 dB down | 17.5 kHz | about half |

## Limits

Rates from 1 to 768,000 Hz (`PcmResampler.MaxRate`), at most 1024 times apart (`PcmResampler.MaxRatio`), and 1 to 255 channels.

## Loop points

`VorbisLoopPoints.ConvertRate` moves a loop to the new rate, to the nearest frame. When the loop's length does not fall on a whole frame, the join is off by up to half a frame. To avoid even that, resample what a looping decoder returns (see [Playing a loop](tags-and-loops.md#playing-a-loop)): the audio then has no join to get wrong.
