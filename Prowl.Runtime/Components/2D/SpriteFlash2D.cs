// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using System.Collections.Generic;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Briefly tints a sprite when <see cref="Flash"/> is called, then blends back to the colour it had.
/// It is made for damage flashes, pickups and UI feedback and needs no material change.
/// </summary>
[AddComponentMenu("2D/Rendering/Sprite Flash 2D")]
[ComponentIcon("\uf0e7")]
public sealed class SpriteFlash2D : Component
{
    public SpriteRenderer? Renderer;
    public Color FlashColor = new(1f, 0.25f, 0.2f, 1f);
    public float Duration = 0.12f;
    public bool FlashOnStart;

    private Color _base;
    private bool _captured;
    private float _remaining;
    private float _total;

    public bool IsFlashing => _remaining > 0f;

    public override void Start()
    {
        EnsureRenderer();
        if (FlashOnStart) Flash();
    }

    public override void Update()
    {
        if (!_captured) Capture();
        if (_remaining <= 0f || Renderer.IsNotValid()) return;

        _remaining -= Time.DeltaTime;
        float t = _total > 0f ? Math.Clamp(_remaining / _total, 0f, 1f) : 0f;
        Renderer!.Color = Lerp(_base, FlashColor, t);
        if (_remaining <= 0f) Renderer.Color = _base;
    }

    /// <summary>Starts a flash with the component's colour and duration.</summary>
    public void Flash() => Flash(FlashColor, Duration);

    /// <summary>Starts a flash with an explicit colour and duration.</summary>
    public void Flash(Color color, float duration)
    {
        EnsureRenderer();
        if (!_captured) Capture();

        FlashColor = color;
        Duration = MathF.Max(0f, duration);
        _total = MathF.Max(0.0001f, Duration);
        _remaining = _total;
        if (Renderer.IsValid()) Renderer!.Color = color;
    }

    /// <summary>Stops the flash and restores the original colour.</summary>
    public void Cancel()
    {
        _remaining = 0f;
        if (_captured && Renderer.IsValid()) Renderer!.Color = _base;
    }

    private void EnsureRenderer()
    {
        if (Renderer.IsNotValid()) Renderer = GetComponent<SpriteRenderer>();
    }

    private void Capture()
    {
        if (Renderer.IsNotValid()) return;
        _base = Renderer!.Color;
        _captured = true;
    }

    private static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color(
            a.R + (b.R - a.R) * t,
            a.G + (b.G - a.G) * t,
            a.B + (b.B - a.B) * t,
            a.A + (b.A - a.A) * t);
    }
}
