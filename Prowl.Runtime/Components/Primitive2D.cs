// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>The silhouette a <see cref="Primitive2D"/> builds. Every shape lives in the XY plane.</summary>
public enum Primitive2DShape
{
    Rectangle,
    Square,
    Circle,
    Ellipse,
    Triangle,
    Capsule,
    Hexagon,
    Polygon,
    Custom,
}

/// <summary>
/// A flat, colored 2D primitive rendered by a <see cref="SpriteRenderer"/>. It writes its own
/// triangle fan into a <see cref="Infinity.Runtime.Resources.Sprite"/> that samples a one pixel
/// white texture, so circles and capsules are real silhouettes rather than stretched quads.
/// </summary>
[ExecuteAlways]
[AddComponentMenu("2D/Rendering/Primitive 2D")]
[ComponentIcon("")]
public sealed class Primitive2D : Component
{
    public Primitive2DShape Shape = Primitive2DShape.Rectangle;
    public Float2 Size = new(1f, 1f);
    public Color Tint = Color.White;
    public int Segments = 32;
    public int SortingOrder;

    /// <summary>Custom outline in local units, used by <see cref="Primitive2DShape.Custom"/>.</summary>
    [Header("Geometry")]
    public List<Float2> Vertices = [];
    public Float2 Offset;
    public Float2 Pivot = new(0.5f, 0.5f);

    [Header("Fill and Outline")]
    public bool Fill = true;
    public Color OutlineColor = Color.Black;
    public float OutlineWidth;

    private SpriteRenderer? _renderer;
    private Sprite? _sprite;
    private Texture2D? _palette;
    private Primitive2DShape _builtShape;
    private Float2 _builtSize;
    private int _builtSegments;
    private Color _builtTint;
    private Color _builtOutlineColor;
    private float _builtOutlineWidth;
    private bool _builtFill;
    private Float2 _builtPivot;
    private Float2 _builtOffset;
    private int _builtVertexHash;

    private static Texture2D? s_white;

    private static Texture2D White
    {
        get
        {
            if (s_white.IsValid()) return s_white!;
            s_white = new Texture2D(1, 1);
            s_white.SetData<Color32>(new Color32[] { new Color32(255, 255, 255, 255) });
            s_white.Name = "Primitive2D White";
            return s_white;
        }
    }

    public override void OnEnable() => EnsureRenderer();

    public override void Start() => EnsureRenderer();

    public override void Update()
    {
        EnsureRenderer();
        Apply();
    }

    /// <summary>Forces the silhouette to be rebuilt on the next frame.</summary>
    public void Rebuild()
    {
        _builtShape = (Primitive2DShape)(-1);
        _builtSegments = -1;
        _builtVertexHash = int.MinValue;
        Apply();
    }

