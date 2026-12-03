# LintMark

![LintMark Structure](LintMarkView.svg)

## Architecture

LintMark is a .NET command-line tool (command `lintmark`, packaged as a .NET tool) that lints Markdown files and, on
request, rewrites them into a canonical form. The system consists of five units that sit directly under it and five
subsystems:

- `Program` (unit): the entry point; hands the `help` command to `HelpCommand`, otherwise dispatches version, help,
  self-validation, or a linting run.
- `Context` (unit): parses the command line and owns all console and log output and the exit code.
- `HelpCommand` (unit): the built-in `help` command, answered from help cards embedded in the assembly.
- `Validation` (unit): the built-in self-validation (`--validate`).
- `PathHelpers` (unit): creates the missing folders of an output file (the log and results files) before it is written.
- `Configuration` (subsystem): the settings model, `.lintmark.yaml` loading, and `.editorconfig` resolution.
- `Document` (subsystem): decoding, parsing, suppression comments, and text-width measurement.
- `Linting` (subsystem): the rule registry, the diagnostic model, and the lint-only rules.
- `Formatting` (subsystem, with the nested subsystems `Blocks` and `Inline`): the canonical form; produces edits.
- `Engine` (subsystem): file discovery, the per-file pipeline, parallelism, atomic writing, and reporting.

```mermaid
flowchart TD
    Program --> HelpCommand
    Program --> Context
    Program --> Validation
    Program --> Engine
    HelpCommand --> Program
    Validation --> Program
    Validation --> Context
    Engine --> Context
    Engine --> Configuration
    Engine --> Document
    Engine --> Linting
    Engine --> Formatting
    Configuration --> Document
    Configuration --> Linting
    Document --> Linting
    Linting --> Document
    Linting --> Configuration
    Linting --> Formatting
    Formatting --> Document
    Formatting --> Configuration
    Formatting --> Linting
```

The arrows show which items use types of another item. The subsystems are layers of one assembly, not separately
deployed components, and the diagram shows that they are not strictly layered. The mutual arrows between `Linting` and
`Document`, `Configuration`, and `Formatting` are intended and come from three shared pieces that live in `Linting`:
the rule registry (`RuleCatalog`, used by `Document` to resolve the rule named in a suppression comment, and by
`Configuration` to validate and default the rule settings), the diagnostic model (`Diagnostic`, produced by
`Formatting`), and `RuleOverrides`, which applies command-line overrides to a `LintMarkConfig`. In return, the lint
rules read the parsed document and the settings, and the table rules reuse a few read-only layout helpers of
`Formatting`. At unit level no unit depends on a unit that depends on it, except that `LintMarkConfig` and
`RuleCatalog` refer to each other (the default rule states and `RuleOverrides.Apply`). `Validation` uses `Program` to
run the version and help actions of the tool, and `HelpCommand` uses `Program.Version` for the version that the help
shows; `Engine` does not use `Program`.

Design principle: a document is never modified in place while it is analyzed. The `Formatting` subsystem and the
lint rules only produce edits and diagnostics for an immutable parsed document; the `Engine` composes the edits into
new text and is the only place that writes a Markdown file. Each file is processed independently, so files can run in
parallel. Subsystem relationships are detailed in the subsystem designs; see *Engine Design* for the orchestration.

## External Interfaces

- **Command line** (in): `lintmark [options] [paths...]`, or the `help` command as the first argument (see *Help
  command* below). A path is a file, directory, glob, or `!` exclude. Options:
  `-v/--version`, `-?/-h/--help`, `--check` (default), `--fix`, `--diff`, `--config <file>`, `--no-config`,
  `--enable <ids>`, `--disable <ids>`, `--silent`, `--validate`, `--results <file>` (also spelled `--result`),
  `--depth <n>`, and `--log <file>`. Contradictory combinations are rejected (see *Context Design*). How errors
  follow `--silent` and `--log` is stated once below, under *Errors, `--silent`, and `--log`*.
- **Help command** (in and out): `lintmark help` prints the topic index and `lintmark help <topic>` prints a topic
  card with its examples, answered from help cards embedded in the tool assembly; HelpCards adds `--example`,
  `--search`, and `--json`. The exit code is 0 for success, 2 for a wrong help argument or an unknown topic, and 70
  for a defective card catalog. `help` must be the first argument. It is answered before the options are parsed, so
  `--silent` and `--log` do not apply and no banner is printed.
- **`.lintmark.yaml`** (in): a YAML mapping of settings and `rules`. The nearest file above each Markdown file is
  used and files are never merged. Unknown keys and invalid values are reported as problems with line and column (see
  *ConfigLoader Design*).
