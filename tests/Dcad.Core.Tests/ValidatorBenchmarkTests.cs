// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>The cost of the invariant check every command pays, on a vehicle-sized project.</summary>
public sealed class ValidatorBenchmarkTests
{
    private const int Devices = 3000;
    private const int Sheets = 50;

    [Fact]
    public void ASmallCommand_OnAVehicleSizedProject_StaysWithinTheInputBudget()
    {
        var document = VehicleSized();
        Assert.Empty(DocumentValidator.Validate(document, Context.Parts));

        var timer = new Stopwatch();
        var current = document;
        for (var i = 0; i < 100; i++)
        {
            // Warm up: the app runs commands with JIT-optimized code, a cold loop measures tier-0 code (~4x slower).
            var warmUp = new UpdateDevice(current.Devices.Values.First() with { Description = $"w{i}" }).Apply(current, Context);
            Assert.True(warmUp.Succeeded, warmUp.ToString());
            current = warmUp.Document;
        }

        const int commands = 20;
        for (var i = 0; i < commands; i++)
        {
            var device = current.Devices.Values.First();
            timer.Start();
            var result = new UpdateDevice(device with { Description = $"d{i}" }).Apply(current, Context);
            timer.Stop();
            Assert.True(result.Succeeded, result.ToString());
            current = result.Document;
        }

        var perCommand = timer.Elapsed.TotalMilliseconds / commands;
        // Measured 2026-10-31 (Release, warmed up): ~7 ms, nearly all of it the full invariant check (open-questions.md D9).
        Console.WriteLine($"One small command on {Devices} devices / {Devices - 1} wires / {Sheets} sheets: {perCommand:F2} ms");
        Assert.True(perCommand < 200, $"A small command took {perCommand} ms.");
    }

    private static ProjectDocument VehicleSized()
    {
        var ids = Enumerable.Range(0, Devices).Select(_ => DeviceId.New()).ToArray();
        var devices = ids.Select((id, i) => new Device { Id = id, Tag = $"E{i + 1}", Parts = DeviceParts.Only(TestParts.Lamp.Id) });
        var wires = Enumerable.Range(0, Devices - 1).Select(i => new Wire
        {
            Id = WireId.New(),
            Number = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
            A = new PinRef(ids[i], "X1", "2"),
            B = new PinRef(ids[i + 1], "X1", "1"),
            CsaMm2 = 0.5,
            Color = "RD",
        });
        var sheets = Enumerable.Range(0, Sheets).Select(s => NewSheet(s + 1, s + 1) with
        {
            Id = SheetId.New(),
            Symbols = ValueDictionary.FromValues(
                ids.Where((_, i) => i % Sheets == s).Select((id, k) => new SymbolInstance
                {
                    Id = SymbolInstanceId.New(),
                    DeviceId = id,
                    Position = new Point2(20 + (k % 20) * 15, 20 + (k / 20) * 15),
                }),
                y => y.Id),
        });
        var document = Empty() with
        {
            Devices = ValueDictionary.FromValues(devices, d => d.Id),
            Wires = ValueDictionary.FromValues(wires, w => w.Id),
            Sheets = ValueDictionary.FromValues(sheets, s => s.Id),
        };
        return UsedParts.Embed(document, Context.Parts);
    }
}
