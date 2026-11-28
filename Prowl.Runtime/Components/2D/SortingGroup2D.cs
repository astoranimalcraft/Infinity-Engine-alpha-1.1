// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using System.Collections.Generic;
using System.Linq;

namespace Infinity.Runtime;

/// <summary>
/// Gives every <see cref="SpriteRenderer"/> below this object a sorting order in one block.
/// Child sprites keep their relative order and the group can move in front of or behind other groups.
/// </summary>
[ExecuteAlways]
[AddComponentMenu("2D/Rendering/Sorting Group 2D")]
[ComponentIcon("\uf0c5")]
public sealed class SortingGroup2D : Component
{
    public int SortingOrder;
    public int Stride = 1;
    public bool IncludeInactive;
    public bool ApplyOnStart = true;

    private readonly Dictionary<SpriteRenderer, int> _original = [];
    private bool _applied;

    public override void OnEnable()
    {
        if (ApplyOnStart) Apply();
    }

    public override void Start()
    {
        if (ApplyOnStart) Apply();
    }

    public override void OnDisable() => Restore();

    /// <summary>Sorts the child renderers now, remembering their original orders for <see cref="Restore"/>.</summary>
    public void Apply()
    {
        SpriteRenderer[] renderers = [.. GameObject.GetComponentsInChildren<SpriteRenderer>(includeSelf: true, includeInactive: IncludeInactive)
            .OrderBy(r => r.GameObject.Name, System.StringComparer.OrdinalIgnoreCase)];
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];
            if (!_original.ContainsKey(renderer)) _original[renderer] = renderer.SortingOrder;
            renderer.SortingOrder = SortingOrder + i * Stride;
        }
        _applied = true;
    }

    /// <summary>Puts every child renderer's original sorting order back.</summary>
    public void Restore()
    {
        if (!_applied) return;
        foreach ((SpriteRenderer renderer, int order) in _original)
            if (renderer.IsValid()) renderer.SortingOrder = order;
        _original.Clear();
        _applied = false;
    }
}
