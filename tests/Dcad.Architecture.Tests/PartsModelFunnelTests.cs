// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Architecture.Tests;

/// <summary>
/// ADR 0023 §4, step P1: a device's parts and pins are read only through Core's <c>DeviceParts</c> and <c>DevicePins</c>, so
/// the model under them can change (P5) without touching their readers. The commands, the validator and the file mapping
/// write the fields and may read them.
/// </summary>
public sealed partial class PartsModelFunnelTests
{
    private static readonly string[] Allowed =
    [
        "src/Dcad.Core/Commands/", "src/Dcad.Core/Validation/", "src/Dcad.IO.Project/",
        "src/Dcad.Core/Model/Device.cs", "src/Dcad.Core/Model/DeviceParts.cs", "src/Dcad.Core/Model/DevicePins.cs",
    ];

    /// <summary>Other entities with a part of their own (a topology node, a protection) - not a device's.</summary>
    [GeneratedRegex(@"\b(?:node|protection)\.PartId\b")]
    private static partial Regex OtherOwner();

    [GeneratedRegex(@"\.PartId\b")]
    private static partial Regex DeviceField();

    /// <summary>Where a part's values may be read raw: the funnel, the record, IO, and code P6 / P9 replace.</summary>
    private static readonly string[] ValuesAllowed =
    [
        "src/Dcad.Core/Library/", "src/Dcad.IO.Project/", "src/Dcad.Core/Model/LibraryUpdates.cs",
        "src/Dcad.Modules.Library/PartEditor/", "src/Dcad.Modules.Library/Browser/Details/",
    ];

    /// <summary>A part's values, read on something named after a part (<c>part.Properties</c>, <c>candidate.Part.FreeProperties</c>).</summary>
    [GeneratedRegex(@"\b\w*[pP]art\w*\??\.(?:Properties|FreeProperties)\b")]
    private static partial Regex PartValues();

    /// <summary>Where a part's connection points may be read raw: Core (<c>PartPins</c>, <c>DevicePins</c>), IO, and the part editor P9 replaces.</summary>
    private static readonly string[] PointsAllowed = ["src/Dcad.Core/", "src/Dcad.IO.Project/", "src/Dcad.Modules.Library/PartEditor/"];

    [GeneratedRegex(@"\.ConnectionPoints\b")]
    private static partial Regex PartPoints();

    [Fact]
    public void ADevicesPartsAndPins_AreReadThroughDevicePartsAndDevicePins()
    {
        var found = Lines(path => Allowed.Any(a => path.StartsWith(a, StringComparison.Ordinal)),
            line => DeviceField().IsMatch(OtherOwner().Replace(line, string.Empty)));

        Assert.True(found.Count == 0, "Read a device's parts through DeviceParts and its pins through DevicePins (ADR 0023 §4):\n" + string.Join('\n', found));
    }

    [Fact]
    public void WhereASymbolIsListed_IsDecidedInSymbolGroupsOnly()
    {
        // CR-40: the catalogs hand the layers on (Core, IO, the app's library service); nobody else reads them.
        var found = Lines(path => path.StartsWith("src/Dcad.Core/Library/", StringComparison.Ordinal) || path.StartsWith("src/Dcad.IO.Project/", StringComparison.Ordinal)
            || path.StartsWith("src/Dcad.App/Parts/", StringComparison.Ordinal), line => line.Contains(".SymbolGroupLayers", StringComparison.Ordinal));

        Assert.True(found.Count == 0, "Ask SymbolGroups.Of(catalog) where a symbol is listed (CR-40):\n" + string.Join('\n', found));
    }

    [Fact]
    public void APartsValues_AreReadThroughPartAttributes()
    {
        var found = Lines(path => ValuesAllowed.Any(a => path.StartsWith(a, StringComparison.Ordinal)), line => PartValues().IsMatch(line));

        Assert.True(found.Count == 0, "Read a part's values through PartAttributes (Stored, ValueOf, Keys) (ADR 0023 §4):\n" + string.Join('\n', found));
    }

    [Fact]
    public void APartsConnectionPoints_AreReadThroughPartPins()
    {
        var found = Lines(path => PointsAllowed.Any(a => path.StartsWith(a, StringComparison.Ordinal)), line => PartPoints().IsMatch(line));

        Assert.True(found.Count == 0, "Read a part's pins through PartPins (Fixed, Enumerate, FindPinDef) or a device's through DevicePins (ADR 0023 §4):\n" + string.Join('\n', found));
    }

