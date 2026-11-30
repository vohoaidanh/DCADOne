// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Architecture.Tests;

/// <summary>
/// Enforces the dependency table in docs/03-architecture.md section 2 and the package rules in
/// docs/08-tech-stack.md. Reads csproj files directly: the C# compiler drops unused references,
/// so inspecting assemblies would miss violations.
/// </summary>
public sealed partial class DependencyRulesTests
{
    private const string Core = "Dcad.Core";
    private const string Engine = "Dcad.Engine";
    private const string Sdk = "Dcad.Sdk";
    private const string IoProject = "Dcad.IO.Project";
    private const string Canvas = "Dcad.Canvas";
    private const string CanvasAvalonia = "Dcad.Canvas.Avalonia";
    private const string Drawing = "Dcad.Drawing";

    private static readonly string[] Plugins =
    [
        "Dcad.Plugins.DrcBasic", "Dcad.Plugins.Excel", "Dcad.Plugins.Pdf", "Dcad.Plugins.Dxf",
    ];

    /// <summary>Project -> project references it may have.</summary>
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
    {
        [Core] = [],
        [Engine] = [Core],
        [Drawing] = [Core], // ADR 0022: the free drawing kit knows the model's primitives and nothing else
        [IoProject] = [Core],
        [Canvas] = [Core, Engine, Drawing], // ADR 0022: the page's shapes take their grips from the drawing kit
        [Sdk] = [Core, Engine, Canvas],
        [CanvasAvalonia] = [Canvas, Drawing], // ADR 0022: the adapter from the canvas control to the drawing controller
        ["Dcad.Cli"] = [Core, Engine, IoProject, Sdk, Canvas, .. Plugins], // Canvas: the PDF engine (D-101, RP-08); never Avalonia
        ["Dcad.App"] = [Core, Engine, IoProject, Sdk, Canvas, CanvasAvalonia, .. Plugins], // and every Dcad.Modules.* project
        ["Dcad.Plugins.DrcBasic"] = [Core, Engine, Sdk],
        ["Dcad.Plugins.Excel"] = [Core, Engine, Sdk],
        ["Dcad.Plugins.Pdf"] = [Core, Engine, Sdk],
        ["Dcad.Plugins.Dxf"] = [Core, Engine, Sdk],
    };

    /// <summary>Project -> package id prefixes it may reference (anything not listed is a violation).</summary>
    private static readonly Dictionary<string, string[]> AllowedPackagePrefixes = new()
    {
        [Core] = [],
        [Engine] = [],
        [Drawing] = [],
        [IoProject] = [],
        [Canvas] = ["SkiaSharp"],
        [Sdk] = [],
        [CanvasAvalonia] = ["Avalonia"],
        ["Dcad.Cli"] = [],
        ["Dcad.App"] = ["Avalonia", "Dock.", "CommunityToolkit.Mvvm", "ProDataGrid"],
        ["Dcad.Plugins.DrcBasic"] = [],
        ["Dcad.Plugins.Excel"] = ["ClosedXML"],
        ["Dcad.Plugins.Pdf"] = ["PDFsharp", "SkiaSharp"],
        ["Dcad.Plugins.Dxf"] = ["ACadSharp"],
    };

    /// <summary>
    /// Built-in workspace modules (docs/ui/representations.md REP-10, D-36): any project named <c>Dcad.Modules.*</c> is
    /// written against the Sdk contracts like a plugin - it may use Core, Engine, Canvas (and its Avalonia host for its
    /// views) and the Sdk, never <c>Dcad.App</c>.
    /// </summary>
    private const string ModulePrefix = "Dcad.Modules.";

    private static readonly string[] ModuleProjectReferences = [Core, Engine, Canvas, CanvasAvalonia, Sdk, Drawing];

    private static readonly string[] ModulePackagePrefixes = ["Avalonia", "CommunityToolkit.Mvvm", "ProDataGrid"];

    private static bool IsModule(string project) => project.StartsWith(ModulePrefix, StringComparison.Ordinal);

