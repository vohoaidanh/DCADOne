// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.Tests;

/// <summary>CR-20: with the command input off, a command's question is a dialog, and Place device picks from a list.</summary>
public sealed class CommandQuestionTests
{
    [Fact]
    public void AOneLetterQuestion_HasAButtonPerAnswer_NamedByItsPrompt()
    {
        var question = new CommandQuestionViewModel("WIRE", "Pin X1.1 has a wire. [S]plice / [A]llow / [C]ancel <S>:", "SAC");

        Assert.Equal(["Splice", "Allow", "Cancel"], question.Choices.Select(c => c.Label));
        Assert.False(question.TakesText);
        Assert.True(question.ChooseKey('a'));
        Assert.Equal("A", question.Answer);
    }

    [Fact]
    public void ATypedQuestion_GivesItsText_OrNothingWhenCancelled()
    {
        var question = new CommandQuestionViewModel("GOTOPAGE", "Page:", null);
        var closed = 0;
        question.Closed += (_, _) => closed++;

        question.Text = " 3 ";
        question.AcceptCommand.Execute(null);
        Assert.Equal(("3", 1), (question.Answer, closed));

        var cancelled = new CommandQuestionViewModel("GOTOPAGE", "Page:", null);
        cancelled.CancelCommand.Execute(null);
        Assert.Null(cancelled.Answer);
    }

    [Fact]
    public void TheDevicePicker_ListsDevicesStillToDrawFirst_AndFilters()
    {
        var context = new CommandContext(TestParts.Catalog);
        var (placed, open) = (DeviceId.New(), DeviceId.New());
        var sheet = SheetId.New();
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(new Device { Id = placed, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Front" }),
            new AddDevice(new Device { Id = open, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Rear" }),
            new AddSheet(new Sheet { Id = sheet, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new PlaceSymbol(sheet, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = placed, Position = new Point2(50, 50) }),
        })
        {
            document = command.Apply(document, context).Document!;
        }

        var picker = new DevicePickerViewModel(document, TestParts.Catalog);

        Assert.Equal(["E2", "E1"], picker.Devices.Select(d => d.Tag)); // E1 is drawn already
        Assert.Equal(open, picker.SelectedDevice!.Device); // Enter places the next one to draw

        picker.Filter = "front";
        Assert.Equal(["E1"], picker.Devices.Select(d => d.Tag));
        picker.AcceptCommand.Execute(null);
        Assert.Equal(placed, picker.Result);
    }
}
