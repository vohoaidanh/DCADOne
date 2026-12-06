// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.App.Localization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>S7 DP-G4: undo steps are named in the UI language - every Core command has its words in en and vi, the
/// English words filled with the command's arguments are its own description, and an open project's store uses them.</summary>
public sealed class UndoTextTests
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Vietnamese = new("vi");

    [Fact]
    public void EveryCoreCommand_HasItsWords_InEnglishAndVietnamese()
    {
        var commands = typeof(DocumentCommand).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(DocumentCommand)) && !t.IsAbstract && t != typeof(Transaction) && t.Name != "ValidatedCommand");

        // A command whose words depend on what it does (TurnSymbols, MoveSheetItems...) has keys under its name.
        Assert.All(commands, type => Assert.True(
            Has(type.Name) || Has(type.Name + ".Rotate") || Has(type.Name + ".Distribute") || Has(type.Name + ".symbol"),
            type.Name));

        static bool Has(string key) => UndoText.Has(key, English) && UndoText.Has(key, Vietnamese);
    }

    [Fact]
    public void TheEnglishWords_FilledWithTheArguments_AreTheCommandsOwnDescription()
    {
        var sheet = SheetId.New();
        var symbols = ValueList.From([SymbolInstanceId.New(), SymbolInstanceId.New()]);
        IDocumentCommand[] commands =
        [
            new AddDevice(new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new RenameDeviceTag(DeviceId.New(), "K2"),
            new Dcad.Core.Commands.Project.RenameLocation("A", "B"),
            new TurnSymbols(sheet, symbols, Point2.Origin, Rotation.R90),
            new TurnSymbols(sheet, [symbols[0]], Point2.Origin, Rotation.R0, Mirror: true),
            new MoveSheetItems(sheet, [EntityRef.Of(symbols[0])], new Point2(5, 0)),
            new MoveSheetItems(sheet, [.. symbols.Select(s => EntityRef.Of(s))], new Point2(5, 0)),
            new SetWireRouting(sheet, [], WireRouting.Auto),
            new DeleteSheet(sheet),
        ];

        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = English;
            Assert.All(commands, c => Assert.Equal(c.Description, UndoText.Of(c)));
            CultureInfo.CurrentUICulture = Vietnamese;
            Assert.Equal("Thêm thiết bị K1", UndoText.Of(commands[0]));
            Assert.Equal("Xoay 2 ký hiệu", UndoText.Of(commands[3]));
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Fact]
    public void ATransaction_KeepsTheWordsItsMakerGaveIt() =>
        Assert.Null(UndoText.Of(new Transaction("Đặt K1", [])));
}
