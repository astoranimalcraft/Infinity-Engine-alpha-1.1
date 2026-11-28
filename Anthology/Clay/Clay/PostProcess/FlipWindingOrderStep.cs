// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Clay.Importer;
using Infinity.Clay.Internal.Intermediate;

namespace Infinity.Clay.PostProcess;

/// <summary>
/// Reverses triangle winding order. Lines and points are untouched.
/// </summary>
internal sealed class FlipWindingOrderStep : IPostProcess
{
    public PostProcessFlags Flag => PostProcessFlags.FlipWindingOrder;
    public string Name => "FlipWindingOrder";

    public void Execute(IntermediateScene scene, ImportContext context)
    {
        foreach (var mesh in scene.Meshes)
        {
            foreach (var face in mesh.Faces)
            {
                var indices = mesh.Faces.IndicesOf(face);
                if (indices.Length == 3)
                {
                    (indices[1], indices[2]) = (indices[2], indices[1]);
                }
                else if (indices.Length > 3)
                {
                    indices.Reverse();
                }
            }
        }
        _ = context;
    }
}
