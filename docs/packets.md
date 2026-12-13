# Packets

For Ogg files, use `VorbisDecoder` and `VorbisEncoder`. When Vorbis packets travel some other way, such as inside your own container or over your own protocol, work with the packets directly.

A Vorbis stream is three header packets (identification, comment and setup) followed by audio packets. Keep them in order, and keep the headers: nothing decodes without them.

## Encoding to packets

`VorbisPacketEncoder` takes the same settings as `VorbisEncoder`:

<!-- example: packet-encode -->
```csharp
var encoder = new VorbisPacketEncoder(channels: 2, sampleRate: 44100);
Send(encoder.IdentificationHeader);
Send(encoder.CommentHeader);
Send(encoder.SetupHeader);

void SendReady()
{
    while (encoder.TryTakePacket(out VorbisEncodedPacket packet))
    {
        Send(packet.Data, packet.GranulePosition);
    }
}

encoder.Write(samples); // as many times as there is audio
SendReady();
encoder.Finish();
SendReady();
```

Each `VorbisEncodedPacket` has its bytes (`Data`), its `GranulePosition` (the number of frames decoded once this packet is) and `IsLast`. The last packet's granule position is trimmed to the exact length of the audio.

In [deep mode](encoding.md#deep-mode), `SetupHeader` and all audio packets are available only after `Finish`.

`VorbisPacketEncoder.Vendor` is the vendor string written in the comment header, and `VorbisPacketEncoder.MaxSampleRate` the highest rate accepted.

## Decoding packets

`VorbisPacketDecoder` is made from the three headers. `Decode` returns how many frames a packet completed, and `GetPcm` gives each channel's samples:

<!-- example: packet-decode -->
```csharp
var decoder = new VorbisPacketDecoder(sent[0], sent[1], sent[2]);
foreach (byte[] packet in sent.Skip(3))
{
    int frames = decoder.Decode(packet); // none for the first packet
    if (frames > 0)
    {
        left.AddRange(decoder.GetPcm(channel: 0)); // one span per channel
    }
}

// The encoder's last granule position is the exact length: drop what lies past it.
left.RemoveRange((int)total, left.Count - (int)total);
```

- The samples from `GetPcm` are valid until the next `Decode`.
- The first packet returns no frames: it only prepares the overlap with the second.
- Nothing is trimmed for you. Your container must carry the length, or the granule positions.
- `MaxFrames` is the most one packet can return, for sizing buffers.
- After a lost packet or a jump, call `Reset`. The next packet then returns no frames.
- A packet that cannot be decoded sets `Discarded` and returns no frames.
- Decoding allocates nothing.
