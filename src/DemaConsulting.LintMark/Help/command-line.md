---
title: Command-line options
summary: Every option and path form, and the order in which a run handles them.
aliases:
  - options
  - flags
  - usage
  - arguments
  - paths
tags:
  - reference
order: 2
see-also:
  - configuration
  - rules
  - self-validation
examples:
  - name: guide
    kind: source
    language: markdown
    save-as: docs/guide.markdown
    description: A compliant Markdown file.
    content: |
      # Guide

      Clean text.
  - name: api
    kind: source
    language: markdown
    save-as: docs/generated/api.markdown
    description: A generated file with asterisk bullets.
    content: |
      # API

      * item
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: glob
    kind: command
    language: shell
    description: Check the files that a glob finds; generated folders are ignored.
    content: '{{tool}} "docs/**/*.markdown"'
  - name: named
    kind: command
    language: shell
    description: A file named as an argument is always processed. Exits 1.
    content: '{{tool}} docs/generated/api.markdown'
    exit: 1
    expect: 'docs/generated/api.markdown:3:1: bullet'
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
  - name: conflict
    kind: command
    language: shell
    description: Some options cannot be combined. Exits 1.
    content: '{{tool}} --fix --diff'
    exit: 1
    expect: 'Error: --fix cannot be combined with --check or --diff'
---
Usage: `{{tool}} [options] [paths...]`. Options start with `-` and may be
given in any order; every other argument is a path. Common runs:

```shell
{{tool}}
{{tool}} --fix "docs/**/*.md"
{{tool}} --diff README.md
```

## Options

- --check: Report problems and write nothing (the default).
- --fix: Rewrite files into canonical form; report what remains.
- --diff: Report problems and print the diff that --fix would apply.
- --config FILE: Use this file instead of finding .lintmark.yaml.
- --no-config: Ignore .lintmark.yaml and .editorconfig.
- --enable IDS: Force rules on, comma-separated (more in [[rules]]).
- --disable IDS: Force rules off; both options are repeatable.
- -v, --version: Print only the version.
- -?, -h, --help: Print the short usage text (example: [[#usage]]).
- --silent: Hide console output. Problems still set exit code 1.
- --log FILE: Also write the output to a file, replacing it. A missing folder is created.
- --validate: Run the self-tests (more in [[self-validation]]).
- --results FILE: Write the self-test results; --result also works.
- --depth N: First heading level of the self-test report, 1 to 6.

## Paths

A path is a file, a folder (every `*.md` file below it), or a glob such as
`"docs/**/*.md"`; quote globs. A pattern that starts with `!` excludes files,
also files named explicitly. Without paths, the tool checks `**/*.md` below
the current folder.

Files in folders that the `ignore` setting lists, by default `generated` and
`node_modules` among others, are skipped (example: [[#glob]]). A file named
as an argument is always processed, whatever its extension (example:
[[#named]]).

## Order

--version, when all arguments are valid, prints only the version and skips
everything else; with --silent and --log, it writes the version to the log
file only (example: [[#silent-log]]). Without --version, the tool prints a
banner, then handles the first of --help, --validate, or the check of the
selected files.

## Errors

An unknown argument, an option without its value, or a rejected combination
prints `Error: ...` and exits 1 (examples: [[#unknown-option]] and
[[#conflict]]). The rejected combinations:

- --fix with --check or --diff.
- --config with --no-config.
- --validate with paths or with the options that check files.

These errors are found before --silent and --log take effect, so they are
always printed and never logged. Errors found later, such as a results file
that cannot be written, follow --silent and --log, and also exit 1.

## Help

`help` is a command, not an option, and must be the first argument.
--silent and --log do not apply to it, and an unknown topic exits 2. To
check a file named help, write ./help.
