// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Sdk.Canvas;

/// <summary>
/// Contributes extra <see cref="RenderItem"/>s for one sheet beyond what <see cref="SceneBuilder"/>
/// produces from the document itself (e.g. a plugin drawing DRC markers or custom overlays). M4-T9.
/// </summary>
public interface IRenderItemProvider
{
    IEnumerable<RenderItem> GetItems(Sheet sheet, ProjectDocument document, IPartCatalog catalog);
}
