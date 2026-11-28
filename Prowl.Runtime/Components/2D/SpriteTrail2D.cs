// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using System.Collections.Generic;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Leaves fading copies of a sprite behind it as it moves. Each copy is an ordinary
/// <see cref="SpriteRenderer"/> in the scene, so sorting, tint and lifetime stay predictable.
/// </summary>
[AddComponentMenu("2D/Rendering/Sprite Trail 2D")]
[ComponentIcon("\uf1e2")]
public sealed class SpriteTrail2D : Component
{
    public SpriteRenderer? Source;
    public float SpawnInterval = 0.06f;
    public float Lifetime = 0.3f;
    public float MinimumDistance = 0.02f;
    public Color StartColor = new(1f, 1f, 1f, 0.55f);
    public Color EndColor = new(1f, 1f, 1f, 0f);
    public int MaxTrailObjects = 48;
    public bool CopyFlip = true;
    public bool CopyScale;

    private readonly List<Entry> _trail = [];
    private float _timer;
    private Float3 _lastPosition;

    private sealed class Entry(GameObject gameObject, SpriteRenderer renderer, float age, Color start, Color end)
    {
        public readonly GameObject GameObject = gameObject;
        public readonly SpriteRenderer Renderer = renderer;
        public float Age = age;
        public readonly Color Start = start;
        public readonly Color End = end;
    }

    public override void Start()
    {
        if (Source.IsNotValid()) Source = GetComponent<SpriteRenderer>();
        _lastPosition = Transform.Position;
    }

    public override void Update()
    {
        if (Source.IsNotValid() || Source!.Sprite.IsNotValid())
        {
            StepFade();
            return;
        }

        _timer -= Time.DeltaTime;
        Float3 position = Transform.Position;
        bool moved = Float3.LengthSquared(position - _lastPosition) >= MinimumDistance * MinimumDistance;
        if (_timer <= 0f && moved)
        {
            Spawn();
            _timer = MathF.Max(0.01f, SpawnInterval);
            _lastPosition = position;
        }

        StepFade();
    }

    /// <summary>Makes one trail copy immediately, ignoring the spawn interval.</summary>
    public void Spawn()
    {
        if (Source.IsNotValid() || Source!.Sprite.IsNotValid()) return;
        if (_trail.Count >= Math.Max(1, MaxTrailObjects)) RemoveOldest();

        SpriteRenderer source = Source;
        var go = new GameObject($"{GameObject.Name} Trail");
        GameObject.Scene.Add(go);
        go.Transform.Position = Transform.Position;
        go.Transform.Rotation = Transform.Rotation;
        if (CopyScale) go.Transform.LocalScale = Transform.LossyScale;

        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.Sprite = source.Sprite;
        renderer.Color = StartColor;
        renderer.SortingOrder = source.SortingOrder - 1;
        renderer.Billboard = source.Billboard;
        if (CopyFlip)
        {
            renderer.FlipX = source.FlipX;
            renderer.FlipY = source.FlipY;
        }

        _trail.Add(new Entry(go, renderer, 0f, StartColor, EndColor));
    }

    /// <summary>Destroys every trail copy and starts over.</summary>
    public void Clear()
    {
        foreach (Entry entry in _trail)
            if (entry.GameObject.IsValid()) entry.GameObject.Destroy();
        _trail.Clear();
    }

    public override void OnDisable() => Clear();

    private void StepFade()
    {
        float life = MathF.Max(0.0001f, Lifetime);
        for (int i = _trail.Count - 1; i >= 0; i--)
        {
            Entry entry = _trail[i];
            entry.Age += Time.DeltaTime;
            float t = Math.Clamp(entry.Age / life, 0f, 1f);
            if (t >= 1f || entry.GameObject.IsNotValid())
            {
                if (entry.GameObject.IsValid()) entry.GameObject.Destroy();
                _trail.RemoveAt(i);
                continue;
            }
            entry.Renderer.Color = new Color(
                entry.Start.R + (entry.End.R - entry.Start.R) * t,
                entry.Start.G + (entry.End.G - entry.Start.G) * t,
                entry.Start.B + (entry.End.B - entry.Start.B) * t,
                entry.Start.A + (entry.End.A - entry.Start.A) * t);
        }
    }

    private void RemoveOldest()
    {
        if (_trail.Count == 0) return;
        Entry entry = _trail[0];
        if (entry.GameObject.IsValid()) entry.GameObject.Destroy();
        _trail.RemoveAt(0);
    }
}
