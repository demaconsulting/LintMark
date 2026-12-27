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

using SharpYaml;
using SharpYaml.Events;

namespace DemaConsulting.LintMark.Verify.Options;

/// <summary>
///     Refuses a base configuration file that repeats a key within one mapping.
/// </summary>
/// <remarks>
///     SharpYaml's node tree accepts a repeated key, so the text is first read as parsing events, where each key is
///     seen with its position. A key is the text of a scalar, or of the scalar that an alias of an earlier anchor
///     stands for, so an alias used as a key is checked too. An alias of an anchor that the document did not define
///     earlier is refused. A key that is not a scalar is never compared. Stateless and thread-safe.
/// </remarks>
internal static class BaseFileKeyCheck
{
    /// <summary>
    ///     The nesting limit used while reading the events, the same as the one used to read the node tree.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     Reads the whole text as events and checks the keys of every mapping of the first document.
    /// </summary>
    /// <param name="yaml">The YAML text. Must not be null.</param>
    /// <exception cref="YamlException">
    ///     Thrown at the position of the first repeated key, or of the first alias of an unknown anchor, and for any
    ///     syntax error or nesting beyond the limit.
    /// </exception>
    public static void Check(string yaml)
    {
        using var reader = new StringReader(yaml);
        var parser = Parser.CreateParser(reader, MaxDepth);
        var anchors = new Dictionary<string, string?>(StringComparer.Ordinal);

        // One entry per open collection: the key set of a mapping, or null for a sequence
        var open = new Stack<MappingKeys?>();
        var documents = 0;

        while (parser.MoveNext())
        {
            var current = parser.Current;

            // Only the first document is read by the node tree, so only it is checked
            if (current is DocumentStart && ++documents > 1)
            {
                return;
            }

            // The end of a collection closes its key set
            if (current is MappingEnd or SequenceEnd)
            {
                open.Pop();
                continue;
            }

            // Every other event of interest is a node: an alias, a scalar, or the start of a collection
            if (current is not (NodeEvent or AnchorAlias))
            {
                continue;
            }

            // An alias must name an anchor that the document defined earlier
            string? aliasedText = null;
            if (current is AnchorAlias alias && !anchors.TryGetValue(alias.Value, out aliasedText))
            {
                throw new YamlException(alias.Start, alias.End, $"Found an alias '*{alias.Value}' referencing an unknown anchor.");
            }

            // A node inside a mapping is alternately a key and a value
            if (open.Count > 0 && open.Peek() is { } keys && keys.NextIsKey())
            {
                var keyText = current is Scalar scalarKey ? scalarKey.Value : aliasedText;
                if (keyText is not null && !keys.Add(keyText))
                {
                    throw new YamlException(current.Start, current.End, $"Duplicate key '{keyText}'.");
                }
            }

            // An anchor stands for the text of a scalar, and for no text when it is on a collection
            if (current is NodeEvent { Anchor: { Length: > 0 } anchor })
            {
                anchors[anchor] = (current as Scalar)?.Value;
            }

            // A collection holds the nodes that follow it until its end
            if (current is MappingStart)
            {
                open.Push(new MappingKeys());
            }
            else if (current is SequenceStart)
            {
                open.Push(null);
            }
        }
    }

    /// <summary>
    ///     The keys seen so far in one mapping, and whether the next node of the mapping is a key.
    /// </summary>
    /// <remarks>
    ///     Keys are compared by their text with an ordinal comparison, whether plain or quoted. Not thread-safe; one
    ///     instance serves one mapping of one read.
    /// </remarks>
    private sealed class MappingKeys
    {
        /// <summary>
        ///     The keys seen so far.
        /// </summary>
        private readonly HashSet<string> _keys = new(StringComparer.Ordinal);

        /// <summary>
        ///     Whether the next node of the mapping is a key.
        /// </summary>
        private bool _nextIsKey = true;

        /// <summary>
        ///     Takes the next node of the mapping and tells whether it is a key.
        /// </summary>
        /// <returns><see langword="true"/> when the node is a key; <see langword="false"/> when it is a value.</returns>
        public bool NextIsKey()
        {
            var isKey = _nextIsKey;
            _nextIsKey = !_nextIsKey;
            return isKey;
        }

        /// <summary>
        ///     Records a key.
        /// </summary>
        /// <param name="key">The text of the key.</param>
        /// <returns><see langword="true"/> when the key is new; <see langword="false"/> when the mapping has it already.</returns>
        public bool Add(string key) => _keys.Add(key);
    }
}
