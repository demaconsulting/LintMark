// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Collections.Immutable;
using DemaConsulting.LintMark.Configuration;
using DemaConsulting.LintMark.Document;
using DemaConsulting.LintMark.Formatting;
using DemaConsulting.LintMark.Formatting.Blocks;
using DemaConsulting.LintMark.Linting;

namespace DemaConsulting.LintMark.Tests;

/// <summary>
///     Test that the TableFormatter class writes pipe tables in the compact or aligned layout, keeps the text of the cells,
///     the widths of the delimiter cells and the prefix of the lines, and leaves a table as written when it cannot be sure of
///     the result.
/// </summary>
public class TableFormatterTests
{
    /// <summary>
    ///     The formatter under test.
    /// </summary>
    private static readonly TableFormatter Formatter = new();

    /// <summary>
    ///     A configuration that asks for aligned tables.
    /// </summary>
    private static readonly LintMarkConfig Aligned = LintMarkConfig.Default with { Tables = TableStyle.Aligned };

    /// <summary>
    ///     Asserts that the formatter alone turns the input into the expected text and that the result is safe and stable.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="expected">The expected output.</param>
    /// <param name="config">The configuration, or <see langword="null"/> for the defaults.</param>
    private static void AssertFormats(string input, string expected, LintMarkConfig? config = null) =>
        BlockFormatterAssertions.AssertFormatterOutput(Formatter, input, expected, config);

    /// <summary>
    ///     Test that pipe tables are accepted and grid tables and other blocks are not.
    /// </summary>
    [Theory]
    [InlineData("| a |\n| --- |\n", true)]
    [InlineData("a | b\n--|--\n", true)]
    [InlineData("+---+\n| a |\n+---+\n", false)]
    [InlineData("text\n", false)]
    [InlineData("- | a |\n  | --- |\n", true)]
    public void TableFormatter_CanFormat_Blocks_AcceptsOnlyPipeTables(string text, bool accepted)
    {
        // Arrange: a document
        var document = BlockFormatterAssertions.Parse(text);

        // Act & Assert: a block is accepted exactly when it is a pipe table
        Assert.Equal(accepted, document.Blocks.Any(block => Formatter.CanFormat(block)));
    }

    /// <summary>
    ///     Test that the compact layout puts one blank inside each pipe and keeps the dashes and colons of every delimiter cell.
    /// </summary>
    [Theory]
    [InlineData("|a|b|\n|-|-|\n|1|2|\n", "| a | b |\n| - | - |\n| 1 | 2 |\n")]
    [InlineData("|a|b|c|d|\n|:-|:-:|-:|-----|\n", "| a | b | c | d |\n| :- | :-: | -: | ----- |\n")]
    [InlineData("a | b\n--- | ---\n1 | 2\n", "| a | b |\n| --- | --- |\n| 1 | 2 |\n")]
    [InlineData("|  a   |   b|\n| ----- | ---- |\n|   1|2   |\n", "| a | b |\n| ----- | ---- |\n| 1 | 2 |\n")]
    [InlineData("| a | b |   \n| --- | --- |  \n| 1 | 2 |\t\n", "| a | b |\n| --- | --- |\n| 1 | 2 |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| | x |\n", "| a | b |\n| --- | --- |\n| | x |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| x | |\n", "| a | b |\n| --- | --- |\n| x | |\n")]
    [InlineData("| 日本語 | é |\n|---|---|\n| ab | 😀 |\n", "| 日本語 | é |\n| --- | --- |\n| ab | 😀 |\n")]
    public void TableFormatter_Format_CompactLayout_IsWrittenFromTheCells(string input, string expected) =>
        AssertFormats(input, expected);

    /// <summary>
    ///     Test that a table that is already compact is not touched.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_CompactTable_ProposesNothing() =>
        BlockFormatterAssertions.AssertUnchanged("| a | b |\n| :--- | ---: |\n| 1 | 2 |\n");

    /// <summary>
    ///     Test that the text of a cell is kept byte for byte: escaped pipes, code spans, inline HTML, links and trailing backslashes.
    /// </summary>
    [Theory]
    [InlineData("|a|b|\n|-|-|\n|`x\\|y`|<b>z</b>|\n", "| a | b |\n| - | - |\n| `x\\|y` | <b>z</b> |\n")]
    [InlineData("|a|b|\n|-|-|\n|[l](http://x.org \"t\")|![i](u.png)|\n", "| a | b |\n| - | - |\n| [l](http://x.org \"t\") | ![i](u.png) |\n")]
    [InlineData("|a|b|\n|-|-|\n|x \\\\ y|trailing\\|\n", "| a | b |\n| - | - |\n| x \\\\ y | trailing\\| |\n")]
    [InlineData("|a|b|\n|-|-|\n|*em*|__st__ &amp; &lt;|\n", "| a | b |\n| - | - |\n| *em* | __st__ &amp; &lt; |\n")]
    public void TableFormatter_Format_CellText_IsKeptByteForByte(string input, string expected) => AssertFormats(input, expected);

