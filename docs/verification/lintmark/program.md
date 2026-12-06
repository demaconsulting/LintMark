## Program

### Verification Approach

`Program` is verified with unit tests in `ProgramTests.cs`. It has no seams to replace: it builds a real `Context`
from argument arrays, calls the real `HelpCommand`, the real `Validation`, and the real `LintMarkEngine`, and reports
through the context.
The tests therefore use no mocks. They pass controlled argument arrays to `Program.Run` and `Program.Main`, capture
the console output with the real context, and assert on the text and the exit code. Scenarios that need files use
real temporary files created by the `TemporaryDirectory` test helper. The behavior of each option is verified in
the `Context` unit and the engine units; here only the dispatch and the error policy are verified.

### Test Environment

N/A - standard test environment. The scenario that starts without arguments runs in the current directory of the
test process, so these tests run sequentially with other tests that use process-wide state.

### Acceptance Criteria

- All unit tests pass with zero failures.
- Version, help, and validation requests are answered without processing any file.
- A run without arguments prints the banner and exits with 0.
- A path argument is processed by the real engine and its findings set the exit code to 1.
- Invalid arguments never escape `Program.Main` as exceptions and give exit code 1.
- Argument, file, data, and reader failures are printed as one `Error:` line with exit code 1.
- `Program.Main` answers the `help` command before the options are parsed, and the usage information ends with the
  pointer to the help command.

### Test Scenarios

#### Normal operation

**Version flag prints only the version**: `--version` prints the version text, no banner, and exits with 0.

**Help flag prints the usage**: `--help` prints the usage and option list, including the `lintmark help [topic]`
usage line, ends with the pointer to the help command, and exits with 0
(`Program_Run_WithHelpFlag_DisplaysUsageInformation`).

**The help command is answered before the options are parsed**: `Program.Main` with `help`, which is not an option,
prints the help topic index (the "Help topics" header and one `id  description` row per root topic) without the banner
and returns 0 (`Program_Main_WithHelpVerb_PrintsHelpIndex`).

**Validate flag runs the self-validation**: `--validate` prints the validation summary and exits with 0.

**No arguments print the banner and process the current directory**: An empty argument list prints the tool name
and copyright notice and exits with 0.

**A path argument runs the engine**: A valid Markdown file is processed and the exit code stays 0.

#### Boundary conditions

N/A - the program has no numeric or size limits; its argument boundaries are verified in the `Context` unit.

#### Error handling

**Invalid arguments give exit code 1**: `Program.Main` with an unknown option returns 1 and does not throw.

**The argument error is printed without a parameter name**: `Program.Main` with an unknown option writes exactly
`Error: Unsupported argument '--invalid-argument'` to standard error
(`Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName`).

**A file failure is one error line with exit code 1**: A log file whose folder cannot be created, because an existing
file stands in its place, gives one `Error: Failed to open log file` line and exit code 1
(`Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`).

**Expected failure types are classified**: argument, operation, file-system (including `FileNotFoundException` and
`DirectoryNotFoundException`), access, format, data, YAML, and source-document exceptions are expected errors
(`Program_IsExpectedError_ExpectedFailure_ReturnsTrue`); a `NullReferenceException` is not
(`Program_IsExpectedError_UnexpectedFailure_ReturnsFalse`). Only the classification is verified there; the catch,
the message format and the exit code are verified end to end by the two `Program_Main_*` scenarios above.
