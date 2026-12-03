// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.LintMark.Utilities;

namespace DemaConsulting.LintMark.Tests;

/// <summary>
///     Unit tests for the PathHelpers class.
/// </summary>
public class PathHelpersTests
{
    /// <summary>
    ///     Test that CreateParentDirectory creates every missing folder of an output file path.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder()
    {
        // Arrange: a file path two folder levels below a folder that does not exist
        using var directory = new TemporaryDirectory();
        var filePath = directory.PathOf("missing/sub/output.log");

        // Act: create the folder of the file
        PathHelpers.CreateParentDirectory(filePath);

        // Assert: the folder exists and the file itself was not created
        Assert.True(Directory.Exists(directory.PathOf("missing/sub")));
        Assert.False(File.Exists(filePath));
    }

    /// <summary>
    ///     Test that CreateParentDirectory leaves an existing folder and its files as they are.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents()
    {
        // Arrange: an existing folder that already holds a file
        using var directory = new TemporaryDirectory();
        var existingFile = directory.WriteFile("existing.txt", "keep");

        // Act: ask for the folder of a new file in the same folder
        PathHelpers.CreateParentDirectory(directory.PathOf("output.log"));

        // Assert: the existing file is unchanged
        Assert.Equal("keep", File.ReadAllText(existingFile));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws IOException when a file has the name of the folder.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException()
    {
        // Arrange: an existing file that stands where the folder of the output file must be
        using var directory = new TemporaryDirectory();
        var blockingFile = directory.WriteFile("blocking.txt", "not a folder");

        // Act & Assert: the folder cannot be created
        Assert.ThrowsAny<IOException>(() =>
            PathHelpers.CreateParentDirectory(Path.Combine(blockingFile, "output.log")));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentNullException when filePath is null.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException()
    {
        // Act & Assert: a null filePath throws ArgumentNullException
        Assert.Throws<ArgumentNullException>(() => PathHelpers.CreateParentDirectory(null!));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentException when filePath is empty or blank.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException()
    {
        // Act & Assert: an empty or blank path names no file and is rejected
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory(""));
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory("   "));
    }
}
