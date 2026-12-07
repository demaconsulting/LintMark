package LintMark_TableFormatter {
    private import SoftwareItemMetadata::*;
    private import LintMark_DocumentParser::*;
    private import LintMark_EditSet::*;
    private import LintMark_LintMarkConfig::*;
    private import LintMark_RuleCatalog::*;
    private import LintMark_TextWidth::*;
    private import OtsDependencies::*;

    part def TableFormatter {
        doc /* Proposes the edits that write GFM pipe tables in the canonical layout: a pipe at both ends of every line and one blank inside each pipe (compact, the default) or every cell padded to the width of its delimiter cell in display columns (aligned), keeping the dash counts and colons of the delimiter row (Pandoc relative column widths) and scaling them in proportion only when the delimiter row is wider than the line length, with padding that never moves a table across Pandoc's 72-column threshold; grid tables, tables that cannot be rewritten safely, and tables with a pipe inside a code span, math, or raw HTML are left as written (also documents the PipeTable supporting type, the reading of a pipe table into rows and cells and the one layout composer, which the table lint rules and the link refactorer share). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.LintMark/Formatting/Blocks/TableFormatter.cs");
            testFiles = ("test/DemaConsulting.LintMark.Tests/Formatting/Blocks/TableFormatterTests.cs");
            designFiles = ("docs/design/lintmark/formatting/blocks/table-formatter.md");
            verificationFiles = ("docs/verification/lintmark/formatting/blocks/table-formatter.md");
            requirementFiles = ("docs/reqstream/lintmark/formatting/blocks/table-formatter.yaml");
        }

        // The formatter implements the block formatter contract, receives its context, uses the line
        // arithmetic and the line ownership of the document formatter, and adds edits to the edit set.
        dependency TableFormatter to LintMark_DocumentFormatter::DocumentFormatter;
        dependency TableFormatter to EditSet;

        // It reads the table and its cells from the parsed document and the Markdown parser library, the
        // table style from the configuration, and tags each edit with a rule identifier from the rule
        // catalog.
        dependency TableFormatter to DocumentParser;
        dependency TableFormatter to Markdig;
        dependency TableFormatter to LintMarkConfig;
        dependency TableFormatter to RuleCatalog;

        // Cell widths are measured in display columns.
        dependency TableFormatter to TextWidth;
    }
}
