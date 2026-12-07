---
title: Tables and links
summary: How pipe tables are laid out, the table checks, and the link-refactor option.
aliases:
  - tables
  - links
  - link-refactor
  - grid-tables
tags:
  - reference
order: 6
see-also:
  - formatting
  - rules
  - configuration
examples:
  - name: table
    kind: source
    language: markdown
    save-as: table.markdown
    description: A pipe table without blanks around its cells.
    content: |
      # Table

      |a|b|
      |-|-|
      |1|2|
  - name: links
    kind: source
    language: markdown
    save-as: links.markdown
    description: An inline link that is wider than 60 columns.
    content: |
      # Links

      Read [the guide](https://example.com/lintmark/docs/user_guide/usage.md) first.
  - name: check
    kind: command
    language: shell
    description: Report the table layout. Exits 1.
    content: '{{tool}} table.markdown'
    exit: 1
    expect: 'table.markdown:3:1: table-column-style'
  - name: fix
    kind: command
    language: shell
    description: Write the table in the compact layout.
    content: '{{tool}} --fix table.markdown'
  - name: refactor
    kind: command
    language: shell
    description: Preview the conversion to a reference link. Exits 1.
    content: '{{tool}} --diff --enable link-refactor links.markdown'
    exit: 1
    expect: |
      links.markdown:3:6: link-refactor
      +<!-- Link References -->
---
{{tool}} writes a pipe table with a pipe at both ends of every line
(`table-pipe-style`) and a blank line before and after it
(`table-blank-lines`). The text of every cell is kept byte for byte. A check
reports a table that differs, and --fix writes `|a|b|` as `| a | b |` (full
file: [[#table]]):

```shell
{{tool}} table.markdown
{{tool}} --fix table.markdown
```

## Table layout

The setting `tables` chooses the layout (`table-column-style`):

- `compact`, the default: one blank on each side of a cell. A change to one
  row never changes another.
- `aligned`: every cell padded to the width of its delimiter cell; a wider
  cell is written as it is. A table that would be wider than `line-length`
  that way is written compact.

The dashes and colons of the delimiter row are content: Pandoc sizes the
columns by them when a line of the table is wider than 72 columns. They are
kept in both layouts, and scaled in proportion only when the delimiter row
is wider than `line-length` (at least three dashes plus the colons per
column). Padding is never changed in a way that moves a table across
Pandoc's 72 columns, by Pandoc's measure or by its widest line as
written; such rows, or such tables, are kept as written.

Grid tables, tables in footnotes, tables with a pipe inside a code span,
math, or HTML (write `\|` to have them formatted), and tables with a row
that ends in a backslash without a closing pipe are left as written.

## Table checks

Four lint-only rules report what no rewrite fixes:

- `table-too-wide`: a table is wider than `line-length` when formatted.
- `table-column-count` (`MD056`): a row has another number of cells than
  the header.
- `grid-table-invalid`: a line looks like a grid table border but the table
  is not valid; the file is then never rewritten.
- `table-grid-unformatted`: a grid table is left as written. It is off by
  default.

## Link refactoring

The `link-refactor` setting converts inline links whose source is wider than
`threshold` (default 60) to reference links. It is off until
`link-refactor.enabled` is `true` in the configuration, or
`--enable link-refactor` is given for one run (example: [[#refactor]]):

```shell
{{tool}} --diff --enable link-refactor links.markdown
```

Only the destination part is replaced, by a label of at most
`label-max-length` (default 40) characters made from the link text. The
definitions are sorted by label in one block at the end of the document,
below the `definitions-marker` comment (default
`<!-- Link References -->`). `in-tables` (default `true`) also converts
links in a table row that is wider than `line-length`. Existing definitions
are kept, and a second run converts nothing more.
