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

using DemaConsulting.LintMark.Linting;
using DemaConsulting.LintMark.Utilities;

namespace DemaConsulting.LintMark.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
/// <remarks>
///     <para>
///         Argument properties are immutable after <see cref="Create"/>. Output (<see cref="WriteLine"/>,
///         <see cref="WriteError"/>), the error flag behind <see cref="ExitCode"/> and <see cref="Dispose"/>
///         are guarded by one lock, so a context may be written from several threads without
///         interleaving lines on the console or in the log file. The lock is a defensive measure: the
///         engine itself reports results from a single thread after its workers have finished.
///     </para>
/// </remarks>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     Guards console output, log file output, the error flag and disposal.
    /// </summary>
    private readonly Lock _outputLock = new();

    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     The values of every <c>--enable</c> option, in the order given.
    /// </summary>
    private readonly List<string> _enable = [];

    /// <summary>
    ///     The values of every <c>--disable</c> option, in the order given.
    /// </summary>
    private readonly List<string> _disable = [];

    /// <summary>
    ///     The positional path arguments in the order given.
    /// </summary>
    private readonly List<string> _paths = [];

    /// <summary>
    ///     The log file path given with <c>--log</c>.
    /// </summary>
    private string? _logFile;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the check flag was specified.
    /// </summary>
    /// <remarks>
    ///     Check mode reports problems without writing any file. It is the default behavior, so the
    ///     flag is an explicit statement of the default and never changes processing.
    /// </remarks>
    public bool Check { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the fix flag was specified: files are rewritten into canonical form
    ///     and the problems that remain are reported.
    /// </summary>
    public bool Fix { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the diff flag was specified: a unified diff of what the fix flag
    ///     would change is printed and nothing is written.
    /// </summary>
    public bool Diff { get; private set; }

    /// <summary>
    ///     Gets the positional path arguments (files, directories, globs and <c>!</c> excludes) in the order given.
    /// </summary>
    public IReadOnlyList<string> Paths => _paths;

    /// <summary>
    ///     Gets the path of the configuration file given with <c>--config</c>, as written on the command line,
    ///     or <see langword="null"/> when none was given.
    /// </summary>
    /// <remarks>
    ///     A relative path is relative to the current directory. When present, configuration discovery is not used.
    /// </remarks>
    public string? ConfigFile { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether <c>--no-config</c> was specified: both <c>.lintmark.yaml</c> and
    ///     <c>.editorconfig</c> are ignored and the built-in defaults apply.
    /// </summary>
    public bool NoConfig { get; private set; }

    /// <summary>
    ///     Gets the rules forced on or off with <c>--enable</c> and <c>--disable</c>; they win over the configuration.
    /// </summary>
    public RuleOverrides RuleOverrides { get; private set; } = RuleOverrides.None;

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private set; }

    /// <summary>
    ///     Gets the heading depth for markdown output (default is 1).
    /// </summary>
    public int HeadingDepth { get; private set; } = 1;

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode
    {
        get
        {
            lock (_outputLock)
            {
                return _hasErrors ? 1 : 0;
            }
        }
    }

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when arguments are invalid, including when <c>--validate</c> is combined with paths, <c>--check</c>,
    ///     <c>--fix</c>, <c>--diff</c>, <c>--config</c> or <c>--no-config</c>, when <c>--fix</c> is combined with
    ///     <c>--check</c> or <c>--diff</c>, when <c>--config</c> is combined with <c>--no-config</c>, or when
    ///     <c>--config</c> has no (or a blank) filename, or when <c>--enable</c> or <c>--disable</c> has no list of rule ids, names a rule that
    ///     cannot be switched (unknown, or always applied), has an empty entry, or names the same rule as the other option,
    ///     or when an option that takes a value is followed by nothing or by another option of the tool.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder of the specified log file cannot be created or the log file cannot be opened.
    /// </exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var result = new Context();
        result.ParseArguments(args);

        // Self-validation is a separate mode: lint arguments would be silently ignored, so reject them
        if (result.Validate
            && (result.Check || result.Fix || result.Diff || result._paths.Count > 0 || result.ConfigFile != null || result.NoConfig
                || result._enable.Count > 0 || result._disable.Count > 0))
        {
            throw new ArgumentException(
                "--validate cannot be combined with paths, --check, --fix, --diff, --config, --no-config, --enable, or --disable");
        }

        // Fixing writes files, checking and diffing promise not to
        if (result.Fix && (result.Check || result.Diff))
        {
            throw new ArgumentException("--fix cannot be combined with --check or --diff");
        }

        // A named configuration file and "no configuration" contradict each other
        if (result.ConfigFile != null && result.NoConfig)
        {
            throw new ArgumentException("--config cannot be combined with --no-config");
        }

        result.RuleOverrides = RuleOverrides.Create(result._enable, result._disable);

        // Open log file if specified
        if (result._logFile != null)
        {
            result.OpenLogFile(result._logFile);
        }

        return result;
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The folder of the log file is created when it does not exist.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the file at <paramref name="logFile"/> cannot be
    ///     opened for writing, wrapping any underlying file-system exception (e.g. <see cref="IOException"/>,
    ///     <see cref="UnauthorizedAccessException"/>).
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Create the folder of the log file when it does not exist
            PathHelpers.CreateParentDirectory(logFile);

            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(logFile, append: false) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context.
        // Expected exceptions include IOException, UnauthorizedAccessException, ArgumentException,
        // NotSupportedException, and other file system-related exceptions.
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Every option name the parser accepts; keep in step with <see cref="ParseArgument"/>.
    /// </summary>
    /// <remarks>
    ///     An option that takes a value must not swallow another option of the tool as that value
    ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
    ///     Other values that start with <c>-</c> are still accepted where the option allows them.
    /// </remarks>
    private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
    {
        "-v", "--version",
        "-?", "-h", "--help",
        "--silent",
        "--validate",
        "--check",
        "--fix",
        "--diff",
        "--config",
        "--no-config",
        "--enable",
        "--disable",
        "--log",
        "--results", "--result",
        "--depth"
    };

    /// <summary>
    ///     Parses command-line arguments
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    private void ParseArguments(string[] args)
    {
        int i = 0;
        while (i < args.Length)
        {
            var arg = args[i++];
            i = ParseArgument(arg, args, i);
        }
    }

    /// <summary>
    ///     Parses a single argument
    /// </summary>
    /// <param name="arg">Argument to parse</param>
    /// <param name="args">All arguments</param>
    /// <param name="index">Current index</param>
    /// <returns>Updated index</returns>
    private int ParseArgument(string arg, string[] args, int index)
    {
        switch (arg)
        {
            case "-v":
            case "--version":
                Version = true;
                return index;

            case "-?":
            case "-h":
            case "--help":
                Help = true;
                return index;

            case "--silent":
                Silent = true;
                return index;

            case "--validate":
                Validate = true;
                return index;

            case "--check":
                Check = true;
                return index;

            case "--fix":
                Fix = true;
                return index;

            case "--diff":
                Diff = true;
                return index;

            case "--config":
                ConfigFile = GetRequiredStringArgument(arg, args, index, "a configuration filename argument");
                if (string.IsNullOrWhiteSpace(ConfigFile) || ConfigFile.StartsWith('-'))
                {
                    throw new ArgumentException($"{arg} requires a configuration filename argument");
                }

                return index + 1;

            case "--no-config":
                NoConfig = true;
                return index;

            case "--enable":
                _enable.Add(GetRequiredStringArgument(arg, args, index, "a comma-separated list of rule ids"));
                return index + 1;

            case "--disable":
                _disable.Add(GetRequiredStringArgument(arg, args, index, "a comma-separated list of rule ids"));
                return index + 1;

            case "--log":
                _logFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                return index + 1;

            case "--results":
            case "--result":
                ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                return index + 1;

            case "--depth":
                HeadingDepth = GetRequiredIntArgument(arg, args, index, "a heading depth argument", 1, 6);
                return index + 1;

            default:
                // Anything that does not start with a dash is a path (file, directory, glob or ! exclude);
                // every other dashed token (including a lone dash) is an unsupported option
                if (arg.Length > 0 && arg[0] != '-')
                {
                    _paths.Add(arg);
                    return index;
                }

                // No parameter name: Program prints the message, which must not end in "(Parameter 'args')"
                throw new ArgumentException($"Unsupported argument '{arg}'");
        }
    }

    /// <summary>
    ///     Gets a required string argument value
    /// </summary>
    /// <param name="arg">Argument name</param>
    /// <param name="args">All arguments</param>
    /// <param name="index">Current index</param>
    /// <param name="description">Description of what's required</param>
    /// <returns>Argument value</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the value is missing or is one of the tool's own option names.
    /// </exception>
    private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
    {
        // A missing value, or another option of the tool in its place, is a missing value
        if (index >= args.Length || KnownOptions.Contains(args[index]))
        {
            throw new ArgumentException($"{arg} requires {description}");
        }

        return args[index];
    }

    /// <summary>
    ///     Gets a required integer argument value
    /// </summary>
    /// <param name="arg">Argument name</param>
    /// <param name="args">All arguments</param>
    /// <param name="index">Current index</param>
    /// <param name="description">Description of what's required</param>
    /// <param name="min">Minimum valid value (inclusive)</param>
    /// <param name="max">Maximum valid value (inclusive)</param>
    /// <returns>Argument value as an integer in [min, max]</returns>
    private static int GetRequiredIntArgument(string arg, string[] args, int index, string description, int min = 1, int max = int.MaxValue)
    {
        var value = GetRequiredStringArgument(arg, args, index, description);
        if (!int.TryParse(value, out var result) || result < min || result > max)
        {
            throw new ArgumentException($"{arg} requires an integer between {min} and {max} for {description}");
        }

        return result;
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <remarks>
    ///     Output is written to stdout. When <see cref="Silent"/> is <c>true</c>, stdout output is
    ///     suppressed, but the message is still written to the log when logging is enabled.
    /// </remarks>
    public void WriteLine(string message)
    {
        // Serialize so concurrent callers cannot interleave lines on the console or in the log
        lock (_outputLock)
        {
            // Write to console unless silent mode is enabled
            if (!Silent)
            {
                Console.WriteLine(message);
            }

            // Write to log file if logging is enabled
            _logWriter?.WriteLine(message);
        }
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <remarks>
    ///     <c>_hasErrors</c> is set to <c>true</c> unconditionally, so <see cref="ExitCode"/> will
    ///     return 1 regardless of whether <see cref="Silent"/> suppresses the console output.
    ///     Stderr output is suppressed when <see cref="Silent"/> is <c>true</c>, but the message
    ///     is still written to the log file when one is open.
    /// </remarks>
    public void WriteError(string message)
    {
        // Serialize so concurrent callers cannot interleave lines or tear the console color changes
        lock (_outputLock)
        {
            // Mark that we have encountered errors
            _hasErrors = true;

            // Write to error console unless silent mode is enabled
            if (!Silent)
            {
                var previousColor = Console.ForegroundColor;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.Error.WriteLine(message);
                Console.ForegroundColor = previousColor;
            }

            // Write to log file if logging is enabled
            _logWriter?.WriteLine(message);
        }
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close the log writer if it exists (not while another thread is writing to it)
        lock (_outputLock)
        {
            _logWriter?.Dispose();
            _logWriter = null;
        }
    }
}
