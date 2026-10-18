// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine;

namespace Dcad.Sdk.Drc;

/// <summary>Input of a single DrcRunner.Run call: a document snapshot, its derived model and the part catalog.</summary>
public sealed record DrcContext(ProjectDocument Document, DerivedModel Derived, IPartCatalog Catalog);
