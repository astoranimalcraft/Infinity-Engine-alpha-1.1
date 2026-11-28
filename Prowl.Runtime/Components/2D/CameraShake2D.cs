// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

namespace Infinity.Runtime;

/// <summary>
/// A tiny gameplay wrapper around <see cref="Camera2D.Shake"/>, for impacts and explosions.
/// It works with the camera on this object or an assigned controller.
/// </summary>
[AddComponentMenu("2D/Camera/Camera Shake 2D")]
[ComponentIcon("\uf0b0")]
public sealed class CameraShake2D : Component
{
    public Camera2D? Controller;
    public float Intensity = 0.25f;
    public float Duration = 0.18f;
    public bool ShakeOnStart;

    public override void Start()
    {
        if (Controller.IsNotValid()) Controller = GetComponent<Camera2D>();
        if (ShakeOnStart) Shake();
    }

    /// <summary>Shakes with the component's intensity and duration.</summary>
    public void Shake() => Shake(Intensity, Duration);

    /// <summary>Shakes with an explicit intensity and duration.</summary>
    public void Shake(float intensity, float duration)
    {
        if (Controller.IsNotValid()) Controller = GetComponent<Camera2D>();
        if (Controller.IsValid())
            Controller!.Shake(MathF.Max(0f, intensity), MathF.Max(0f, duration));
    }
}
