// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Canvas.Rendering;
using Dcad.Core.Library;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;

namespace Dcad.App.Tests;

/// <summary>
/// Step P (risk check of docs/ui/parts-work-plan.md §3): every page of both samples is drawn into a text snapshot, so a change
/// of the part, device or symbol model that draws differently is seen. <c>DCAD_UPDATE_GOLDEN=1</c> writes the snapshots again;
/// read the diff before committing it.
/// </summary>
public sealed class SampleSceneSnapshotTests
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, Converters = { new ByRuntimeType<Primitive>(), new ByRuntimeType<RenderItem>() } };

    [Theory]
    [InlineData("headlamp")]
    [InlineData("machine-24v")]
    public void EveryPageOfTheSample_DrawsAsItsSnapshot(string sample)
    {
        var root = FindRepoRoot();
        var library = LibraryStore.Load([Path.Combine(root, "tests", "TestLibrary"), Path.Combine(root, "library")]);
        var catalog = new InMemoryPartCatalog(library.Parts, library.Symbols);
        var document = ProjectStorage.Load(Path.Combine(root, "samples", sample + ".dcad")).Document;

        var text = new StringBuilder();
        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            text.Append("# page ").Append(sheet.Number.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var item in SceneBuilder.Build(sheet, document, catalog).Items)
            {
                text.Append(item.GetType().Name).Append(' ').Append(JsonSerializer.Serialize<RenderItem>(item, Json)).Append('\n');
            }
        }

        var path = Path.Combine(root, "tests", "Dcad.App.Tests", "Snapshots", sample + ".scene.txt");
        if (Environment.GetEnvironmentVariable("DCAD_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text.ToString());
        }

        var expected = File.ReadAllText(path).Split('\n');
        var actual = text.ToString().Split('\n');
        var first = Enumerable.Range(0, Math.Min(expected.Length, actual.Length)).FirstOrDefault(i => expected[i] != actual[i], -1);
        Assert.True(first < 0 && expected.Length == actual.Length,
            first < 0 ? $"{sample}: {actual.Length} lines, expected {expected.Length}" : $"{sample} line {first + 1}:\n- {expected[first]}\n+ {actual[first]}");
    }

    /// <summary>Writes a value of an abstract type with the members of its runtime type (a line's ends, a text's string).</summary>
    private sealed class ByRuntimeType<T> : JsonConverter<T>
        where T : class
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("$type", value.GetType().Name);
            using var members = JsonDocument.Parse(JsonSerializer.Serialize(value, value.GetType(), Plain(options)));
            foreach (var member in members.RootElement.EnumerateObject())
            {
                member.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        private static JsonSerializerOptions Plain(JsonSerializerOptions options)
        {
            var plain = new JsonSerializerOptions(options);
            plain.Converters.Remove(plain.Converters.First(c => c is ByRuntimeType<T>));
            return plain;
        }
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }
}