    /// <summary>
    ///     Test that rows with more or fewer cells than the header keep the cells they have and a line of text keeps no pipe.
    /// </summary>
    [Theory]
    [InlineData("a | b\n--- | ---\n1 | 2 | 3\n4 |\n", "| a | b |\n| --- | --- |\n| 1 | 2 | 3 |\n| 4 |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| 1 | 2 |\nno pipe here\n", "| a | b |\n| --- | --- |\n| 1 | 2 |\nno pipe here\n")]
    public void TableFormatter_Format_RowsOfOtherLength_AreNeverRepaired(string input, string expected) => AssertFormats(input, expected);

    /// <summary>
    ///     Test that the prefix of every line (list markers, indentation, quote markers) is kept.
    /// </summary>
    [Theory]
    [InlineData("- |a|b|\n  |-|-|\n  |1|2|\n", "- | a | b |\n  | - | - |\n  | 1 | 2 |\n")]
    [InlineData("- item\n\n  |a|b|\n  |:-:|-:|\n  |1|2|\n", "- item\n\n  | a | b |\n  | :-: | -: |\n  | 1 | 2 |\n")]
    [InlineData("> |a|b|\n> |-|-|\n> |1|2|\n", "> | a | b |\n> | - | - |\n> | 1 | 2 |\n")]
    [InlineData("> > |a|b|\n> > |-|-|\n", "> > | a | b |\n> > | - | - |\n")]
    [InlineData("1. one\n\n   > |a|b|\n   > |-|-|\n   > |1|2|\n", "1. one\n\n   > | a | b |\n   > | - | - |\n   > | 1 | 2 |\n")]
    [InlineData("   |a|b|\n   |-|-|\n", "   | a | b |\n   | - | - |\n")]
    public void TableFormatter_Format_TableInContainer_KeepsThePrefix(string input, string expected) => AssertFormats(input, expected);

