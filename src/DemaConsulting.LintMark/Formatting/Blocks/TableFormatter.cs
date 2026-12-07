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
using System.Text;
using DemaConsulting.LintMark.Configuration;
using DemaConsulting.LintMark.Document;
using DemaConsulting.LintMark.Linting;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace DemaConsulting.LintMark.Formatting.Blocks;

/// <summary>
///     Writes GFM pipe tables in the canonical layout: a pipe at both ends of every line and one blank inside each pipe
///     (compact, the default), or every cell padded to the width of its delimiter cell (aligned), always keeping the
///     column widths the delimiter row encodes.
/// </summary>
/// <remarks>
///     <para>
///         The number of dashes and the colons of every delimiter cell are content, not layout: Pandoc sizes the columns of
///         a pipe table in proportion to them whenever a line of the table is wider than its column limit (see
///         <see cref="PipeTable.PandocColumns"/>). They are therefore written back exactly as they are, and changed only
///         when the delimiter row does not fit the line length, where they are scaled in proportion (see
///         <see cref="PipeTable.Compose"/>). The padding of the cells never moves a table across Pandoc's threshold, by
///         Pandoc's own measure or by the width of its widest line as written.
///     </para>
///     <para>
///         The compact layout depends only on the cells and the delimiter row of a table, so editing one row never
///         changes another row: the reason it is the default (smaller diffs, fewer merge conflicts). The aligned layout is
///         opt-in (<see cref="TableStyle.Aligned"/>); it pads every cell to the width of its delimiter cell and is used for
///         a table only when every line of it fits the line length. The text of every cell is taken from the source and
///         written back unchanged (escapes such as <c>\|</c>, code spans and inline HTML survive byte for byte); only the
///         blanks around the cells and the pipes at the ends of the lines change. The prefix of every line (block quote
///         markers, list markers, indentation) is never touched, and so a table inside a list item or a block quote keeps it.
///     </para>
///     <para>
///         Rows that have more or fewer cells than the header are written with the cells they have: a parser pads or
///         ignores cells silently, and inventing or dropping content is not the formatter's business (the lint-only
///         <c>table-column-count</c> rule reports them). Pandoc grid tables are another block kind and are not
///         accepted. A table is left as written when it cannot be read with certainty (see <see cref="PipeTable"/>) or lies
///         in a footnote; in particular a table with an unescaped pipe inside a code span, inline math or raw HTML is left
///         as written, because GFM splits the cell at that pipe and Pandoc does not. A table with a row whose closing pipe
///         cannot be added safely (the row ends in a backslash or is a lone pipe) is left as written too, unless its
///         delimiter row has to be scaled to fit the line length (see <see cref="PipeTable.Compose"/>).
///     </para>
///     <para>
///         Thread safety: the instance holds only immutable data; one instance serves every worker thread.
///     </para>
/// </remarks>
internal sealed class TableFormatter : IBlockFormatter
{
    /// <summary>
    ///     Gets the identifiers of the rules this formatter enforces.
    /// </summary>
    public ImmutableArray<string> RuleIds { get; } =
    [
        RuleCatalog.TablePipeStyleRuleId,
        RuleCatalog.TableColumnStyleRuleId,
        RuleCatalog.TrailingWhitespaceRuleId
    ];

    /// <summary>
    ///     Determines whether a block is a pipe table.
    /// </summary>
    /// <param name="block">The block to test. Must not be null.</param>
    /// <returns><see langword="true"/> for a pipe table; <see langword="false"/> for a grid table and every other block.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="block"/> is null.</exception>
    public bool CanFormat(BlockInfo block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block.Kind == BlockKind.Table && block.Node is Table;
    }

    /// <summary>
    ///     Proposes the edits that bring a table into canonical form.
    /// </summary>
    /// <param name="context">The document and settings. Must not be null.</param>
    /// <param name="block">The table. Must be accepted by <see cref="CanFormat"/>.</param>
    /// <param name="edits">Receives one edit for every line that changes. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when an edit conflicts with another (a defect, not a property of the document).</exception>
    public void Format(FormatContext context, BlockInfo block, EditSet edits)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(edits);

        // A table that cannot be read with certainty, or that lies where the container rules are unreliable, is left as written
        var layout = context.Layout;
        var firstLine = layout.LineOf(block.Start);
        if (context.Ownership.IsInFootnote(firstLine) || context.Ownership.IsProtected(firstLine) || PipeTable.TryParse(layout, block) is not { } table)
        {
            return;
        }

        // Compose the table: the configured layout with the delimiter widths kept (or scaled to fit the line length)
        var lines = table.Compose(context.Config.Tables, context.Config.LineLength);

        // Propose one edit for every line whose content differs
        var proposed = new List<TextEdit>();
        for (var index = 0; index < table.Rows.Length; index++)
        {
            var row = table.Rows[index];
            var original = layout.Text[row.ContentStart..row.LineEnd];
            if (!string.Equals(original, lines[index], StringComparison.Ordinal))
            {
                proposed.Add(new TextEdit(row.ContentStart, row.LineEnd - row.ContentStart, lines[index], ChooseRule(layout.Text, row, lines[index])));
            }
        }

        foreach (var edit in proposed)
        {
            edits.Add(edit);
        }
    }

    /// <summary>
    ///     Measures the prefix of a line in columns, with tabs advancing to the next tab stop.
    /// </summary>
    /// <param name="prefix">The prefix: quote markers, list markers and blanks.</param>
    /// <returns>The width in columns.</returns>
    internal static int PrefixWidth(string prefix)
    {
        var column = 0;
        foreach (var c in prefix)
        {
            column = c == '\t' ? LineLayout.NextTabStop(column) : column + 1;
        }

        return column;
    }

    /// <summary>
    ///     Chooses the rule an edit of a line is reported under.
    /// </summary>
    /// <param name="text">The LF-normalized text.</param>
    /// <param name="row">The row.</param>
    /// <param name="replacement">The new content of the line.</param>
    /// <returns>
    ///     The trailing whitespace rule when only blanks at the end of the line go; the pipe style rule when the line lacks
    ///     its leading or trailing pipe; the column style rule otherwise.
    /// </returns>
    private static string ChooseRule(string text, PipeTableRow row, string replacement)
    {
        if (string.Equals(text[row.ContentStart..row.ContentEnd], replacement, StringComparison.Ordinal))
        {
            return RuleCatalog.TrailingWhitespaceRuleId;
        }

        return row.HasLeadingPipe && row.HasTrailingPipe ? RuleCatalog.TableColumnStyleRuleId : RuleCatalog.TablePipeStyleRuleId;
    }
}

