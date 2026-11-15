// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Dcad.Cli.Tests;

/// <summary>RP-08 <c>dcad-cli</c> on <c>samples/headlamp.dcad</c>: exit codes, the files produced, usage on a wrong option.</summary>
public sealed class CliTests : IDisposable
{
    private static readonly string Root = RootOf();

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("dcad-cli-");

    private static string Headlamp => Path.Combine(Root, "samples", "headlamp.dcad");

    public void Dispose() => _folder.Delete(recursive: true);

    private static string RootOf([CallerFilePath] string file = "")
    {
        var root = new DirectoryInfo(Path.GetDirectoryName(file)!);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        return root!.FullName;
    }

    private static (int Code, string Output, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = CliApp.Run(args, output, error, bundledLibrary: Path.Combine(Root, "library"));
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Drc_Json_SaysTheIssues_AndExitsByWhetherThereAreErrors()
    {
        var (code, output, error) = Run("drc", Headlamp, "--format", "json");

        Assert.Equal(string.Empty, error);
        using var json = JsonDocument.Parse(output);
        var errors = json.RootElement.GetProperty("errors").GetInt32();
        Assert.Equal(errors > 0 ? CliApp.DrcErrors : CliApp.Ok, code);
        Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("issues").ValueKind);

        var text = Run("drc", Headlamp);
        Assert.Equal(code, text.Code);
        Assert.Contains($"{errors} error(s)", text.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ExportPdf_WritesTheFile_ThePagesAsked()
    {
        var pdf = Path.Combine(_folder.FullName, "out.pdf");

        var (code, output, error) = Run("export", "pdf", Headlamp, "-o", pdf, "--bw", "--lang", "en");

        Assert.Equal((CliApp.Ok, string.Empty), (code, error));
        Assert.True(new FileInfo(pdf).Length > 0);
        Assert.Contains("page(s)", output, StringComparison.Ordinal);
        Assert.Equal(CliApp.CannotRun, Run("export", "pdf", Headlamp, "-o", pdf, "--pages", "99").Code);
    }

    [Fact]
    public void ExportTables_Xlsx_OrOneCsvPerReport()
    {
        var xlsx = Path.Combine(_folder.FullName, "tables.xlsx");
        Assert.Equal(CliApp.Ok, Run("export", "tables", Headlamp, "-o", xlsx).Code);
        Assert.True(new FileInfo(xlsx).Length > 0);

        var folder = Path.Combine(_folder.FullName, "csv");
        var (code, output, _) = Run("export", "tables", Headlamp, "-o", folder, "--format", "csv", "--reports", "bom,wires", "--lang", "en");
        Assert.Equal(CliApp.Ok, code);
        var files = Directory.GetFiles(folder);
        Assert.Equal(2, files.Length);
        var bom = Directory.GetFiles(folder, "*-bom.csv").Single();
        Assert.Equal([0xEF, 0xBB, 0xBF], File.ReadAllBytes(bom)[..3]);
        Assert.StartsWith("Item,Qty", File.ReadAllText(bom), StringComparison.Ordinal); // en: ',' and English headers
        Assert.Equal(2, output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Theory]
    [InlineData("drc", "--nope", "x")]
    [InlineData("export", "pdf")]
    [InlineData("frobnicate")]
    [InlineData]
    [InlineData("export", "tables", "p", "-o", "x", "--reports", "parts")]
    public void AWrongCommandOrOption_Exits2_WithTheUsage(params string[] args)
    {
        var (code, _, error) = Run(args);

        Assert.Equal(CliApp.CannotRun, code);
        Assert.Contains("usage: dcad-cli", error, StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingProject_Exits2_AndHelpExits0()
    {
        var (code, _, error) = Run("drc", Path.Combine(_folder.FullName, "none.dcad"));
        Assert.Equal(CliApp.CannotRun, code);
        Assert.Contains("not found", error, StringComparison.Ordinal);

        var help = Run("--help");
        Assert.Equal(CliApp.Ok, help.Code);
        Assert.Contains("export tables", help.Output, StringComparison.Ordinal);
    }
}