    /// <summary>
    /// Where a part's stored function list may be read raw: the record and its funnel's home (Core <c>Library</c>: the
    /// validators and <c>PartFunctions</c>), the commands that write it, IO, and the part editor P9 replaces.
    /// </summary>
    private static readonly string[] FunctionsAllowed =
    [
        "src/Dcad.Core/Library/", "src/Dcad.Core/Commands/", "src/Dcad.IO.Project/", "src/Dcad.Modules.Library/PartEditor/",
    ];

    /// <summary>A part's functions, read on something named after a part (<c>part.Functions</c>, <c>d.Part.Functions</c>).</summary>
    [GeneratedRegex(@"\b\w*[pP]art\w*\??\.Functions\b")]
    private static partial Regex PartFunctionList();

    [Fact]
    public void APartsFunctions_AreReadThroughPartFunctions()
    {
        var found = Lines(path => FunctionsAllowed.Any(a => path.StartsWith(a, StringComparison.Ordinal)), line => PartFunctionList().IsMatch(line));

        Assert.True(found.Count == 0, "Read a part's functions through PartFunctions.Of (the one-block rule, ADR 0023 §2, §4):\n" + string.Join('\n', found));
    }

    /// <summary>
    /// Where the values of a device, a device function or a part function may be read raw (ADR 0023 §3, step P6 c4): the
    /// readers <c>DeviceProperties</c> and <c>DeviceIo</c>, the body <c>DeviceParts</c> makes, the function a symbol drawn first
    /// makes, Core's library and commands, the validator, IO, and the part editor P9 replaces.
    /// </summary>
    private static readonly string[] FunctionValuesAllowed =
    [
        "src/Dcad.Core/Library/", "src/Dcad.Core/Commands/", "src/Dcad.Core/Validation/", "src/Dcad.IO.Project/",
        "src/Dcad.Core/Model/DeviceProperties.cs", "src/Dcad.Core/Model/DeviceIo.cs", "src/Dcad.Core/Model/DeviceParts.cs",
        "src/Dcad.Core/Model/SymbolFirst.cs", "src/Dcad.Modules.Library/PartEditor/",
    ];

    /// <summary>Values read on something named after a device, a function or a template (<c>device.Values</c>, <c>partFunction.Values</c>).</summary>
    [GeneratedRegex(@"\b\w*(?:[fF]unction|[dD]evice|[tT]emplate)\??\.Values\b")]
    private static partial Regex FunctionValues();

    [Fact]
    public void TheValuesOfDevicesAndFunctions_AreReadThroughDevicePropertiesAndDeviceIo()
    {
        var found = Lines(path => FunctionValuesAllowed.Any(a => path.StartsWith(a, StringComparison.Ordinal)), line => FunctionValues().IsMatch(line));

        Assert.True(found.Count == 0, "Read a device's or a function's values through DeviceProperties, a channel's through DeviceIo (ADR 0023 §3):\n" + string.Join('\n', found));
    }

    [Fact]
    public void APartsKind_IsAskedOfPartKinds()
    {
        var found = Lines(path => path.StartsWith("src/Dcad.Core/Library/", StringComparison.Ordinal), line => line.Contains("Category.IsDevice", StringComparison.Ordinal));

        Assert.True(found.Count == 0, "Ask PartKinds what a part is (ADR 0023 §4):\n" + string.Join('\n', found));
    }

    private static readonly string[] Roots = ["src", "plugins"];

    private static List<string> Lines(Func<string, bool> skipFile, Func<string, bool> flagged)
    {
        var found = new List<string>();
        // The plugins are read too: a plugin reads the model only as any module does (P5 found DRC rules reading a device's part raw).
        foreach (var file in Roots.SelectMany(root => Directory.EnumerateFiles(Path.Combine(RepoLayout.Root, root), "*.cs", SearchOption.AllDirectories)))
        {
            var path = Path.GetRelativePath(RepoLayout.Root, file).Replace('\\', '/');
            if (path.Contains("/obj/", StringComparison.Ordinal) || path.Contains("/bin/", StringComparison.Ordinal) || skipFile(path))
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimStart();
                if (!line.StartsWith("//", StringComparison.Ordinal) && flagged(line))
                {
                    found.Add($"{path}:{i + 1}: {line}");
                }
            }
        }

        return found;
    }
}
