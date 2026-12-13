# Tags and loops

## Reading tags

A Vorbis file carries a list of comments, each normally `NAME=value`, plus a vendor string naming the encoder. Names are compared ignoring case, and a name may appear more than once.

<!-- example: read-tags -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
VorbisComments comments = decoder.Comments;

string? title = comments.GetFirstValue("title"); // names ignore case
IReadOnlyList<string> artists = comments.GetValues("ARTIST"); // names may repeat

foreach (VorbisComment entry in comments.Entries)
{
    if (entry.IsValid)
    {
        Show(entry.Name!, entry.Value!);
    }
}
```

`VorbisComments` also has `Vendor`, and `IsComplete`, which is false when the comment header was cut short. An entry without the `NAME=value` form is kept, with `IsValid` false and the raw text in `Text`.

Common names are `TITLE`, `ARTIST`, `ALBUM`, `DATE`, `GENRE`, `TRACKNUMBER` and `DESCRIPTION`. Treat values as untrusted text from the file.

In a chained file, `Comments` changes with the link being played.

## Writing tags

<!-- example: write-tags -->
```csharp
var settings = new VorbisEncoderSettings
{
    Tags =
    [
        new("TITLE", "Overworld"),
        new("ARTIST", "First composer"),
        new("ARTIST", "Second composer"),
    ],
};
```

A name is printable ASCII without `=`; a value is any text. The encoder always adds an `ENCODER` tag naming this library and its version, in place of any you give.

The library does not edit the tags of an existing file. Writing new ones means encoding the audio again, which loses a little quality each time:

<!-- example: keep-tags -->
```csharp
VorbisDecodedAudio audio = VorbisDecoder.DecodeAll(File.OpenRead(path));

// Loop points are written from LoopPoints, so their tags must not be among the others.
var tags = VorbisEncoderSettings.TagsFrom(audio.Comments)
    .Where(tag => !tag.Key.Equals("LOOPSTART", StringComparison.OrdinalIgnoreCase)
        && !tag.Key.Equals("LOOPLENGTH", StringComparison.OrdinalIgnoreCase));
var settings = new VorbisEncoderSettings
{
    Quality = VorbisQuality.Low,
    Tags = [.. tags],
    LoopPoints = audio.LoopPoints,
};

using var encoder = new VorbisEncoder(File.Create(outputPath), audio.Info.Channels, audio.Info.SampleRate, settings);
encoder.Write(audio.Samples);
```

## Loop points

Game music often has an introduction followed by a section that repeats. The `LOOPSTART` and `LOOPLENGTH` comments record it, in sample frames. They are a common convention, not part of the Vorbis specification. The library reads them as a `VorbisLoopPoints` with `Start`, `Length` and `End`.

## Playing a loop

A decoder on a seekable stream loops with no gap. `LoopRegion` starts as the file's tagged loop, and `LoopCount` says how many times to jump back:

<!-- example: play-loop -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
if (decoder.LoopRegion is not null) // the tagged loop, when there is one
{
    decoder.LoopCount = 2; // or VorbisDecoder.LoopForever
}

var buffer = new float[4096 * decoder.Info.Channels];
int frames;
while ((frames = decoder.Read(buffer)) > 0)
{
    Play(buffer.AsSpan(0, frames * decoder.Info.Channels));
}
```

With a count of 2, the loop is heard three times, then the rest of the file plays. Setting `LoopCount` with no `LoopRegion` throws `InvalidOperationException`.

You can loop any region, tagged or not:

<!-- example: own-loop -->
```csharp
using var decoder = new VorbisDecoder(File.OpenRead(path));
decoder.LoopRegion = new VorbisLoopPoints(Start: 4410, Length: 8820);
decoder.LoopCount = VorbisDecoder.LoopForever;
// ... and later, to let the music run on to its end:
decoder.LoopCount = 0;
```

Wrapping round a loop allocates no memory, except when the region crosses more than 16 links of a chained file, or fewer very large ones.

`decoder.LoopPoints` is the tagged loop fitted to the audio: an end past the file's end is moved to it, and a start past it means no loop.

## Writing a loop

<!-- example: write-loop -->
```csharp
var settings = new VorbisEncoderSettings
{
    LoopPoints = new VorbisLoopPoints(Start: 11025, Length: 22050), // in sample frames
};
```

`Tags` must not also hold `LOOPSTART` or `LOOPLENGTH`. An end past the audio is allowed; a start at or past it makes finishing throw `InvalidOperationException`, after the file has been written in full.

To read the tags exactly as written, without fitting them to the audio:

<!-- example: loop-from-comments -->
```csharp
VorbisLoopPoints? loop = VorbisLoopPoints.FromComments(decoder.Comments); // the tags as written
```

To move a loop to another sample rate, see [Resampling](resampling.md#loop-points).
