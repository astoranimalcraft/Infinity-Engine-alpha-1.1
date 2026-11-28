// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.DIK;
using Infinity.Editor.Core;
using Infinity.Editor.GUI;
using Infinity.Editor.Theming;
using Infinity.OrigamiUI;
using Infinity.PaperUI;
using Infinity.PaperUI.LayoutEngine;
using Infinity.Runtime;

namespace Infinity.Editor.GUI.Panels;

/// <summary>
/// Inspector for every <see cref="BsodOptions"/> field, with Start and Stop buttons. The same options
/// object is read by the API, so a value edited here behaves exactly like one set from a script.
/// </summary>
public class BsodSettingsPanel : DockPanel
{
    [MenuItem("Tools/DIK/BSOD Settings", priority: 0)]
    private static void Open() => EditorApplication.Instance?.OpenPanel<BsodSettingsPanel>();

    public override string Title => "BSOD Simulator";
    public override string Icon => EditorIcons.Skull;

    private readonly BsodOptions _options = new();
    private BsodSimulator? _simulator;

    public override void OnGUI(Paper paper, float width, float height)
    {
        const float toolbar = 64f;
        using (paper.Column("bsod_root").Width(width).Height(height).Padding(8, 8, 0, 0).Gap(6).Enter())
        {
            using (paper.Row("bsod_toolbar").Width(UnitValue.Stretch()).Height(toolbar - 12).Gap(6).Enter())
            {
                Origami.Button(paper, "bsod_start", $"{EditorIcons.Play}  Start", Start).Primary().Show();
                Origami.Button(paper, "bsod_stop", $"{EditorIcons.Stop}  Stop", Stop).Show();
                paper.Box("bsod_state").Width(UnitValue.Stretch()).Height(UnitValue.Stretch())
                    .Text(_simulator is { IsRunning: true } ? "Simulation running" : "Idle", EditorTheme.DefaultFont)
                    .TextColor(EditorTheme.Ink300).FontSize(EditorTheme.FontSizeSmall)
                    .Alignment(TextAlignment.MiddleRight).IsNotInteractable();
            }

            Origami.ScrollView(paper, "bsod_scroll", width - 16, height - toolbar - 8).Body(() =>
            {
                using (paper.Column("bsod_fields").Width(UnitValue.Stretch()).Height(UnitValue.Auto).Gap(2).Enter())
                    PropertyGridUtils.Draw(paper, "bsod_grid", _options);
            });
        }
    }

    private void Start()
    {
        _simulator?.Dispose();
        _simulator = new BsodSimulator(_options);
        _simulator.Start();
    }

    private void Stop()
    {
        _simulator?.Stop();
        _simulator?.Dispose();
        _simulator = null;
    }
}
