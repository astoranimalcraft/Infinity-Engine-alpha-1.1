// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Moves an object back and forth between local waypoints, waiting at each one. The transform's
/// starting position is the first waypoint, so the object never jumps when the component is enabled.
/// </summary>
[AddComponentMenu("2D/Gameplay/Patrol 2D")]
[ComponentIcon("\uf074")]
public sealed class Patrol2D : Component
{
    public Float2[] Waypoints = [];
    public float Speed = 2f;
    public float WaitAtWaypoint = 0.35f;
    public bool PingPong = true;
    public bool Loop = true;
    public bool MoveOnX = true;
    public bool MoveOnY = true;
    public bool FaceDirection = true;

    public int CurrentIndex { get; private set; }
    public bool IsWaiting => _wait > 0f;

    private float _wait;
    private int _direction = 1;

    public override void Start()
    {
        if (Waypoints.Length == 0)
            Waypoints = [Float2.Zero, new Float2(3f, 0f)];
    }

    public override void Update()
    {
        if (Waypoints.Length == 0) return;
        if (_wait > 0f) { _wait -= Time.DeltaTime; return; }

        Float2 start = new(Transform.Position.X, Transform.Position.Y);
        Float2 target = Waypoints[Math.Clamp(CurrentIndex, 0, Waypoints.Length - 1)];
        Float2 delta = target - start;
        if (!MoveOnX) delta.X = 0f;
        if (!MoveOnY) delta.Y = 0f;

        float distance = Float2.Length(delta);
        float step = MathF.Max(0.01f, Speed) * Time.DeltaTime;
        if (distance <= step)
        {
            Transform.Position = new Float3(target.X, target.Y, Transform.Position.Z);
            _wait = MathF.Max(0f, WaitAtWaypoint);
            Next();
            return;
        }

        Float2 move = Float2.Normalize(delta) * step;
        Transform.Position = new Float3(start.X + move.X, start.Y + move.Y, Transform.Position.Z);
        if (FaceDirection && MathF.Abs(move.X) > 1e-4f)
            _direction = move.X >= 0f ? 1 : -1;
    }

    /// <summary>Turns the visual towards the direction of travel without touching the sprite's flip flags.</summary>
    public int Facing => _direction;

    /// <summary>Moves immediately to the next waypoint in the patrol order.</summary>
    public void Next()
    {
        if (Waypoints.Length <= 1) return;
        if (PingPong)
        {
            int next = CurrentIndex + _direction;
            if (next >= Waypoints.Length || next < 0)
            {
                _direction = -_direction;
                next = CurrentIndex + _direction;
            }
            CurrentIndex = next;
        }
        else CurrentIndex = Loop ? (CurrentIndex + 1) % Waypoints.Length : Math.Min(CurrentIndex + 1, Waypoints.Length - 1);
        CurrentIndex = Math.Clamp(CurrentIndex, 0, Waypoints.Length - 1);
    }

    /// <summary>Restarts the patrol at the first waypoint.</summary>
    public void Restart()
    {
        CurrentIndex = 0;
        _direction = 1;
        _wait = 0f;
    }
}
