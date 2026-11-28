// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Quill;
using Infinity.Vector;
using Infinity.Vector.Geometry;

namespace Infinity.PaperUI;

/// <summary>
/// Represents a drawable UI element command.
/// </summary>
internal class ElementRenderCommand
{
    public LayoutEngine.ElementHandle Element { get; set; }
    public Action<Canvas, Rect>? RenderAction { get; set; }
}
