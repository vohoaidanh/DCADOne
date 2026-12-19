// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>All rules of this plugin (docs/15-extensibility.md; registered with Dcad.Sdk.Drc.DrcRunner by the host).</summary>
public static class BasicDrcRules
{
    public static ValueList<IDrcRule> All { get; } = ValueList.From(new IDrcRule[]
    {
        new Conn001UnconnectedPin(),
        new Conn002MultipleWiresOnPin(),
        new Conn003WireMissingPin(),
        new Data001DuplicateTagOrNumber(),
        new Data002DeviceNotOnSheet(),
        new Data003WireColorUnknown(),
        new Data004DeviceLocationUnknown(),
        new Data005PartNewerRevision(),
        new Data006PieceDrawnTwice(),
        new Data007DeviceWithoutLocation(),
        new Data008DeviceWithoutPart(),
        new Data009PartFunctionMissing(),
        new Data010PageFieldMissing(),
        new Elec001CsaBelowRecommended(),
        new Elec002SignalConflict(),
        new Elec003LoadExceedsRating(),
        new Elec004ChannelKindMismatch(),
        new Elec005CsaBelowFuseRating(),
        new Elec006IoSymbolKindMismatch(),
        new Bus001CanTerminationCount(),
        new Bus002CanPairNotTwisted(),
        new Bus003NetworkMemberMissing(),
    });
}
