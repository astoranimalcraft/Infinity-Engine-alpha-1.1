// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Marks a scene as a 2D world and applies its gravity and pixel settings to <see cref="Physics2D"/>.
/// The Empty 2D template adds one automatically so the scene has no 3D lighting or floor.
/// </summary>
[ExecuteAlways]
[AddComponentMenu("2D/World/World 2D Settings")]
[ComponentIcon("")]
public sealed class World2DSettings : Component
{
    public Float2 Gravity = new(0f, -9.81f);
    public float PixelsPerUnit = 100f;
    public bool AutoSortSprites = true;

    /// <summary>The neutral grey a 2D view without its own settings clears to.</summary>
    public static readonly Color DefaultBackgroundColor = new(0.22f, 0.23f, 0.25f, 1f);

    /// <summary>The flat background a 2D camera clears to. The default is Unity's neutral grey.</summary>
    public Color BackgroundColor = DefaultBackgroundColor;

    /// <summary>A 2D world has no sky, no sun and no horizon; the camera clears straight to <see cref="BackgroundColor"/>.</summary>
    public bool HideSky = true;

    public static World2DSettings? Active { get; private set; }

    /// <summary>Set while the editor's Scene view is in its front-on 2D mode, with no 2D world required.</summary>
    public static bool EditorView2D { get; set; }

    /// <summary>The settings belonging to <paramref name="scene"/>, when that scene is a 2D world.</summary>
    public static World2DSettings? For(SceneInstance? scene)
    {
        if (Active.IsValid() && Active!.GameObject.IsValid() && ReferenceEquals(Active.GameObject.Scene, scene))
            return Active;

        if (scene.IsNotValid()) return null;
        foreach (GameObject go in scene!.Objects)
        {
            World2DSettings? settings = go.GetComponent<World2DSettings>();
            if (settings.IsValid()) return settings;
        }
        return null;
    }

    /// <summary>True when <paramref name="scene"/> has a 2D world marker.</summary>
    public static bool Is2D(SceneInstance? scene) => For(scene).IsValid();

    public override void OnEnable()
    {
        Active = this;
        Apply();
    }

    public override void Start()
    {
        if (ReferenceEquals(Active, this)) Apply();
    }

    public override void OnDisable()
    {
        if (!ReferenceEquals(Active, this)) return;
        Active = null;
        Physics2D.Gravity = new Float2(0f, -9.81f);
        Physics2D.PixelsPerUnit = 100f;
        Physics2D.AutoSortSprites = true;
    }

    public void Apply()
    {
        Physics2D.Gravity = Gravity;
        Physics2D.PixelsPerUnit = PixelsPerUnit > 0f ? PixelsPerUnit : 100f;
        Physics2D.AutoSortSprites = AutoSortSprites;
    }
}