/// <summary>
///     The source of a GFM pipe table read line by line, and the layouts it can be written in.
/// </summary>
/// <remarks>
///     <para>
///         The parser decides which lines are a table; this type reads the cells from the source text of those lines
///         (never from the inline content the parser builds), so that the text of a cell survives byte for byte. A line is split
///         at every pipe that is not escaped by a backslash; the pipe that starts the content and the one that ends it are
///         delimiters, not cell boundaries; the blanks around a cell are dropped from <see cref="PipeTableRow.Cells"/> and
///         kept in <see cref="PipeTableRow.RawCells"/>. The prefix of a line (quote markers, list markers, indentation) is
///         kept apart and never changes. The width of every delimiter cell (its dashes and colons) is kept in
///         <see cref="SeparatorWidths"/>, because Pandoc sizes the columns by it.
///     </para>
///     <para>
///         A table is read only when the reading is certain: a pipe that follows two or more backslashes (the parsers
///         disagree whether it is escaped), an unescaped pipe inside a code span, inline math or raw HTML (GFM splits the
///         cell there, Pandoc does not), a tab inside a cell, a delimiter row that is not one, or a result that does not
///         agree with the parser's own view of the table (the number of columns, their alignment and the number of rows)
///         makes <see cref="TryParse"/> return <see langword="null"/>, and the table is then left as written.
///     </para>
///     <para>
///         Thread safety: immutable once created; safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class PipeTable
{
    /// <summary>
    ///     Pandoc's default column limit (its <c>--columns</c> option): when a line of a pipe table, by Pandoc's measure, is
    ///     wider than this, Pandoc sizes the columns in proportion to the widths of the delimiter cells; otherwise it sizes
    ///     them to their content.
    /// </summary>
    /// <remarks>
    ///     Pandoc measures a table as the larger of the sum of the delimiter cell widths and the sum of the raw widths of the
    ///     first cells of every other row (blanks around the cells included), plus one for every pipe a full row has. A
    ///     rewrite must not move that measure across this limit, or the rendered column widths change; nor may it move the
    ///     widest line as written (the delimiter row and the cells beyond the header included) across it.
    /// </remarks>
    internal const int PandocColumns = 72;

    /// <summary>
    ///     The fewest dashes a scaled delimiter cell keeps (the colons of its alignment come on top).
    /// </summary>
    private const int MinimumDashes = 3;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PipeTable"/> class.
    /// </summary>
    /// <param name="rows">Every line of the table: the header row, the delimiter row and the body rows.</param>
    /// <param name="alignments">The alignment of every column the delimiter row declares.</param>
    /// <param name="separatorWidths">The width of every delimiter cell: its dashes and colons.</param>
    private PipeTable(ImmutableArray<PipeTableRow> rows, ImmutableArray<TableAlignment> alignments, ImmutableArray<int> separatorWidths)
    {
        Rows = rows;
        Alignments = alignments;
        SeparatorWidths = separatorWidths;
    }

    /// <summary>
    ///     How the cells of a body or header row are written in a layout.
    /// </summary>
    private enum RowStyle
    {
        /// <summary>
        ///     One blank inside each pipe.
        /// </summary>
        Compact,

        /// <summary>
        ///     Every cell padded to the width of its delimiter cell when it fits in it.
        /// </summary>
        Aligned,

        /// <summary>
        ///     The row as written, with only the missing end pipes added and the trailing blanks of a row without a closing pipe
        ///     kept inside its last cell.
        /// </summary>
        Authored
    }

    /// <summary>
    ///     Gets every line of the table in order; index 0 is the header row, index 1 the delimiter row.
    /// </summary>
    public ImmutableArray<PipeTableRow> Rows { get; }

    /// <summary>
    ///     Gets the alignment of every column, as the delimiter row declares them.
    /// </summary>
    public ImmutableArray<TableAlignment> Alignments { get; }

    /// <summary>
    ///     Gets the width of every delimiter cell as written: its dashes plus its colons (Pandoc's relative column width).
    /// </summary>
    /// <remarks>Every width is at least one more than the number of colons of the column (a delimiter cell has a dash).</remarks>
    public ImmutableArray<int> SeparatorWidths { get; }

    /// <summary>
    ///     Gets the number of columns, which is the number of cells of the header row.
    /// </summary>
    public int ColumnCount => Alignments.Length;

    /// <summary>
    ///     Reads a table block.
    /// </summary>
    /// <param name="layout">The line arithmetic of the document. Must not be null.</param>
    /// <param name="block">A block of the document. Must not be null.</param>
    /// <returns>The table, or <see langword="null"/> when the block is not a pipe table or cannot be read with certainty.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PipeTable? TryParse(LineLayout layout, BlockInfo block)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(block);

        // Only a pipe table of the parser is read: a grid table is another block kind
        if (block.Kind != BlockKind.Table || block.Node is not Table table)
        {
            return null;
        }

        var (first, last) = LineOwnership.LinesOf(layout, block);
        if (last <= first)
        {
            return null;
        }

        var rows = ImmutableArray.CreateBuilder<PipeTableRow>(last - first + 1);
        for (var line = first; line <= last; line++)
        {
            if (ReadRow(layout, block, line, line == first) is not { } row)
            {
                return null;
            }

            rows.Add(row);
        }

        if (ReadAlignments(rows[1]) is not { } alignments || alignments.Length != rows[0].Cells.Length)
        {
            return null;
        }

        // The reading must agree with the parser on what the table is
        if (!AgreesWithParser(layout.Text, table, alignments, rows))
        {
            return null;
        }

        // A delimiter cell holds only dashes and colons, so its length is its width
        var separatorWidths = rows[1].Cells.Select(static cell => cell.Length).ToImmutableArray();
        return new PipeTable(rows.ToImmutable(), alignments, separatorWidths);
    }

    /// <summary>
    ///     Writes the table in the configured layout, keeping the column widths the delimiter row encodes.
    /// </summary>
    /// <param name="style">The configured layout: compact (one blank inside each pipe) or aligned (cells padded to their delimiter cell).</param>
    /// <param name="lineLength">The line length; 0 means no limit.</param>
    /// <returns>The content of every line (without its prefix), in the order of <see cref="Rows"/>.</returns>
    /// <remarks>
    ///     <para>
    ///         This is the one layout the formatter writes and the lint rules measure. The delimiter cells keep their dashes
    ///         and colons (see <see cref="FitWidths"/>, which scales them only when the delimiter row does not fit the line
    ///         length). The other rows are written in the first layout of this list that keeps the table on the side of
    ///         <see cref="PandocColumns"/> it has as written by both measures: Pandoc's own (<see cref="PandocWidth"/>, which
    ///         decides between content-sized and dash-proportional columns) and the widest line as written
    ///         (<see cref="LineWidth"/>, which also counts the delimiter row and the cells beyond the header):
    ///     </para>
    ///     <list type="number">
    ///         <item>aligned, when it is configured and every line of it with its prefix fits the line length;</item>
    ///         <item>compact;</item>
    ///         <item>
    ///             the rows as written, with only the missing end pipes added and the trailing blanks of a row without a
    ///             closing pipe kept inside its last cell (Pandoc counts them in that cell).
    ///         </item>
    ///     </list>
    ///     <para>
    ///         When a row lacks its closing pipe and one cannot be added safely, because the row ends in a backslash (the pipe
    ///         would be escaped, and a blank before it would make Pandoc read an escaped blank) or is a lone pipe, and the
    ///         delimiter row was not scaled, every line is returned exactly as written, so the table gets no edit. The same
    ///         happens when none of the layouts keeps both sides and the delimiter row was not scaled (for example a delimiter
    ///         row padded across the limit, or a row with cells beyond the header that the compact blanks would carry across
    ///         it). When scaling changed the delimiter row (it was wider than the line length), the first candidate that keeps
    ///         both sides, or else the first candidate, is written: the loss is unavoidable, and no candidate glues a pipe to a
    ///         trailing backslash (the compact and aligned layouts always put a blank before it, and the authored layout is
    ///         not offered for such a row). The choice depends only on the cells, the widths and the sides of the limit,
    ///         which the result keeps, so composing the composed table again gives the same lines.
    ///     </para>
    /// </remarks>
    public ImmutableArray<string> Compose(TableStyle style, int lineLength)
    {
        // The delimiter widths: as written, or scaled when the delimiter row is wider than the line length
        var widths = FitWidths(lineLength);
        var scaled = !widths.SequenceEqual(SeparatorWidths);

        // A row whose end pipe cannot be added safely (it ends in a backslash, or is a lone pipe) is kept as written, and
        // with it the whole table, unless the delimiter row must change anyway
        var authored = Layout(widths, RowStyle.Authored);
        if (authored is null && !scaled)
        {
            return [.. Rows.Select(static row => row.Source)];
        }

        // The candidate layouts, in order of preference
        var candidates = new List<ImmutableArray<string>>(3);
        if (style == TableStyle.Aligned && Layout(widths, RowStyle.Aligned) is { } aligned && Fits(aligned, lineLength))
        {
            candidates.Add(aligned);
        }

        candidates.Add(Layout(widths, RowStyle.Compact)!.Value);
        if (authored is { } written)
        {
            candidates.Add(written);
        }

        // The first candidate on the same side of Pandoc's limit as the table as written, by both measures: Pandoc's own
        // (which decides the rendered column widths) and the widest line as written (every pipe, the delimiter row and the
        // cells beyond the header included, which Pandoc ignores)
        var usesWidths = PandocWidth(Rows.Select(static row => row.RawCells), SeparatorWidths) > PandocColumns;
        var isWide = LineWidth([.. Enumerable.Range(0, Rows.Length).Select(AuthoredLine)]) > PandocColumns;
        foreach (var candidate in candidates)
        {
            var raw = candidate.Select(static line => SplitRaw(line)?.Segments ?? [line]);
            if (PandocWidth(raw, widths) > PandocColumns == usesWidths && LineWidth(candidate) > PandocColumns == isWide)
            {
                return candidate;
            }
        }

        // No layout keeps both sides: a scaled table gets the first candidate, since its widths change both measures anyway;
        // an unscaled one is left exactly as written (the authored layout keeps every raw cell, and so Pandoc's choice, but
        // it rewrites the delimiter row and adds the end pipes a row lacks, which can move the widest line across the limit)
        return scaled ? candidates[0] : [.. Rows.Select(static row => row.Source)];
    }

    /// <summary>
    ///     Chooses the width of every delimiter cell: as written when the delimiter row fits the line length, scaled in
    ///     proportion otherwise.
    /// </summary>
    /// <param name="lineLength">The line length; 0 means no limit.</param>
    /// <returns>The width (dashes plus colons) of every delimiter cell.</returns>
    /// <remarks>
    ///     The delimiter row with one blank inside each pipe is <c>Σw + 3n + 1</c> columns wide. When that, with the prefix of
    ///     the line, exceeds the line length, the widths are scaled to the budget <c>lineLength − prefix − (3n + 1)</c>
    ///     with <see cref="ScaleWidths"/>. A column keeps at least three dashes plus its colons, or its own width when that
    ///     is smaller, so that scaling never widens a column. When the minimums do not fit either, they are written, and the
    ///     <c>table-too-wide</c> rule reports the line.
    /// </remarks>
    internal ImmutableArray<int> FitWidths(int lineLength)
    {
        // Without a limit, or when the delimiter row fits, the widths are kept exactly
        var structure = (3 * ColumnCount) + 1;
        var prefix = TableFormatter.PrefixWidth(Rows[1].Prefix);
        if (lineLength == 0 || prefix + SeparatorWidths.Sum() + structure <= lineLength)
        {
            return SeparatorWidths;
        }

        // Otherwise scale them to the room the line leaves, never below the minimum of a column
        var minimums = SeparatorWidths.Select((width, column) => Math.Min(width, MinimumDashes + Colons(Alignments[column]))).ToArray();
        return ScaleWidths(SeparatorWidths, minimums, lineLength - prefix - structure);
    }

    /// <summary>
    ///     Scales widths in proportion to a budget, keeping every width at or above its minimum.
    /// </summary>
    /// <param name="widths">The widths to scale; every one at least 1.</param>
    /// <param name="minimums">The minimum of every width, as many as <paramref name="widths"/>; each between 0 and its width.</param>
    /// <param name="budget">The sum the result should have; expected to be less than the sum of <paramref name="widths"/>.</param>
    /// <returns>
    ///     The minimums when their sum is at least the budget; otherwise widths that sum to the budget, each between its
    ///     minimum and its original width.
    /// </returns>
    /// <remarks>
    ///     <para>
    ///         The proportional share of a column is <c>w·B/W</c>. A column whose share is below its minimum is fixed at the
    ///         minimum and the shares of the others are computed again from what is left (water-filling), until no more
    ///         columns are fixed. The shares are then rounded down, and the units left over go one each to the columns with
    ///         the largest fractional parts (the largest-remainder method), ties going to the wider original column and then
    ///         to the leftmost: for a fixed sum this keeps every width closest to its share, and so the ratios closest to the
    ///         original. The arithmetic is exact (integers), so the result is deterministic.
    ///     </para>
    ///     <para>Pure and thread-safe.</para>
    /// </remarks>
    internal static ImmutableArray<int> ScaleWidths(IReadOnlyList<int> widths, IReadOnlyList<int> minimums, int budget)
    {
        // When even the minimums do not fit, nothing better than them exists
        var count = widths.Count;
        if (budget <= minimums.Sum())
        {
            return [.. minimums];
        }

        // Fix every column whose share is below its minimum, and repeat with what is left until none is fixed
        var free = Enumerable.Repeat(true, count).ToArray();
        long left;
        long weight;
        bool fixedAny;
        do
        {
            left = budget - Enumerable.Range(0, count).Where(column => !free[column]).Sum(column => (long)minimums[column]);
            weight = Enumerable.Range(0, count).Where(column => free[column]).Sum(column => (long)widths[column]);
            fixedAny = false;
            for (var column = 0; column < count; column++)
            {
                if (free[column] && widths[column] * left < minimums[column] * weight)
                {
                    free[column] = false;
                    fixedAny = true;
                }
            }
        }
        while (fixedAny);

        // Round the shares of the free columns down, and give the units left over to the largest remainders
        var result = minimums.ToArray();
        var remainders = new long[count];
        var spare = left;
        for (var column = 0; column < count; column++)
        {
            if (free[column])
            {
                result[column] = (int)(widths[column] * left / weight);
                remainders[column] = widths[column] * left % weight;
                spare -= result[column];
            }
        }

        var order = Enumerable.Range(0, count)
            .Where(column => free[column])
            .OrderByDescending(column => remainders[column])
            .ThenByDescending(column => widths[column])
            .ThenBy(column => column);
        foreach (var column in order.Take((int)spare))
        {
            result[column]++;
        }

        return [.. result];
    }

    /// <summary>
    ///     Determines whether every line of a layout, with its prefix, fits the line length.
    /// </summary>
    /// <param name="lines">The content of every line of the layout.</param>
    /// <param name="limit">The line length; 0 means no limit.</param>
    /// <returns><see langword="true"/> when no limit is set or no line is wider than the limit.</returns>
    private bool Fits(ImmutableArray<string> lines, int limit)
    {
        if (limit == 0)
        {
            return true;
        }

        for (var index = 0; index < lines.Length; index++)
        {
            if (TableFormatter.PrefixWidth(Rows[index].Prefix) + TextWidth.Of(lines[index]) > limit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Measures a table as Pandoc does to decide whether its columns are sized by the delimiter cells.
    /// </summary>
    /// <param name="rows">The raw cells of every line, in the order of <see cref="Rows"/> (the delimiter row is skipped).</param>
    /// <param name="widths">The widths of the delimiter cells.</param>
    /// <returns>
    ///     The larger of the sum of the delimiter widths and the widest row (the raw widths of its first cells, one for each
    ///     column, blanks included), plus one for every pipe of a full row.
    /// </returns>
    /// <remarks>
    ///     A line of text without pipes ends a Pandoc table and is not measured. The widths are display widths
    ///     (<see cref="TextWidth"/>), the closest available match to Pandoc's own measure; the two can differ only for unusual
    ///     emoji or combining sequences. Like Pandoc, the measure ignores the blanks of the delimiter row and the cells beyond
    ///     the header; <see cref="LineWidth"/> is the measure that counts them.
    /// </remarks>
    private int PandocWidth(IEnumerable<ImmutableArray<string>> rows, ImmutableArray<int> widths)
    {
        var widest = widths.Sum();
        var index = 0;
        foreach (var raw in rows)
        {
            if (index != 1 && !IsPlainText(index))
            {
                widest = Math.Max(widest, raw.Take(ColumnCount).Sum(TextWidth.Of));
            }

            index++;
        }

        return widest + ColumnCount + 1;
    }

    /// <summary>
    ///     Measures the widest line of a table as it is written, the second measure of the threshold guard.
    /// </summary>
    /// <param name="lines">The content of every line (without its prefix), in the order of <see cref="Rows"/>.</param>
    /// <returns>The display width of the widest line, the rows of plain text (see <see cref="IsPlainText"/>) skipped.</returns>
    /// <remarks>
    ///     <para>
    ///         Pandoc's own measure (<see cref="PandocWidth"/>) ignores the padding of the delimiter row and the cells beyond
    ///         the header, so a rewrite that keeps it can still move the widest line of the table across
    ///         <see cref="PandocColumns"/>. This measure counts every line exactly as it is written: every pipe, the blanks of
    ///         the delimiter row and every cell of a longer row. The guard of <see cref="Compose"/> keeps both measures on the
    ///         side of the limit the table has as written (see <see cref="AuthoredLine"/>), so that it compares like with like.
    ///     </para>
    ///     <para>
    ///         A row of plain text ends the table for Pandoc and is written as it is by every layout, so it is not measured: it
    ///         would only hide a change of the table's own lines. The prefix of a line never changes and is not counted, as it
    ///         is not counted by Pandoc. Pure and thread-safe.
    ///     </para>
    /// </remarks>
    private int LineWidth(IReadOnlyList<string> lines)
    {
        var widest = 0;
        for (var index = 0; index < lines.Count; index++)
        {
            if (!IsPlainText(index))
            {
                widest = Math.Max(widest, TextWidth.Of(lines[index]));
            }
        }

        return widest;
    }

    /// <summary>
    ///     Gets the content of a line of the table as it was authored, for <see cref="LineWidth"/>.
    /// </summary>
    /// <param name="index">The index of the line in <see cref="Rows"/>.</param>
    /// <returns>
    ///     The content of the line (without its prefix) up to its last character that is not a blank; for a header or body row
    ///     without a closing pipe, up to the end of the line, because its trailing blanks belong to its last cell (Pandoc counts
    ///     them, and the authored layout keeps them).
    /// </returns>
    /// <remarks>
    ///     The blanks after a closing pipe, or after the delimiter row, are not part of the table and no layout writes them,
    ///     so they are not counted: they must never keep a table from being formatted.
    /// </remarks>
    private string AuthoredLine(int index)
    {
        var row = Rows[index];
        return index != 1 && !row.HasTrailingPipe ? row.Source : row.Source[..(row.ContentEnd - row.ContentStart)];
    }

    /// <summary>
    ///     Writes every line of the table with the given delimiter widths and row style.
    /// </summary>
    /// <param name="widths">The width (dashes plus colons) of every delimiter cell.</param>
    /// <param name="style">How the header and body rows are written.</param>
    /// <returns>
    ///     The content of every line (without its prefix), in the order of <see cref="Rows"/>; <see langword="null"/> when the
    ///     rows cannot be written as authored without changing them (see <see cref="Authored"/>).
    /// </returns>
    private ImmutableArray<string>? Layout(ImmutableArray<int> widths, RowStyle style)
    {
        var lines = ImmutableArray.CreateBuilder<string>(Rows.Length);
        for (var index = 0; index < Rows.Length; index++)
        {
            var row = Rows[index];
            var line = index switch
            {
                1 => Join(Alignments.Select((alignment, column) => Delimiter(alignment, widths[column]))),
                _ when IsPlainText(index) => row.Cells[0],
                _ => style switch
                {
                    RowStyle.Aligned => Join(row.Cells.Select((cell, column) => column < widths.Length ? Pad(cell, widths[column]) : cell)),
                    RowStyle.Authored => Authored(row),
                    _ => Join(row.Cells)
                }
            };
            if (line is null)
            {
                return null;
            }

            lines.Add(line);
        }

        return lines.ToImmutable();
    }

    /// <summary>
    ///     Pads the text of a cell with blanks to the width of its delimiter cell.
    /// </summary>
    /// <param name="cell">The text of the cell.</param>
    /// <param name="width">The width of the delimiter cell of its column.</param>
    /// <returns>The padded text, or the text as it is when it is wider than the delimiter cell (the delimiter is never widened).</returns>
    private static string Pad(string cell, int width)
    {
        var used = TextWidth.Of(cell);
        return used <= width ? cell + new string(' ', width - used) : cell;
    }

    /// <summary>
    ///     Writes a row as it is, with the pipes it lacks at its ends added directly (no blank) and the trailing blanks of a row
    ///     without a closing pipe kept inside its last cell, so that every raw cell, and
    ///     so Pandoc's measure, stays the same.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>
    ///     The line, or <see langword="null"/> when a trailing pipe would be glued to a backslash (it would be escaped) or to
    ///     a lone leading pipe.
    /// </returns>
    private static string? Authored(PipeTableRow row)
    {
        var last = row.RawCells[^1];
        if (!row.HasTrailingPipe && (last.Trim(' ', '\t').Length == 0 || last.EndsWith('\\')))
        {
            return null;
        }

        return "|" + string.Join('|', row.RawCells) + "|";
    }

    /// <summary>
    ///     Determines whether a line is a body row that holds no pipe at all: a line of text that the parser takes as a row of one cell.
    /// </summary>
    /// <param name="index">The index of the line in <see cref="Rows"/>.</param>
    /// <returns><see langword="true"/> for such a row, which is written as it is: giving it pipes is not the formatter's business.</returns>
    private bool IsPlainText(int index) => index >= 2 && Rows[index].HasNoPipe;

    /// <summary>
    ///     Joins cells into a line with one blank inside each pipe (one blank in all for an empty cell).
    /// </summary>
    /// <param name="cells">The text of the cells.</param>
    /// <returns>The line.</returns>
    private static string Join(IEnumerable<string> cells)
    {
        // A blank on each side of a cell's text; an empty cell is a single blank, so that no cell is wider than it needs to be
        var line = new StringBuilder("|");
        foreach (var cell in cells)
        {
            line.Append(' ');
            if (cell.Length > 0)
            {
                line.Append(cell).Append(' ');
            }

            line.Append('|');
        }

        return line.ToString();
    }

    /// <summary>
    ///     Counts the colons a delimiter cell has for an alignment.
    /// </summary>
    /// <param name="alignment">The alignment of the column.</param>
    /// <returns>0 for none, 1 for left or right, 2 for center.</returns>
    private static int Colons(TableAlignment alignment) => alignment switch
    {
        TableAlignment.Left or TableAlignment.Right => 1,
        TableAlignment.Center => 2,
        _ => 0
    };

    /// <summary>
    ///     Writes one cell of the delimiter row.
    /// </summary>
    /// <param name="alignment">The alignment of the column.</param>
    /// <param name="width">The width of the cell: dashes plus colons, at least one more than the colons.</param>
    /// <returns>The cell: dashes, with a colon on the side or sides the alignment asks for.</returns>
    private static string Delimiter(TableAlignment alignment, int width)
    {
        var line = new string('-', Math.Max(1, width - Colons(alignment)));
        return alignment switch
        {
            TableAlignment.Left => ":" + line,
            TableAlignment.Right => line + ":",
            TableAlignment.Center => ":" + line + ":",
            _ => line
        };
    }

    /// <summary>
    ///     Reads one line of a table.
    /// </summary>
    /// <param name="layout">The line arithmetic.</param>
    /// <param name="block">The table block.</param>
    /// <param name="line">The zero-based line.</param>
    /// <param name="isFirst">Whether this is the first line of the table, where the block starts at the content.</param>
    /// <returns>The row, or <see langword="null"/> when the line cannot be read with certainty.</returns>
    private static PipeTableRow? ReadRow(LineLayout layout, BlockInfo block, int line, bool isFirst)
    {
        var text = layout.Text;
        var lineStart = layout.LineStart(line);
        var lineEnd = layout.LineEnd(line);

        // The content starts after the prefix: at the block start on the first line, after quote markers and blanks on the others
        var contentStart = isFirst ? block.Start : lineStart;
        if (!isFirst)
        {
            while (contentStart < lineEnd && text[contentStart] is ' ' or '\t' or '>')
            {
                contentStart++;
            }
        }

        if (contentStart < lineStart || contentStart >= lineEnd || LineLayout.IsBlankChar(text[contentStart]))
        {
            return null;
        }

        var contentEnd = lineEnd;
        while (LineLayout.IsBlankChar(text[contentEnd - 1]))
        {
            contentEnd--;
        }

        if (Split(text[contentStart..contentEnd]) is not { } split)
        {
            return null;
        }

        // Without a closing pipe the trailing blanks belong to the last cell, as Pandoc reads the row, so they count toward
        // its measure; the trimmed cells do not change
        var raw = split.Raw;
        if (!split.Trailing && contentEnd < lineEnd)
        {
            raw = raw.SetItem(raw.Length - 1, raw[^1] + text[contentEnd..lineEnd]);
        }

        return new PipeTableRow(
            line,
            text[lineStart..contentStart],
            contentStart,
            contentEnd,
            lineEnd,
            text[contentStart..lineEnd],
            split.Cells,
            raw,
            split.Leading,
            split.Trailing);
    }

    /// <summary>
    ///     Splits the content of a line into cells.
    /// </summary>
    /// <param name="content">The content of the line: not empty, no blank at either end.</param>
    /// <returns>
    ///     The trimmed cells, the raw cells (blanks kept) and whether the content has a leading and a trailing pipe;
    ///     <see langword="null"/> when the split is uncertain.
    /// </returns>
    private static (ImmutableArray<string> Cells, ImmutableArray<string> Raw, bool Leading, bool Trailing)? Split(string content)
    {
        // A pipe inside a code span, math or raw HTML is a cell boundary for GFM but not for Pandoc
        if (SplitRaw(content) is not { } split || HasPipeInsideInlineSpan(content))
        {
            return null;
        }

        var cells = ImmutableArray.CreateBuilder<string>(split.Segments.Length);
        foreach (var segment in split.Segments)
        {
            var cell = segment.Trim(' ', '\t');
            if (cell.Contains('\t'))
            {
                return null;
            }

            cells.Add(cell);
        }

        return (cells.ToImmutable(), split.Segments, split.Leading, split.Trailing);
    }

    /// <summary>
    ///     Splits the content of a line at every pipe not escaped by a backslash, keeping the blanks around the cells.
    /// </summary>
    /// <param name="content">The content of the line: not empty, no blank at either end.</param>
    /// <returns>
    ///     The text between the pipes (the pipes at the ends are not cell boundaries) and whether the content has a leading and
    ///     a trailing pipe; <see langword="null"/> when a pipe follows two backslashes (the parsers disagree whether it is escaped).
    /// </returns>
    private static (ImmutableArray<string> Segments, bool Leading, bool Trailing)? SplitRaw(string content)
    {
        var leading = content[0] == '|';
        var segments = ImmutableArray.CreateBuilder<string>();
        var segmentStart = leading ? 1 : 0;
        var lastPipe = leading ? 0 : -1;
        var index = segmentStart;
        while (index < content.Length)
        {
            var c = content[index];
            if (c == '\\' && index + 1 < content.Length)
            {
                // A pipe after a backslash is part of the cell; a pipe after two backslashes is read differently by different parsers
                if (content[index + 1] == '\\' && index + 2 < content.Length && content[index + 2] == '|')
                {
                    return null;
                }

                index += 2;
                continue;
            }

            if (c == '|')
            {
                segments.Add(content[segmentStart..index]);
                segmentStart = index + 1;
                lastPipe = index;
            }

            index++;
        }

        segments.Add(content[segmentStart..]);

        // A pipe at the very end (other than the one that starts the content) ends the last cell and does not begin another
        var trailing = lastPipe == content.Length - 1 && !(leading && content.Length == 1);
        if (trailing)
        {
            segments.RemoveAt(segments.Count - 1);
        }

        return (segments.ToImmutable(), leading, trailing);
    }

    /// <summary>
    ///     Determines whether an unescaped pipe lies inside a code span, inline math or raw HTML (or an autolink).
    /// </summary>
    /// <param name="content">The content of a line.</param>
    /// <returns><see langword="true"/> when such a pipe exists, which makes the cells of the line uncertain.</returns>
    /// <remarks>
    ///     The scan is deliberately conservative: it may see math or HTML where a parser sees none, and then only leaves a
    ///     table as written. Backslash-escaped openers are skipped. A pipe preceded by a backslash does not count, because GFM
    ///     and Pandoc both keep it in its cell.
    /// </remarks>
    private static bool HasPipeInsideInlineSpan(string content)
    {
        var index = 0;
        while (index < content.Length)
        {
            var c = content[index];
            if (c == '\\')
            {
                index += 2;
                continue;
            }

            var end = c switch
            {
                '`' => CodeSpanEnd(content, index),
                '$' => MathEnd(content, index),
                '<' => HtmlEnd(content, index),
                _ => -1
            };
            if (end < 0)
            {
                // An unmatched run of backticks is literal text as a whole
                index += c == '`' ? BacktickRun(content, index) : 1;
                continue;
            }

            for (var position = index + 1; position < end; position++)
            {
                if (content[position] == '|' && content[position - 1] != '\\')
                {
                    return true;
                }
            }

            index = end;
        }

        return false;
    }

    /// <summary>
    ///     Counts the backticks of the run that starts at a position.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <param name="start">The position of a backtick.</param>
    /// <returns>The length of the run.</returns>
    private static int BacktickRun(string content, int start)
    {
        var end = start;
        while (end < content.Length && content[end] == '`')
        {
            end++;
        }

        return end - start;
    }

    /// <summary>
    ///     Finds the end of the code span that a run of backticks opens: the next run of exactly as many backticks.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <param name="start">The position of the opening run.</param>
    /// <returns>The position just after the closing run, or -1 when the run opens no code span.</returns>
    private static int CodeSpanEnd(string content, int start)
    {
        var length = BacktickRun(content, start);
        var index = start + length;
        while (index < content.Length)
        {
            if (content[index] != '`')
            {
                index++;
                continue;
            }

            var run = BacktickRun(content, index);
            if (run == length)
            {
                return index + run;
            }

            index += run;
        }

        return -1;
    }

    /// <summary>
    ///     Finds the end of the inline math that a dollar sign opens, by Pandoc's rules for <c>$…$</c> and <c>$$…$$</c>.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <param name="start">The position of the dollar sign.</param>
    /// <returns>The position just after the closing dollar sign or signs, or -1 when the dollar sign opens no math.</returns>
    /// <remarks>
    ///     Inline math opens with a dollar sign followed by a character that is not a blank and closes with a dollar sign
    ///     preceded by a character that is not a blank and not followed by a digit; display math is closed by the next
    ///     <c>$$</c>. Escaped characters inside are skipped.
    /// </remarks>
    private static int MathEnd(string content, int start)
    {
        var display = start + 1 < content.Length && content[start + 1] == '$';
        var index = start + (display ? 2 : 1);
        if (index >= content.Length || (!display && LineLayout.IsBlankChar(content[index])))
        {
            return -1;
        }

        while (index < content.Length)
        {
            var c = content[index];
            if (c == '\\')
            {
                index += 2;
                continue;
            }

            if (c == '$')
            {
                if (display)
                {
                    if (index + 1 < content.Length && content[index + 1] == '$')
                    {
                        return index + 2;
                    }
                }
                else if (!LineLayout.IsBlankChar(content[index - 1]) && (index + 1 >= content.Length || !char.IsAsciiDigit(content[index + 1])))
                {
                    return index + 1;
                }
            }

            index++;
        }

        return -1;
    }

    /// <summary>
    ///     Finds the end of the raw HTML tag, comment or autolink that a less-than sign opens.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <param name="start">The position of the less-than sign.</param>
    /// <returns>
    ///     The position just after the terminator of the tag, comment or autolink, or -1 when the sign opens no tag.
    /// </returns>
    /// <remarks>
    ///     A greater-than sign inside a quoted attribute value or an HTML comment does not end the raw HTML, so the span must
    ///     run to the real terminator: otherwise a pipe after such a sign would look like a cell boundary although Pandoc
    ///     keeps it in its cell. A comment (<c>&lt;!--</c>) runs to the next <c>--&gt;</c>. Elsewhere a single or double quote
    ///     after an equals sign (blanks allowed between them) opens an attribute value that runs to the next matching quote;
    ///     a quote anywhere else is plain text, so an apostrophe in an autolink opens nothing. When the comment or the quoted
    ///     value is not closed on the line, the span falls back to the next greater-than sign, which keeps a stray less-than
    ///     sign from swallowing the rest of the line.
    /// </remarks>
    private static int HtmlEnd(string content, int start)
    {
        if (start + 1 >= content.Length || !(char.IsAsciiLetter(content[start + 1]) || content[start + 1] is '/' or '!' or '?'))
        {
            return -1;
        }

        // An HTML comment ends only at its closing marker, whatever greater-than signs it holds
        if (content.AsSpan(start).StartsWith("<!--", StringComparison.Ordinal))
        {
            var commentClose = content.IndexOf("-->", start + 4, StringComparison.Ordinal);
            if (commentClose >= 0)
            {
                return commentClose + 3;
            }
        }
        else
        {
            // A tag ends at the first greater-than sign outside a quoted attribute value
            var index = start + 1;
            while (index < content.Length)
            {
                var c = content[index];
                if (c == '>')
                {
                    return index + 1;
                }

                if (c is '"' or '\'' && OpensAttributeValue(content, start, index))
                {
                    var quoteClose = content.IndexOf(c, index + 1);
                    if (quoteClose < 0)
                    {
                        break;
                    }

                    index = quoteClose + 1;
                    continue;
                }

                index++;
            }
        }

        // An unclosed comment or attribute value is not raw HTML: end at the next greater-than sign as before
        var close = content.IndexOf('>', start + 1);
        return close < 0 ? -1 : close + 1;
    }

    /// <summary>
    ///     Determines whether a quote inside a tag opens an attribute value: it follows an equals sign, blanks allowed between.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <param name="start">The position of the less-than sign that opens the tag; the search does not go back past it.</param>
    /// <param name="quote">The position of the quote.</param>
    /// <returns><see langword="true"/> when the quote opens an attribute value.</returns>
    private static bool OpensAttributeValue(string content, int start, int quote)
    {
        var index = quote - 1;
        while (index > start && LineLayout.IsBlankChar(content[index]))
        {
            index--;
        }

        return index > start && content[index] == '=';
    }

    /// <summary>
    ///     Reads the alignment of every column from the delimiter row.
    /// </summary>
    /// <param name="delimiter">The second row of the table.</param>
    /// <returns>The alignments, or <see langword="null"/> when a cell is not made of dashes with optional colons at its ends.</returns>
    private static ImmutableArray<TableAlignment>? ReadAlignments(PipeTableRow delimiter)
    {
        var alignments = ImmutableArray.CreateBuilder<TableAlignment>(delimiter.Cells.Length);
        foreach (var cell in delimiter.Cells)
        {
            var left = cell.StartsWith(':');
            var right = cell.Length > 1 && cell.EndsWith(':');
            var dashes = cell.AsSpan(left ? 1 : 0, cell.Length - (left ? 1 : 0) - (right ? 1 : 0));
            if (dashes.IsEmpty || dashes.ContainsAnyExcept('-'))
            {
                return null;
            }

            alignments.Add((left, right) switch
            {
                (true, true) => TableAlignment.Center,
                (true, false) => TableAlignment.Left,
                (false, true) => TableAlignment.Right,
                _ => TableAlignment.None
            });
        }

        return alignments.ToImmutable();
    }

    /// <summary>
    ///     Determines whether the reading of a table agrees with the parser's view of it.
    /// </summary>
    /// <param name="text">The text of the document.</param>
    /// <param name="table">The parser's table.</param>
    /// <param name="alignments">The alignments read from the delimiter row.</param>
    /// <param name="rows">The rows read (the delimiter row is one of them).</param>
    /// <returns>
    ///     <see langword="true"/> when the columns, their alignment, the number of rows and the text of every cell are the same.
    /// </returns>
    private static bool AgreesWithParser(string text, Table table, ImmutableArray<TableAlignment> alignments, ImmutableArray<PipeTableRow>.Builder rows)
    {
        if (table.ColumnDefinitions.Count != alignments.Length || table.Count != rows.Count - 1)
        {
            return false;
        }

        // Every cell the parser holds must be the text this reading holds, so that a rewrite of the blanks around the cells
        // cannot move text from one cell to another
        for (var index = 0; index < rows.Count; index++)
        {
            if (index != 1 && table[index == 0 ? 0 : index - 1] is TableRow parsed && !CellsAgree(text, rows[index], parsed))
            {
                return false;
            }
        }

        for (var column = 0; column < alignments.Length; column++)
        {
            var expected = table.ColumnDefinitions[column].Alignment switch
            {
                TableColumnAlign.Left => TableAlignment.Left,
                TableColumnAlign.Center => TableAlignment.Center,
                TableColumnAlign.Right => TableAlignment.Right,
                _ => TableAlignment.None
            };
            if (expected != alignments[column])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Determines whether the cells of a row, as this reading splits them, are the cells the parser holds.
    /// </summary>
    /// <param name="text">The text of the document.</param>
    /// <param name="row">The row as read here.</param>
    /// <param name="parsed">The row as the parser holds it.</param>
    /// <returns><see langword="true"/> when every cell that both hold has the same text; an empty cell has no span to compare.</returns>
    private static bool CellsAgree(string text, PipeTableRow row, TableRow parsed)
    {
        var count = Math.Min(row.Cells.Length, parsed.Count);
        for (var column = 0; column < count; column++)
        {
            var ours = row.Cells[column];
            var span = ((TableCell)parsed[column]).Span;
            if (ours.Length == 0 || span.End < span.Start)
            {
                continue;
            }

            if (span.End >= text.Length
                || !string.Equals(text.AsSpan(span.Start, span.Length).Trim().ToString(), ours, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
///     One line of a pipe table: where its content is in the text and the cells it holds.
/// </summary>
/// <remarks>
///     Supporting type of <see cref="PipeTable"/>. Immutable; safe for concurrent use.
/// </remarks>
/// <param name="Line">The zero-based line of the row.</param>
/// <param name="Prefix">The text of the line before its content: quote markers, list markers and indentation.</param>
/// <param name="ContentStart">The offset where the content of the line starts, just after the prefix.</param>
/// <param name="ContentEnd">The offset just after the last character of the content that is not a blank.</param>
/// <param name="LineEnd">The offset where the line ends (its line feed or the end of the text).</param>
/// <param name="Source">The content of the line as written, from the end of the prefix to the end of the line, trailing blanks kept.</param>
/// <param name="Cells">The text of every cell, without the blanks around it and without the delimiting pipes.</param>
/// <param name="RawCells">
///     The text between the pipes, blanks kept, as many as <see cref="Cells"/>: what Pandoc measures to decide whether the
///     column widths of the delimiter row apply. For a row without a closing pipe the last raw cell runs to the end of the
///     line, trailing blanks included, as Pandoc reads it.
/// </param>
/// <param name="HasLeadingPipe">Whether the content starts with a pipe.</param>
/// <param name="HasTrailingPipe">Whether the content ends with a pipe that is not also its leading pipe.</param>
internal sealed record PipeTableRow(
    int Line,
    string Prefix,
    int ContentStart,
    int ContentEnd,
    int LineEnd,
    string Source,
    ImmutableArray<string> Cells,
    ImmutableArray<string> RawCells,
    bool HasLeadingPipe,
    bool HasTrailingPipe)
{
    /// <summary>
    ///     Gets a value indicating whether the content has no pipe at all (a line of text that the parser takes as a row of one cell).
    /// </summary>
    public bool HasNoPipe => !HasLeadingPipe && !HasTrailingPipe && Cells.Length == 1;
}
/// <summary>
///     How the cells of a pipe table column are aligned, as the delimiter row says.
/// </summary>
internal enum TableAlignment
{
    /// <summary>
    ///     No colon in the delimiter cell: the parser's default alignment.
    /// </summary>
    None,

    /// <summary>
    ///     A colon before the dashes (<c>:---</c>).
    /// </summary>
    Left,

    /// <summary>
    ///     A colon on both sides of the dashes (<c>:---:</c>).
    /// </summary>
    Center,

    /// <summary>
    ///     A colon after the dashes (<c>---:</c>).
    /// </summary>
    Right
}
