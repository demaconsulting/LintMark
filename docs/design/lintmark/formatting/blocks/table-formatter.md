#### TableFormatter

![Blocks Structure](BlocksView.svg)

##### Purpose

`TableFormatter` proposes the edits that write each GFM pipe table in canonical layout: a pipe at both ends of every
line and one blank inside each pipe (`compact`, the default), or every cell padded to the width of its delimiter cell
(`aligned`, opt-in). The delimiter row is content: Pandoc sizes the columns of a pipe table in proportion to the dashes
and colons of its delimiter cells whenever a line of the table is wider than its column limit (72 by default), so the
dash count and the colons of every delimiter cell are written back exactly, and scaled only when the delimiter row does
not fit the line length. Only the blanks around cells and the end pipes change otherwise, and never in a way that moves
the table across Pandoc's limit, by Pandoc's own measure or by the width of its widest line as written; the text of
every cell is written back byte for byte. It enforces `table-pipe-style`, `table-column-style`, and
`trailing-whitespace`. The supporting types `PipeTable`, `PipeTableRow`, and `TableAlignment` are described here.

##### Data Model

`TableFormatter` is an internal sealed class without fields.

- `RuleIds`: `table-pipe-style`, `table-column-style`, and `trailing-whitespace`.
- *Accepted blocks*: a block of kind `Table` whose node is a Markdig `Table`. A Pandoc grid table has kind `GridTable`
  and is never accepted.

**PipeTable** (sealed class, immutable) is the table read from the source: `Rows` (an array of `PipeTableRow`; index 0
is the header, index 1 the delimiter row), `Alignments` (one `TableAlignment` per column of the delimiter row),
`SeparatorWidths` (the dashes plus colons of every delimiter cell, Pandoc's relative column widths), and `ColumnCount`
(the cells of the header). `PandocColumns` (72) is Pandoc's default column limit. `TryParse(LineLayout, BlockInfo)`
builds it; `Compose(TableStyle, int)` writes the layout the formatter writes and the lint rules measure, as the content
of every line without its prefix. `FitWidths(int)` and the pure `ScaleWidths(widths, minimums, budget)` choose the
delimiter widths.

**PipeTableRow** (sealed record) holds `Line`, `Prefix` (quote markers, list markers, indentation, never touched),
`ContentStart`, `ContentEnd`, `LineEnd`, `Cells` (trimmed text without the delimiting pipes), `RawCells` (the text
between the pipes with its blanks, what Pandoc measures), `HasLeadingPipe`, and `HasTrailingPipe`; `HasNoPipe` is true
for a body line of text with no pipe, which the parser reads as a one-cell row. **TableAlignment** is `None`, `Left`,
`Center`, or `Right`, as the colons of the delimiter row say.

##### Key Methods

**CanFormat**: Returns `true` for a pipe table and `false` for a grid table and every other block.

**Format**: Adds one edit for every line that changes (`FormatContext context`, `BlockInfo block`, `EditSet edits`).
The block must be accepted by `CanFormat` (not verified).

1. The table is left as written when its first line is in a footnote or protected, or `PipeTable.TryParse` returns
   `null`.
2. The lines are `PipeTable.Compose(LintMarkConfig.Tables, LintMarkConfig.LineLength)`.
3. For each row whose content (from `ContentStart` to `LineEnd`, so trailing blanks go too) differs from the layout, one
   `TextEdit` replaces it. The rule is `trailing-whitespace` when only the end of the line changes, `table-pipe-style`
   when the line lacks its leading or trailing pipe, and `table-column-style` otherwise (a scaled delimiter row
   included). Edits are added after all are proposed.

**TryParse** returns `null` (so the table is left as written) when the block is not a pipe table, it has fewer than two
lines, a line cannot be read, the delimiter row is not dashes with optional colons, its cell count differs from the
header, or the reading disagrees with the parser (`AgreesWithParser`: column count, alignment, row count, and the text
of every non-empty cell the parser holds). A line is split at every pipe not escaped by a backslash. A pipe after two
backslashes (parsers disagree) and a tab inside a cell make the line unreadable. So does an unescaped pipe inside a code
span (a backtick run closed by the next run of the same length), inline math (`$` followed by a non-blank, closed by a
`$` after a non-blank and not before a digit; `$$…$$`), or raw HTML or an autolink (`<` followed by a letter, `/`, `!`,
or `?`, up to the next `>` outside a quoted attribute value, a single or double quote after `=`; a comment `<!--` runs
to the next `-->`; an unclosed comment or quoted value ends at the next `>`): GFM splits the cell at that pipe while
Pandoc keeps one cell, so any rewrite would change one of the two renderings. The scan skips escaped openers and is
deliberately conservative: a false match only leaves a table as written. The first and last pipe of the content are
delimiters, not cell boundaries. For a row without a closing pipe, the last raw cell (`RawCells`) runs to the end of the
line, trailing blanks included, as Pandoc's `pipeTableRow` reads it; the trimmed `Cells` do not change, and `Source`
keeps the content of the line as written. `SeparatorWidths` are the lengths of the trimmed delimiter cells.

**Compose** writes the delimiter row with `FitWidths(lineLength)` and the other rows in the first of these layouts that
keeps both measures of the threshold guard (below) on the side of 72 the table has as written:

1. *Aligned*, only when `TableStyle.Aligned` is configured and every line with its prefix (`PrefixWidth`, tab-aware,
   plus `TextWidth.Of`) fits the line length, or the line length is 0. Every cell of the first `ColumnCount` columns is
   padded with blanks to the width of its delimiter cell when its display width fits it; a wider cell is written as it
   is, and the delimiter row is never widened to the content. Extra cells are written compact.
2. *Compact*: one blank inside each pipe (a single blank for an empty cell).
3. *Authored*: every row as written, a missing leading or trailing pipe added without a blank and the trailing blanks of
   a row without a closing pipe kept inside its last cell (Pandoc counts them in that cell), so that every raw cell is
   unchanged. It is not offered when a pipe would be glued to a trailing backslash or to a lone pipe.

When a row lacks its closing pipe and one cannot be added safely (the row ends in a backslash, where the pipe would be
escaped and a blank before it would make Pandoc read an escaped blank, or it is a lone pipe), so that *Authored* is not
offered, and the delimiter row was not scaled, `Compose` returns every line as written (`Source`) before trying any
layout: the table gets no edit, and so `--check` reports no `table-pipe-style` or `table-column-style` finding for it.

All three write the delimiter row as `| <cell> | <cell> |` with the chosen widths, and a body line without a pipe as it
is. **Threshold guard**: Pandoc measures
`P = max(Σw, max over the header and body rows of Σ TextWidth of the first n raw cells) + n + 1` and applies the
delimiter widths only when `P > PandocColumns` (`PandocWidth`). Pandoc's measure ignores the blanks of the delimiter
row and the cells beyond the header, so the guard also measures `L`, the display width of the widest line as written
(`LineWidth`: every pipe, the delimiter row, and every cell of a longer row, without the prefix; a body line without a
pipe, which ends the table for Pandoc and which every layout writes as it is, is skipped). For the table as written,
`L` takes each line up to its last non-blank character (`AuthoredLine`); for a header or body row without a closing
pipe it takes the line to its end, because those trailing blanks belong to its last cell. `Compose` computes `P` for
the table as written (with `SeparatorWidths`) and for each candidate (with the chosen widths, re-splitting the composed
lines), `L` for both, and returns the first candidate on the same side of 72 as the table as written by both measures.
When none is and the delimiter row was not scaled, every line is returned as written (`Source`) and the table gets no
edit, trailing blanks included: removing them could change Pandoc's rendering. This covers, for example, a delimiter
row padded across 72 (every layout writes the delimiter row compact) and a row whose cells beyond the header would be
carried across 72 by the compact blanks. When scaling changed the delimiter row, the first candidate on the same side
by both measures, or else the first candidate, is returned: the loss is unavoidable. No candidate glues a closing pipe
to a trailing backslash: *Compact* and *Aligned* put a blank before it, and *Authored* is not offered for such a row.
`TextWidth` approximates Pandoc's own display measure; the two can differ only for unusual emoji or combining sequences
at exactly the limit.

**FitWidths** returns `SeparatorWidths` unchanged (counts below three included) when the line length is 0 or
`prefix + Σw + 3n + 1` fits it. Otherwise it calls `ScaleWidths` with the budget `S' = lineLength − prefix − (3n + 1)`
and the minimums `m_i = min(w_i, 3 + colons_i)`, so that scaling never widens a narrow column.

**ScaleWidths** returns the minimums when `S' ≤ Σm` (they are written and `table-too-wide` reports the line). Otherwise,
in exact integer arithmetic, it fixes every free column whose share `w_i·B/W` is below its minimum at the minimum and
repeats with the remaining budget `B` and weight `W` until no column is fixed (water-filling), then rounds the shares
down and gives the units left over to the largest remainders, ties going to the larger original width and then to the
leftmost column (largest remainder). The result sums to the budget, lies between `m_i` and `w_i`, and is deterministic.
For example, widths 10, 20, 30, and 60 with a budget of 47 become 4, 8, 12, and 23.

**Fixed points.** Every candidate is a function of the cells (or the authored text) and the widths, the delimiter row
of the result fits the line length, and the choice depends only on the sides of 72 by both measures, which the result
keeps; a second
run therefore reads the same cells and widths and writes the same lines. Rows with more or fewer cells than the header
are written with the cells they have; inventing or dropping content is not the formatter's business (the lint-only
`table-column-count` rule reports them).