    /// <summary>
    ///     Test that tables are left as written when the reading is not certain: a tab in a cell, a trailing backslash, a cell with a
    ///     no-break space at its edge (the parser's cell is not the cell this reading finds), a grid table.
    /// </summary>
    [Theory]
    [InlineData("|a\tb|c|\n|-|-|\n")]
    [InlineData("|a|b\\\\|\n|-|-|\n|1|2|\n")]
    [InlineData("|\u00A0a|b\u00A0|\n|-|-|\n")]
    [InlineData("+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n")]
    public void TableFormatter_Format_UncertainTable_IsLeftAsWritten(string input) =>
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input).Edits);

    /// <summary>
    ///     Test that a table with an unescaped pipe inside a code span, an HTML tag, math or an autolink is left as written:
    ///     GFM splits the cell at that pipe and Pandoc does not, so no rewrite of the blanks around the cells is safe.
    /// </summary>
    [Theory]
    [InlineData("|a|b|\n|-|-|\n|`x|y`|z|\n")]
    [InlineData("| a | b |\n| --- | --- |\n| `a|b` | c |\n")]
    [InlineData("|a|b|\n|-|-|\n|<span title=\"a|b\">x</span>|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|$a|b$|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|<http://x/a|b>|z|\n")]
    [InlineData("| a | b |\n| --- | --- |\n|<span title=\"a>b|c\">x</span>|y|\n")]
    [InlineData("| a | b |\n| --- | --- |\n|<span title='a>b|c'>x</span>|y|\n")]
    [InlineData("| a | b |\n| --- | --- |\n|<!-- a>b|c -->|y|\n")]
    public void TableFormatter_Format_PipeInsideCodeSpanMathOrHtml_IsLeftAsWritten(string input) =>
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input).Edits);

    /// <summary>
    ///     Test that a pipe inside the text of a link splits the cell as the parser does (Pandoc splits it too), and that the
    ///     rewrite then keeps the page.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_PipeInsideLinkText_SplitsTheCellAsTheParserDoes() =>
        AssertFormats("|a|b|\n|-|-|\n|[a|b](u)|z|\n", "| a | b |\n| - | - |\n| [a | b](u) | z |\n");

    /// <summary>
    ///     Test that the dashes and colons of every delimiter cell are kept exactly, also below three dashes, so that the
    ///     relative column widths Pandoc derives from them do not change.
    /// </summary>
    [Theory]
    [InlineData("|a|b|\n|-|---|\n", "| a | b |\n| - | --- |\n")]
    [InlineData("|ID|Item|Reason|Explanation|\n|:--|:---|:-----|:----------|\n", "| ID | Item | Reason | Explanation |\n| :-- | :--- | :----- | :---------- |\n")]
    [InlineData("|a|b|c|\n|:-:|--:|:-|\n", "| a | b | c |\n| :-: | --: | :- |\n")]
    public void TableFormatter_Format_DelimiterWidths_AreKeptExactly(string input, string expected)
    {
        // Act & Assert: the compact layout is as expected, and the aligned layout writes the same delimiter row
        AssertFormats(input, expected);
        var aligned = BlockFormatterAssertions.ApplyFormatter(Formatter, input, Aligned).Formatted;
        Assert.Equal(expected.Split('\n')[1], aligned.Split('\n')[1]);
    }

    /// <summary>
    ///     Test that a padded table whose delimiter row makes Pandoc size the columns (7 : 63 dashes) keeps that row and is
    ///     compacted, so the rendered widths stay 10 % and 90 %.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_TableWithWidthIntent_KeepsTheDelimiterRow()
    {
        // Arrange: the header and body padded to the delimiter row, which is wider than Pandoc's limit
        var dashes = new string('-', 63);
        var input = $"| Name  | Description{new string(' ', 52)} |\n|-------|{dashes}|\n| a     | b{new string(' ', 62)} |\n";

        // Act & Assert: the delimiter cells keep their dashes; the cells lose their padding
        AssertFormats(input, $"| Name | Description |\n| ------- | {dashes} |\n| a | b |\n");
    }

    /// <summary>
    ///     Test that a compact table with a long delimiter row that fits the line length is already canonical.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_TableWithLongDelimiter_ProposesNothing() =>
        BlockFormatterAssertions.AssertUnchanged($"| a | b |\n| ------- | {new string('-', 63)} |\n| 1 | 2 |\n");

    /// <summary>
    ///     Test that the end pipes are added to a table without them and the dashes of its delimiter cells are kept.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_NoEndPipes_KeepsTheDelimiterCounts() =>
        AssertFormats("a | b\n---|-\n1 | 2\n", "| a | b |\n| --- | - |\n| 1 | 2 |\n");

    /// <summary>
    ///     Test that a delimiter row wider than the line length is scaled in proportion to fit it exactly, with the prefix of
    ///     a container counted.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_DelimiterWiderThanLineLength_IsScaledInProportion()
    {
        // Arrange: four columns of 10, 20, 30 and 60 dashes; a limit of 60 leaves 47 for the dashes
        var delimiter = string.Join('|', new[] { 10, 20, 30, 60 }.Select(count => new string('-', count)));
        const string scaled = "| ---- | -------- | ------------ | ----------------------- |";

        // Act & Assert: the widths become 4, 8, 12 and 23 (largest remainder), and the line is 60 columns wide
        Assert.Equal(60, scaled.Length);
        AssertFormats($"|a|b|c|d|\n|{delimiter}|\n", $"| a | b | c | d |\n{scaled}\n", LintMarkConfig.Default with { LineLength = 60 });
        AssertFormats($"> |a|b|c|d|\n> |{delimiter}|\n", $"> | a | b | c | d |\n> {scaled}\n", LintMarkConfig.Default with { LineLength = 62 });
    }

    /// <summary>
    ///     Test that scaling keeps at least three dashes plus the colons of a column, and never widens a narrower column.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_DelimiterScaling_KeepsMinimumsAndNarrowColumns()
    {
        // Arrange: a left-aligned column of 3, a column of 1 and a column of 100 dashes, with a limit of 40
        var input = $"|a|b|c|\n|:--|-|{new string('-', 100)}|\n";

        // Act & Assert: the first two columns keep their widths; the third takes the rest of the 40 columns
        AssertFormats(input, $"| a | b | c |\n| :-- | - | {new string('-', 26)} |\n", LintMarkConfig.Default with { LineLength = 40 });
    }

    /// <summary>
    ///     Test that the minimum widths are written when even they do not fit the line length.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_DelimiterMinimumsDoNotFit_WritesTheMinimums() =>
        AssertFormats($"|a|b|c|\n|:--|-|{new string('-', 100)}|\n", "| a | b | c |\n| :-- | - | --- |\n", LintMarkConfig.Default with { LineLength = 14 });

    /// <summary>
    ///     Test that padding which alone makes Pandoc size the columns by the delimiter row is kept (compacting it would
    ///     make Pandoc size them by their content).
    /// </summary>
    [Fact]
    public void TableFormatter_Format_PaddingThatMakesPandocUseWidths_IsKept()
    {
        // Arrange: a table whose padded rows are wider than Pandoc's limit; its delimiter row is short
        var input = $"| Key | Value{new string(' ', 68)} |\n| --- | --- |\n| k   | v{new string(' ', 72)} |\n";

        // Act & Assert: nothing changes, in either layout
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input).Edits);
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input, Aligned).Edits);
    }

    /// <summary>
    ///     Test that the blanks of the compact layout are not added when they would make Pandoc size the columns by the
    ///     delimiter row: the rows are kept as written and only the delimiter row is normalized.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_BlanksThatWouldMakePandocUseWidths_AreNotAdded()
    {
        // Arrange: rows of 68 characters between their pipes (Pandoc's measure 71); compact they would measure 75
        var row = $"|{new string('x', 34)}|{new string('y', 34)}|";
        var input = $"{row}\n|---|---|\n{row}\n";

        // Act & Assert: the rows are kept, the delimiter row gets its blanks
        AssertFormats(input, $"{row}\n| --- | --- |\n{row}\n");
        AssertFormats(input, $"{row}\n| --- | --- |\n{row}\n", Aligned);
    }

    /// <summary>
    ///     Test that an aligned layout whose padding would make Pandoc size the columns by the delimiter row is written
    ///     compact instead.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_AlignedPaddingThatWouldCrossTheThreshold_FallsBackToCompact()
    {
        // Arrange: delimiter cells of 3 and 30 dashes and a row with a first cell of 50 characters (Pandoc's measure 54);
        // padding the second cell to its 30 dashes gives 87, compact the table measures 58
        var dashes = new string('-', 30);
        var cell = new string('x', 50);
        var input = $"|a|b|\n|---|{dashes}|\n|{cell}|y|\n";

        // Act & Assert: the table is written compact, with the delimiter row kept
        AssertFormats(input, $"| a | b |\n| --- | {dashes} |\n| {cell} | y |\n", Aligned);
    }

    /// <summary>
    ///     Test that, under the threshold guard, the end pipes a row lacks are added without blanks, so that Pandoc's
    ///     measure of the row does not change.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_NoEndPipesUnderTheGuard_AddsPipesWithoutBlanks()
    {
        // Arrange: a header whose padding alone makes Pandoc size the columns (measure 76); compact it would measure 9
        var padding = new string(' ', 70);
        var input = $"a{padding}| b\n---|---\n1 | 2\n";

        // Act & Assert: the pipes are added directly, the padding is kept
        AssertFormats(input, $"|a{padding}| b|\n| --- | --- |\n|1 | 2|\n");
    }

    /// <summary>
    ///     Test that a table that no layout can write on the same side of Pandoc's threshold, and whose delimiter row is
    ///     not scaled, is left exactly as written rather than written compact across the threshold.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_NoLayoutKeepsPandocChoice_LeavesTableAsWritten()
    {
        // Arrange: the padding makes Pandoc size the columns by the delimiter row (measure 79); compact would measure 10,
        // and the authored layout is not offered (a trailing pipe after the backslash would be escaped), so the table is
        // kept as written
        var input = $"| a | b |\n| --- | --- |\n| x{new string(' ', 70)} | y\\\n";

        // Act & Assert: the table gets no edit in either configured layout
        AssertFormats(input, input);
        AssertFormats(input, input, Aligned);
    }

    /// <summary>
    ///     Test that a delimiter row whose own padding makes the widest line of the table wider than Pandoc's limit is left
    ///     as written, although Pandoc ignores that padding: no layout would keep the widest line on the same side.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_PaddedSeparatorWiderThanThreshold_IsLeftAsWritten()
    {
        // Arrange: a delimiter row of 79 columns (70 blanks before its first dashes); Pandoc's measure is 9, and every
        // layout would write the delimiter row in 13 columns
        var input = $"| a | b |\n|{new string(' ', 70)}---|---|\n| 1 | 2 |\n";

        // Act & Assert: the table gets no edit in either configured layout
        AssertFormats(input, input);
        AssertFormats(input, input, Aligned);
    }

    /// <summary>
    ///     Test that the cells of a row beyond the header, which Pandoc ignores, are measured as written: the compact blanks
    ///     must not carry the line across Pandoc's limit.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_ExtraCellsCrossingThreshold_AreMeasuredAsWritten()
    {
        // Arrange: a last row of 71 columns with a third cell of 65 characters; compact it would be 77 columns wide
        var input = $"| a | b |\n|---|---|\n|1|2|{new string('x', 65)}|\n";

        // Act: format the table, and format the result again
        var formatted = BlockFormatterAssertions.ApplyFormatter(Formatter, input).Formatted;
        var again = BlockFormatterAssertions.ApplyFormatter(Formatter, formatted).Edits;

        // Assert: no line is wider than the limit, the long row is kept as written, and the result is stable
        Assert.All(formatted.Split('\n'), line => Assert.True(line.Length <= PipeTable.PandocColumns, line));
        Assert.Contains($"|1|2|{new string('x', 65)}|\n", formatted, StringComparison.Ordinal);
        Assert.Empty(again);
    }

    /// <summary>
    ///     Test that a narrow table with a row that ends in a backslash and lacks its closing pipe is left exactly as
    ///     written: the pipe cannot be added after the backslash (it would be escaped), nor after a blank (Pandoc would
    ///     read an escaped blank), and so the row, and with it the table, keeps its source.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_RowEndingInBackslashWithoutEndPipe_IsLeftAsWritten()
    {
        // Arrange: a compact table, well below Pandoc's limit, whose last row ends in a backslash without a closing pipe
        const string input = "| a | b |\n| --- | --- |\na|b\\\n";

        // Act & Assert: no edit in either configured layout, and the document is reported as canonical
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input).Edits);
        Assert.Empty(BlockFormatterAssertions.ApplyFormatter(Formatter, input, Aligned).Edits);
        BlockFormatterAssertions.AssertUnchanged(input);
        BlockFormatterAssertions.AssertUnchanged(input, Aligned);
    }

    /// <summary>
    ///     Test that a table with a row that ends in a backslash is still written when its delimiter row must be scaled to
    ///     fit the line length, and that the closing pipe added to that row never follows the backslash directly.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_RowEndingInBackslashWithScaledDelimiter_NeverEscapesTheEndPipe()
    {
        // Arrange: a delimiter row of 2 × 60 dashes, wider than a limit of 40, and a last row that ends in a backslash
        var dashes = new string('-', 60);
        var input = $"| a | b |\n|{dashes}|{dashes}|\na|b\\\n";
        var config = LintMarkConfig.Default with { LineLength = 40 };

        // Act: format the table
        var formatted = BlockFormatterAssertions.ApplyFormatter(Formatter, input, config).Formatted;

        // Assert: the delimiter row is scaled, and the last row gets its closing pipe after a blank, not after the backslash
        var lines = formatted.Split('\n');
        Assert.True(lines[1].Length <= 40);
        Assert.Equal("| a | b\\ |", lines[2]);
    }

    /// <summary>
    ///     Test that the trailing blanks of a row without an end pipe, which Pandoc counts in its last cell, are kept inside
    ///     that cell when the end pipe is added, so that Pandoc's choice of column widths does not change.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_TrailingBlanksOfRowWithoutEndPipe_AreKeptInLastCell()
    {
        // Arrange: the trailing blanks of the last row make Pandoc's measure 82; without them it would be 9
        var padding = new string(' ', 75);
        var input = $"a | b\n---|---\n1 | 2{padding}\n";

        // Act & Assert: the end pipes are added after the trailing blanks, which stay in the last cell
        AssertFormats(input, $"|a | b|\n| --- | --- |\n|1 | 2{padding}|\n");
    }

    /// <summary>
    ///     Test that the aligned layout pads every cell to the width of its delimiter cell, measured in display columns, and
    ///     writes a wider cell as it is without widening the delimiter row.
    /// </summary>
    [Theory]
    [InlineData("| a | 日本 |\n|---|---|\n| long cell | x |\n", "| a   | 日本 |\n| --- | --- |\n| long cell | x   |\n")]
    [InlineData("|h|i|j|\n|:-|-:|:-:|\n|aaaa|bbbb|cccc|\n", "| h  | i  | j   |\n| :- | -: | :-: |\n| aaaa | bbbb | cccc |\n")]
    [InlineData("|a|\n|-|\n|b|\n", "| a |\n| - |\n| b |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| `x\\|y` | z |\n", "| a   | b   |\n| --- | --- |\n| `x\\|y` | z   |\n")]
    [InlineData("|a|b|\n|------|---|\n|long|x|\n", "| a      | b   |\n| ------ | --- |\n| long   | x   |\n")]
    public void TableFormatter_Format_AlignedLayout_PadsToTheDelimiterWidths(string input, string expected) => AssertFormats(input, expected, Aligned);

    /// <summary>
    ///     Test that wide characters are padded by their display width in the aligned layout.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_AlignedWideCharacters_PadToTheDelimiterWidth() =>
        AssertFormats("| 日本 | a |\n| ------ | --- |\n| x | y |\n", "| 日本   | a   |\n| ------ | --- |\n| x      | y   |\n", Aligned);

    /// <summary>
    ///     Test that an aligned table inside a block quote or a list item keeps its prefix.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_AlignedTableInContainer_KeepsThePrefix() =>
        AssertFormats("> |a|b|\n> |----|---|\n> |long|x|\n", "> | a    | b   |\n> | ---- | --- |\n> | long | x   |\n", Aligned);

    /// <summary>
    ///     Test that an aligned table that does not fit the line length is written compact, and that no limit always aligns.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_AlignedTableThatDoesNotFit_FallsBackToCompact()
    {
        // Arrange: the aligned form is 33 columns wide, the compact form 24
        const string input = "| a | bbbbbbbbbbbbbbbb |\n|----------|---|\n| cccccccccc | d |\n";
        const string aligned = "| a          | bbbbbbbbbbbbbbbb |\n| ---------- | --- |\n| cccccccccc | d   |\n";

        // Act & Assert: it fits no limit of 25, fits a limit of 33 and always fits without a limit
        AssertFormats(input, "| a | bbbbbbbbbbbbbbbb |\n| ---------- | --- |\n| cccccccccc | d |\n", Aligned with { LineLength = 25 });
        AssertFormats(input, aligned, Aligned with { LineLength = 33 });
        AssertFormats(input, aligned, Aligned with { LineLength = 0 });
    }

    /// <summary>
    ///     Test that the delimiter row decides the aligned layout: inputs with the same delimiter cells give the same result,
    ///     an aligned input is not changed again, and other delimiter cells give another result.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_AlignedInputs_DependOnTheDelimiterRow()
    {
        // Arrange: one table written compact, padded and aligned, all with the same delimiter cells
        string[] inputs = ["|a|b|\n|----|---|\n|long|x|\n", "|   a   |b|\n| ---- | --- |\n|long  |   x|\n", "| a    | b   |\n| ---- | --- |\n| long | x   |\n"];

        // Act: format each as aligned, and the same cells with another delimiter row
        var aligned = inputs.Select(input => BlockFormatterAssertions.ApplyFormatter(Formatter, input, Aligned).Formatted).Distinct().ToList();
        var other = BlockFormatterAssertions.ApplyFormatter(Formatter, "|a|b|\n|-|-|\n|long|x|\n", Aligned).Formatted;

        // Assert: one result, which is the aligned input unchanged; the other delimiter row gives another result
        Assert.Equal(["| a    | b   |\n| ---- | --- |\n| long | x   |\n"], aligned);
        Assert.Equal("| a | b |\n| - | - |\n| long | x |\n", other);
    }

    /// <summary>
    ///     Test that the rule of an edit tells what changed: pipes, layout or trailing blanks.
    /// </summary>
    [Fact]
    public void TableFormatter_Format_Edits_CarryTheRuleOfTheChange()
    {
        // Arrange: a line without pipes at its ends, a line with a wrong layout, a line with trailing blanks only and a canonical line
        var (edits, _) = BlockFormatterAssertions.ApplyFormatter(Formatter, "a | b\n|---|---|\n| 1 | 2 |  \n| 3 | 4 |\n");

        // Act & Assert: three lines change, each under its own rule, and the canonical line is not touched
        Assert.Equal(
            [RuleCatalog.TablePipeStyleRuleId, RuleCatalog.TableColumnStyleRuleId, RuleCatalog.TrailingWhitespaceRuleId],
            edits.Select(edit => edit.RuleId));
    }

    /// <summary>
    ///     Test that a suppression of a table rule leaves the table as written, by the rule id and by the markdownlint number.
    /// </summary>
    [Theory]
    [InlineData("<!-- markdownlint-disable MD060 -->\n\n|a|b|\n|-|-|\n")]
    [InlineData("<!-- lintmark-disable table-pipe-style -->\n\na | b\n--|--\n")]
    [InlineData("<!-- markdownlint-disable-next-line MD055 -->\n|a|b|\n|-|-|\n")]
    public void TableFormatter_Format_SuppressedRule_LeavesTheTableAsWritten(string text) =>
        BlockFormatterAssertions.AssertUnchanged(text);

    /// <summary>
    ///     Test that awkward tables are rewritten safely and stably with the production formatters, both layouts.
    /// </summary>
    [Theory]
    [InlineData("||\n|-|\n")]
    [InlineData("|\n|-|\n|\n")]
    [InlineData("|a|\n|-|\n||\n|||\n")]
    [InlineData("|a|b|\n|-|-|\n|x \\| y|`a|b`|\n|[a|b](u)|<span a=\"|\">|\n")]
    [InlineData("|a|b|\n|-|-|\n|trailing\\|\n|\\|lead|x|\n")]
    [InlineData("|a|b|\n|-|-|\n|1|2|\n- list\n")]
    [InlineData("| a | b |\n|---|---|\n| 1 | 2 |\n\n[^1]: | x | y |\n    |---|---|\n")]
    [InlineData("> |a|b|\n|-|-|\n> |1|2|\n")]
    [InlineData("- a\n\n    |a|b|\n    |-|-|\n")]
    [InlineData("Text\n|a|b|\n|-|-|\n|1|2|\nMore\n")]
    [InlineData("a | b\n-|---\n1 | 2\n")]
    [InlineData("|a|b|c|\n|:-|:-:|-:|\n|日本|😀|é|\n")]
    [InlineData("| a | b |\n| --- | --- |\n| `a|b` | c |\n")]
    [InlineData("|a|b|\n|-|-|\n|`x\\|y`|$a|b$|\n")]
    public void TableFormatter_Format_AwkwardTables_AreSafeAndStable(string text)
    {
        BlockFormatterAssertions.AssertSafeAndStable(text);
        BlockFormatterAssertions.AssertSafeAndStable(text, Aligned);
        BlockFormatterAssertions.AssertSafeAndStable(text.Replace("|", "\u2502", StringComparison.Ordinal));
    }
}

