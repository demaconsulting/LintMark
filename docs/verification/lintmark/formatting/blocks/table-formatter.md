#### TableFormatter

##### Verification Approach

`TableFormatter` (with the `PipeTable` model) is verified with unit tests in `TableFormatterTests.cs`. The real parser,
`LintMarkConfig`, and `EditSet` are used; nothing is replaced by a double. `PipeTable` is tested directly (parsing
cells, pipes, alignment, and delimiter widths, composing the compact and aligned text, scaling the delimiter widths, and
stability of the composed text), and
`TableFormatter` is tested through `BlockFormatterAssertions`, which asserts the exact text, that the result renders the
same, and that a second run is stable. Most scenarios are theories with several tables, including wide characters.

##### Test Environment

The tests need the standard test runner and in-memory text. The shared helper `BlockFormatterAssertions` calls the
HTML-equivalence and structure checks of the development tool `tools/LintMark.Verify` as a test oracle, so the test
project references that tool. The tool is not shipped and is not a software item; it is built with the tests and needs
no network access and no Pandoc installation.

##### Acceptance Criteria

- All unit tests pass with zero failures.
- Only pipe tables are accepted: grid tables and text are not.
- The compact layout writes one blank inside each pipe. The aligned layout pads every cell to the width of its delimiter
  cell, measured in display columns, and writes a wider cell as it is.
- Both layouts keep the dashes and colons of every delimiter cell, including cells of fewer than three dashes, when the
  delimiter row fits the line length.
- A delimiter row wider than the line length is scaled in proportion to fit it exactly (largest remainder), keeping at
  least three dashes plus the colons of a column and never widening a narrower column; when even the minimums do not
  fit, the minimums are written.
- A table is never moved across Pandoc's 72-column threshold, by Pandoc's own measure or by the width of its widest line
  as written (the delimiter row and the cells beyond the header included): padding that makes Pandoc apply the widths is
  kept, blanks that would make it apply them are not added, and a table that no layout keeps on its side by both
  measures is left as written.
- Leading and trailing pipes are written, and the cell text is kept byte for byte.
- An aligned table that does not fit the line length falls back to compact.
- A table in a container keeps its prefix.
- Rows of another length, tables the parser is not sure about, and tables with an unescaped pipe inside a code span,
  math, or raw HTML are never repaired or changed.
- A table with a row whose closing pipe cannot be added safely (the row ends in a backslash or is a lone pipe) is left
  as written unless its delimiter row must be scaled to fit the line length; a scaled table never gets a closing pipe
  directly after a backslash.
- Formatting the output again yields identical output.
- Edits are credited to the rule of the change, and a suppressed rule leaves the table as written.

##### Test Scenarios

**Compact layout is written from the cells**: Tables with loose, missing, or extra outer pipes and spaces, with
alignment colons, empty cells, and wide characters are written in the compact layout with their delimiter cells kept.

**Compact table gets no edit**: A table that is already compact proposes nothing, also with a long delimiter row.

**Delimiter widths are kept**: Delimiter cells of one dash, of uneven lengths, and with colons keep their dashes and
colons in both layouts; a padded table whose delimiter row makes Pandoc size the columns keeps that row; a table without
end pipes keeps its counts.

**Delimiter row is scaled to fit**: A delimiter row of 10, 20, 30, and 60 dashes at a line length of 60 (also inside a
block quote) becomes 4, 8, 12, and 23; a narrow and an aligned column keep their widths; minimums that do not fit are
written; `ScaleWidths` is checked for largest-remainder rounding, both tie rules, clamping, and its postconditions.

**Pandoc threshold is kept**: Padding that alone puts a table above 72 is kept; compact blanks that would put a table
above 72 are not added; aligned padding that would cross the threshold falls back to compact; end pipes are added
without blanks under the guard; a table whose rows cannot be given end pipes safely is left as written; the trailing
blanks of a row without an end pipe count toward Pandoc's measure and are kept inside its last cell; a delimiter row
whose own padding makes its line wider than 72 is left as written in both layouts; and a row whose cells beyond the
header would be carried across 72 by the compact blanks is kept as written, with no line wider than 72 and a stable
second pass.

**Aligned layout pads to the delimiter widths**: With the aligned setting every cell is padded to its delimiter cell
(wide characters by display width), a wider cell is written as it is, and inputs with the same delimiter row give the
same result.

**Wide table falls back to compact**: An aligned table that would exceed the line length is written compact.

**Cell text is kept**: Cell text, including escaped pipes and a pipe in the text of a link, stays byte for byte.

**Pipe inside a code span, math, or HTML is left as written**: Tables with such a pipe are not edited and are not read;
an escaped pipe in a code span and dollar or less-than signs that open nothing keep a table readable.

**Table in a container keeps its prefix**: Tables in a list item or a quote are written with their prefix, compact and
aligned.

**Rows of other length are not repaired**: Rows with fewer or more cells keep their cells.

**Uncertain table is left as written**: A table the parser cannot read with certainty is not edited.

**Row ending in a backslash is left as written**: A narrow table whose last row ends in a backslash without a closing
pipe gets no edit and no finding in either layout; with a delimiter row scaled to fit the line length, the row gets its
closing pipe after a blank, never directly after the backslash.

**Awkward tables are safe and stable**: Unusual shapes are formatted safely, and the composed table is stable in both
layouts, with scaling, and under the threshold guard.

**Edits carry the rule of the change**: Pipe edits are credited to `table-pipe-style`, layout edits to
`table-column-style`, and whitespace to `trailing-whitespace`.

**Suppressed rule leaves the table**: A suppressed rule keeps the table as written.
