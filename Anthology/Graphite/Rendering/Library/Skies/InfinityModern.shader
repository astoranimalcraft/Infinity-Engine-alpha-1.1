Shader "Graphite/Sky/InfinityModern"
{
    Properties
    {
        _ZenithColor("Day Zenith", Color) = (0.035, 0.145, 0.48, 1.0)
        _HorizonColor("Day Horizon", Color) = (0.30, 0.55, 0.88, 1.0)
        _NightZenithColor("Night Zenith", Color) = (0.0025, 0.0045, 0.018, 1.0)
        _NightHorizonColor("Night Horizon", Color) = (0.008, 0.014, 0.045, 1.0)
        _SunsetHorizonColor("Sunset Horizon", Color) = (0.95, 0.30, 0.10, 1.0)
        _SunsetStrength("Sunset Strength", Float) = 0.55 [Range(0.0, 2.0)]
        _NightBrightness("Night Sky Brightness", Float) = 0.035 [Range(0.0, 1.0)]
        _GroundColor("Ground", Color) = (0.020, 0.024, 0.035, 1.0)
        _VoidColor("Void", Color) = (0.004, 0.007, 0.016, 1.0)
        _VoidFog("Void Fog", Float) = 0.80 [Range(0.0, 2.0)]
        _VoidFogColor("Void Fog Color", Color) = (0.28, 0.38, 0.55, 1.0)
        _VoidFogDensity("Void Fog Density", Float) = 0.012 [Range(0.0, 0.2)]
        _VoidFogHeight("Void Fog Height", Float) = 120.0 [Range(1.0, 2000.0)]
        _GradientExponent("Zenith Falloff", Float) = 1.9 [Range(0.25, 8)]
        _HorizonHeight("Horizon Height", Float) = 0.10 [Range(0.0, 0.6)]
        _HorizonSoftness("Horizon Softness", Float) = 0.28 [Range(0.01, 1.0)]
        _VoidStrength("Void Blend", Float) = 0.55 [Range(0.0, 1.0)]
        _StarAmount("Stars", Float) = 0.55 [Range(0.0, 1.0)]
        _Stars("Night Stars", Float) = 1.0 [Range(0.0, 2.0)]

        _SunSize("Sun Size", Float) = 1.0 [Range(0.0, 10.0)]
        _SunGlow("Sun Glow", Float) = 1.0 [Range(0.0, 5.0)]
        _SunBrightness("Sun Brightness", Float) = 1.0 [Range(0.0, 8.0)]
        _Tint("Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        intensity("Intensity", Float) = 1.0 [Range(0.0, 8.0)]

        _CloudCoverage("Cloud Coverage", Float) = 0.42 [Range(0.0, 1.0)]
        _CloudScale("Cloud Scale", Float) = 1.7 [Range(0.1, 12.0)]
        _CloudDensity("Cloud Density", Float) = 0.78 [Range(0.0, 1.0)]
        _CloudSoftness("Cloud Softness", Float) = 0.16 [Range(0.01, 0.8)]
        _CloudHeight("Cloud Bottom", Float) = 0.02 [Range(0.0, 0.5)]
        _CloudSpeed("Cloud Shape Offset", Float) = 0.0
        _CloudShadowColor("Cloud Shadow", Color) = (0.30, 0.38, 0.52, 1.0)
        _CloudLitColor("Cloud Light", Color) = (1.0, 0.97, 0.92, 1.0)
        _CloudBrightness("Cloud Brightness", Float) = 1.0 [Range(0.0, 4.0)]
        _HighLayer("High Layer", Float) = 0.16 [Range(0.0, 1.0)]
        _HighLayerScale("High Layer Scale", Float) = 4.5 [Range(0.5, 30.0)]
    }

    Surface "Sky"
    {
        GLSLPROGRAM
        #include "Graphite/Skies.glsl"

        uniform vec4 _ZenithColor;
        uniform vec4 _HorizonColor;
        uniform vec4 _NightZenithColor;
        uniform vec4 _NightHorizonColor;
        uniform vec4 _SunsetHorizonColor;
        uniform float _SunsetStrength;
        uniform float _NightBrightness;
        uniform vec4 _GroundColor;
        uniform vec4 _VoidColor;
        uniform float _VoidFog;
        uniform vec4 _VoidFogColor;
        uniform float _VoidFogDensity;
        uniform float _VoidFogHeight;
        uniform float _GradientExponent;
        uniform float _HorizonHeight;
        uniform float _HorizonSoftness;
        uniform float _VoidStrength;
        uniform float _StarAmount;
        uniform float _Stars;
        uniform float _SunSize;
        uniform float _SunGlow;
        uniform float _SunBrightness;
        uniform vec4 _Tint;
        uniform float intensity;
        uniform float _CloudCoverage;
        uniform float _CloudScale;
        uniform float _CloudDensity;
        uniform float _CloudSoftness;
        uniform float _CloudHeight;
        uniform float _CloudSpeed;
        uniform vec4 _CloudShadowColor;
        uniform vec4 _CloudLitColor;
        uniform float _CloudBrightness;
        uniform float _HighLayer;
        uniform float _HighLayerScale;

        float InfinityHash(vec3 p)
        {
            p = fract(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float InfinityNoise(vec3 p)
        {
            vec3 i = floor(p);
            vec3 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = InfinityHash(i + vec3(0, 0, 0));
            float n100 = InfinityHash(i + vec3(1, 0, 0));
            float n010 = InfinityHash(i + vec3(0, 1, 0));
            float n110 = InfinityHash(i + vec3(1, 1, 0));
            float n001 = InfinityHash(i + vec3(0, 0, 1));
            float n101 = InfinityHash(i + vec3(1, 0, 1));
            float n011 = InfinityHash(i + vec3(0, 1, 1));
            float n111 = InfinityHash(i + vec3(1, 1, 1));
            float nx00 = mix(n000, n100, f.x);
            float nx10 = mix(n010, n110, f.x);
            float nx01 = mix(n001, n101, f.x);
            float nx11 = mix(n011, n111, f.x);
            return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
        }

        float InfinityFBM(vec3 p)
        {
            float value = 0.0;
            float amplitude = 0.5;
            for (int i = 0; i < 6; i++)
            {
                value += InfinityNoise(p) * amplitude;
                p = p * 2.04 + vec3(11.7, 5.3, 7.9);
                amplitude *= 0.5;
            }
            return value;
        }

        // A cloud cell's coverage from weather, billow and erosion octaves. Point space is already projected.
        float InfinityCloudCoverage(vec3 p, float coverage, float softness)
        {
            float weather = InfinityFBM(p * 0.42 + vec3(4.1, 8.7, 2.3));
            float billow = InfinityFBM(p * 1.55 + vec3(1.9, 3.4, 9.2));
            float detail = InfinityFBM(p * 3.70 + vec3(7.3, 2.1, 4.5));
            float shape = weather * 0.58 + billow * 0.30 + detail * 0.12;
            float threshold = 1.0 - clamp(coverage, 0.0, 1.0);
            return smoothstep(threshold, threshold + max(softness, 0.01), shape);
        }

        vec3 InfinitySkyGradient(vec3 direction, float day, float twilight)
        {
            float up = clamp(direction.y, 0.0, 1.0);
            float horizon = 1.0 - smoothstep(0.0, max(_HorizonHeight, 0.001) + _HorizonSoftness, up);
            float t = pow(up, max(_GradientExponent, 0.01));

            vec3 zenith = mix(_NightZenithColor.rgb, _ZenithColor.rgb, day);
            vec3 horizonColor = mix(_NightHorizonColor.rgb, _HorizonColor.rgb, day);
            float sunset = clamp(twilight * _SunsetStrength, 0.0, 1.0);
            float warmBand = sunset * pow(1.0 - smoothstep(0.0, 0.34, up), 1.5);
            horizonColor = mix(horizonColor, _SunsetHorizonColor.rgb, warmBand);

            vec3 gradient = mix(horizonColor, zenith, t);
            gradient = mix(gradient, horizonColor, pow(horizon, 3.0) * 0.55);

            float voidMask = smoothstep(0.65, 1.0, up) * clamp(_VoidStrength, 0.0, 1.0);
            gradient = mix(gradient, _VoidColor.rgb, voidMask);

            // UE-style height fog: a soft horizon haze above ground and an optical-depth falloff below it,
            // so the map edge reads as atmosphere instead of an empty void.
            vec3 fogColor = mix(_NightHorizonColor.rgb * 0.8, _VoidFogColor.rgb, day);
            float haze = clamp(_VoidFog * (1.0 - smoothstep(0.0, 0.55, up)) * 0.18, 0.0, 1.0);
            gradient = mix(gradient, fogColor, haze);

            if (direction.y < 0.0)
            {
                float below = smoothstep(0.0, 0.45, -direction.y);
                Graphite_ViewData view = Graphite_View();
                float cameraHeight = max(view.cameraHigh.y + view.cameraLow.y, 0.0);
                float heightScale = max(_VoidFogHeight, 1.0);
                float optical = _VoidFogDensity * heightScale / max(-direction.y, 0.015)
                    * exp(-cameraHeight / heightScale);
                float fog = clamp((1.0 - exp(-optical)) * _VoidFog, 0.0, 1.0);
                vec3 lower = mix(_GroundColor.rgb, fogColor, fog);
                gradient = mix(gradient, lower, below);
            }
            return gradient;
        }

        float InfinityStars(vec3 direction, float seedOffset)
        {
            vec3 p = direction * 820.0 + vec3(seedOffset);
            vec3 cell = floor(p);
            vec3 f = fract(p) - 0.5;
            float seed = InfinityHash(cell);
            float point = smoothstep(0.44, 0.04, length(f));
            float gate = step(0.992, seed);
            float twinkle = 0.68 + 0.32 * sin(Graphite_View().time.x * 1.8 + seed * 120.0);
            return point * gate * twinkle;
        }

        vec3 Sky(vec3 direction)
        {
            vec3 sun = Graphite_SunDirection();
            vec3 sunLux = Graphite_SunIlluminance();
            float lux = Graphite_Luminance(sunLux);
            float sunHeight = sun.y;
            float day = smoothstep(-0.20, 0.10, sunHeight);
            float twilight = 1.0 - smoothstep(0.0, 0.30, abs(sunHeight + 0.02));
            float dayLight = mix(max(_NightBrightness, 0.0), 1.0, day);
            float horizonFade = smoothstep(_CloudHeight, _CloudHeight + 0.18, direction.y);

            // Planar projection keeps cloud cells round overhead and stretches them naturally at the horizon.
            vec3 offset = vec3(_CloudSpeed, 0.0, -_CloudSpeed * 0.7);
            vec3 cloudPoint = direction / max(direction.y, 0.045) * _CloudScale + offset;
            vec3 sunFlat = normalize(vec3(sun.x, 0.0, sun.z) + vec3(1e-5, 0.0, 0.0));
            float coverage = InfinityCloudCoverage(cloudPoint, _CloudCoverage, _CloudSoftness);
            float shadowed = InfinityCloudCoverage(cloudPoint + sunFlat * 0.75, _CloudCoverage, _CloudSoftness);
            coverage *= smoothstep(0.0, 0.06, direction.y) * horizonFade * _CloudDensity;

            // Silver lining, a lit face toward the sun and a cool self-shadowed side.
            float towardSun = max(dot(normalize(vec3(direction.x, max(direction.y, 0.03), direction.z)), sun), 0.0);
            float sunFace = pow(towardSun, 2.2);
            float silver = pow(towardSun, 14.0);
            vec3 cloudLit = mix(_CloudLitColor.rgb, _SunsetHorizonColor.rgb, clamp(twilight * 0.55, 0.0, 1.0));
            vec3 ambient = mix(_CloudShadowColor.rgb, cloudLit, 0.38 + 0.24 * clamp(direction.y, 0.0, 1.0));
            vec3 transmitted = cloudLit * (0.38 + 1.55 * sunFace) * (1.0 - 0.55 * shadowed);
            vec3 cloud = ambient * 0.55 + transmitted;
            cloud += cloudLit * silver * 0.65 * (1.0 - coverage * 0.55);
            cloud *= (_CloudBrightness * lux * GRAPHITE_SKY_NITS_PER_LUX * dayLight);

            // A faint high cirrus deck, softened and stretched by high wind.
            float high = smoothstep(0.62, 0.92, InfinityFBM(cloudPoint * _HighLayerScale + vec3(2.7, 0.5, 5.1)));
            high *= _HighLayer * smoothstep(0.08, 0.40, direction.y) * 0.28;
            vec3 highColor = mix(_CloudLitColor.rgb, _CloudShadowColor.rgb, 0.35) * (lux * GRAPHITE_SKY_NITS_PER_LUX * _CloudBrightness * dayLight);

            vec3 gradient = InfinitySkyGradient(direction, day, twilight);
            vec3 color = gradient * (lux * GRAPHITE_SKY_NITS_PER_LUX * dayLight);
            color = mix(color, cloud, clamp(coverage, 0.0, 1.0));
            color = mix(color, highColor, clamp(high, 0.0, 1.0));

            // A real night: stars fade in as the sky darkens, hide behind clouds and disappear below the horizon.
            float starFade = (1.0 - day) * smoothstep(0.02, 0.22, direction.y) * (1.0 - clamp(coverage, 0.0, 1.0));
            float stars = InfinityStars(direction, 0.0) + InfinityStars(direction, 37.0) * 0.65;
            stars *= (_Stars * (0.4 + 0.6 * _StarAmount)) * starFade;
            float nightLevel = clamp(1.0 - day, 0.0, 1.0);
            color += vec3(0.80, 0.88, 1.0) * (stars * nightLevel * lux * GRAPHITE_SKY_NITS_PER_LUX * 0.0014);

            if (_SunSize > 0.0 && !(Graphite_IsCapture() && Graphite_DirectionalCount() > 0u))
            {
                vec3 hue = sunLux / max(lux, 1e-6);
                color += Graphite_SunDisk(direction, sun, _SunSize, _SunGlow)
                    * hue * (lux * GRAPHITE_SKY_NITS_PER_LUX * GRAPHITE_SUN_DISK_BRIGHTNESS * _SunBrightness)
                    * smoothstep(-0.01, 0.0, direction.y);
            }

            return color * _Tint.rgb * intensity;
        }
        ENDGLSL
    }
}
