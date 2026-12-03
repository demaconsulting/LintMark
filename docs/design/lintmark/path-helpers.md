## PathHelpers

![LintMark Structure](LintMarkView.svg)

### Purpose

`PathHelpers` prepares the path of an output file before the tool writes it. Its single responsibility is to create
the missing folders of that path, so that `--log` and `--results` can name a file in a folder that does not exist yet,
such as `artifacts/logs/lintmark.log` in a CI job.

### Data Model

N/A - the unit is a static class with no state.

### Key Methods

**CreateParentDirectory(filePath)**: rejects a null, empty, or blank path, takes the folder of the full path, and
creates every missing folder on it with `Directory.CreateDirectory`. An existing folder and its contents are left as
they are, and a path with no folder (a root) needs nothing. The file itself is not created.

### Error Handling

`CreateParentDirectory` throws `ArgumentNullException` for a null path and `ArgumentException` for an empty, blank, or
invalid path. When a folder cannot be created it lets the `IOException` (for example, an existing file has the name of
the folder) or `UnauthorizedAccessException` of the file system pass to the caller. Every caller handles both as
expected errors, so the user sees `Error: ...` and exit code 1: `Context` wraps them into the
`InvalidOperationException` of a log file that cannot be opened, which `Program.Main` prints, and `Validation` reports
them through `WriteError` as `Error: Failed to write results file: ...`.

### Dependencies

None; it uses only the .NET file system API.

### Concurrency

Stateless and safe to call from several threads. It is not protected against another process deleting the folder at
the same time.

### Callers

`Context` (before opening the `--log` file) and `Validation` (before writing the `--results` file).