##### Error Handling

A null argument throws `ArgumentNullException`. A table that cannot be read with certainty, or that lies in a
footnote, produces no edit and no report. An edit that conflicts with another throws `InvalidOperationException` from
`EditSet.Add`; that is a defect, and `LintMarkEngine` reports it as a `file-format-error`. Nothing is caught here.

##### Dependencies

- **IBlockFormatter**, **FormatContext**, **LineLayout**, and **LineOwnership** (`DocumentFormatter` unit) - the
  contract, the settings, line arithmetic, and the footnote and protected lines.
- **EditSet** and **TextEdit** (`EditSet` unit) - the edits.
- **BlockInfo**, **BlockKind**, and **ParsedDocument** (`DocumentParser` unit) - the table block.
- **TextWidth** (`TextWidth` unit, `Document` subsystem) - display width of cells and lines.
- **LintMarkConfig** and **TableStyle** (`LintMarkConfig` unit) - the `tables` and `line-length` settings.
- **RuleCatalog** (`Linting` subsystem) - the rule identifiers.
- **Markdig** (OTS) - `Table`, `TableRow`, and `TableCell` for the agreement check.

##### Callers

- **DocumentFormatter** - calls `CanFormat` for every block and `Format` for tables that are not suppressed, and again
  for the tables whose cells changed when links are converted to reference links.
- **LintRules** (`Linting` subsystem) - `TableRules` uses `PipeTable.TryParse`, `PipeTable.Compose`, and
  `TableFormatter.PrefixWidth` for `table-column-count` and `table-too-wide`.
- **LinkRefactorer** (`Inline` subsystem) - uses `PipeTable.TryParse`, `PipeTable.Compose`, and
  `TableFormatter.PrefixWidth` to find table rows that are too wide as formatted.
