// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Variants;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class VariantCommandsTests
{
    [Fact]
    public void Options_AddValidateRemove()
    {
        var doc = Build().Run(new AddOption(new VariantOption("DIESEL", "Diesel engine")));

        doc.Fails(new AddOption(new VariantOption("DIESEL", "again")), "OPTION_ALREADY_EXISTS");
        doc.Fails(new AddOption(new VariantOption("BAD-CODE", "x")), "OPTION_CODE_INVALID");
        doc = doc.Run(new RemoveOption("DIESEL"));
        Assert.False(doc.Options.ContainsKey("DIESEL"));
        doc.Fails(new RemoveOption("DIESEL"), "OPTION_NOT_FOUND");
    }

    [Fact]
    public void RemoveOption_RefusesWhenUsed_AndCleansConfigurations()
    {
        var doc = Build();
        doc.Fails(new RemoveOption("LED"), "OPTION_IN_USE");

        doc = doc.Run(new SetVariantExpr(EntityRef.Of(D(Lamp2)), null)).Run(new RemoveOption("LED"));

        Assert.Empty(doc.Configurations["Premium"].OptionCodes);
    }

    [Fact]
    public void Configurations_ReferenceExistingOptions()
    {
        var doc = Build();

        doc.Fails(new SetConfiguration(new VariantConfiguration("Base") { OptionCodes = ["XENON"] }), "CONFIGURATION_OPTION_MISSING");
        doc = doc.Run(new SetConfiguration(new VariantConfiguration("Base")));
        Assert.Equal(2, doc.Configurations.Count);
        doc = doc.Run(new RemoveConfiguration("Base"));
        Assert.Single(doc.Configurations);
        doc.Fails(new RemoveConfiguration("Base"), "CONFIGURATION_NOT_FOUND");
    }

    [Fact]
    public void SetVariantExpr_OnEveryEntityKind()
    {
        var doc = Build()
            .Run(new SetVariantExpr(EntityRef.Of(D(Lamp1)), " LED "))
            .Run(new SetVariantExpr(EntityRef.Of(W(1)), "!LED"))
            .Run(new SetVariantExpr(EntityRef.Of(H(1)), "LED | !LED"));

        Assert.Equal("LED", doc.Devices[D(Lamp1)].VariantExpr);
        Assert.Equal("!LED", doc.Wires[W(1)].VariantExpr);
        Assert.Equal("LED | !LED", doc.Harnesses[H(1)].VariantExpr);
        doc.Fails(new SetVariantExpr(EntityRef.Of(W(1)), "LED &&"), "VARIANT_INVALID");
        doc.Fails(new SetVariantExpr(EntityRef.Of(H(1)), "XENON"), "VARIANT_UNKNOWN_OPTION");
        doc.Fails(new SetVariantExpr(EntityRef.Of(D(99)), "LED"), "ENTITY_NOT_FOUND");
        doc.Fails(new SetVariantExpr(EntityRef.Of(S(1)), "LED"), "VARIANT_TARGET_UNSUPPORTED");
        doc.Fails(new SetVariantExpr(EntityRef.Of(C(1)), "LED"), "ENTITY_NOT_FOUND");
        doc.Fails(new SetVariantExpr(new EntityRef(EntityKind.Device, D(Lamp1).Value, "pin:X1/1"), "LED"), "VARIANT_TARGET_UNSUPPORTED"); // a part of a device has no expression of its own
        Assert.Equal($"device:{D(1)}", EntityRef.Of(D(1)).ToString());
        Assert.Equal(EntityKind.Network, EntityRef.Of(Net(1)).Kind);
    }
}
