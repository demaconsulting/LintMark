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

using System.Reflection;
using System.Text;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;
using SharpYaml.Schemas;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests of the SharpYaml OTS package: they pin the event-level parsing behavior that
///     LintMark's configuration loader relies on, the bounded node tree that the verification tool reads its base
///     file with, and the places where the library does less than the loader needs or reports differently
///     than the loader reports (zero-based marks, byte order marks, repeated keys, unknown anchors).
/// </summary>
public class SharpYamlTests
{
    /// <summary>
    ///     The nesting limit of the loader, written out so that the tests do not depend on the library default.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     The byte order mark character (code point 65279) as a string.
    /// </summary>
    private static readonly string ByteOrderMark = char.ConvertFromUtf32(65279);

    /// <summary>
    ///     The options of the bounded node tree: the Core schema and the fixed limits.
    /// </summary>
    private static readonly YamlSerializerOptions TreeOptions = new()
    {
        MaxDepth = MaxDepth,
        MaxAliasExpansion = 100_000,
        Schema = YamlSchemaKind.Core,
    };

    /// <summary>
    ///     Reads every event of a YAML text with the nesting limit of the loader.
    /// </summary>
    /// <param name="yaml">The YAML text.</param>
    /// <returns>The events in stream order.</returns>
    private static List<ParsingEvent> ReadEvents(string yaml)
    {
        using var reader = new StringReader(yaml);
        var parser = Parser.CreateParser(reader, MaxDepth);
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Selects the scalar events of a YAML text.
    /// </summary>
    /// <param name="yaml">The YAML text.</param>
    /// <returns>The scalars in stream order.</returns>
    private static List<Scalar> ReadScalars(string yaml) => [.. ReadEvents(yaml).OfType<Scalar>()];

    /// <summary>
    ///     Builds a flow sequence nested to a given depth as the value of a key.
    /// </summary>
    /// <param name="depth">The number of nested sequences.</param>
    /// <returns>The YAML text.</returns>
    private static string NestedFlow(int depth) => "a: " + new string('[', depth) + new string(']', depth) + "\n";

    /// <summary>
    ///     Proves that the assembly is the SharpYaml package. No version is named: the behavior that LintMark relies on
    ///     is proved by the other tests of this class, which fail when a release changes it.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheExpectedPackage()
    {
        // Arrange: the assembly of the library
        var assembly = typeof(YamlSerializer).Assembly;

        // Act: read its name and informational version
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert: the package is SharpYaml and it carries a version
        Assert.Equal("SharpYaml", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Validates that keys and values of a block mapping carry zero-based line and column positions.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_BlockMapping_ReportsKeysAndValuesWithZeroBasedPositions()
    {
        // Arrange: a two-entry block mapping
        const string yaml = "line-length: 100\nwrap: fill\n";

        // Act: read the scalars
        var scalars = ReadScalars(yaml);

        // Assert: key and value starts count from zero and the end follows the last character
        Assert.Equal(["line-length", "100", "wrap", "fill"], scalars.Select(s => s.Value));
        Assert.Equal(
            [(0, 0), (0, 13), (1, 0), (1, 6)],
            scalars.Select(s => (s.Start.Line, s.Start.Column)));
        Assert.Equal((0, 11), (scalars[0].End.Line, scalars[0].End.Column));
    }

    /// <summary>
    ///     Validates that carriage-return line feed input is numbered the same as line feed input.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_CrlfInput_ReportsSameLinesAsLf()
    {
        // Arrange: the same document with both line endings
        const string lf = "a: 1\nb: 2\nc: 3\n";
        var crlf = lf.Replace("\n", "\r\n", StringComparison.Ordinal);

        // Act: read the scalar positions of both
        var lfPositions = ReadScalars(lf).Select(s => (s.Start.Line, s.Start.Column)).ToList();
        var crlfPositions = ReadScalars(crlf).Select(s => (s.Start.Line, s.Start.Column)).ToList();

        // Assert: identical positions
        Assert.Equal(lfPositions, crlfPositions);
    }

    /// <summary>
    ///     Validates that entries of a flow mapping carry positions and that the mapping style is reported.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_FlowMapping_ReportsPositions()
    {
        // Arrange: a flow mapping on one line
        const string yaml = "{a: 1, b: 2}\n";

        // Act: read the events
        var events = ReadEvents(yaml);
        var scalars = events.OfType<Scalar>().ToList();

        // Assert: the mapping is flow style and the scalars are positioned within the line
        Assert.Equal(YamlStyle.Flow, events.OfType<MappingStart>().Single().Style);
        Assert.Equal([1, 4, 7, 10], scalars.Select(s => s.Start.Column));
        Assert.All(scalars, s => Assert.Equal(0, s.Start.Line));
    }

    /// <summary>
    ///     Validates that plain, quoted and block scalars are distinguishable by style.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_ScalarStyles_ReportPlainAndQuoted()
    {
        // Arrange: one value of every style
        const string yaml = "a: plain\nb: \"double\"\nc: 'single'\nd: |\n  literal\ne: >\n  folded\n";

        // Act: read the value scalars (every second scalar)
        var values = ReadScalars(yaml).Where((_, index) => index % 2 == 1).ToList();

        // Assert: the styles are reported
        Assert.Equal(
            [ScalarStyle.Plain, ScalarStyle.DoubleQuoted, ScalarStyle.SingleQuoted, ScalarStyle.Literal, ScalarStyle.Folded],
            values.Select(v => v.Style));
    }

    /// <summary>
    ///     Validates that an empty stream and a comment-only stream contain no document.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("# only a comment\n")]
    public void SharpYaml_Parser_EmptyAndCommentOnlyStreams_ProduceNoDocument(string yaml)
    {
        // Arrange: the stream is supplied by the data

        // Act: read the events
        var events = ReadEvents(yaml);

        // Assert: no document is present
        Assert.DoesNotContain(events, e => e is DocumentStart);
    }

    /// <summary>
    ///     Validates that a key without a value reports an empty plain scalar.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_EmptyValue_IsEmptyPlainScalar()
    {
        // Arrange: a key with no value, and keys with the null spellings
        const string yaml = "a:\nb: ~\nc: null\n";

        // Act: read the value scalars
        var values = ReadScalars(yaml).Where((_, index) => index % 2 == 1).ToList();

        // Assert: all three are plain scalars the caller can classify as null
        Assert.Equal(["", "~", "null"], values.Select(v => v.Value));
        Assert.All(values, v => Assert.Equal(ScalarStyle.Plain, v.Style));
    }

    /// <summary>
    ///     Validates that a document marker alone produces a document holding one empty scalar.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_DocumentMarkerOnly_ProducesEmptyScalarDocument()
    {
        // Arrange: a lone document start marker
        const string yaml = "---\n";

        // Act: read the events
        var events = ReadEvents(yaml);

        // Assert: one document containing one empty plain scalar
        Assert.Single(events.OfType<DocumentStart>());
        var scalar = Assert.Single(events.OfType<Scalar>());
        Assert.Equal(string.Empty, scalar.Value);
        Assert.Equal(ScalarStyle.Plain, scalar.Style);
    }

    /// <summary>
    ///     Validates that anchors, aliases and tags are reported so that a caller can reject them, and that an
    ///     alias is an event of its own that is not a node event.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_AnchorAliasAndTag_AreReported()
    {
        // Arrange: an anchor, an alias and a tag
        const string yaml = "a: &x 1\nb: *x\nc: !!str 2\n";

        // Act: read the events
        var events = ReadEvents(yaml);
        var alias = Assert.Single(events.OfType<AnchorAlias>());

        // Assert: each construct is visible on its event, and the alias is not a node event
        Assert.Equal("x", events.OfType<Scalar>().First(s => s.Value == "1").Anchor);
        Assert.Equal("x", alias.Value);
        Assert.IsNotType<NodeEvent>(alias, exactMatch: false);
        Assert.False(string.IsNullOrEmpty(events.OfType<Scalar>().First(s => s.Value == "2").Tag));
        Assert.True(string.IsNullOrEmpty(events.OfType<Scalar>().First(s => s.Value == "1").Tag));
        Assert.Equal((1, 3), (alias.Start.Line, alias.Start.Column));
    }

    /// <summary>
    ///     Pins that the event parser does not reject an alias of an anchor that was never defined, nor an alias used
    ///     as a mapping key, so the caller must report both.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_UnknownAliasAndAliasKey_AreDeliveredAsEvents()
    {
        // Arrange: an alias of an unknown anchor as a value, and an alias as a key
        const string yaml = "a: *missing\n*missing : 1\n";

        // Act: read the events
        var aliases = ReadEvents(yaml).OfType<AnchorAlias>().ToList();

        // Assert: both aliases arrive, each with its own position
        Assert.Equal(["missing", "missing"], aliases.Select(a => a.Value));
        Assert.Equal([(0, 3), (1, 0)], aliases.Select(a => (a.Start.Line, a.Start.Column)));
    }

    /// <summary>
    ///     Validates that several documents in one stream are reported as several document starts.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_MultipleDocuments_AreReported()
    {
        // Arrange: two documents
        const string yaml = "a: 1\n---\nb: 2\n";

        // Act: read the events
        var documents = ReadEvents(yaml).OfType<DocumentStart>().ToList();

        // Assert: two starts, the second on line index 1 (line 2)
        Assert.Equal(2, documents.Count);
        Assert.Equal(1, documents[1].Start.Line);
    }

    /// <summary>
    ///     Pins that the parser does not reject duplicate keys, so the caller must detect them.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_DuplicateKeys_AreNotRejected()
    {
        // Arrange: the same key twice
        const string yaml = "a: 1\na: 2\n";

        // Act: read the scalars
        var scalars = ReadScalars(yaml);

        // Assert: both occurrences are delivered with their own positions
        Assert.Equal(["a", "1", "a", "2"], scalars.Select(s => s.Value));
        Assert.Equal(1, scalars[2].Start.Line);
    }

    /// <summary>
    ///     Validates that malformed input throws a YAML exception that carries a position and a reason.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_MalformedInput_ThrowsYamlExceptionWithPosition()
    {
        // Arrange: a quoted scalar that is never closed, on the second line
        const string yaml = "a: 1\nb: \"never closed\n";

        // Act: read until the failure
        var exception = Assert.ThrowsAny<YamlException>(() => ReadEvents(yaml));

        // Assert: the position is where the bad scalar starts (zero-based, line index 1, column 3), with a reason
        Assert.Equal((1, 3), (exception.Start.Line, exception.Start.Column));
        Assert.False(string.IsNullOrWhiteSpace(exception.Reason));
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }

    /// <summary>
    ///     Validates that an unclosed flow sequence fails with a YAML exception.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_UnclosedFlowSequence_ThrowsYamlException()
    {
        // Arrange: a flow sequence that is never closed
        const string yaml = "a: [1, 2\nb: c\n";

        // Act: read until the failure
        var exception = Assert.ThrowsAny<YamlException>(() => ReadEvents(yaml));

        // Assert: a position and a reason are reported
        Assert.True(exception.Start.Line >= 0);
        Assert.False(string.IsNullOrWhiteSpace(exception.Reason));
    }

    /// <summary>
    ///     Validates that tab indentation is rejected with a YAML exception.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_TabIndentation_ThrowsYamlException()
    {
        // Arrange: a nested mapping indented with a tab
        const string yaml = "a:\n\tb: 1\n";

        // Act: read until the failure
        var exception = Assert.ThrowsAny<YamlException>(() => ReadEvents(yaml));

        // Assert: a position is reported
        Assert.True(exception.Start.Line >= 0);
    }

    /// <summary>
    ///     Validates that nesting up to the limit is parsed and that nesting beyond it fails with a positioned YAML
    ///     exception, instead of the parser running without bound.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingBeyondTheLimit_ThrowsPositionedYamlException()
    {
        // Arrange: flow sequences nested up to the limit and one level beyond it
        var atLimit = NestedFlow(MaxDepth - 1);
        var beyondLimit = NestedFlow(MaxDepth + 1);

        // Act: read both
        var accepted = ReadEvents(atLimit);
        var exception = Assert.ThrowsAny<YamlException>(() => ReadEvents(beyondLimit));

        // Assert: the nesting within the limit was read completely, and the failure names its position and reason
        Assert.Equal(MaxDepth - 1, accepted.OfType<SequenceStart>().Count());
        Assert.True(exception.Start.Line >= 0);
        Assert.False(string.IsNullOrWhiteSpace(exception.Reason));
    }

    /// <summary>
    ///     Validates that a very deeply nested flow collection fails with a YAML exception without exhausting the
    ///     stack.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_DeeplyNestedFlowInput_FailsWithoutStackExhaustion()
    {
        // Arrange: a flow sequence nested 3000 levels, parsed on a thread with a small stack (256 KiB)
        // so that any recursion in the parser would fail here
        const int depth = 3000;
        var yaml = NestedFlow(depth);
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    _ = ReadEvents(yaml);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            256 * 1024)
        {
            // A parser that never finishes must not keep the test host alive after the join times out
            IsBackground = true
        };

        // Act: run to completion
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "Parsing nested input did not finish in time");

        // Assert: the nesting was refused with a YAML exception
        Assert.IsAssignableFrom<YamlException>(failure);
    }

    /// <summary>
    ///     Validates that a document is read into a bounded node tree whose nesting and alias expansion are limited, so
    ///     that the base file of the verification tool cannot exhaust the stack or the memory.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NodeTree_EnforcesNestingAndAliasLimits()
    {
        // Arrange: a document nested beyond the limit, and one whose aliases fan out to far more nodes than allowed
        var tooDeep = NestedFlow(MaxDepth + 1);
        var bomb = new StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            bomb.Append($"l{level}: &l{level} [{items}]\n");
        }

        // Act: read both, and a small document
        var deep = Assert.ThrowsAny<YamlException>(() => YamlSerializer.Deserialize<YamlElement>(tooDeep, TreeOptions));
        var fanOut = Assert.ThrowsAny<YamlException>(() => YamlSerializer.Deserialize<YamlElement>(bomb.ToString(), TreeOptions));
        var small = YamlSerializer.Deserialize<YamlElement>("a: 1\nb:\n  - x\n", TreeOptions);

        // Assert: both limits are positioned errors, and a small document is a mapping of scalars and a sequence
        Assert.True(deep.Start.Line >= 0);
        Assert.True(fanOut.Start.Line >= 0);
        var mapping = Assert.IsType<YamlMapping>(small);
        Assert.Equal("1", Assert.IsType<YamlValue>(mapping[0].Value).Value);
        Assert.Equal("x", Assert.IsType<YamlValue>(Assert.Single(Assert.IsType<YamlSequence>(mapping[1].Value))).Value);
    }

