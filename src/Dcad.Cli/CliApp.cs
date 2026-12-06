// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;
using System.Text.Json;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Engine.Reports;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Plugins.DrcBasic;
using Dcad.Plugins.Excel;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Reports;

namespace Dcad.Cli;

/// <summary>
/// RP-08 <c>dcad-cli</c>: DRC and the exports without the UI - the same <see cref="DrcRunner"/>, <see cref="PdfExporter"/>,
/// <see cref="ReportBuilder"/> and renderers the app uses (the rules and formats come from the bundled plugins through
/// the plugin registry, like in the app). Exit codes: 0 done (DRC: no errors), 1 DRC found errors, 2 cannot run.
/// </summary>
public static class CliApp
{
    public const int Ok = 0;

    public const int DrcErrors = 1;

    public const int CannotRun = 2;

    public const string Usage = """
        usage: dcad-cli [--library <folder>]... <command>

          drc <project> [--format text|json]
          export pdf <project> -o <file.pdf> [--pages 1-3,5] [--bw] [--lang vi|en]
          export tables <project> -o <file.xlsx | folder> [--format xlsx|csv] [--lang vi|en] [--reports devices,wires,bom]
          --version | --help

        --library adds a part library folder (the first one wins); the library next to dcad-cli is always used last.
        exit codes: 0 done (drc: no errors), 1 drc found errors, 2 cannot run.
        """;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string Version
    {
        get
        {
            var version = typeof(CliApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
            var plus = version.IndexOf('+', StringComparison.Ordinal);
            return plus > 0 ? version[..plus] : version;
        }
    }

    /// <summary>Runs one command line; never throws (a failure is said on <paramref name="error"/> with exit code 2).</summary>
    /// <param name="bundledLibrary">The library used last; null = the <c>library</c> folder next to the executable.</param>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, string? bundledLibrary = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        try
        {
            var command = Arguments.Parse(args);
            if (command.Help)
            {
                output.WriteLine(Usage);
                return Ok;
            }

            if (command.Version)
            {
                output.WriteLine($"dcad-cli {Version}");
                return Ok;
            }

            var libraries = command.Libraries.Append(bundledLibrary ?? Path.Combine(AppContext.BaseDirectory, "library")).Where(Directory.Exists).ToList();
            return command.Words switch
            {
                ["drc", var project] => Drc(command, project, libraries, output),
                ["export", "pdf", var project] => ExportPdf(command, project, libraries, output),
                ["export", "tables", var project] => ExportTables(command, project, libraries, output),
                [] => throw new UsageException("no command"),
                _ => throw new UsageException($"unknown command '{string.Join(' ', command.Words)}'"),
            };
        }
        catch (UsageException ex)
        {
            error.WriteLine($"dcad-cli: {ex.Message}");
            error.WriteLine(Usage);
            return CannotRun;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
            or FormatException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"dcad-cli: {ex.Message}");
            return CannotRun;
        }
    }

    /// <summary>The bundled plugins, registered as the app registers them: DRC rules and report formats.</summary>
    private static PluginRegistry Plugins() => PluginRegistry.Build([new BasicDrcPlugin(), new ExcelPlugin()]);

    private static (ProjectDocument Document, IPartCatalog Catalog) Load(string project, IReadOnlyList<string> libraries)
    {
        if (!Directory.Exists(project) && !File.Exists(project))
        {
            throw new IOException($"project '{project}' not found");
        }

        var library = LibraryStore.Load(libraries);
        return (ProjectStorage.Load(project).Document, new InMemoryPartCatalog(library.Parts, library.Symbols));
    }

    private static int Drc(Arguments command, string project, IReadOnlyList<string> libraries, TextWriter output)
    {
        command.Only("--format", "--library");
        var format = command.Value("--format") ?? "text";
        if (format is not ("text" or "json"))
        {
            throw new UsageException($"--format must be text or json, not '{format}'");
        }

        var (document, catalog) = Load(project, libraries);
        var issues = DrcRunner.Run(new DrcContext(document, DerivedModel.For(document, catalog), catalog), Plugins().DrcRules)
            .OrderByDescending(i => i.Severity).ThenBy(i => i.RuleId, StringComparer.Ordinal).ToList();
        var errors = issues.Count(i => i.Severity == DrcSeverity.Error);
        var warnings = issues.Count(i => i.Severity == DrcSeverity.Warning);
        if (format == "json")
        {
            var json = new
            {
                project = document.Meta.Name,
                errors,
                warnings,
                issues = issues.Select(i => new { rule = i.RuleId, severity = Name(i.Severity), message = i.Message, subjects = i.Subjects.ToArray() }),
            };
            output.WriteLine(JsonSerializer.Serialize(json, JsonOptions));
        }
        else
        {
            foreach (var issue in issues)
            {
                output.WriteLine($"{Name(issue.Severity),-7} {issue.RuleId,-8} {issue.Message}");
            }

            output.WriteLine($"{document.Meta.Name}: {errors} error(s), {warnings} warning(s), {issues.Count - errors - warnings} info");
        }

        return errors > 0 ? DrcErrors : Ok;
    }

    private static string Name(DrcSeverity severity) => severity switch
    {
        DrcSeverity.Error => "error",
        DrcSeverity.Warning => "warning",
        _ => "info",
    };

    private static int ExportPdf(Arguments command, string project, IReadOnlyList<string> libraries, TextWriter output)
    {
        command.Only("-o", "--pages", "--bw", "--lang", "--library");
        var target = command.Value("-o") ?? throw new UsageException("export pdf needs -o <file.pdf>");
        var language = Language(command);
        var (document, catalog) = Load(project, libraries);
        IReadOnlyList<SheetId> sheets = PageRanges.All(document);
        if (command.Value("--pages") is { } pages)
        {
            var range = PageRanges.Parse(pages, document);
            if (!range.IsValid)
            {
                throw new UsageException(range.MissingPage is { } missing ? $"page {missing} does not exist" : $"bad page range '{range.BadPart ?? pages}'");
            }

            sheets = range.Sheets;
        }

        if (sheets.Count == 0)
        {
            throw new InvalidOperationException("the project has no pages");
        }

        PdfExporter.ExportToFile(target, document, sheets,
            new PdfOptions { Catalog = catalog, BlackAndWhite = command.Flag("--bw"), Language = language }, CancellationToken.None);
        output.WriteLine($"{Path.GetFullPath(target)}: {sheets.Count} page(s)");
        return Ok;
    }

    private static int ExportTables(Arguments command, string project, IReadOnlyList<string> libraries, TextWriter output)
    {
        command.Only("-o", "--format", "--lang", "--reports", "--library");
        var target = command.Value("-o") ?? throw new UsageException("export tables needs -o <file.xlsx | folder>");
        var format = command.Value("--format")
            ?? (Directory.Exists(target) || !Path.HasExtension(target) ? CsvReportRenderer.RendererId : ExcelReportRenderer.RendererId);
        var reportIds = (command.Value("--reports") ?? string.Join(',', ReportIds.All))
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.ToLowerInvariant()).Distinct().ToList();
        if (reportIds.Count == 0 || reportIds.Any(id => !ReportIds.All.Contains(id)))
        {
            throw new UsageException($"--reports takes {string.Join(", ", ReportIds.All)}");
        }

        var (document, catalog) = Load(project, libraries);
        var language = Language(command) ?? document.Settings.Print.Language;
        IReportRenderer renderer = format == CsvReportRenderer.RendererId
            ? new CsvReportRenderer(CsvReportRenderer.SeparatorFor(language))
            : Plugins().ReportRenderers.FirstOrDefault(r => r.Id == format) ?? throw new UsageException($"--format must be xlsx or csv, not '{format}'");

        var reports = reportIds.Select(id => ReportText.Localize(ReportBuilder.Build(id, document, catalog)!, language, catalog)).ToList();
        var files = ReportFiles.FilesFor(renderer, target, document.Meta.Name, reportIds);
        ReportFiles.Write(renderer, reports, files, ReportText.InfoOf(document, DateTimeOffset.Now, language));
        foreach (var file in files)
        {
            output.WriteLine(Path.GetFullPath(file));
        }

        return Ok;
    }

    private static string? Language(Arguments command) =>
        command.Value("--lang") switch
        {
            null => null,
            var code when code is "vi" or "en" => code,
            var other => throw new UsageException($"--lang must be vi or en, not '{other}'"),
        };

    private sealed class UsageException(string message) : Exception(message);

    /// <summary>The command line split into words (the command and its project) and options.</summary>
    private sealed class Arguments
    {
        private static readonly HashSet<string> Flags = new(StringComparer.Ordinal) { "--bw", "--help", "-h", "--version" };

        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
        private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

        public List<string> Words { get; } = [];

        public List<string> Libraries { get; } = [];

        public bool Help => _flags.Contains("--help") || _flags.Contains("-h");

        public bool Version => _flags.Contains("--version");

        public static Arguments Parse(IReadOnlyList<string> args)
        {
            var parsed = new Arguments();
            for (var i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                if (!arg.StartsWith('-') || arg == "-")
                {
                    parsed.Words.Add(arg);
                }
                else if (Flags.Contains(arg))
                {
                    parsed._flags.Add(arg);
                }
                else if (i + 1 < args.Count)
                {
                    var value = args[++i];
                    if (arg == "--library")
                    {
                        parsed.Libraries.Add(value);
                    }

                    parsed._values[arg == "--output" ? "-o" : arg] = value;
                }
                else
                {
                    throw new UsageException($"{arg} needs a value");
                }
            }

            return parsed;
        }

        public string? Value(string name) => _values.GetValueOrDefault(name);

        public bool Flag(string name) => _flags.Contains(name);

        /// <summary>Refuses an option this command does not take.</summary>
        public void Only(params string[] allowed)
        {
            if (_values.Keys.Concat(_flags).FirstOrDefault(o => !allowed.Contains(o)) is { } option)
            {
                throw new UsageException($"unknown option {option}");
            }
        }
    }
}