    private void EnsureRenderer()
    {
        if (_renderer.IsNotValid())
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer.IsNotValid()) _renderer = GameObject.AddComponent<SpriteRenderer>();
        }
        if (_renderer.IsNotValid()) return;
        _renderer.Billboard = true;
        _renderer.Color = Color.White;
        _renderer.SortingOrder = SortingOrder;
    }

    private void Apply()
    {
        if (_renderer.IsNotValid()) return;

        int vertexHash = HashVertices();
        if (_sprite.IsNotValid() || _builtShape != Shape || _builtSize != Size || _builtSegments != Segments
            || !_builtTint.Equals(Tint) || !_builtOutlineColor.Equals(OutlineColor)
            || _builtOutlineWidth != OutlineWidth || _builtFill != Fill
            || _builtPivot != Pivot || _builtOffset != Offset || _builtVertexHash != vertexHash)
            Build(vertexHash);

        if (_sprite.IsValid() && _renderer.Sprite != _sprite)
            _renderer.Sprite = _sprite;

        _renderer.Color = Color.White;
        _renderer.SortingOrder = SortingOrder;
    }

    private int HashVertices()
    {
        int hash = 17;
        foreach (Float2 vertex in Vertices) hash = hash * 31 + vertex.GetHashCode();
        return hash;
    }

    private void Build(int vertexHash)
    {
        Float2 size = Shape switch
        {
            Primitive2DShape.Square => new Float2(MathF.Min(Size.X, Size.Y), MathF.Min(Size.X, Size.Y)),
            _ => new Float2(MathF.Max(0.0001f, Size.X), MathF.Max(0.0001f, Size.Y)),
        };

        List<Float2> outline = BuildOutline(size);
        if (outline.Count < 3)
            outline = [new Float2(-size.X * 0.5f, -size.Y * 0.5f), new Float2(size.X * 0.5f, -size.Y * 0.5f),
                       new Float2(size.X * 0.5f, size.Y * 0.5f), new Float2(-size.X * 0.5f, size.Y * 0.5f)];

        ApplyPivotAndOffset(outline);

        var verts = new List<Float2>();
        var uvs = new List<Float2>();
        var indices = new List<ushort>();
        var fillUv = new Float2(0.25f, 0.5f);
        var outlineUv = new Float2(0.75f, 0.5f);

        if (Fill)
        {
            ushort center = (ushort)verts.Count;
            verts.Add(Float2.Zero);
            uvs.Add(fillUv);
            for (int i = 0; i < outline.Count; i++)
            {
                verts.Add(outline[i]);
                uvs.Add(fillUv);
            }
            for (int i = 0; i < outline.Count; i++)
            {
                indices.Add(center);
                indices.Add((ushort)(i + 1));
                indices.Add((ushort)((i + 1) % outline.Count + 1));
            }
        }

        if (OutlineWidth > 0f)
        {
            Float2 center = Average(outline);
            for (int i = 0; i < outline.Count; i++)
            {
                Float2 p1 = outline[i];
                Float2 p2 = outline[(i + 1) % outline.Count];
                Float2 inward1 = Normalize(center - p1) * OutlineWidth;
                Float2 inward2 = Normalize(center - p2) * OutlineWidth;

                ushort baseIndex = (ushort)verts.Count;
                verts.Add(p1);
                verts.Add(p2);
                verts.Add(p2 + inward2);
                verts.Add(p1 + inward1);
                uvs.Add(outlineUv);
                uvs.Add(outlineUv);
                uvs.Add(outlineUv);
                uvs.Add(outlineUv);

                indices.Add(baseIndex);
                indices.Add((ushort)(baseIndex + 1));
                indices.Add((ushort)(baseIndex + 2));
                indices.Add(baseIndex);
                indices.Add((ushort)(baseIndex + 2));
                indices.Add((ushort)(baseIndex + 3));
            }
        }

        if (verts.Count == 0)
        {
            // No fill and no outline still has to be a valid sprite rather than an empty mesh.
            verts.Add(new Float2(-size.X * 0.5f, -size.Y * 0.5f));
            verts.Add(new Float2(size.X * 0.5f, -size.Y * 0.5f));
            verts.Add(new Float2(size.X * 0.5f, size.Y * 0.5f));
            verts.Add(new Float2(-size.X * 0.5f, size.Y * 0.5f));
            uvs.Add(fillUv);
            uvs.Add(fillUv);
            uvs.Add(fillUv);
            uvs.Add(fillUv);
            indices.AddRange([0, 1, 2, 0, 2, 3]);
        }

        if (_sprite.IsNotValid()) _sprite = new Sprite { Name = "Primitive2D" };
        _sprite.Texture = Palette();
        _sprite.Rect = new SpriteRect(0, 0, 2, 1);
        _sprite.PixelsPerUnit = 1f;
        _sprite.Pivot = new Float2(0.5f, 0.5f);
        _sprite.Vertices = [.. verts];
        _sprite.UV = [.. uvs];
        _sprite.Indices = [.. indices];

        _builtShape = Shape;
        _builtSize = Size;
        _builtSegments = Segments;
        _builtTint = Tint;
        _builtOutlineColor = OutlineColor;
        _builtOutlineWidth = OutlineWidth;
        _builtFill = Fill;
        _builtPivot = Pivot;
        _builtOffset = Offset;
        _builtVertexHash = vertexHash;
    }

    private Texture2D Palette()
    {
        if (_palette.IsNotValid())
        {
            _palette = new Texture2D(2, 1) { Name = "Primitive2D Palette" };
        }
        _palette.SetData<Color32>(new Color32[] { Tint, OutlineColor });
        return _palette;
    }

    private void ApplyPivotAndOffset(List<Float2> outline)
    {
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (Float2 point in outline)
        {
            minX = MathF.Min(minX, point.X);
            minY = MathF.Min(minY, point.Y);
            maxX = MathF.Max(maxX, point.X);
            maxY = MathF.Max(maxY, point.Y);
        }

        var shift = new Float2(minX + (maxX - minX) * Pivot.X, minY + (maxY - minY) * Pivot.Y);
        for (int i = 0; i < outline.Count; i++)
            outline[i] = outline[i] - shift + Offset;
    }

    private static Float2 Average(List<Float2> points)
    {
        Float2 sum = Float2.Zero;
        foreach (Float2 point in points) sum += point;
        return points.Count == 0 ? Float2.Zero : sum * (1f / points.Count);
    }

    private static Float2 Normalize(Float2 value)
    {
        float length = MathF.Sqrt(value.X * value.X + value.Y * value.Y);
        return length <= 1e-6f ? Float2.Zero : value * (1f / length);
    }

    private List<Float2> BuildOutline(Float2 size)
    {
        float w = size.X, h = size.Y;
        switch (Shape)
        {
            case Primitive2DShape.Triangle:
                return [new Float2(0f, h * 0.5f), new Float2(w * 0.5f, -h * 0.5f), new Float2(-w * 0.5f, -h * 0.5f)];

            case Primitive2DShape.Custom:
                return Vertices.Count >= 3 ? [.. Vertices] : [];

            case Primitive2DShape.Polygon:
            case Primitive2DShape.Circle:
            case Primitive2DShape.Ellipse:
            case Primitive2DShape.Hexagon:
            {
                int count = Shape == Primitive2DShape.Hexagon ? 6
                    : Shape == Primitive2DShape.Polygon ? Math.Max(3, Segments)
                    : Math.Max(8, Segments);
                var points = new List<Float2>(count);
                for (int i = 0; i < count; i++)
                {
                    float angle = MathF.Tau * i / count + MathF.PI / 2f;
                    points.Add(new Float2(MathF.Cos(angle) * w * 0.5f, MathF.Sin(angle) * h * 0.5f));
                }
                return points;
            }

            case Primitive2DShape.Capsule:
                return RoundedRect(w, h, MathF.Min(w, h) * 0.5f);

            default:
                return [new Float2(-w * 0.5f, -h * 0.5f), new Float2(w * 0.5f, -h * 0.5f),
                        new Float2(w * 0.5f, h * 0.5f), new Float2(-w * 0.5f, h * 0.5f)];
        }
    }

    private List<Float2> RoundedRect(float w, float h, float radius)
    {
        radius = MathF.Min(radius, MathF.Min(w, h) * 0.5f);
        int steps = Math.Max(4, Segments / 4);
        var points = new List<Float2>(steps * 4);

        void Arc(float cx, float cy, float from, float to)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = from + (to - from) * i / steps;
                points.Add(new Float2(cx + MathF.Cos(a) * radius, cy + MathF.Sin(a) * radius));
            }
        }

        float hw = w * 0.5f, hh = h * 0.5f;
        Arc(hw - radius, hh - radius, 0f, MathF.PI * 0.5f);
        Arc(-hw + radius, hh - radius, MathF.PI * 0.5f, MathF.PI);
        Arc(-hw + radius, -hh + radius, MathF.PI, MathF.PI * 1.5f);
        Arc(hw - radius, -hh + radius, MathF.PI * 1.5f, MathF.PI * 2f);
        return points;
    }
}
