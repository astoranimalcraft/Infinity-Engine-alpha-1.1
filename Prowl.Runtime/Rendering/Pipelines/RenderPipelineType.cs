namespace Infinity.Runtime.Rendering.Pipelines;

public enum RenderPipelineType
{
    /// <summary>The original Prowl rendering path, shown as Prowl Pipeline Legacy.</summary>
    [global::Infinity.Runtime.InspectorName("Prowl Pipeline Legacy")]
    Legacy = 0,

    [global::Infinity.Runtime.InspectorName("Infinity Modern Pipeline")]
    InfinityModern = 1
}
