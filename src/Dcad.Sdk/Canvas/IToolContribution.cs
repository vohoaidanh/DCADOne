// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;

namespace Dcad.Sdk.Canvas;

/// <summary>
/// Registers one canvas tool (built-in or from a plugin). Built-in tools are contributed through this
/// same interface, not through private hooks (docs/03-architecture.md section 5; M4-T9).
/// </summary>
public interface IToolContribution
{
    string Id { get; }

    string DisplayName { get; }

    ITool CreateTool();
}
