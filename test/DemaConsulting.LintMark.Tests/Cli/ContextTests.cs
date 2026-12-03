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

using DemaConsulting.LintMark.Cli;

namespace DemaConsulting.LintMark.Tests;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Null(context.ResultsFile);
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--version"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--help"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--silent"]);

        // Assert: verify expected behavior
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--validate"]);

        // Assert: verify expected behavior
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert: verify expected behavior
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act: execute the operation being tested
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: verify expected behavior
            // Verify log file was written
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_MessageHasNoParameterName()
    {
        // Act: parse an unknown argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));

        // Assert: the message is the intended text only, as Program prints it to the user
        Assert.Equal("Unsupported argument '--unknown'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert: the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --results value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the results file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results", "--validate"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--results requires a results filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --enable value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_EnableFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the rule list belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--enable", "--fix"]));

        // Assert: the usual missing-value error is reported instead of treating '--fix' as a rule id
        Assert.Equal("--enable requires a comma-separated list of rule ids", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act: give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert: the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias flag (legacy alias for --results).
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act: execute the operation using the legacy --result alias
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert: verify --result sets ResultsFile identically to --results
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the depth flag.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--depth", "3"]);

        // Assert: verify expected behavior
        Assert.Equal(3, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-integer value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert - log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file (directory or invalid characters)
        // Use a directory path so it cannot be opened as a file
        var invalidLogPath = Path.GetTempPath(); // temp directory itself, not a file

        // Act & Assert: the failure is wrapped with the path and keeps the original exception
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
        Assert.Contains("Failed to open log file", exception.Message);
        Assert.Contains(invalidLogPath, exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    /// <summary>
    ///     Test that --log creates the folders of the log file when they do not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log path below folders that do not exist
        using var directory = new TemporaryDirectory();
        var logFile = directory.PathOf("missing/dir/run.log");

        // Act: open the log and write to it
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            context.WriteLine("Test message");
        }

        // Assert: the folders and the log file were created
        Assert.Contains("Test message", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that --log reports a wrapped failure when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: an existing file that stands where the folder of the log file must be
        using var directory = new TemporaryDirectory();
        var blockingFile = directory.WriteFile("blocking.txt", "not a folder");

        // Act / Assert: the usual log-open error is reported and keeps the original exception
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create(["--log", Path.Combine(blockingFile, "run.log")]));
        Assert.StartsWith("Failed to open log file", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    /// <summary>
    ///     Test that an existing file named as the log is truncated when the context is created, as in the other tools.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_ExistingFile_TruncatesFile()
    {
        // Arrange: an existing file with content
        using var directory = new TemporaryDirectory();
        var logFile = directory.WriteFile("existing.md", "# Existing\n");

        // Act: create the context, and inspect the file before anything is written
        long lengthAfterCreate;
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            lengthAfterCreate = new FileInfo(logFile).Length;
            context.WriteLine("log line");
        }

        // Assert: the content was replaced when the context was created, and the log holds only the new line
        Assert.Equal(0, lengthAfterCreate);
        Assert.Equal("log line" + Environment.NewLine, File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that Dispose closes the log file, so it can be deleted, and that later writes do not fail.
    /// </summary>
    [Fact]
    public void Context_Dispose_ClosesLogFile()
    {
        // Arrange: a context that has written a line
        using var directory = new TemporaryDirectory();
        var logFile = directory.PathOf("run.log");
        var context = Context.Create(["--silent", "--log", logFile]);
        context.WriteLine("first");

        // Act: dispose, then write again
        context.Dispose();
        context.WriteLine("second");

        // Assert: the content is what was written before disposal, and the closed file can be deleted
        Assert.Equal("first" + Environment.NewLine, File.ReadAllText(logFile));
        File.Delete(logFile);
        Assert.False(File.Exists(logFile));
    }

    /// <summary>
    ///     Test creating a context with positional arguments sets the paths in the order given.
    /// </summary>
    [Fact]
    public void Context_Create_PositionalPaths_SetsPathsInOrder()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["docs/**/*.md", "README.md", "!docs/generated/**"]);

        // Assert: paths are kept in order, including the exclude pattern, and no flag is set
        Assert.Equal(["docs/**/*.md", "README.md", "!docs/generated/**"], context.Paths);
        Assert.False(context.Check);
        Assert.False(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the check flag.
    /// </summary>
    [Fact]
    public void Context_Create_CheckFlag_SetsCheckTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--check"]);

        // Assert: check is set, nothing else changes
        Assert.True(context.Check);
        Assert.Empty(context.Paths);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that paths can be mixed with flags in any order and that option values are not mistaken for paths.
    /// </summary>
    [Fact]
    public void Context_Create_PathsMixedWithFlags_ParsesBoth()
    {
        // Arrange: a log file whose name must not be taken as a path
        var logFile = Path.Combine(Path.GetTempPath(), $"context_paths_{Guid.NewGuid()}.log");
        try
        {
            // Act: execute the operation being tested
            using var context = Context.Create(["a.md", "--silent", "--log", logFile, "--check", "b.md"]);

            // Assert: only the positional arguments are paths
            Assert.Equal(["a.md", "b.md"], context.Paths);
            Assert.True(context.Silent);
            Assert.True(context.Check);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that combining the validate flag with paths is a usage error.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateWithPaths_ThrowsArgumentException()
    {
        // Act & Assert: the combination is rejected with a message naming the flag
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--validate", "docs"]));
        Assert.Contains("--validate", exception.Message);
    }

    /// <summary>
    ///     Test that combining the validate flag with the check flag is a usage error.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateWithCheck_ThrowsArgumentException()
    {
        // Act & Assert: the combination is rejected
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--check", "--validate"]));
        Assert.Contains("--check", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the fix flag.
    /// </summary>
    [Fact]
    public void Context_Create_FixFlag_SetsFix()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--fix"]);

        // Assert: fix is set, nothing else changes
        Assert.True(context.Fix);
        Assert.False(context.Diff);
        Assert.False(context.Check);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the diff flag.
    /// </summary>
    [Fact]
    public void Context_Create_DiffFlag_SetsDiff()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--diff"]);

        // Assert: diff is set, nothing else changes
        Assert.True(context.Diff);
        Assert.False(context.Fix);
        Assert.False(context.Check);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that combining the fix flag with the check flag is a usage error.
    /// </summary>
    [Fact]
    public void Context_Create_FixWithCheck_Throws()
    {
        // Act & Assert: the combination is rejected with the documented message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--fix", "--check"]));
        Assert.Contains("--fix cannot be combined with --check or --diff", exception.Message);
    }

    /// <summary>
    ///     Test that combining the validate flag with a rule override is a usage error.
    /// </summary>
    [Theory]
    [InlineData("--enable")]
    [InlineData("--disable")]
    public void Context_Create_ValidateWithRuleOverride_Throws(string option)
    {
        // Act & Assert: the combination is rejected
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--validate", option, "MD037"]));
        Assert.Contains("--validate cannot be combined with", exception.Message);
    }

    /// <summary>
    ///     Test that the enable and disable options take comma-separated lists of ids and legacy numbers, may be repeated, and are resolved.
    /// </summary>
    [Fact]
    public void Context_Create_EnableAndDisable_AreResolvedToCanonicalIds()
    {
        // Act: name rules by id and by number, in several options
        using var context = Context.Create(["--enable", "descriptive-link-text, MD014", "--disable", "MD037", "--enable", "link-space", "a.md"]);

        // Assert: canonical ids in ordinal order, and the path is still a path
        Assert.Equal(["descriptive-link-text", "dollar-sign-in-shell-code", "link-space"], context.RuleOverrides.Enabled);
        Assert.Equal(["emphasis-space"], context.RuleOverrides.Disabled);
        Assert.Equal(["a.md"], context.Paths);
    }

    /// <summary>
    ///     Test that an invalid rule list is a usage error that names the problem.
    /// </summary>
    [Theory]
    [InlineData("--enable", "no-such-rule", "unknown rule 'no-such-rule'")]
    [InlineData("--disable", "trailing-whitespace", "always applied")]
    [InlineData("--enable", "MD037,,MD039", "empty rule id")]
    [InlineData("--enable", " ", "comma-separated list")]
    public void Context_Create_InvalidRuleList_Throws(string option, string value, string message)
    {
        // Act & Assert: the usage error carries the option and the reason
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([option, value]));
        Assert.Contains(option, exception.Message);
        Assert.Contains(message, exception.Message);
    }

    /// <summary>
    ///     Test that a missing rule list, a rule named by both options and a dropped alias are handled.
    /// </summary>
    [Fact]
    public void Context_Create_RuleListEdgeCases_BehaveAsDocumented()
    {
        // Act & Assert: the value is required, a contradiction is rejected, a dropped alias is accepted and ignored
        Assert.Contains("--enable requires", Assert.Throws<ArgumentException>(() => Context.Create(["--enable"])).Message);
        Assert.Contains("--disable requires", Assert.Throws<ArgumentException>(() => Context.Create(["--disable"])).Message);
        Assert.Contains("both --enable and --disable", Assert.Throws<ArgumentException>(() => Context.Create(["--enable", "MD037", "--disable", "emphasis-space"])).Message);
        using var context = Context.Create(["--disable", "MD033"]);
        Assert.True(context.RuleOverrides.IsEmpty);
    }

    /// <summary>
    ///     Test that the diff flag may be combined with the check flag, since neither writes a file.
    /// </summary>
    [Fact]
    public void Context_Create_DiffWithCheck_Accepted()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--diff", "--check"]);

        // Assert: both are set
        Assert.True(context.Diff);
        Assert.True(context.Check);
        Assert.False(context.Fix);
    }

    /// <summary>
    ///     Test that the config option exposes the file it was given.
    /// </summary>
    [Fact]
    public void Context_Create_ConfigFlag_SetsConfigFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--config", "conf/lint.yaml", "a.md"]);

        // Assert: the value is exposed as written and is not mistaken for a path
        Assert.Equal("conf/lint.yaml", context.ConfigFile);
        Assert.False(context.NoConfig);
        Assert.Equal(["a.md"], context.Paths);
    }

    /// <summary>
    ///     Test that the config option without a value is a usage error.
    /// </summary>
    [Fact]
    public void Context_Create_ConfigFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert: the missing value is reported by name
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--config"]));
        Assert.Contains("--config requires a configuration filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option directly after the config option is rejected instead of being taken as its value.
    /// </summary>
    /// <param name="option">The option that follows.</param>
    [Theory]
    [InlineData("--no-config")]
    [InlineData("--validate")]
    [InlineData("-v")]
    public void Context_Create_ConfigFlag_FollowedByOption_ThrowsArgumentException(string option)
    {
        // Act & Assert: the option is not swallowed as the file name
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--config", option]));
        Assert.Contains("--config requires a configuration filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that repeating the config option keeps the last value.
    /// </summary>
    [Fact]
    public void Context_Create_ConfigFlag_Repeated_LastWins()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--config", "first.yaml", "--config", "second.yaml"]);

        // Assert: the last value is used
        Assert.Equal("second.yaml", context.ConfigFile);
    }

    /// <summary>
    ///     Test that the no-config flag is exposed.
    /// </summary>
    [Fact]
    public void Context_Create_NoConfigFlag_SetsNoConfig()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--no-config"]);

        // Assert: the flag is set and no configuration file is named
        Assert.True(context.NoConfig);
        Assert.Null(context.ConfigFile);
        Assert.Empty(context.Paths);
    }

    /// <summary>
    ///     Test that naming a configuration file and disabling configuration contradict each other.
    /// </summary>
    [Fact]
    public void Context_Create_ConfigWithNoConfig_ThrowsArgumentException()
    {
        // Act & Assert: the contradiction is a usage error naming both options
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--config", "a.yaml", "--no-config"]));
        Assert.Contains("--config", exception.Message);
        Assert.Contains("--no-config", exception.Message);
    }

    /// <summary>
    ///     Test that concurrent error writers produce intact lines in the log file and set the exit code.
    /// </summary>
    [Fact]
    public void Context_WriteError_ConcurrentWriters_AllLinesWrittenIntact()
    {
        // Arrange: a log file and many long lines
        var logFile = Path.Combine(Path.GetTempPath(), $"context_concurrent_err_{Guid.NewGuid()}.log");
        try
        {
            int exitCode;
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: write from many threads at once
                Parallel.For(0, 400, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
                    context.WriteError($"error-{i}-{new string('x', 300)}"));
                exitCode = context.ExitCode;
            }

            // Assert: every line is present exactly once and intact
            var lines = File.ReadAllLines(logFile);
            Assert.Equal(1, exitCode);
            Assert.Equal(400, lines.Length);
            Assert.Equal(
                Enumerable.Range(0, 400).Select(i => $"error-{i}-{new string('x', 300)}").Order(StringComparer.Ordinal).ToList(),
                lines.Order(StringComparer.Ordinal).ToList());
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the short forms of the version and help flags set the same values as the long forms.
    /// </summary>
    [Theory]
    [InlineData("-v", true, false)]
    [InlineData("-?", false, true)]
    [InlineData("-h", false, true)]
    public void Context_Create_ShortFlags_BehaveLikeTheLongFlags(string flag, bool version, bool help)
    {
        // Act: create the context
        using var context = Context.Create([flag]);

        // Assert: the matching value is set
        Assert.Equal(version, context.Version);
        Assert.Equal(help, context.Help);
    }

    /// <summary>
    ///     Test that validation cannot be combined with any option that selects what to lint.
    /// </summary>
    [Theory]
    [InlineData("--fix")]
    [InlineData("--diff")]
    [InlineData("--no-config")]
    [InlineData("--config", "x.yaml")]
    public void Context_Create_ValidateWithLintOption_Throws(params string[] option)
    {
        // Act and Assert: the combination is rejected
        Assert.Throws<ArgumentException>(() => Context.Create(["--validate", .. option]));
    }

    /// <summary>
    ///     Test that a heading depth outside its range, and a blank configuration file name, are rejected.
    /// </summary>
    [Theory]
    [InlineData("--depth", "0")]
    [InlineData("--depth", "7")]
    [InlineData("--config", " ")]
    public void Context_Create_ValueOutOfRange_Throws(string flag, string value)
    {
        // Act and Assert: the value is rejected
        Assert.Throws<ArgumentException>(() => Context.Create([flag, value]));
    }
}