/// <summary>
///     Test that the PipeTable class reads the cells and delimiter widths of a table from its source lines, and writes its
///     layouts keeping those widths.
/// </summary>
public class PipeTableTests
{
    /// <summary>
    ///     Reads the first table block of a text.
    /// </summary>
    /// <param name="text">The LF-normalized text.</param>
    /// <returns>The table, or <see langword="null"/> when the first table-like block cannot be read.</returns>
    private static PipeTable? Read(string text)
    {
        var document = BlockFormatterAssertions.Parse(text);
        var block = document.Blocks.First(candidate => candidate.Kind is BlockKind.Table or BlockKind.GridTable);
        return PipeTable.TryParse(new LineLayout(document.Source), block);
    }

    /// <summary>
    ///     Test that the cells, the pipes at the ends and the alignment are read from the source lines.
    /// </summary>
    [Fact]
    public void PipeTable_TryParse_Table_ReadsCellsPipesAndAlignment()
    {
        // Arrange and Act: a table with every alignment, an escaped pipe, a missing cell and a line without leading pipe
        var table = Read("|  a  | b |c|d|\n|:--|:-:|--:|---|\n| 1 \\| 2 | `x` | |\n3 | 4 | 5 | 6 | 7\n");

        // Assert: four columns with their alignment and widths, and the cells of each line as written, trimmed and raw
        Assert.NotNull(table);
        Assert.Equal(4, table.ColumnCount);
        Assert.Equal([TableAlignment.Left, TableAlignment.Center, TableAlignment.Right, TableAlignment.None], table.Alignments);
        Assert.Equal([3, 3, 3, 3], table.SeparatorWidths);
        Assert.Equal(["a", "b", "c", "d"], table.Rows[0].Cells);
        Assert.Equal(["  a  ", " b ", "c", "d"], table.Rows[0].RawCells);
        Assert.Equal(["1 \\| 2", "`x`", ""], table.Rows[2].Cells);
        Assert.Equal(["3", "4", "5", "6", "7"], table.Rows[3].Cells);
        Assert.True(table.Rows[0].HasLeadingPipe && table.Rows[0].HasTrailingPipe);
        Assert.True(table.Rows[2].HasLeadingPipe && table.Rows[2].HasTrailingPipe);
        Assert.False(table.Rows[3].HasLeadingPipe);
        Assert.False(table.Rows[3].HasTrailingPipe);
        Assert.Equal([0, 1, 2, 3], table.Rows.Select(row => row.Line));
    }

