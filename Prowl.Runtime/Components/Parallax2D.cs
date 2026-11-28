// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Moves a layer with the camera by a fraction of its movement, creating depth in a 2D scene.
/// A factor of 1 moves with the world, 0 stays fixed in front of the camera, and 0.5 is a typical
/// distant background.
/// </summary>
[AddComponentMenu("2D/Camera/Parallax 2D")]
[ComponentIcon("")]
public sealed class Parallax2D : Component
{
    public Camera? SourceCamera;
    public Float2 Factor = new(0.5f, 0.25f);
    public bool FollowX = true;
    public bool FollowY = true;

    private Float3 _start;
    private Float2 _cameraStart;
    private bool _ready;

    public override void Start() => Capture();

    private void Capture()
    {
        Camera? camera = SourceCamera.IsValid() ? SourceCamera : Camera.Main;
        if (camera.IsNotValid()) return;
        _start = Transform.Position;
        _cameraStart = new Float2(camera!.Transform.Position.X, camera.Transform.Position.Y);
        _ready = true;
    }

    public override void LateUpdate()
    {
        if (!_ready) { Capture(); return; }
        Camera? camera = SourceCamera.IsValid() ? SourceCamera : Camera.Main;
        if (camera.IsNotValid()) return;

        Float2 movement = new Float2(camera!.Transform.Position.X, camera.Transform.Position.Y) - _cameraStart;
        float x = FollowX ? _start.X + movement.X * Factor.X : _start.X;
        float y = FollowY ? _start.Y + movement.Y * Factor.Y : _start.Y;
        Transform.Position = new Float3(x, y, _start.Z);
    }

    /// <summary>Records the current position as the parallax origin.</summary>
    public void Rebase() => Capture();
}