    /// <summary>
    ///     Validates that a node tree built from a read document and from new scalar nodes is written as a YAML document
    ///     that the event parser reads back with every value as written, which is how the verification tool composes a
    ///     configuration file from its base file and its settings.
    /// </summary>
    [Fact]
    public void SharpYaml_NodeTree_ReadAndExtended_WritesPlainScalarsTheParserReadsBack()
    {
        // Arrange: a read document that holds an integer and a nested mapping, extended with an integer, a boolean and text
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("line-length: 100\nnested:\n  threshold: 50\n", TreeOptions));
        root.Add(new YamlValue("flag", CoreSchema.Instance), new YamlValue(true, CoreSchema.Instance));
        root.Add(new YamlValue("count", CoreSchema.Instance), new YamlValue(90L, CoreSchema.Instance));
        root.Add(new YamlValue("wrap", CoreSchema.Instance), new YamlValue("fill", CoreSchema.Instance));
        var nested = Assert.IsType<YamlMapping>(root["nested"]);
        nested.Remove("threshold");
        nested.Add(new YamlValue("threshold", CoreSchema.Instance), new YamlValue(33L, CoreSchema.Instance));

        // Act: write the tree and read the events back
        var scalars = ReadScalars(root.ToString());

        // Assert: every key and value arrives as written, in the plain style, with no tag
        Assert.Equal(
            ["line-length", "100", "nested", "threshold", "33", "flag", "true", "count", "90", "wrap", "fill"],
            scalars.Select(s => s.Value));
        Assert.All(scalars, s => Assert.Equal(ScalarStyle.Plain, s.Style));
        Assert.All(scalars, s => Assert.True(string.IsNullOrEmpty(s.Tag)));
    }
    /// <summary>
    ///     Pins that a leading byte order mark is removed by the parser and is not part of the first key. The loader
    ///     still removes the mark when it decodes the file, so it does not depend on this.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_LeadingByteOrderMark_IsNotPartOfFirstKey()
    {
        // Arrange: a document whose text starts with the byte order mark character
        var yaml = ByteOrderMark + "line-length: 100\n";

        // Act: read the scalars
        var scalars = ReadScalars(yaml);

        // Assert: the first key is the text without the mark
        Assert.Equal("line-length", scalars[0].Value);
    }

    /// <summary>
    ///     Validates that independent parser instances used from many threads produce identical results.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_IndependentParsers_ParallelParse_IdenticalResults()
    {
        // Arrange: a document and its sequential result
        const string yaml = "line-length: 100\nrules:\n  line-length: false\nignore:\n  - a/**\n  - b/**\n";
        var expected = ReadScalars(yaml).Select(s => $"{s.Value}@{s.Start.Line}:{s.Start.Column}").ToList();

        // Act: parse the same document from many threads
        var results = new List<string>[200];
        Parallel.For(
            0,
            results.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 16 },
            index => results[index] = [.. ReadScalars(yaml).Select(s => $"{s.Value}@{s.Start.Line}:{s.Start.Column}")]);

        // Assert: every result equals the sequential one
        Assert.All(results, r => Assert.Equal(expected, r));
    }
}