    /// <summary>
    ///     Test that the prefix of every line is the text before its content, also in a list item and a block quote.
    /// </summary>
    [Theory]
    [InlineData("| a |\n| --- |\n| 1 |\n", "", "")]
    [InlineData("- | a |\n  | --- |\n  | 1 |\n", "- ", "  ")]
    [InlineData("> | a |\n> | --- |\n> | 1 |\n", "> ", "> ")]
    [InlineData("> - | a |\n>   | --- |\n>   | 1 |\n", "> - ", ">   ")]
    public void PipeTable_TryParse_TableInContainer_SeparatesThePrefix(string text, string first, string other)
    {
        // Act: read the table
        var table = Read(text);

        // Assert: the first line has the prefix with the list marker, the others the prefix without it
        Assert.NotNull(table);
        Assert.Equal(first, table.Rows[0].Prefix);
        Assert.All(table.Rows.Skip(1), row => Assert.Equal(other, row.Prefix));
        Assert.All(table.Rows, row => Assert.Equal('|', text[row.ContentStart]));
    }

    /// <summary>
    ///     Test that a table that cannot be read with certainty is not read.
    /// </summary>
    [Theory]
    [InlineData("+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n")]
    [InlineData("| a\tb |\n| --- |\n")]
    [InlineData("| a \\\\| b |\n| --- |\n")]
    [InlineData("|a|b|\n|-|-|\n|`x|y`|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|``x|`y``|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|$a|b$|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|$$a|b$$|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|<span title=\"a|b\">x</span>|z|\n")]
    [InlineData("|a|b|\n|-|-|\n|<http://x/a|b>|z|\n")]
    public void PipeTable_TryParse_UncertainOrOtherBlock_ReturnsNull(string text) => Assert.Null(Read(text));

