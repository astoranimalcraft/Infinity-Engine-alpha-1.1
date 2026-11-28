// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.IO;
using System.Linq;

using Infinity.Editor.Core;
using Infinity.Editor.GUI.ScriptEditor;
using Infinity.Editor.Theming;
using Infinity.OrigamiUI;
using Infinity.Runtime;

namespace Infinity.Editor.GUI;

/// <summary>Editor-wide maintenance tools collected under the Tools menu.</summary>
public static class ToolsMenu
{
    [MenuItem("Tools/Reload Shader", priority: -100, Icon = EditorIcons.Rotate)]
    private static void ReloadAllShaders()
    {
        ShaderWorkspaces.Invalidate();

        int builtIn = BuiltInAssets.ReloadShaders();
        int project = 0;

        if (EditorAssetBackend.Instance is { } backend)
        {
            foreach (AssetEntry entry in backend.GetAllEntries().ToList())
            {
                string ext = Path.GetExtension(entry.Path);
                if (!ext.Equals(".shader", StringComparison.OrdinalIgnoreCase)
                    && !ext.Equals(".compute", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    backend.Reimport(entry.Guid);
                    project++;
                }
                catch (Exception ex)
                {
                    Runtime.Debug.LogWarning($"[Shaders] Could not reload '{entry.Path}': {ex.Message}");
                }
            }
        }

        Toasts.Success("Shaders reloaded",
            $"{builtIn} built-in sky, material and object shaders and {project} project shaders were parsed again.");
        Runtime.Debug.Log($"[Shaders] Reloaded {builtIn} built-in and {project} project shaders.");
    }
}
