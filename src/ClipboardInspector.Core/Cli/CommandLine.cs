using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Reporting;

namespace ClipboardInspector.Core.Cli;

/// <summary>What the application should do.</summary>
public enum RunMode
{
    /// <summary>Start the GUI.</summary>
    Gui,

    /// <summary>Write a report and exit.</summary>
    Report,

    /// <summary>Print usage and exit.</summary>
    Help,

    /// <summary>Print the version and exit.</summary>
    Version,

    /// <summary>The arguments are invalid.</summary>
    Error,
}

/// <summary>Parsed command line.</summary>
public sealed record CommandLineOptions(RunMode Mode, string? ReportPath = null, bool IncludeData = false, string? ErrorMessage = null);

/// <summary>Exit codes of the command line mode.</summary>
public static class ExitCodes
{
    /// <summary>Success.</summary>
    public const int Success = 0;

    /// <summary>Reading the clipboard or writing the report failed.</summary>
    public const int Failure = 1;

    /// <summary>Invalid arguments or unsupported platform.</summary>
    public const int Usage = 2;
}

/// <summary>Parses command line arguments.</summary>
public static class CommandLineParser
{
    /// <summary>Usage text.</summary>
    public const string Usage =
        """
        Usage: ClipboardInspector [options]

          (no options)            Start the GUI.
          --report <path>         Write a JSON report of the current clipboard to <path> and exit.
                                  Use '-' to write to standard output.
          --include-data          Include the data of each format (Base64) in the report.
          --version               Print the version and exit.
          -h, --help              Print this help and exit.

        Exit codes: 0 = success, 1 = failure, 2 = invalid arguments or unsupported platform.
        """;

    /// <summary>Parses <paramref name="args"/>.</summary>
    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? reportPath = null;
        var includeData = false;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-h" or "--help" or "/?":
                    return new CommandLineOptions(RunMode.Help);
                case "--version":
                    return new CommandLineOptions(RunMode.Version);
                case "--include-data":
                    includeData = true;
                    break;
                case "--report":
                    if (i + 1 >= args.Count || (args[i + 1].StartsWith("--", StringComparison.Ordinal) && args[i + 1] != "-"))
                    {
                        return new CommandLineOptions(RunMode.Error, ErrorMessage: "--report requires a path.");
                    }

                    reportPath = args[++i];
                    break;
                default:
                    return new CommandLineOptions(RunMode.Error, ErrorMessage: $"Unknown argument: {args[i]}");
            }
        }

        if (reportPath is not null)
        {
            return new CommandLineOptions(RunMode.Report, reportPath, includeData);
        }

        return includeData
            ? new CommandLineOptions(RunMode.Error, ErrorMessage: "--include-data can only be used with --report.")
            : new CommandLineOptions(RunMode.Gui);
    }
}

/// <summary>Runs the non-GUI modes.</summary>
public static class CliRunner
{
    /// <summary>Runs <paramref name="options"/> and returns the exit code.</summary>
    /// <param name="options">Parsed options (any mode except <see cref="RunMode.Gui"/>).</param>
    /// <param name="reader">Clipboard reader, or <c>null</c> when the platform has no command line reader.</param>
    /// <param name="analyzers">Analyzers used for the report.</param>
    /// <param name="stdout">Standard output.</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task<int> RunAsync(
        CommandLineOptions options,
        IClipboardReader? reader,
        AnalyzerRegistry analyzers,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(analyzers);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        switch (options.Mode)
        {
            case RunMode.Help:
                await stdout.WriteLineAsync(CommandLineParser.Usage).ConfigureAwait(false);
                return ExitCodes.Success;
            case RunMode.Version:
                await stdout.WriteLineAsync($"Clipboard Inspector {ReportBuilder.ToolVersion}").ConfigureAwait(false);
                return ExitCodes.Success;
            case RunMode.Error:
                await stderr.WriteLineAsync(options.ErrorMessage).ConfigureAwait(false);
                await stderr.WriteLineAsync(CommandLineParser.Usage).ConfigureAwait(false);
                return ExitCodes.Usage;
            case RunMode.Report:
                break;
            default:
                throw new ArgumentException("GUI mode is not handled by the CLI runner.", nameof(options));
        }

        if (reader is null)
        {
            await stderr.WriteLineAsync("The command line report is not supported on this platform yet.").ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        try
        {
            var snapshot = await reader.CaptureAsync(CaptureOptions.Default, cancellationToken).ConfigureAwait(false);
            var document = ReportBuilder.Build(snapshot, analyzers, options.IncludeData);
            if (options.ReportPath == "-")
            {
                await stdout.WriteLineAsync(ReportBuilder.ToJson(document)).ConfigureAwait(false);
            }
            else
            {
                var stream = File.Create(options.ReportPath!);
                await using (stream.ConfigureAwait(false))
                {
                    await ReportBuilder.WriteAsync(stream, document, cancellationToken).ConfigureAwait(false);
                }

                await stdout.WriteLineAsync($"Report written: {options.ReportPath} ({document.FormatCount} formats)").ConfigureAwait(false);
            }

            return ExitCodes.Success;
        }
        catch (Exception ex) when (ex is ClipboardAccessException or IOException or UnauthorizedAccessException)
        {
            await stderr.WriteLineAsync($"Error: {ex.Message}").ConfigureAwait(false);
            return ExitCodes.Failure;
        }
    }
}