- **`.editorconfig`** (in): read only for the line ending (`end_of_line`) when the configuration does not set
  `end-of-line`; ignored with `--no-config`.
- **Markdown files** (in and out): read as UTF-8 bytes; rewritten only with `--fix`, by an atomic replace.
- **Standard error** (out): findings as `path:line:col: rule-id message`, ordered by path, line, column, rule, and
  message.
- **Standard output** (out): banner, help, version, the `--diff` unified diff, and the self-validation report;
  suppressed by `--silent`.
- **Log file** (out): `--log <file>` receives the same lines as the console. Missing folders of the path are created.
- **Results file** (out): `--results <file>` (or `--result <file>`) receives the self-validation results as TRX
  (`.trx`) or JUnit (`.xml`). Missing folders of the path are created.
- **Exit code** (out): 0 when no finding, problem, or error was reported, 1 otherwise (including an invalid command
  line); the `help` command has its own exit codes (see *Help command*). The one exception is an unexpected internal
  error: `Program` writes `Unexpected error: ...` to standard error
  and re-throws it, so the process ends with the failure code of the runtime.
- **Errors, `--silent`, and `--log`**: argument errors, and a log file or log folder that cannot be opened or
  created, are found before the context exists, so they are always printed to standard error as `Error: ...` and
  never logged. Every later error, such as a finding or a results file that cannot be written, goes through the
  context, so `--silent` hides it and `--log` records it. The exit code is 1 either way.

Rule identifiers are kebab-case names with legacy rule-number aliases (such as `MD013`) accepted wherever a rule is
named.

## Dependencies

Runtime OTS items consumed by the shipped tool:

- Markdig: Markdown parsing (see the *Markdig* OTS design).
- FileSystemGlobbing: glob matching for path arguments and `ignore` (see *FileSystemGlobbing*).
- YamlDotNet: event-level reading of `.lintmark.yaml` (see *YamlDotNet*).
- EditorConfig: `.editorconfig` resolution (see *EditorConfig*).
- TestResults: TRX and JUnit writing for self-validation (see *TestResults*).
- HelpCards: the built-in `help` command and its help cards (see *HelpCards*).

LintMark consumes no Shared Packages. OTS tools never ship, so they are not dependencies of the system; they are
parts of the `Toolchain` described in *OTS Software Integration Design*. The local items depend on each other as
described in the subsystem and unit designs.

## Risk Control Measures

N/A - no segregation is required for risk control; the system is a development tool and no IEC 62304 safety
classification applies. The safeguards that exist are design measures:

- Rewrites are applied atomically (temporary file, then replace) and only when the resulting bytes differ from the file,
  so a failed write never leaves a partial file and a clean file is never touched.
- A document that the parser could only read by dropping grid tables is format-unsafe and is never rewritten.
- Symbolic links are resolved before reading and writing, so a link is not replaced by a regular file.
- Formatting is deterministic and works on edits that cannot overlap; invalid edits fail the one file, not the run.
- Correctness of rewrites (structure preserved, rendered output equivalent, idempotent result) is not proven at run
  time and the tool contains no runtime proof or re-check step. It is verified at development time by the corpus
  harness `tools/LintMark.Verify`, a non-shipping development tool (see the verification documents).

## Data Flow

```text
arguments --> HelpCommand (first argument "help": answer from the help cards and return its exit code)
arguments --> Context --> Program --> Engine
Engine: discover files (FileDiscovery)
  per file, in parallel:
    configuration (nearest .lintmark.yaml, or --config / defaults) + .editorconfig line ending
    read bytes --> decode --> parse (SourceDocument, DocumentParser, SuppressionMap)
    lint rules (LintRuleEngine) --> diagnostics
    format (DocumentFormatter) --> edits and formatting diagnostics
    compose edits (EditSet, SourcePatcher) --> new text --> bytes
  merge results in path order
  --fix: write changed files atomically (AtomicFileWriter); remaining findings re-linted on the new text
  report (TextReporter; DiffReporter with --diff) --> console, log file --> exit code
```

## Design Constraints

- Platforms: .NET 10 and .NET 11 (`net10.0`, `net11.0`); Windows, Linux, and macOS with identical results.
- Performance: processing time is linear in document size; edit composition uses an offset rebase that avoids
  quadratic behavior; input limits guard configuration parsing.
- Determinism: output ordering and rewrite results do not depend on thread scheduling or the machine; formatting is
  idempotent.
- Encoding: UTF-8 input and output; a byte order mark and the dominant line ending are preserved unless configured.
- Security: no network access; Markdown files are only read and written within the paths selected by the user, and the
  tool otherwise reads only the configuration files it discovers or is given and writes only the `--log` and
  `--results` files it is given, creating their missing folders.
- Side effects: a run without `--fix` writes no Markdown file.
