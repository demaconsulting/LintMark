## SharpYaml Verification

This document provides the verification evidence for the SharpYaml OTS software item. Requirements for this OTS
item are defined in the SharpYaml OTS Software Requirements document.

### Required Functionality

SharpYaml is the YAML library used by the `Configuration` subsystem to read `.lintmark.yaml` files. LintMark uses
only its event-level parser: it depends on it to report the exact line and column of every key, value, and syntax
error, to tell plain from quoted scalars, to see anchors, aliases, tags, and document starts so that it can reject
them, to deliver repeated keys so that it can detect duplicates itself, to refuse nesting beyond a fixed limit as an
ordinary error, and to parse on many threads with independent parser instances.

### Verification Approach

SharpYaml has no self-validation mode. It is verified by integration tests in the dedicated OTS test project
`test/OtsSoftwareTests` (`SharpYamlTests.cs`), which reference the SharpYaml package directly and not the
LintMark project, with a plain (minimum) version like the main project. Each scenario describes a behavior that LintMark
relies on and that the tests confirm, by reading the parsing events of small YAML texts (with the nesting limit
that the loader passes) and asserting on the events, styles, and positions. No files are needed. The scenarios that
record places where the library does less than the loader needs pin the behavior that the `ConfigLoader` unit
compensates for, so that a library update that changes it is noticed: repeated keys are delivered instead of being
rejected, and an alias of an unknown anchor or an alias used as a key is delivered as an event. The byte-order-mark
scenario pins library behavior and is not linked to a requirement, because what LintMark needs (a UTF-8 marker at the
start of a file is accepted) is verified in the `ConfigLoader` unit. The two scenarios of the node tree pin the
behavior that the `LintMark.Verify` developer tool relies on, and are not linked to a requirement either, because the
shipped tool does not use the node tree. The behaviors that belong to the loader's own handling (what is reported for
each fault, and the limit on the nesting depth that the loader applies before parsing) are verified in the
`ConfigLoader` unit tests.

### Test Scenarios

#### The assembly is the SharpYaml package

**Scenario**: The name and the informational version of the SharpYaml assembly are read.

**Expected**: The name is `SharpYaml` and the version is present. No version is named, so a newer release is accepted
while the scenarios below pass.

#### Block mapping keys and values carry zero-based positions

**Scenario**: A two-entry block mapping is read event by event.

**Expected**: The scalars are the keys and values in order, their start positions are zero-based (line 0 column 0,
line 0 column 13, line 1 column 0, line 1 column 6), and the end position follows the last character.

#### CRLF input is numbered like LF input

**Scenario**: The same three-line document is read with LF and with CRLF line endings.

**Expected**: Every scalar has the same line and column in both.

#### Flow mapping entries carry positions

**Scenario**: A flow mapping on one line is read.

**Expected**: The mapping is reported as flow style, and the scalars start in columns 1, 4, 7, and 10 of line 0.

#### Plain, quoted, literal, and folded scalars are told apart

**Scenario**: A document with one value of each style is read.

**Expected**: The values are reported as plain, double-quoted, single-quoted, literal, and folded.

#### A key without a value and the spellings of null are plain scalars

**Scenario**: A key with no value, a key with `~`, and a key with `null` are read.

**Expected**: The values are the empty text, `~`, and `null`, each a plain scalar, so that the caller can classify
them as null and reject them.

#### Empty and comment-only input has no document

**Scenario**: Empty text, blank lines, and a comment-only text are read.

**Expected**: No document start event appears.

#### A lone document marker is one document with an empty scalar

**Scenario**: The text `---` alone is read.

**Expected**: One document start and one empty plain scalar are reported.

#### Anchors, aliases, and tags are reported

**Scenario**: A document with an anchor, an alias to it, and a tag is read.

**Expected**: The anchor and the tag are visible on their events, the untagged scalar has no tag, and one alias event
with the name of the anchor appears at its position. The alias is not a node event, so the caller must check for it
explicitly.

#### An alias of an unknown anchor and an alias used as a key are delivered

**Scenario**: A document with an alias of an anchor that was never defined, and an alias used as a mapping key, is
read.

**Expected**: Both aliases arrive as events with their names and their own positions, so the caller can reject them.

#### Several documents are reported as several document starts

**Scenario**: Two documents separated by a document marker are read.

**Expected**: Two document starts appear, and the second is on line 1 (the second line).

#### Repeated keys are delivered, not rejected

**Scenario**: A mapping with the same key twice is read.

**Expected**: All four scalars arrive, and the second occurrence has its own position on line 1, so the caller must
detect the duplicate.

#### Malformed input throws a YAML exception with a position

**Scenario**: A quoted scalar that is never closed, on the second line, is read.

**Expected**: A YAML exception is thrown whose start is exactly line 1, column 3 (the opening quote), and whose reason
and message are not empty.

#### An unclosed flow sequence throws a YAML exception

**Scenario**: A flow sequence that is never closed is read.

**Expected**: A YAML exception is thrown with a position and a reason.

#### Tab indentation throws a YAML exception

**Scenario**: A nested mapping indented with a tab is read.

**Expected**: A YAML exception is thrown and its start has a line of at least 0.

#### Nesting beyond the limit throws a positioned YAML exception

**Scenario**: A flow sequence nested one level below the limit, and one nested one level beyond it, are read with the
nesting limit of 64.

**Expected**: The first is read completely, and the second throws a YAML exception with a position and a reason.

#### Deeply nested flow input fails without exhausting the stack

**Scenario**: A flow sequence nested 3,000 levels deep is read on a thread with a 256 KiB stack, so that any
recursion in the parser would fail.

**Expected**: Reading finishes within the time allowed with a YAML exception, and the process survives. The parsing
thread is a background thread, so a parser that never finishes cannot keep the test host alive. That the loader's own
limit is enforced, and that a file nested far beyond it is rejected promptly, are verified in the `ConfigLoader` unit
and the `Configuration` subsystem tests.

#### The bounded node tree enforces its limits (pinned library behavior, not a requirement)

**Scenario**: A document nested one level beyond the limit, and a document whose aliases fan out to more than half a
million nodes, are deserialized into a node tree with a nesting limit of 64 and an alias expansion limit of 100,000;
a small document is deserialized as well.

**Expected**: Both limits throw a YAML exception with a position, and the small document is a mapping of scalars and a
sequence.

#### A node tree is written as plain scalars (pinned library behavior, not a requirement)

**Scenario**: A document read into a node tree is extended with integer, boolean, and text scalar nodes built with the
Core schema, a value is replaced, and the tree is written to text that is read back as events.

**Expected**: Every key and value arrives as written, in the plain style and without a tag, which is how the
`LintMark.Verify` developer tool composes a configuration file.

#### A leading byte order mark is ignored (pinned library behavior, not a requirement)

**Scenario**: A text that starts with the byte order mark character followed by `line-length: 100` is read.

**Expected**: The first key is `line-length`, without the mark. The loader still removes the mark before parsing, so
it does not depend on this.

#### Independent parsers give identical results on many threads

**Scenario**: The same document is parsed by independent parser instances from up to 16 threads, 200 times.

**Expected**: Every result, as a list of values with their positions, equals the sequential result.
