## PathHelpers

### Verification Approach

`PathHelpers` is verified with unit tests in `PathHelpersTests.cs`, which create real folders and files in a
`TemporaryDirectory`; no mocks are used. Its callers are verified with it: the `Context`, `Validation`, and `Program`
tests and the system integration tests write the log and results files into missing folders and into a folder that
cannot be created.

### Test Environment

N/A - standard test environment. Each test uses its own temporary directory, which is removed afterwards.

### Acceptance Criteria

- All unit tests pass with zero failures.
- Every missing folder of an output path is created, and the file itself is not created.
- An existing folder and its files are left unchanged.
- A folder that cannot be created, because an existing file has its name, throws an `IOException`.
- A null path throws `ArgumentNullException`; an empty or blank path throws `ArgumentException`.

### Test Scenarios

#### Normal operation

**Missing folders are created**: A path two levels below a folder that does not exist gets all its folders, and the
file is not created (`PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder`).

**An existing folder is kept**: A file that already exists in the folder keeps its content
(`PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents`).

#### Boundary conditions

**An empty or blank path is refused**: `""` and `"   "` throw `ArgumentException`
(`PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException`).

#### Error handling

**A folder blocked by a file is reported**: When an existing file stands where the folder must be, an `IOException`
is thrown (`PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException`).

**A null path is refused**: `null` throws `ArgumentNullException`
(`PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException`).
