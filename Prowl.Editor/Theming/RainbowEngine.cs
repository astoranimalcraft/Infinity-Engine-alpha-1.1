// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;
using System.Drawing;

using Infinity.OrigamiUI;

namespace Infinity.Editor.Theming;

/// <summary>
/// Animates the editor's live Origami palette. The base theme is snapshotted once, then every frame
/// only the colour ramps are rebuilt, so widgets and custom-drawn editor chrome both follow it.
/// </summary>
internal static class RainbowEngine
{
    private static OrigamiTheme? _theme;
    private static OrigamiTheme? _base;
    private static Color _current = Color.White;
    private static float _time;

    public static void Tick(EditorThemeData? settings, OrigamiTheme live, float deltaSeconds)
    {
        if (settings == null || !settings.RainbowEnabled)
        {
            if (_base != null && ReferenceEquals(_theme, live)) Restore(live);
            _theme = null;
            _base = null;
            return;
        }

        if (_base == null || !ReferenceEquals(_theme, live))
        {
            _theme = live;
            _base = live.Clone();
            _current = Color.White;
            _time = 0f;
        }

        _time += MathF.Max(0f, deltaSeconds) * MathF.Max(0.01f, settings.RainbowSpeed);
        Color target = Evaluate(settings, _time);
        float smoothness = MathF.Max(0f, settings.RainbowSmoothness);
        _current = smoothness <= 0f ? target : Lerp(_current, target, 1f - MathF.Exp(-deltaSeconds / smoothness));
        Apply(live, _base, settings, _current);
    }

    private static void Restore(OrigamiTheme live)
    {
        if (_base == null) return;
        CopyRamps(_base, live);
    }

    private static void CopyRamps(OrigamiTheme from, OrigamiTheme to)
    {
        to.Neutral = from.Neutral.Clone();
        to.Primary = from.Primary.Clone();
        to.Blue = from.Blue.Clone();
        to.Red = from.Red.Clone();
        to.Green = from.Green.Clone();
        to.Amber = from.Amber.Clone();
        to.Ink = from.Ink.Clone();
        to.Glass = from.Glass;
        to.Popover = from.Popover;
        to.BorderSoft = from.BorderSoft;
        to.BorderStrong = from.BorderStrong;
        to.Shadow = from.Shadow;
        to.HoverOverride = from.HoverOverride;
        to.SelectedOverride = from.SelectedOverride;
        to.FocusOverride = from.FocusOverride;
        to.ScrollbarOverride = from.ScrollbarOverride;
        to.SplitterOverride = from.SplitterOverride;
        to.TooltipOverride = from.TooltipOverride;
    }

    private static void Apply(OrigamiTheme live, OrigamiTheme baseTheme, EditorThemeData settings, Color accent)
    {
        CopyRamps(baseTheme, live);

        float intensity = Math.Clamp(settings.RainbowIntensity, 0f, 1f) * Math.Clamp(settings.RainbowOpacity, 0f, 1f);
        if (intensity <= 0f) return;

        if (settings.RainbowTintAccents)
        {
            live.Primary = LerpRamp(baseTheme.Primary, RampFromColor(accent, settings, baseTheme.Primary), intensity);
            if (!settings.RainbowPreserveSemanticColors)
            {
                live.Blue = LerpRamp(baseTheme.Blue, RampFromColor(ShiftHue(accent, 0.12f), settings, baseTheme.Blue), intensity);
                live.Green = LerpRamp(baseTheme.Green, RampFromColor(ShiftHue(accent, -0.12f), settings, baseTheme.Green), intensity);
                live.Amber = LerpRamp(baseTheme.Amber, RampFromColor(ShiftHue(accent, 0.24f), settings, baseTheme.Amber), intensity);
                live.Red = LerpRamp(baseTheme.Red, RampFromColor(ShiftHue(accent, -0.24f), settings, baseTheme.Red), intensity);
            }
        }

        if (settings.RainbowTintPanels)
        {
            float amount = intensity * 0.22f;
            live.Neutral = BlendRamp(baseTheme.Neutral, accent, amount);
            live.Glass = Lerp(baseTheme.Glass, accent, amount * 0.6f);
        }

        if (settings.RainbowTintBorders)
        {
            float amount = intensity * 0.65f;
            live.BorderSoft = Lerp(baseTheme.BorderSoft, accent, amount * 0.45f);
            live.BorderStrong = Lerp(baseTheme.BorderStrong, accent, amount);
        }

        if (settings.RainbowTintText)
        {
            live.Ink = BlendRamp(baseTheme.Ink, accent, intensity * 0.16f);
        }

        if (settings.RainbowTintMenus)
        {
            live.Popover = Lerp(baseTheme.Popover, accent, intensity * 0.28f);
            live.Glass = Lerp(live.Glass, accent, intensity * 0.12f);
        }
    }

