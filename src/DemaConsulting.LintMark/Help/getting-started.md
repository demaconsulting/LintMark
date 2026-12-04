---
title: Getting started
summary: Install the tool, check a Markdown file, preview the fixes, and apply them.
aliases:
  - start
  - quickstart
  - examples
  - install
tags:
  - tutorial
order: 1
see-also:
  - command-line
  - configuration
  - troubleshooting
examples:
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.LintMark
  - name: ci-steps
    kind: snippet
    language: yaml
    save-as: ci-steps.yaml
    description: GitHub Actions steps that set up .NET and run the tool.
    content: |
      - name: Check out the repository
        uses: actions/checkout@v4
      - name: Set up .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.x
      - name: Restore the local .NET tools
        run: dotnet tool restore
      - name: Check the Markdown files
        run: dotnet {{tool}} --check
  - name: notes
    kind: source
    language: markdown
    save-as: notes.markdown
    description: A Markdown file with a list that needs fixing.
    content: |
      # Notes

      Some text
      * one
      * two
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: check
    kind: command
    language: shell
    description: Report what differs from the canonical form. Exits 1.
    content: '{{tool}} notes.markdown'
    exit: 1
    expect: |
      notes.markdown:4:1: bullet
      notes.markdown:4:1: list-blank-lines
  - name: diff
    kind: command
    language: shell
    description: Preview the fixes as a unified diff. Exits 1.
    content: '{{tool}} --diff notes.markdown'
    exit: 1
    expect: '+- one'
  - name: fix
    kind: command
    language: shell
    description: Rewrite the file. Exits 0 when nothing remains.
    content: '{{tool}} --fix notes.markdown'
  - name: topic
    kind: command
    language: shell
    description: Print a help topic, here the list of options.
    content: '{{tool}} help command-line'
    expect: '--fix'
---
{{tool}} checks Markdown files against a canonical form, reports each place
that differs, and rewrites the files on request.

1. Install it in your repository as a local tool (needs the .NET 10 SDK or
   later). A local tool runs as `dotnet {{tool}}`, as in every command below:

   ```shell
   dotnet new tool-manifest
   dotnet tool install --local DemaConsulting.LintMark
   ```

   Skip `dotnet new tool-manifest` when .config/dotnet-tools.json already
   exists, and commit that file.

2. Check that it runs. This prints the version:

   ```shell
   dotnet {{tool}} --version
   ```

3. Check a file. Save a Markdown file with a list that needs fixing as
   notes.markdown (full file: [[#notes]]), then check it. Each place that
   differs prints as `path:line:col: rule-id message`, and the run exits 1:

   ```shell
   dotnet {{tool}} notes.markdown
   ```

4. Preview the fixes, then apply them. --diff prints what --fix would change
   and writes nothing. --fix rewrites the file, reports what remains, and
   exits 0 when nothing does:

   ```shell
   dotnet {{tool}} --diff notes.markdown
   dotnet {{tool}} --fix notes.markdown
   ```

Without paths, the tool checks every `*.md` file below the current folder; a
file that you name is checked whatever its extension (more in
[[command-line]]). A .lintmark.yaml file changes the settings (more in
[[configuration]]).

The other topics write commands as `{{tool}} ...`, the global form; with a
local tool, start them with `dotnet {{tool}}`. Print any topic with
`{{tool}} help TOPIC`, find one with `{{tool}} help --search WORDS`, and add
--json to get any help answer as JSON.

## CI and global installs

In GitHub Actions, set up .NET 10 with actions/setup-dotnet, then restore the
tools and check every `*.md` file (full steps: [[#ci-steps]]):

```shell
dotnet tool restore
dotnet {{tool}} --check
```

For one machine, install it globally and run it as {{tool}}, without the
`dotnet` prefix:

```shell
dotnet tool install -g DemaConsulting.LintMark
```

This help describes {{tool}} {{version}}.
