// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System.Linq;

using Infinity.Echo;
using Infinity.Editor.GUI;
using Infinity.Editor.GUI.Panels;
using Infinity.Editor.GUI.SceneView;
using Infinity.Runtime;
using Infinity.Runtime.Resources;
using Infinity.Vector;

using Xunit;

namespace Infinity.Editor.Test;

public class FlipbookSceneSpawnTests : EditorTestHarness
{
    [Fact]
    public void SlicedFlipbookFrames_HaveQuadGeometry()
    {
        using var texture = new Texture2D(64, 64);

        Flipbook book = Flipbook.FromSpriteSheet(texture, 2, 2);

        Assert.Equal(4, book.FrameCount);
        foreach (Sprite frame in book.Frames)
        {
            Assert.Equal(4, frame.Vertices.Length);
            Assert.Equal(4, frame.UV.Length);
            Assert.Equal(6, frame.Indices.Length);
        }
    }


    [Fact]
    public void SpawnFlipbook_CreatesOneHierarchyObject()
    {
        var flipbook = new Flipbook("Hero") { DoubleSided = true };
        Assets.CreateAsset(flipbook, "Hero.flipbook");

        var payload = new AssetDragPayload(flipbook.AssetID, "Hero", "Hero.flipbook", typeof(Flipbook));
        HierarchyPanel.SpawnAssetInScene(payload, null, Float3.Zero);

        SceneInstance scene = EditorSceneManager.EditedWorld;
        GameObject hero = Assert.Single(scene.Objects.Where(o => o.Name == "Hero"));
        Assert.Empty(hero.Children.Where(c => c.Name.EndsWith(" (Back)")));
    }

    [Fact]
    public void DoubleSidedBackFace_IsNotSaved_AndDoesNotMultiplyOnReload()
    {
        using var scene = new SceneInstance(SceneMode.Edit);
        var hero = new GameObject("Hero");
        SpriteAnimation animation = hero.AddComponent<SpriteAnimation>();
        animation.AutoCreateRenderer = true;
        animation.AutoCreateBackFace = true;
        animation.DoubleSided = true;
        scene.Add(hero);

        animation.EnsureBackFace();

        GameObject back = Assert.Single(hero.Children.Where(c => c.Name.EndsWith(" (Back)")));
        Assert.True(back.HideFlags.HasFlag(HideFlags.Hide));
        Assert.True(back.HideFlags.HasFlag(HideFlags.DontSave));

        EchoObject tree = scene.ActiveSection.CaptureTree();
        using SceneInstance loaded = SceneInstance.Instantiate(SceneContent.Read(tree), SceneMode.Edit);

        GameObject loadedHero = Assert.Single(loaded.Objects.Where(o => o.Name == "Hero"));
        GameObject loadedBack = Assert.Single(loadedHero.Children.Where(c => c.Name.EndsWith(" (Back)")));
        Assert.True(loadedBack.HideFlags.HasFlag(HideFlags.DontSave));
    }
}