    private static Color Evaluate(EditorThemeData settings, float time)
    {
        float t = DirectionTime(settings, time);
        float sat = Math.Clamp(settings.RainbowSaturation, 0f, 1f);
        float val = Math.Clamp(settings.RainbowBrightness, 0.05f, 1f);
        Color[] palette = Palette(settings);

        return settings.RainbowAnimation switch
        {
            RainbowAnimation.RgbCycle => FromHsv(Frac(t * 0.45f), 1f, val),
            RainbowAnimation.ColorWave => FromHsv(Frac(t * 0.12f + 0.1f * MathF.Sin(t * 2.2f)), sat, val),
            RainbowAnimation.GradientFlow => SamplePalette(palette, t * 0.16f, val),
            RainbowAnimation.NeonPulse => FromHsv(HueOf(palette[0]), sat, val * (0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(t * 4f)))),
            RainbowAnimation.Spectrum => FromHsv(Frac(t * 0.05f), 1f, val),
            RainbowAnimation.ColorShift => FromHsv(Frac(0.5f + t * 0.03f), sat, val),
            RainbowAnimation.Aurora => Lerp(
                FromHsv(Frac(t * 0.05f), sat, val),
                FromHsv(Frac(0.35f + t * 0.04f), sat, val),
                0.5f + 0.5f * MathF.Sin(t * 0.7f)),
            RainbowAnimation.BreathingColors => FromHsv(
                Frac(t * 0.06f),
                Math.Clamp(sat * (0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(t * 1.3f))), 0f, 1f),
                Math.Clamp(val * (0.72f + 0.28f * (0.5f + 0.5f * MathF.Sin(t * 1.7f))), 0f, 1f)),
            _ => FromHsv(Frac(t * 0.08f), sat, val),
        };
    }

    private static float DirectionTime(EditorThemeData settings, float time) => settings.RainbowDirection switch
    {
        RainbowDirection.Reverse => -time,
        RainbowDirection.PingPong => 2f * MathF.Sin(time * 0.45f),
        RainbowDirection.Alternating => ((int)(time * 0.5f) & 1) == 0 ? time : -time,
        _ => time,
    };

    private static Color[] Palette(EditorThemeData settings)
    {
        var colors = new List<Color>();
        foreach (string hex in settings.RainbowPalette)
        {
            if (string.IsNullOrWhiteSpace(hex)) continue;
            Color color = ColorRamp.ParseHex(hex);
            if (color != Color.Magenta) colors.Add(color);
        }
        if (colors.Count > 0) return [.. colors];

        int count = Math.Clamp(settings.RainbowColorCount, 2, 32);
        for (int i = 0; i < count; i++)
            colors.Add(FromHsv(i / (float)count, Math.Clamp(settings.RainbowSaturation, 0.2f, 1f), Math.Clamp(settings.RainbowBrightness, 0.2f, 1f)));
        return [.. colors];
    }

    private static Color SamplePalette(Color[] palette, float position, float brightness)
    {
        if (palette.Length == 0) return FromHsv(0f, 0.8f, brightness);
        float scaled = Frac(position) * palette.Length;
        int index = (int)scaled % palette.Length;
        int next = (index + 1) % palette.Length;
        Color color = Lerp(palette[index], palette[next], scaled - MathF.Floor(scaled));
        return Scale(color, brightness);
    }

    private static OrigamiRamp RampFromColor(Color color, EditorThemeData settings, OrigamiRamp alphaSource)
    {
        float hue = HueOf(color);
        var ramp = new OrigamiRamp();
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f;
            Color stop = FromHsv(hue, Math.Clamp(settings.RainbowSaturation * (0.55f + 0.45f * t), 0f, 1f),
                Math.Clamp(settings.RainbowBrightness * (0.18f + 0.82f * t), 0f, 1f));
            ramp.SetStop(i, WithAlpha(stop, StopAlpha(alphaSource, i)));
        }
        return ramp;
    }

    private static OrigamiRamp BlendRamp(OrigamiRamp source, Color tint, float amount)
    {
        var ramp = new OrigamiRamp();
        for (int i = 0; i < 7; i++)
            ramp.SetStop(i, Lerp(source.GetStop(i), tint, amount));
        return ramp;
    }

    private static OrigamiRamp LerpRamp(OrigamiRamp a, OrigamiRamp b, float t)
    {
        var ramp = new OrigamiRamp();
        for (int i = 0; i < 7; i++)
            ramp.SetStop(i, Lerp(a.GetStop(i), b.GetStop(i), t));
        return ramp;
    }

    private static Color ShiftHue(Color color, float amount) => FromHsv(Frac(HueOf(color) + amount), SaturationOf(color), ValueOf(color));

    private static float StopAlpha(OrigamiRamp ramp, int index) => ramp.GetStop(index).A / 255f;

    private static Color WithAlpha(Color color, float alpha) =>
        Color.FromArgb((int)Math.Clamp(alpha * 255f, 0f, 255f), color.R, color.G, color.B);

    private static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    private static Color Scale(Color color, float value) => Color.FromArgb(
        color.A,
        (int)Math.Clamp(color.R * value, 0f, 255f),
        (int)Math.Clamp(color.G * value, 0f, 255f),
        (int)Math.Clamp(color.B * value, 0f, 255f));

    private static float Frac(float value) => value - MathF.Floor(value);

    private static float HueOf(Color color)
    {
        float r = color.R / 255f, g = color.G / 255f, b = color.B / 255f;
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float delta = max - min;
        if (delta <= 1e-6f) return 0f;
        float hue = max == r ? (g - b) / delta % 6f : max == g ? (b - r) / delta + 2f : (r - g) / delta + 4f;
        return Frac(hue / 6f);
    }

    private static float SaturationOf(Color color)
    {
        float r = color.R / 255f, g = color.G / 255f, b = color.B / 255f;
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        return max <= 1e-6f ? 0f : (max - min) / max;
    }

    private static float ValueOf(Color color) => MathF.Max(color.R, MathF.Max(color.G, color.B)) / 255f;

    private static Color FromHsv(float hue, float saturation, float value)
    {
        hue = Frac(hue) * 6f;
        saturation = Math.Clamp(saturation, 0f, 1f);
        value = Math.Clamp(value, 0f, 1f);
        int sector = (int)MathF.Floor(hue);
        float fraction = hue - sector;
        float p = value * (1f - saturation);
        float q = value * (1f - saturation * fraction);
        float t = value * (1f - saturation * (1f - fraction));
        (float r, float g, float b) = sector switch
        {
            0 => (value, t, p),
            1 => (q, value, p),
            2 => (p, value, t),
            3 => (p, q, value),
            4 => (t, p, value),
            _ => (value, p, q),
        };
        return Color.FromArgb(255, (int)Math.Clamp(r * 255f, 0f, 255f), (int)Math.Clamp(g * 255f, 0f, 255f), (int)Math.Clamp(b * 255f, 0f, 255f));
    }
}
