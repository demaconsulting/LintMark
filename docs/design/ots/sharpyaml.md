## SharpYaml

This document describes the integration and usage design for the `SharpYaml` OTS software item (the NuGet package of
the same name).

### Purpose

SharpYaml is the YAML library used by the `Configuration` subsystem to read `.lintmark.yaml` files, and by the
`LintMark.Verify` developer tool to read the base configuration file of a verification run. It turns YAML text into a
stream of parsing events with exact source positions, which LintMark needs in order to report every configuration
problem at the line and column where it is written, and to see details that an object-mapping layer hides: which
scalars were quoted, which values are null, whether a node carries an anchor or a tag, and where a second document
starts. It is chosen because it is a maintained .NET YAML implementation that targets the platforms LintMark supports,
exposes its low-level parser with a nesting limit, bounds alias expansion, and is the YAML library chosen by the
organization.

### Features Used

- The event-level `Parser`, created with `Parser.CreateParser(TextReader, int)` over a `StringReader` and a fixed
  nesting limit, and advanced one event at a time (`MoveNext` and `Current`); no object mapping, serializer, or
  deserializer in the shipped tool
- The start and end marks of every event, zero-based, used as the positions of keys, values, and syntax errors; the
  loader converts them to the one-based positions of its messages in one place
- Scalar events with their text and style (plain, quoted, literal, or folded), which the schema uses to accept
  only plain numbers and booleans and to recognize null
- Mapping and sequence start and end events, in block and flow style
- The anchor and tag of a node event, and alias events (`AnchorAlias`, which is not a node event and is checked
  explicitly), which the schema rejects
- Document start events, used to reject a second document and to treat a stream with no document, or a lone
  document marker, as "no settings"
- `YamlException`, whose start mark and `Reason` give the position and the wording of a syntax error; the loader
  reports the `Reason`, because the `Message` of the exception starts with a zero-based position of its own
- CRLF input, which yields the same line numbers as LF input
- In the developer tool only: `YamlSerializer.Deserialize<YamlElement>` with explicit options (a nesting limit of 64,
  an alias expansion limit of 100,000 nodes and the Core schema) to read the base file into a node tree, `YamlValue`
  nodes built with the Core schema, and the text writer of the tree to compose the configuration file

Not used: object mapping, type converters, merge keys, the unbounded model loader (`YamlStream.Load`), and any
rendering.

Behaviors of the library that the design depends on and compensates for (each is pinned by the integration tests
in `test/OtsSoftwareTests` unless stated otherwise):

- Duplicate keys are not detected. `ConfigParser` detects them while validating.
- An alias is delivered as an event even when its anchor was never defined, and also as a mapping key. `ConfigParser`
  reports every alias as unsupported, so neither case needs a check of its own.
- A leading byte order mark is ignored by the parser. `ConfigLoader` still decodes the bytes and removes the mark
  before parsing, so it does not depend on this.
- The nesting limit counts the mappings and sequences of any style that are open at once. A text nested beyond it
  fails with a `YamlException` that carries a position, and a very deeply nested text is refused the same way
  without exhausting the stack. `ConfigParser` passes a limit of twice the bracket limit it enforces itself, so that
  the 64 brackets it admits are always parsed together with the mappings that hold them; it rejects input with more
  than 64 brackets before the parser sees it, with its own message and position.
- Marks count from zero and the `Message` of an exception carries a zero-based position prefix. `ConfigParser`
  converts the marks and reports the `Reason`, so the one-based positions are unchanged and the wording of a syntax
  error no longer carries a `(Line: n, Col: n, Idx: n)` prefix.
- Errors are positioned where the library detects them: a tab used for indentation is reported at the tab, and a
  flow sequence that is not closed is reported where the next token cannot continue it (a plain scalar of a flow
  collection may span lines).

### Integration Pattern

SharpYaml is consumed as a NuGet package reference with a plain (minimum) version in the main project, as a runtime
dependency of the shipped tool, and by the OTS integration test project. `ConfigParser` creates one `Parser` over the
decoded text for each parse and reads it to the end on one thread; no parser instance is shared, so concurrent parses of
different files are independent. No initialization, configuration file, or disposal beyond the reader is required.
Exceptions from the parser never escape the configuration subsystem: they become positioned `config-error` problems.
Because the library is used only at event level, a library upgrade can change only the events, marks, and exceptions
listed above.

The package reference is a plain (minimum) version. The behavior that LintMark relies on (the limits, the marks, the
reasons and positions of errors) can change between releases, so the tests in `test/OtsSoftwareTests/SharpYamlTests.cs`
record it, and a release that changes it fails them. The license conclusion of the package carries no version, and its
declared license is the guard: if a release declares another license, the build warns and the license is reviewed
again.

SharpYaml has no self-validation mode. The evidence for the behaviors LintMark depends on is the integration test
project `test/OtsSoftwareTests`, which exercises the library directly: the package, positions of keys and
values in block and flow style, CRLF handling, scalar styles, empty and comment-only streams, null values, a lone
document marker, anchors, aliases (unknown and as keys) and tags, multiple documents, accepted duplicate keys,
positioned syntax errors, tab indentation, nesting at and beyond the limit, deeply nested flow input, the bounded node
tree of the developer tool, the ignored byte order mark, and parallel parsing with independent parsers.

The ignored byte order mark is pinned by a test without a requirement: what LintMark needs, that a UTF-8 marker at
the start of a configuration file is accepted, is a requirement of `ConfigLoader`, and the way the loader achieves
it is a design decision described above. The node tree of the developer tool is likewise pinned without a requirement,
because the shipped tool does not use it.
