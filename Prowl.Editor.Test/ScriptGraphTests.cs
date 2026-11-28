// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System.IO;

using Infinity.Editor.Projects.Scripting;
using Infinity.Runtime;
using Infinity.Runtime.Animation;
using Infinity.Runtime.Graphs;
using Infinity.Vector;

using Xunit;

namespace Infinity.Editor.Test;

public class ScriptGraphTests
{
    [Fact]
    public void DefaultGraph_CompilesToLoadableAssembly()
    {
        var graph = new ScriptGraph("Smoke Graph");
        GraphNodeRecord start = graph.AddNode(ScriptGraphNodes.OnStart, Float2.Zero);
        GraphNodeRecord log = graph.AddNode(ScriptGraphNodes.Log, new Float2(240f, 0f));
        start.PropertyInputs["Next"] = log.Id;

        string source = graph.ToCSharp();
        Assert.Contains("public sealed class", source);
        Assert.Contains("Debug.Log", source);

        Assert.True(ScriptGraphCompiler.Compile(graph, out string message), message);
        Assert.True(File.Exists(graph.AssemblyPath), message);

        var host = new GameObject("Graph Host");
        var runner = host.AddComponent<ScriptGraphRunner>();
        runner.Graph = graph;
        runner.Reload();
        Assert.True(runner.IsRunning);
    }


    [Fact]
    public void NewMathFlowAndRotationNodes_Compile()
    {
        var graph = new ScriptGraph("Extra Nodes");
        GraphNodeRecord start = graph.AddNode(ScriptGraphNodes.OnStart, Float2.Zero);
        GraphNodeRecord sequence = graph.AddNode(ScriptGraphNodes.Sequence, new Float2(200f, 0f));
        GraphNodeRecord log = graph.AddNode(ScriptGraphNodes.Log, new Float2(400f, -80f));
        GraphNodeRecord setRotation = graph.AddNode(ScriptGraphNodes.SetRotation, new Float2(400f, 80f));
        GraphNodeRecord getRotation = graph.AddNode(ScriptGraphNodes.GetRotation, new Float2(200f, 160f));
        GraphNodeRecord abs = graph.AddNode(ScriptGraphNodes.Abs, new Float2(200f, 260f));
        GraphNodeRecord value = graph.AddNode(ScriptGraphNodes.Float, new Float2(0f, 260f));

        start.PropertyInputs["Next"] = sequence.Id;
        sequence.PropertyInputs["First"] = log.Id;
        sequence.PropertyInputs["Second"] = setRotation.Id;
        setRotation.Inputs[1].Node = getRotation.Id;
        abs.Inputs[0].Node = value.Id;
        log.Inputs[1].Node = abs.Id;

        string source = graph.ToCSharp();
        Assert.Contains("ScriptGraphOps.Abs", source);
        Assert.Contains("Transform.Rotation", source);

        Assert.True(ScriptGraphCompiler.Compile(graph, out string message), message);
    }

    [Fact]
    public void KeyUpAndMathNodes_GenerateExpectedCode()
    {
        var graph = new ScriptGraph("Key Up Graph");
        GraphNodeRecord keyUp = graph.AddNode(ScriptGraphNodes.OnKeyUp, Float2.Zero);
        GraphNodeRecord log = graph.AddNode(ScriptGraphNodes.Log, new Float2(220f, 0f));
        keyUp.PropertyInputs["Next"] = log.Id;

        GraphNodeRecord remap = graph.AddNode(ScriptGraphNodes.Remap, new Float2(0f, 160f));
        GraphNodeRecord normalize = graph.AddNode(ScriptGraphNodes.NormalizeVector, new Float2(0f, 320f));
        GraphNodeRecord vector = graph.AddNode(ScriptGraphNodes.Vector3, new Float2(-220f, 320f));
        normalize.Inputs[0].Node = vector.Id;
        remap.Inputs[0].Node = normalize.Id;
        log.Inputs[1].Node = remap.Id;

        string source = graph.ToCSharp();
        Assert.Contains("Input.GetKeyUp", source);
        Assert.Contains("ScriptGraphOps.Remap", source);
        Assert.Contains("ScriptGraphOps.Normalize", source);
    }

    [Fact]
    public void NewMaterialNodes_CompileToShaderSource()
    {
        var graph = new MaterialGraph("UV Material");
        GraphNodeRecord output = graph.AddNode(MaterialGraphNodes.Output, Float2.Zero);
        GraphNodeRecord checker = graph.AddNode(MaterialGraphNodes.Checker, new Float2(-240f, 0f));
        output.Inputs[0].Node = checker.Id;

        string source = graph.ToShaderSource();
        Assert.Contains("mix(", source);
        Assert.Contains("floor(", source);
    }

    [Fact]
    public void MaterialGraph_GeneratesSurfaceAndPostProcessSource()
    {
        var graph = new MaterialGraph("Smoke Material");
        GraphNodeRecord output = graph.AddNode(MaterialGraphNodes.Output, Float2.Zero);
        GraphNodeRecord color = graph.AddNode(MaterialGraphNodes.ConstColor, new Float2(-240f, 0f));
        output.Inputs[0].Node = color.Id;

        string surface = graph.ToShaderSource();
        Assert.Contains("Surface \"Lit\"", surface);
        Assert.Contains("p.baseColor", surface);

        graph.PostProcess = true;
        string post = MaterialGraphCompiler.CompilePostProcessFragment(graph);
        Assert.Contains("outColor", post);
    }

    [Fact]
    public void QuaternionApi_IsAFirstClassPin()
    {
        Assert.Equal(ScriptPinKind.Quaternion, ScriptGraphApiCatalog.KindOf(typeof(Quaternion)));

        var graph = new ScriptGraph("Rotation Graph");
        graph.Variables.Add(new ScriptGraphVariable
        {
            Name = "rotation",
            Type = ScriptPinKind.Quaternion,
            Vector = new Float3(10f, 20f, 30f),
        });

        string source = graph.ToCSharp();
        Assert.Contains("Quaternion rotation = Quaternion.FromEuler", source);
        Assert.Contains("10", source);
        Assert.Contains("30", source);

        Quaternion value = ScriptGraphOps.ToQuat(new Float3(0f, 90f, 0f));
        Assert.Equal(90f, Quaternion.ToEuler(value).Y, 1);
    }
}
