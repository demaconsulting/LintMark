package OtsTools {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) tools that build, test, lint, and document LintMark; none of them ships. */

    part def Toolchain {
        doc /* The build, test, lint, documentation, and compliance tools of the repository. */

        part buildMark : BuildMark;
        part canvasNet : CanvasNet;
        part fileAssert : FileAssert;
        part pandoc : Pandoc;
        part reqStream : ReqStream;
        part reviewMark : ReviewMark;
        part sarifMark : SarifMark;
        part sbomMark : SbomMark;
        part sonarMark : SonarMark;
        part sonarScanner : SonarScanner;
        part sysml2Tools : SysML2Tools;
        part textLint : TextLint;
        part versionMark : VersionMark;
        part weasyPrint : WeasyPrint;
        part xunit : XUnit;
        part yamlLint : YamlLint;
    }

    part def BuildMark {
        doc /* BuildMark build-notes tool (OTS): generates the build notes document from the repository history. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/buildmark.md");
            verificationFiles = ("docs/verification/ots/tools/buildmark.md");
            requirementFiles = ("docs/reqstream/ots/tools/buildmark.yaml");
        }
    }

    part def FileAssert {
        doc /* FileAssert document assertion tool (OTS): checks that the generated documents and diagrams exist and have the expected content. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/fileassert.md");
            verificationFiles = ("docs/verification/ots/tools/fileassert.md");
            requirementFiles = ("docs/reqstream/ots/tools/fileassert.yaml");
        }
    }

    part def Pandoc {
        doc /* Pandoc document converter (OTS): converts the Markdown documents to HTML. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/pandoc.md");
            verificationFiles = ("docs/verification/ots/tools/pandoc.md");
            requirementFiles = ("docs/reqstream/ots/tools/pandoc.yaml");
        }
    }

    part def ReqStream {
        doc /* ReqStream requirements traceability tool (OTS): checks that every requirement is satisfied by passing tests and produces the requirements and trace matrix documents. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/reqstream.md");
            verificationFiles = ("docs/verification/ots/tools/reqstream.md");
            requirementFiles = ("docs/reqstream/ots/tools/reqstream.yaml");
        }
    }

    part def ReviewMark {
        doc /* ReviewMark file review enforcement tool (OTS): checks that every file that needs review is covered by a current review and produces the review plan and report. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/reviewmark.md");
            verificationFiles = ("docs/verification/ots/tools/reviewmark.md");
            requirementFiles = ("docs/reqstream/ots/tools/reviewmark.yaml");
        }
    }

    part def SarifMark {
        doc /* SarifMark SARIF conversion tool (OTS): converts the code scanning results to a readable report. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/sarifmark.md");
            verificationFiles = ("docs/verification/ots/tools/sarifmark.md");
            requirementFiles = ("docs/reqstream/ots/tools/sarifmark.yaml");
        }
    }

    part def SbomMark {
        doc /* SbomMark package SBOM tool (OTS): embeds CycloneDX and SPDX SBOMs in the tool package and verifies and checks them. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/sbommark.md");
            verificationFiles = ("docs/verification/ots/tools/sbommark.md");
            requirementFiles = ("docs/reqstream/ots/tools/sbommark.yaml");
        }
    }

    part def SonarMark {
        doc /* SonarMark quality report tool (OTS): produces the SonarCloud quality report document. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/sonarmark.md");
            verificationFiles = ("docs/verification/ots/tools/sonarmark.md");
            requirementFiles = ("docs/reqstream/ots/tools/sonarmark.yaml");
        }
    }

    part def SysML2Tools {
        doc /* SysML2Tools architecture model tool (OTS): lints the SysML2 model, answers queries about it, and renders the design diagrams. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/sysml2tools.md");
            verificationFiles = ("docs/verification/ots/tools/sysml2tools.md");
            requirementFiles = ("docs/reqstream/ots/tools/sysml2tools.yaml");
        }
    }

    part def VersionMark {
        doc /* VersionMark tool-version documentation tool (OTS): records the versions of the tools used by the pipeline. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/versionmark.md");
            verificationFiles = ("docs/verification/ots/tools/versionmark.md");
            requirementFiles = ("docs/reqstream/ots/tools/versionmark.yaml");
        }
    }

    part def WeasyPrint {
        doc /* WeasyPrint HTML-to-PDF converter (OTS): produces the PDF documents from the generated HTML. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/weasyprint.md");
            verificationFiles = ("docs/verification/ots/tools/weasyprint.md");
            requirementFiles = ("docs/reqstream/ots/tools/weasyprint.yaml");
        }
    }

    part def XUnit {
        doc /* xUnit unit-testing framework (OTS): discovers and runs the automated tests and reports their results. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/xunit.md");
            verificationFiles = ("docs/verification/ots/tools/xunit.md");
            requirementFiles = ("docs/reqstream/ots/tools/xunit.yaml");
        }
    }

    part def CanvasNet {
        doc /* CanvasNet diagram and image tool (OTS): renders the diagram blocks of the documents through its Pandoc filter and draws the README hero image. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/canvasnet.md");
            verificationFiles = ("docs/verification/ots/tools/canvasnet.md");
            requirementFiles = ("docs/reqstream/ots/tools/canvasnet.yaml");
        }
    }

    part def SonarScanner {
        doc /* SonarScanner for .NET (OTS): submits the static analysis and coverage of the build to SonarCloud. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/sonarscanner.md");
            verificationFiles = ("docs/verification/ots/tools/sonarscanner.md");
            requirementFiles = ("docs/reqstream/ots/tools/sonarscanner.yaml");
        }
    }

    part def TextLint {
        doc /* TextLint spell-checking tool (OTS): spell-checks the documentation, configuration, and source files. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/textlint.md");
            verificationFiles = ("docs/verification/ots/tools/textlint.md");
            requirementFiles = ("docs/reqstream/ots/tools/textlint.yaml");
        }
    }

    part def YamlLint {
        doc /* YamlLint YAML lint and auto-fix tool (OTS): lints the YAML files of the repository and repairs fixable problems in place. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/tools/yamllint.md");
            verificationFiles = ("docs/verification/ots/tools/yamllint.md");
            requirementFiles = ("docs/reqstream/ots/tools/yamllint.yaml");
        }
    }}
