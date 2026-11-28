// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Vector;

namespace Infinity.Runtime.Rendering;

/// <summary>Fades the displayed image toward a colour, the usual screen fade to black.</summary>
[VolumeComponentMenu("Image/Screen Fade")]
public sealed class ScreenFade : PostEffect
{
    [Range(0f, 1f)] public VolumeParameter<float> Amount = new(0f);
    public VolumeParameter<Color> Color = new(new Color(0f, 0f, 0f, 1f));

    public override bool IsActive => Amount.Value > 0f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 60;

    protected override string Shader => """
        uniform float _Amount;
        uniform vec4 _Color;

        void main()
        {
            vec4 source = Graphite_SampleSource(vUV);
            outColor = vec4(mix(source.rgb, _Color.rgb, clamp(_Amount, 0.0, 1.0)), source.a);
        }
        """;
}

/// <summary>Cinematic bars that keep a target aspect ratio, independent of the window shape.</summary>
[VolumeComponentMenu("Image/Letterbox")]
public sealed class Letterbox : PostEffect
{
    /// <summary>Target width divided by height, such as 2.39 for scope.</summary>
    [Range(0.5f, 4f)] public VolumeParameter<float> Aspect = new(2.39f);

    /// <summary>How much of the calculated bar is drawn, 0 to 1.</summary>
    [Range(0f, 1f)] public VolumeParameter<float> Amount = new(1f);

    public VolumeParameter<Color> Color = new(new Color(0f, 0f, 0f, 1f));

    public override bool IsActive => Amount.Value > 0f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 61;

    protected override string Shader => """
        uniform float _Aspect;
        uniform float _Amount;
        uniform vec4 _Color;

        void main()
        {
            vec2 size = vec2(Graphite_Size(Graphite_Source, 0));
            float screenAspect = size.x / max(size.y, 1.0);
            float targetAspect = max(_Aspect, 0.1);
            float bar = 0.0;
            if (screenAspect > targetAspect)
            {
                float visibleWidth = targetAspect / screenAspect;
                bar = step(0.5 - visibleWidth * 0.5, abs(vUV.x - 0.5));
            }
            else
            {
                float visibleHeight = screenAspect / targetAspect;
                bar = step(0.5 - visibleHeight * 0.5, abs(vUV.y - 0.5));
            }

            vec4 source = Graphite_SampleSource(vUV);
            outColor = vec4(mix(source.rgb, _Color.rgb, bar * clamp(_Amount, 0.0, 1.0)), source.a);
        }
        """;
}

/// <summary>Inverts the displayed colour, partially or completely.</summary>
[VolumeComponentMenu("Color/Invert")]
public sealed class ColorInvert : PostEffect
{
    [Range(0f, 1f)] public VolumeParameter<float> Amount = new(0f);

    public override bool IsActive => Amount.Value > 0f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 62;

    protected override string Shader => """
        uniform float _Amount;

        void main()
        {
            vec4 source = Graphite_SampleSource(vUV);
            outColor = vec4(mix(source.rgb, 1.0 - source.rgb, clamp(_Amount, 0.0, 1.0)), source.a);
        }
        """;
}

/// <summary>Quantises the displayed colour into a fixed number of levels.</summary>
[VolumeComponentMenu("Stylize/Posterize")]
public sealed class ColorPosterize : PostEffect
{
    [Range(2f, 64f)] public VolumeParameter<int> Steps = new(8);
    [Range(0f, 1f)] public VolumeParameter<float> Amount = new(0f);

    public override bool IsActive => Amount.Value > 0f && Steps.Value >= 2;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 63;

    protected override string Shader => """
        uniform int _Steps;
        uniform float _Amount;

        void main()
        {
            vec4 source = Graphite_SampleSource(vUV);
            float steps = max(float(_Steps - 1), 1.0);
            vec3 quantised = floor(source.rgb * steps + 0.5) / steps;
            outColor = vec4(mix(source.rgb, quantised, clamp(_Amount, 0.0, 1.0)), source.a);
        }
        """;
}

/// <summary>Horizontal scanlines that can drift over time.</summary>
[VolumeComponentMenu("Stylize/Scanlines")]
public sealed class Scanlines : PostEffect
{
    [Range(0f, 1f)] public VolumeParameter<float> Intensity = new(0f);
    [Range(1f, 1000f)] public VolumeParameter<float> Frequency = new(240f);
    [Range(0f, 20f)] public VolumeParameter<float> Speed = new(0f);

    public override bool IsActive => Intensity.Value > 0f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 64;

    protected override string Shader => """
        uniform float _Intensity;
        uniform float _Frequency;
        uniform float _Speed;
        uniform float _Time;

        void main()
        {
            vec4 source = Graphite_SampleSource(vUV);
            float wave = sin((vUV.y + _Time * _Speed) * _Frequency * 6.2831853);
            float line = 0.5 + 0.5 * wave;
            outColor = vec4(source.rgb * (1.0 - line * _Intensity), source.a);
        }
        """;
}

/// <summary>Radial lens distortion around a movable centre.</summary>
[VolumeComponentMenu("Image/Lens Distortion")]
public sealed class LensDistortion : PostEffect
{
    [Range(-1f, 1f)] public VolumeParameter<float> Amount = new(0f);
    [Range(0.5f, 2f)] public VolumeParameter<float> Scale = new(1f);
    public VolumeParameter<Float2> Center = new(new Float2(0.5f, 0.5f));

    public override bool IsActive => Amount.Value != 0f || Scale.Value != 1f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 65;

    protected override string Shader => """
        uniform float _Amount;
        uniform float _Scale;
        uniform vec2 _Center;

        void main()
        {
            vec2 delta = vUV - _Center;
            float r2 = dot(delta, delta);
            vec2 uv = _Center + delta * (1.0 + _Amount * r2) * _Scale;
            outColor = Graphite_SampleSource(clamp(uv, vec2(0.0), vec2(1.0)));
        }
        """;
}

/// <summary>Maps luminance through two colours, the usual duotone look.</summary>
[VolumeComponentMenu("Color/Gradient Map")]
public sealed class GradientMap : PostEffect
{
    public VolumeParameter<Color> Low = new(new Color(0.02f, 0.02f, 0.08f, 1f));
    public VolumeParameter<Color> High = new(new Color(1f, 0.85f, 0.55f, 1f));
    [Range(0f, 1f)] public VolumeParameter<float> Amount = new(0f);

    public override bool IsActive => Amount.Value > 0f;

    protected override PostEffectStage Stage => PostEffectStage.AfterTonemap;
    protected override int Order => 66;

    protected override string Shader => """
        uniform vec4 _Low;
        uniform vec4 _High;
        uniform float _Amount;

        void main()
        {
            vec4 source = Graphite_SampleSource(vUV);
            float luminance = dot(source.rgb, vec3(0.2126, 0.7152, 0.0722));
            vec3 mapped = mix(_Low.rgb, _High.rgb, clamp(luminance, 0.0, 1.0));
            outColor = vec4(mix(source.rgb, mapped, clamp(_Amount, 0.0, 1.0)), source.a);
        }
        """;
}
