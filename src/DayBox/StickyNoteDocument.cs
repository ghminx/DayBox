using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Documents;

namespace DayBox;

internal static class StickyNoteDocument
{
    public static FlowDocument Create(string text, StickyNoteFormat? format)
    {
        var document = new FlowDocument { PagePadding = new Thickness(0), ColumnWidth = double.PositiveInfinity };
        document.Resources[typeof(Paragraph)] = new Style(typeof(Paragraph))
        {
            Setters = { new Setter(Block.MarginProperty, new Thickness(0)) }
        };
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var marks = format?.Marks ?? [];
        var bullets = (format?.Bullets ?? []).ToHashSet();
        var offset = 0;
        var markIndex = 0;
        List? list = null;
        for (var line = 0; line < lines.Length; line++)
        {
            var paragraph = new Paragraph();
            var value = lines[line];
            var position = 0;
            while (markIndex < marks.Length && marks[markIndex].Start < offset + value.Length)
            {
                var mark = marks[markIndex++];
                var start = mark.Start - offset;
                if (position < start) paragraph.Inlines.Add(new Run(value[position..start]));
                var run = new Run(value.Substring(start, mark.Length));
                if (mark.Bold) run.FontWeight = FontWeights.Bold;
                if (mark.Strike) run.TextDecorations = TextDecorations.Strikethrough;
                paragraph.Inlines.Add(run);
                position = start + mark.Length;
            }
            if (position < value.Length) paragraph.Inlines.Add(new Run(value[position..]));

            if (bullets.Contains(line))
            {
                if (list is null)
                {
                    list = new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new Thickness(0),
                        Padding = new Thickness(21, 0, 0, 0) };
                    document.Blocks.Add(list);
                }
                list.ListItems.Add(new ListItem(paragraph));
            }
            else
            {
                document.Blocks.Add(paragraph);
                list = null;
            }
            offset += value.Length + 1;
        }
        return document;
    }

    public static bool HasStrike(object? decorations) =>
        decorations is TextDecorationCollection collection &&
        collection.Any(decoration => decoration.Location == TextDecorationLocation.Strikethrough);

    public static (string Text, StickyNoteFormat? Format) Read(FlowDocument document)
    {
        var text = new StringBuilder();
        var marks = new List<StickyNoteMark>();
        var bullets = new List<int>();
        var line = -1;

        void BeginLine(bool bullet)
        {
            if (++line > 0) text.Append('\n');
            if (bullet) bullets.Add(line);
        }

        void ReadInlines(InlineCollection inlines, bool parentStrike)
        {
            foreach (var inline in inlines)
            {
                var strike = parentStrike || HasStrike(inline.TextDecorations);
                switch (inline)
                {
                    case Run { Text.Length: > 0 } run:
                        var bold = run.FontWeight.ToOpenTypeWeight() >= 600;
                        if (bold || strike) marks.Add(new(text.Length, run.Text.Length, bold, strike));
                        text.Append(run.Text);
                        break;
                    case Span span:
                        ReadInlines(span.Inlines, strike);
                        break;
                    case LineBreak:
                        BeginLine(false);
                        break;
                }
            }
        }

        void ReadBlocks(BlockCollection blocks, bool bullet)
        {
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case Paragraph paragraph:
                        BeginLine(bullet);
                        ReadInlines(paragraph.Inlines, false);
                        bullet = false;
                        break;
                    case List list:
                        foreach (var item in list.ListItems) ReadBlocks(item.Blocks, true);
                        break;
                }
            }
        }

        ReadBlocks(document.Blocks, false);
        return (text.ToString(), marks.Count == 0 && bullets.Count == 0 ? null : new(marks.ToArray(), bullets.ToArray()));
    }
}
