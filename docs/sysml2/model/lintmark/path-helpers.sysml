package LintMark_PathHelpers {
    private import SoftwareItemMetadata::*;

    part def PathHelpers {
        doc /* Output path helper: creates the missing folders of an output file (the log file and the self-validation results file) before the file is written. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.LintMark/Utilities/PathHelpers.cs");
            testFiles = ("test/DemaConsulting.LintMark.Tests/Utilities/PathHelpersTests.cs");
            designFiles = ("docs/design/lintmark/path-helpers.md");
            verificationFiles = ("docs/verification/lintmark/path-helpers.md");
            requirementFiles = ("docs/reqstream/lintmark/path-helpers.yaml");
        }
    }
}