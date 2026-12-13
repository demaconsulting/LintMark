# OTS Software Integration Design

This document provides the integration and usage design for all Off-The-Shelf (OTS) software items used by LintMark.

## Scope

OTS items are third-party tools and libraries consumed by the project. This document covers the integration pattern and
usage design for each item. The internal design of OTS items is out of scope; only how this project integrates and
uses each item is documented. The OTS items fall into two groups:

- **Runtime OTS** libraries that are part of the shipped tool: Markdig, FileSystemGlobbing, YamlDotNet, EditorConfig,
  TestResults, and HelpCards. They are modeled in `docs/sysml2/model/ots.sysml` as parts of the LintMark system and
  are referenced by the local software items that use them. Their pages are in `docs/design/ots/`.
- **OTS tools** used to build, test, lint, and document the tool: BuildMark, CanvasNet, FileAssert, Pandoc,
  ReqStream, ReviewMark, SarifMark, SbomMark, SonarMark, SonarScanner, SysML2Tools, TextLint, VersionMark, WeasyPrint,
  xUnit, and YamlLint. They never ship; they are modeled in `docs/sysml2/model/tools.sysml` as parts of the `Toolchain`
  (rendered as `ToolchainView`), and their pages are in `docs/design/ots/tools/`.

![OTS Tools](ToolchainView.svg)

The lint and fix scripts also run the previous release of LintMark itself from the tool manifest. That is this
repository's own package, not an OTS item, so it is not modeled here.

## OTS Items

The following OTS items have integration design documentation:

Runtime OTS:

- EditorConfig - editor settings (`.editorconfig`) library
- FileSystemGlobbing - glob pattern matching library
- HelpCards - built-in help library
- Markdig - Markdown parsing library
- TestResults - TRX and JUnit result file library
- YamlDotNet - YAML parsing library

OTS tools:

- BuildMark - build-notes documentation tool
- CanvasNet - diagram rendering Pandoc filter and image tool
- FileAssert - document assertion tool
- Pandoc - Markdown-to-HTML conversion tool
- ReqStream - requirements traceability tool
- ReviewMark - file review enforcement tool
- SarifMark - SARIF report conversion tool
- SbomMark - package SBOM generation and checking tool
- SonarMark - SonarCloud quality report tool
- SonarScanner - SonarCloud analysis submission tool
- SysML2Tools - architecture model validation and diagram rendering tool
- TextLint - spell-checking tool
- VersionMark - tool-version documentation tool
- WeasyPrint - HTML-to-PDF conversion tool
- xUnit - unit-testing framework
- YamlLint - YAML lint and auto-fix tool

## Selection Criteria

An OTS item is adopted only when its license is compatible with the MIT license of LintMark and its redistribution
terms allow it to be shipped (runtime libraries) or used in the pipeline (tools). The item must be actively maintained
by a community or vendor with a track record of fixing defects and security issues, and it must do one well-defined job
that the project would otherwise have to build and verify itself. Preference goes to items that supply their own
self-validation evidence (`--validate` results) or whose behavior is straightforward to exercise with focused
integration tests. Runtime libraries are chosen for a small, stable API surface, because each one is part of the
shipped tool.

HelpCards is selected because it serves the built-in `help` command from Markdown cards embedded in the tool assembly,
and ships the test helpers that validate the cards and run their command examples against the built tool. It is the
shared DEMA Consulting implementation, so the help command behaves the same in every tool of the toolchain.

## Version Management Policy

Upgrades are initiated by Dependabot, which proposes NuGet package and GitHub Actions updates every week. The pinned
.NET tools in the local tool manifest (`.config/dotnet-tools.json`) are updated by hand. Every upgrade goes through a
pull request, and the normal CI run (build, tests, OTS self-validation, linting, and document generation) must pass
before it is merged. A major version change, or a release note that mentions a behavior change, triggers a review of
the matching integration design and verification pages. Builds are reproducible because package versions are pinned
in the project files and tool versions are pinned in the tool manifest; the tool versions used by a release are
captured with VersionMark and recorded in the build notes. Version numbers are deliberately not repeated in this
document.

## General Integration Approach

Runtime libraries are consumed directly through their public API by the unit that needs them, and each library is
used by one subsystem or a few units so that an upgrade has a small blast radius. Build and pipeline tools are
consumed as command-line programs, either as pinned .NET tools run through `dotnet`, or as GitHub Actions steps, and
their outputs (reports, documents, TRX files) are the interface. Failures of an OTS item surface as a failed build or
a failed lint step; the tool never continues silently with a missing or broken OTS result.

LintMark itself is not an OTS item of its own pipeline: the Markdown of this repository is checked and formatted with
the tool built from the same source, never with an earlier release. `lint.ps1` and `fix.ps1` build it from the working
tree, and CI checks the repository in the build-docs job with the package built by the same run, after its unit tests
and self-validation have passed. The version used is therefore the version being built, which the build notes record.

## Qualification Strategy

Runtime libraries are qualified by integration tests in the dedicated OTS test project, which exercise every feature
listed in the item's integration design against the packages directly. The exception is HelpCards, which is qualified by
the help tests of the tool itself: they use the real package with the cards that the tool ships, which is the only
configuration in which its features are used. OTS tools are qualified by their own self-validation results, saved as TRX
files and traced to the OTS requirements by ReqStream, and by FileAssert assertions on the documents they produce.
SonarScanner has no self-validation, so FileAssert checks the analysis task file it writes after submitting the
analysis. Before a version upgrade is accepted, the vendor release notes are read, the OTS tests and self-validations
are re-run, and the integration design is updated when a feature it lists has changed.

## References

N/A
