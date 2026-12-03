package LintMark_Validation {
    private import SoftwareItemMetadata::*;
    private import LintMark_Context::*;
    private import LintMark_PathHelpers::*;
    private import OtsDependencies::*;

    part def Validation {
        doc /* Orchestrates the self-validation test suite: version and help, plus functional self-tests that check, fix, preview and configure the tool against fixture files in an isolated temporary directory; reports pass/fail results, and writes them to a TRX or JUnit results file when asked. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.LintMark/SelfTest/Validation.cs");
            testFiles = ("test/DemaConsulting.LintMark.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/lintmark/validation.md");
            verificationFiles = ("docs/verification/lintmark/validation.md");
            requirementFiles = ("docs/reqstream/lintmark/validation.yaml");
        }

        // The self-tests write their output through the context and run the tool itself through the program
        // entry point.
        dependency Validation to Context;
        dependency Validation to LintMark_Program::Program;

        // The results file is written with the test results library, after its folder is created.
        dependency Validation to TestResults;
        dependency Validation to PathHelpers;
    }
}