    private static string[]? ProjectRule(string project) =>
        AllowedProjectReferences.TryGetValue(project, out var rule) ? rule : IsModule(project) ? ModuleProjectReferences : null;

    private static string[]? PackageRule(string project) =>
        AllowedPackagePrefixes.TryGetValue(project, out var rule) ? rule : IsModule(project) ? ModulePackagePrefixes : null;

    /// <summary>Packages whose license or direction was rejected (docs/08-tech-stack.md, docs/11-agent-guide.md).</summary>
    private static readonly string[] BannedPackagePrefixes =
    [
        "FluentAssertions", "MediatR", "AutoMapper", "Moq",
        "Avalonia.Controls.TreeDataGrid", "JsonSchema.Net",
    ];

    /// <summary>Package ids approved for Directory.Packages.props. Add here only after checking the license.</summary>
    private static readonly HashSet<string> ApprovedPackages = new(StringComparer.Ordinal)
    {
        "Avalonia", "Avalonia.Desktop", "Avalonia.Skia", "Avalonia.Themes.Fluent", "Avalonia.Headless.XUnit",
        "Dock.Avalonia", "Dock.Model.Avalonia", "Dock.Avalonia.Themes.Fluent",
        "CommunityToolkit.Mvvm",
        "ProDataGrid",
        "xunit.v3.mtp-v2", "coverlet.MTP",
        "NJsonSchema",
        "PdfPig",
        "ClosedXML", // MIT; its own dependencies DocumentFormat.OpenXml, ExcelNumberFormat, RBush (MIT) and SixLabors.Fonts 1.0.0 (Apache-2.0)
        "SkiaSharp",
        "Verify", "Verify.XunitV3",
    };

