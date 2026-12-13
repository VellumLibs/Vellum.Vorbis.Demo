// Copyright (c) 2026 Rathinosk(TM) Entertainment.
// SPDX-License-Identifier: MIT
// MIT License: see LICENSE.md in the demo's folder.

using Vellum.Vorbis.Demo.Audio;
using Vellum.Vorbis.Demo.Window;

namespace Vellum.Vorbis.Demo.Tests;

public class WindowLogicTests
{
    [Fact]
    public void ADragShowsThePlaceAndChoosesItOnlyOnRelease()
    {
        var drag = new BarDrag();
        drag.Move(50, 101);
        Assert.Null(drag.Place);

        drag.Press(25, 101);
        Assert.Equal(0.25, drag.Place);
        drag.Move(50, 101);
        Assert.Equal(0.5, drag.Place);

        // Past the ends of the bar, the nearest end.
        drag.Move(500, 101);
        Assert.Equal(1, drag.Place);
        drag.Move(-3, 101);
        Assert.Equal(0, drag.Place);

        Assert.Equal(0, drag.Release());
        Assert.Null(drag.Place);
        Assert.Null(drag.Release());
    }

    [Fact]
    public void ACanceledDragChoosesNothing()
    {
        var drag = new BarDrag();
        Assert.False(drag.Cancel());

        drag.Press(25, 101);

        Assert.True(drag.Cancel());
        Assert.Null(drag.Release());
    }

    [Theory]
    [InlineData(Keys.Space, "PlayOrPause", false)]
    [InlineData(Keys.S, "Stop", false)]
    [InlineData(Keys.Home, "ToStart", false)]
    [InlineData(Keys.Left, "Back", true)]
    [InlineData(Keys.Right, "Forward", true)]
    [InlineData(Keys.End, "ToEnd", false)]
    [InlineData(Keys.L, "Loop", false)]
    [InlineData(Keys.Control | Keys.O, "Open", false)]
    [InlineData(Keys.Control | Keys.E, "Export", false)]
    public void KeysGiveTheirCommands(Keys key, string command, bool repeats)
    {
        Assert.Equal(command, Shortcuts.For(key, isRepeat: false).ToString());
        Assert.Equal(repeats, Shortcuts.For(key, isRepeat: true) is not null);
    }

    [Theory]
    [InlineData(Keys.O)]
    [InlineData(Keys.Control | Keys.S)]
    [InlineData(Keys.Alt | Keys.Left)]
    public void OtherKeysAreLeftAlone(Keys key) => Assert.Null(Shortcuts.For(key, isRepeat: false));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(65.9, "1:05")]
    [InlineData(3725, "1:02:05")]
    [InlineData(90000, "25:00:00")]
    public void TimesAreShort(double seconds, string expected) => Assert.Equal(expected, Texts.Time(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0, "0 bytes")]
    [InlineData(999, "999 bytes")]
    [InlineData(1000, "1 KB")]
    [InlineData(812_400, "812 KB")]
    [InlineData(3_140_000, "3.1 MB")]
    public void SizesAreShort(long bytes, string expected) => Assert.Equal(expected, Texts.Size(bytes));

    [Theory]
    [InlineData(44100, 2, 0, 1, "Ogg Vorbis · 44.1 kHz · stereo")]
    [InlineData(8000, 1, 0, 1, "Ogg Vorbis · 8 kHz · mono")]
    [InlineData(11025, 6, 1, 3, "Ogg Vorbis · 11.025 kHz · 6 channels · part 2 of 3")]
    public void DetailsNameTheFormatAndThePart(int rate, int channels, int part, int partCount, string expected) =>
        Assert.Equal(expected, Texts.Details("Ogg Vorbis", AudioFormat.WithUsualSpeakers(rate, channels), part, partCount));

    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("a\r\nb\tc\0", "a␍␊b␉c␀")]
    [InlineData("\u007F \u0085", "␡ \uFFFD")]
    [InlineData("left\u202Eright\u2066\u200F", "left\uFFFDright\uFFFD\uFFFD")] // would reorder the text around them
    [InlineData("\u2028", "\uFFFD")]
    [InlineData("👩\u200D🚀", "👩\u200D🚀")] // a joiner inside an emoji stays
    public void TextFromAFileIsMadeHarmless(string text, string expected) => Assert.Equal(expected, Texts.Safe(text));

    [Fact]
    public void LongTextFromAFileIsCutWithoutBreakingACharacter()
    {
        Assert.Equal(new string('a', 500) + "…", Texts.Safe(new string('a', 100_000)));
        Assert.Equal(new string('a', 499) + "…", Texts.Safe(new string('a', 499) + "🚀"));
    }

    [Fact]
    public void EveryCommentGetsARow()
    {
        var tags = new FileTags("vendor", [new Tag("ARTIST", "one"), new Tag("ARTIST", "two\n"), new Tag(null, "no equals sign")]);

        Assert.Equal([("ARTIST", "one"), ("ARTIST", "two␊"), ("", "no equals sign")], Texts.TagRows(tags));
    }

    [Fact]
    public void AnEndlessCommentListIsCutAndSaysSo()
    {
        var tags = new FileTags("vendor", [.. Enumerable.Range(0, 5000).Select(i => new Tag("N", i.ToString()))]);

        var rows = Texts.TagRows(tags);

        Assert.Equal(1001, rows.Count);
        Assert.Equal(("…", "4000 more comments"), rows[^1]);
    }

    [Theory]
    [InlineData(null, "Tags are shown for Ogg Vorbis files.")]
    [InlineData(0, "No tags · written by Some Encoder")]
    [InlineData(2, "Tags · written by Some Encoder")]
    public void TheHeadingSaysWhatTagsThereAre(int? count, string expected)
    {
        var tags = count is { } n ? new FileTags("Some Encoder", [.. Enumerable.Repeat(new Tag("A", "b"), n)]) : null;

        Assert.Equal(expected, Texts.TagsHeading(tags));
    }

    [Theory]
    [InlineData(1_234_000, 100, 10_000_000, "1.2 MB · 99 kbit/s on average · 12.3% of the original file")]
    [InlineData(800_000, 50, 400_000, "800 KB · 128 kbit/s on average · 200% of the original file")]
    public void APreviewIsDescribedBySizeBitrateAndShare(long size, int seconds, long original, string expected) =>
        Assert.Equal(expected, Texts.Preview(size, TimeSpan.FromSeconds(seconds), original));
}
