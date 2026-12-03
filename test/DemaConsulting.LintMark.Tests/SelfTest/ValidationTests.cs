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
using DemaConsulting.LintMark.SelfTest;

namespace DemaConsulting.LintMark.Tests;

/// <summary>
///     Unit tests for the Validation class.
/// </summary>
[Collection("Sequential")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: setup test conditions
        // No setup required — null is the input under test.

        // Act & Assert: invoke Run with null context and verify ArgumentNullException is thrown
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run prints a summary containing total, passed, and failed counts.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PrintsSummary()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation with silent context and log file
                Validation.Run(context);
            }

            // Assert: verify summary lines are written to log file
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Total Tests:", logContent);
            Assert.Contains("Passed:", logContent);
            Assert.Contains("Failed:", logContent);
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
    ///     Test that every row of the validation information table has the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllRowsHaveSameWidth()
    {
        // Arrange: a log file to capture the silent output
        using var directory = new TemporaryDirectory();
        var logFile = directory.PathOf("validation.log");
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act: run validation, which writes the information table
            Validation.Run(context);
        }

        // Assert: the header, separator, and all five value rows have one width
        var rows = File.ReadAllLines(logFile).Where(line => line.StartsWith('|')).Take(7).ToList();
        Assert.Equal(7, rows.Count);
        Assert.StartsWith("| Information", rows[0], StringComparison.Ordinal);
        Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
        Assert.Contains(rows, row => row.StartsWith("| Time Stamp", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that Run writes the results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange: a TRX path below a folder that does not exist
        using var directory = new TemporaryDirectory();
        var trxFile = directory.PathOf("results/nested/validation.trx");
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act: run validation with the results file in the missing folder
        Validation.Run(context);

        // Assert: the folder and the TRX file were created, and no error was reported
        Assert.Contains("<TestRun", File.ReadAllText(trxFile));
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange: an existing file that stands where the folder of the results file must be, and a log
        using var directory = new TemporaryDirectory();
        var blockingFile = directory.WriteFile("blocking.txt", "not a folder");
        var logFile = directory.PathOf("validation.log");
        var trxFile = Path.Combine(blockingFile, "validation.trx");
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
        {
            // Act: run validation with the results file below the blocking file
            Validation.Run(context);

            // Assert: the error sets exit code 1
            Assert.Equal(1, context.ExitCode);
        }

        // Assert: the error is reported in the usual form
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that Run runs every self-test, including the functional tests of linting, fixing, previewing and
    ///     configuration, and that each one passes.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_RunsAndPassesEverySelfTest()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        string[] testNames =
        [
            "LintMark_VersionDisplay",
            "LintMark_HelpDisplay",
            "LintMark_CleanFileNoFindings",
            "LintMark_ViolationsReported",
            "LintMark_FixRewritesToCanonicalForm",
            "LintMark_DiffPreviewsFixes",
            "LintMark_ConfigurationHonored"
        ];
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation with silent context and log file
                Validation.Run(context);
            }

            // Assert: every self-test is reported as passed and the totals agree
            var logContent = File.ReadAllText(logFile);
            foreach (var testName in testNames)
            {
                Assert.Contains($"✓ {testName} - Passed", logContent);
            }

            Assert.Contains($"Total Tests: {testNames.Length}", logContent);
            Assert.Contains($"Passed: {testNames.Length}", logContent);
            Assert.Contains("Failed: 0", logContent);
            Assert.DoesNotContain("✗", logContent);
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
    ///     Test that Run restores the current directory after the functional self-tests switch it.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_RestoresCurrentDirectory()
    {
        // Arrange: remember the current directory
        var originalDirectory = Directory.GetCurrentDirectory();
        using var context = Context.Create(["--silent"]);

        // Act: run validation
        Validation.Run(context);

        // Assert: the current directory is unchanged
        Assert.Equal(originalDirectory, Directory.GetCurrentDirectory());
    }

    /// <summary>
    ///     Test that Run heads the summary at the depth given by the depth option.
    /// </summary>
    [Fact]
    public void Validation_Run_DepthTwo_HeadsTheSummaryAtThatDepth()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile, "--depth", "2"]))
            {
                // Act: run validation with a heading depth of two
                Validation.Run(context);
            }

            // Assert: the heading has two number signs, not one
            var logContent = File.ReadAllText(logFile);
            Assert.Matches(@"(?m)^## DEMA Consulting LintMark\r?$", logContent);
            Assert.DoesNotMatch(@"(?m)^# DEMA Consulting LintMark", logContent);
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
    ///     Test that Run exits with code zero when all self-validation tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_ExitCodeIsZero()
    {
        // Arrange: create silent context for validation run
        using var context = Context.Create(["--silent"]);

        // Act: run validation with silent context
        Validation.Run(context);

        // Assert: verify exit code is zero indicating successful validation
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run writes a valid TRX file when the results path ends with .trx.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange: setup TRX file path for test results output
        var trxFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with TRX results output
            Validation.Run(context);

            // Assert: verify TRX file is created with expected content
            Assert.True(File.Exists(trxFile));
            var content = File.ReadAllText(trxFile);
            Assert.Contains("<TestRun", content);
            Assert.Contains("LintMark_ViolationsReported", content);
        }
        finally
        {
            if (File.Exists(trxFile))
            {
                File.Delete(trxFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes a valid JUnit XML file when the results path ends with .xml.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange: setup XML file path for JUnit results output
        var xmlFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.xml");
        try
        {
            using var context = Context.Create(["--silent", "--results", xmlFile]);

            // Act: run validation with XML results output  
            Validation.Run(context);

            // Assert: verify XML file is created with JUnit format content
            Assert.True(File.Exists(xmlFile));
            var content = File.ReadAllText(xmlFile);
            Assert.Contains("<testsuites", content);
        }
        finally
        {
            if (File.Exists(xmlFile))
            {
                File.Delete(xmlFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run does not write a results file when the extension is unsupported.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile()
    {
        // Arrange: setup unsupported file extension and log file to capture error output
        var jsonFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.json");
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--results", jsonFile, "--log", logFile]))
            {
                // Act: run validation with unsupported results file extension
                Validation.Run(context);

                // Assert context state while still valid: no results file and non-zero exit code
                Assert.False(File.Exists(jsonFile));
                Assert.Equal(1, context.ExitCode);
            }

            // Assert log content after disposal to ensure the log writer has been closed and flushed
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Unsupported results file format", logContent);
        }
        finally
        {
            if (File.Exists(jsonFile))
            {
                File.Delete(jsonFile);
            }

            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }
}