    /// <summary>
    ///     Test that an escaped pipe in a code span, and dollar signs, less-than signs and backticks that open nothing, keep a
    ///     table readable.
    /// </summary>
    [Theory]
    [InlineData("| a | b |\n| --- | --- |\n| `x\\|y` | z |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| $5 | $6 |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| a < b | c > d |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| \\`x | y` |\n")]
    [InlineData("| a | b |\n| --- | --- |\n| `x` | `y` |\n")]
    public void PipeTable_TryParse_PipeOutsideInlineSpans_IsRead(string text) => Assert.NotNull(Read(text));

    /// <summary>
    ///     Test that the compact layout needs one blank inside each pipe, keeps the delimiter cells and that a line of text
    ///     without any pipe is kept as it is.
    /// </summary>
    [Fact]
    public void PipeTable_Compose_Compact_WritesOneBlankInsideEachPipe()
    {
        // Arrange: a table with a row that is a line of text
        var table = Read("a|b\n:-:|-\n1|2\ntext\n");

        // Act: compose
        Assert.NotNull(table);
        var lines = table.Compose(TableStyle.Compact, 0);

        // Assert: the pipes are added, the delimiter cells and the line of text are not changed
        Assert.Equal(["| a | b |", "| :-: | - |", "| 1 | 2 |", "text"], lines);
    }

