// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Linq;

using Infinity.Echo;

namespace Infinity.Editor.Migration.Releases;

/// <summary>Infinity 1.2: projects from the old sky and shader set move onto the Infinity Modern sky.</summary>
internal sealed class Release_1_2 : MigrationRelease
{
    public override string Name => "1.2";

    public override MigrationStep[] Steps =>
    [
        new("Old procedural skies become the Infinity Modern sky so 3D scenes keep a sky after upgrading", ModernSky),
    ];

    private const string SceneContentType = "Infinity.Runtime.Resources.SceneContent";
    private const string SceneType = "Infinity.Runtime.Resources.Scene";

    // BuiltInAssets.GuidFor of the old procedural sky and the Infinity Modern sky.
    private static readonly Guid ProceduralSky = new("73295c5c-0e55-4550-ae74-f13cd62796d2");
    private static readonly Guid InfinityModernSky = new("79389717-f585-5d56-b242-3a6b14d14806");

    private static void ModernSky(MigrationContext ctx) => ctx.RewriteEchoAssets(ModernSkyAsset);

    private static EchoObject? ModernSkyAsset(EchoObject echo)
    {
        bool changed = false;
        Visit(echo, ref changed);
        return changed ? echo : null;
    }

    private static void Visit(EchoObject tag, ref bool changed)
    {
        if (tag.TagType == EchoType.List)
        {
            foreach (EchoObject item in tag.List) Visit(item, ref changed);
            return;
        }
        if (tag.TagType != EchoType.Compound) return;

        string? type = TypeName(tag);
        if (type is SceneContentType or SceneType && tag.TryGet("Environment", out EchoObject? environment)
            && environment!.TagType == EchoType.Compound)
            changed |= UpdateEnvironment(environment);

        foreach (string name in tag.GetNames().ToList()) Visit(tag[name], ref changed);
    }

    private static bool UpdateEnvironment(EchoObject environment)
    {
        if (!environment.TryGet("SkyMaterial", out EchoObject? sky) || sky!.TagType != EchoType.Compound) return false;

        // An asset reference is shared, so leave a material asset the user chose alone.
        if (sky.TryGet("$asset", out _)) return false;
        if (!sky.TryGet("_shader", out EchoObject? shader) || shader!.TagType != EchoType.Compound) return false;
        if (!shader.TryGet("$asset", out EchoObject? asset) || asset!.TagType != EchoType.String) return false;
        if (!Guid.TryParse(asset.StringValue, out Guid current) || current != ProceduralSky) return false;

        asset.StringValue = InfinityModernSky.ToString();
        if (sky.TryGet("Name", out EchoObject? name) && name!.TagType == EchoType.String)
            name.StringValue = "Infinity Modern Sky";
        return true;
    }

    private static string? TypeName(EchoObject tag)
    {
        if (!tag.TryGet("$type", out EchoObject? type) || type!.TagType != EchoType.String) return null;
        string value = type.StringValue;
        int comma = value.IndexOf(',');
        return comma < 0 ? value : value[..comma];
    }
}