    [Fact]
    public void EverySourceProject_HasAnArchitectureRule()
    {
        var unknown = RepoLayout.SourceProjects
            .Select(p => p.Name)
            .Where(n => ProjectRule(n) is null || PackageRule(n) is null)
            .ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void RuleTable_DoesNotMentionMissingProjects()
    {
        var existing = RepoLayout.SourceProjects.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var missing = AllowedProjectReferences.Keys.Where(k => !existing.Contains(k)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void ProjectReferences_FollowTheDependencyTable()
    {
        var violations = RepoLayout.SourceProjects
            .Where(p => ProjectRule(p.Name) is not null)
            .SelectMany(p => p.ProjectReferences
                .Where(r => !ProjectRule(p.Name)!.Contains(r) && !(p.Name == "Dcad.App" && IsModule(r)))
                .Select(r => $"{p.Name} -> {r}"))
            .ToList();

        Assert.Empty(violations);
    }

    [Fact]
    public void PackageReferences_FollowThePackageRules()
    {
        var violations = RepoLayout.SourceProjects
            .Where(p => PackageRule(p.Name) is not null)
            .SelectMany(p => p.PackageReferences
                .Where(id => !PackageRule(p.Name)!.Any(prefix => id.StartsWith(prefix, StringComparison.Ordinal)))
                .Select(id => $"{p.Name} -> package {id}"))
            .ToList();

        Assert.Empty(violations);
    }

    [Fact]
    public void NoProject_UsesABannedPackage()
    {
        var banned = RepoLayout.AllProjects
            .SelectMany(p => p.PackageReferences.Select(id => (Project: p.Name, Id: id)))
            .Concat(RepoLayout.PackageVersionIds.Select(id => (Project: "Directory.Packages.props", Id: id)))
            .Where(x => BannedPackagePrefixes.Any(b => x.Id.StartsWith(b, StringComparison.OrdinalIgnoreCase)))
            .Select(x => $"{x.Project}: {x.Id}")
            .ToList();

        Assert.Empty(banned);
    }

    [Fact]
    public void CentralPackageVersions_AreAllApproved()
    {
        var unapproved = RepoLayout.PackageVersionIds.Where(id => !ApprovedPackages.Contains(id)).ToList();

        Assert.Empty(unapproved);
    }

    [Fact]
    public void EveryPackageReference_IsApproved()
    {
        var unapproved = RepoLayout.AllProjects
            .SelectMany(p => p.PackageReferences.Select(id => (Project: p.Name, Id: id)))
            .Where(x => !ApprovedPackages.Contains(x.Id))
            .Select(x => $"{x.Project}: {x.Id}")
            .ToList();

        Assert.Empty(unapproved);
    }

    [Fact]
    public void Projects_DoNotPinOrOverridePackageVersionsLocally()
    {
        var pinned = RepoLayout.AllProjects
            .Where(p => LocalVersionAttribute().IsMatch(File.ReadAllText(p.Path)))
            .Select(p => Path.GetRelativePath(RepoLayout.Root, p.Path))
            .ToList();

        Assert.Empty(pinned);
    }

    /// <summary>
    /// M4-T9: Sdk's built-in canvas tool/render-item contributions must use Dcad.Canvas's public API only,
    /// the same as a plugin would — never a back door via InternalsVisibleTo.
    /// </summary>
    [Fact]
    public void Canvas_GrantsNoInternalsAccessToAnyOtherProject()
    {
        var canvasProject = RepoLayout.SourceProjects.Single(p => p.Name == Canvas);

        Assert.DoesNotContain("InternalsVisibleTo", File.ReadAllText(canvasProject.Path));
    }

    [Fact]
    public void Modules_NeverReferenceTheApp()
    {
        Assert.DoesNotContain("Dcad.App", ModuleProjectReferences);
        Assert.Null(ProjectRule("Dcad.App.Extras"));
        Assert.Equal(ModuleProjectReferences, ProjectRule("Dcad.Modules.Schematic"));
    }

    /// <summary>D-70: a module works with another one only through the Sdk (a command by name, the shared selection),
    /// never by referencing it.</summary>
    [Fact]
    public void Modules_NeverReferenceEachOther()
    {
        var modules = RepoLayout.SourceProjects.Where(p => IsModule(p.Name)).ToList();
        Assert.Contains(modules, p => p.Name == "Dcad.Modules.Library");
        foreach (var module in modules)
        {
            Assert.DoesNotContain(ModuleReference().Matches(File.ReadAllText(module.Path)).Select(m => m.Groups[1].Value), r => r != module.Name);
        }
    }

    /// <summary>D-70: the Library module's <c>Catalog</c> layer is plain C# - no Avalonia, no view model base - so a new
    /// screen can be put on it without touching it.</summary>
    [Theory]
    [InlineData("Catalog")]
    [InlineData("PartEditor/Editing")] // D-76: the part editing, apart from every screen
    public void TheLibraryCatalog_AndThePartEditing_ArePlainCSharp(string layer)
    {
        var folder = Path.Combine([RepoLayout.Root, "src", "Dcad.Modules.Library", .. layer.Split('/')]);
        var files = Directory.GetFiles(folder, "*.cs");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.False(text.Contains("using Avalonia", StringComparison.Ordinal) || text.Contains("CommunityToolkit", StringComparison.Ordinal), file);
        }
    }

    /// <summary>D-75: the shell names a module in its composition root only (<c>Plugins/BundledModules.cs</c>); everything
    /// else reaches the modules through the Sdk, so Properties, New device and the rest stay the modules' own.</summary>
    [Fact]
    public void TheApp_NamesNoModuleOutsideItsCompositionRoot()
    {
        var app = Path.Combine(RepoLayout.Root, "src", "Dcad.App");
        var root = Path.Combine(app, "Plugins", "BundledModules.cs");
        Assert.True(File.Exists(root), root);
        var offenders = Directory.EnumerateFiles(app, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".axaml", StringComparison.Ordinal))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => !string.Equals(Path.GetFullPath(f), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase))
            .Where(f => File.ReadAllText(f).Contains("Dcad.Modules.", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(app, f))
            .ToList();
        Assert.Empty(offenders);
    }

    [GeneratedRegex(@"<ProjectReference[^>]*(Dcad\.Modules\.[A-Za-z.]+)\.csproj")]
    private static partial Regex ModuleReference();

    [GeneratedRegex(@"<PackageReference[^>]*\s(?:Version|VersionOverride)=")]
    private static partial Regex LocalVersionAttribute();
}