    /// <summary>
    ///     Test that the aligned layout pads every cell to the width of its delimiter cell.
    /// </summary>
    [Fact]
    public void PipeTable_Compose_Aligned_PadsToTheDelimiterWidths()
    {
        // Arrange: a wide character cell, a row with an extra cell and a line of text
        var table = Read("| a | 日本語 |\n|:-----|-----:|\n| widest | b |\n| x | y | extra |\ntext\n");

        // Act: compose
        Assert.NotNull(table);
        var lines = table.Compose(TableStyle.Aligned, 0);

        // Assert: the columns are 6 and 6 wide, the extra cell is written compact, the text is kept
        Assert.Equal(
            ["| a      | 日本語 |", "| :----- | -----: |", "| widest | b      |", "| x      | y      | extra |", "text"],
            lines);
    }

    /// <summary>
    ///     Test that widths are scaled to a budget by water-filling and largest-remainder rounding.
    /// </summary>
    /// <param name="widths">The widths to scale.</param>
    /// <param name="minimums">The minimum of every width.</param>
    /// <param name="budget">The sum to reach.</param>
    /// <param name="expected">The expected widths.</param>
    [Theory]
    [InlineData(new[] { 10, 20, 30, 60 }, new[] { 3, 3, 3, 3 }, 47, new[] { 4, 8, 12, 23 })]
    [InlineData(new[] { 3, 9 }, new[] { 1, 1 }, 6, new[] { 1, 5 })]
    [InlineData(new[] { 6, 3, 3 }, new[] { 1, 1, 1 }, 6, new[] { 3, 2, 1 })]
    [InlineData(new[] { 3, 1, 100 }, new[] { 3, 1, 3 }, 30, new[] { 3, 1, 26 })]
    [InlineData(new[] { 5, 5, 90 }, new[] { 4, 4, 4 }, 20, new[] { 4, 4, 12 })]
    [InlineData(new[] { 3, 1, 100 }, new[] { 3, 1, 3 }, 4, new[] { 3, 1, 3 })]
    public void PipeTable_ScaleWidths_Widths_UseLargestRemainder(int[] widths, int[] minimums, int budget, int[] expected)
    {
        // Act: scale
        var scaled = PipeTable.ScaleWidths(widths, minimums, budget);

        // Assert: the expected widths, each between its minimum and its width, summing to the budget when the minimums fit
        Assert.Equal(expected, scaled);
        Assert.All(Enumerable.Range(0, widths.Length), column => Assert.InRange(scaled[column], minimums[column], widths[column]));
        Assert.Equal(budget >= minimums.Sum() ? budget : minimums.Sum(), scaled.Sum());
        Assert.Equal(scaled, PipeTable.ScaleWidths(widths, minimums, budget));
    }

    /// <summary>
    ///     Test that the result of a layout is a function of the cells and the delimiter widths: composing the composed table
    ///     gives the same lines, in both layouts, with and without scaling, and under the threshold guard.
    /// </summary>
    [Theory]
    [InlineData("|a|:-:|\n|-|:-:|\n|1|22222|\n", 0)]
    [InlineData("|a|b|c|d|\n|----------|--------------------|------------------------------|------------------------------------------------------------|\n|1|2|3|4|\n", 60)]
    [InlineData("|xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx|yyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyy|\n|---|---|\n", 120)]
    public void PipeTable_Compose_ComposedTable_IsStable(string text, int lineLength)
    {
        // Arrange: a table
        var original = Read(text);
        Assert.NotNull(original);

        foreach (var style in new[] { TableStyle.Compact, TableStyle.Aligned })
        {
            // Act: read the composed layout again
            var lines = original.Compose(style, lineLength);
            var again = Read(string.Join('\n', lines) + "\n");

            // Assert: the same lines again
            Assert.NotNull(again);
            Assert.Equal(lines, again.Compose(style, lineLength));
        }
    }
}
