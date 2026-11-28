// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;
using System.Threading;

using Infinity.Echo;
using Infinity.Graphite.Rendering;
using Infinity.Runtime.Rendering;
using Infinity.Runtime.Rendering.Pipelines.Infinity;
using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>What a camera shows behind the scene.</summary>
public enum CameraBackground
{
    Skybox,
    Color,

    /// <summary>
    /// The cameras drawn before it into the same target, a lower <see cref="Camera.Depth"/>, for cameras stacked over
    /// others such as a first person weapon or world space UI.
    /// </summary>
    None,
}

/// <summary>Which headset eyes a camera renders to while XR is running.</summary>
[Flags]
public enum StereoTargetEyeMask
{
    None = 0,
    Left = 1,
    Right = 2,
    Both = Left | Right,
}

/// <summary>How one render of a camera goes, beyond the camera's own settings.</summary>
public struct CameraRenderOptions
{
    /// <summary>Where the camera draws when it has no <see cref="Camera.Target"/>, null for the window.</summary>
    public RenderTexture? FallbackTarget;

    /// <summary>Draws the gizmos and Debug.Draw shapes queued this frame.</summary>
    public bool DisplayGizmos;

    /// <summary>What the view is for, which decides the features that run on it.</summary>
    public ViewKind Kind;

    /// <summary>Features drawn on this render only, after the camera's effects.</summary>
    public IReadOnlyList<RenderFeature>? Features;

    /// <summary>Views that must draw before this one, such as ones whose targets it samples.</summary>
    public RenderView[]? DependsOn;

    /// <summary>Global axis values for this render alone, such as a debug view's GRAPHITE_DEBUG.</summary>
    public GlobalKeyword[]? Keywords;

    /// <summary>
    /// A view of the caller's own, for a preview of the camera such as the editor's. The render draws the whole of
    /// <see cref="FallbackTarget"/> at its aspect, even when the camera has a <see cref="Camera.Target"/>, and keeps its
    /// history in this view. The camera's screen size, aspect and own views stay as its last real render left them.
    /// It always draws through the forward path, whatever <see cref="Graphics.CameraPipeline"/> is.
    /// </summary>
    public RenderView? View;
}

/// <summary>
/// How cameras become views of a frame. Prowl's own, <see cref="ForwardCameraPipeline"/>, draws each camera as a Graphite
/// view running the world's features and the camera's effects. A pipeline of another design builds each camera's view
/// with <see cref="Camera.BuildView"/> and adds it with features of its own. Set it on <see cref="Graphics.CameraPipeline"/>.
/// </summary>
public abstract class CameraPipeline
{
    /// <summary>Adds a camera's render to this frame. Main thread.</summary>
    public abstract void Render(Camera camera, in CameraRenderOptions options);
}

/// <summary>Prowl's forward pipeline: each camera a Graphite view with the world's features and the camera's effects.</summary>
public sealed class ForwardCameraPipeline : CameraPipeline
{
    public override void Render(Camera camera, in CameraRenderOptions options) => camera.RenderForward(options);
}

[AddComponentMenu("Rendering/Camera")]
[ComponentIcon("")] // Camera
public class Camera : Component
{
    /// <summary>Draws the effects of the volumes the camera listens to and of its base profile.</summary>
    public bool PostProcessing = true;

    /// <summary>
    /// Applies the camera's volumes without entering their boxes. Leave it off and the camera or its
    /// <see cref="VolumeTrigger"/> must be inside a local volume for that volume's post processing to run.
    /// </summary>
    [Tooltip("Marque para o pós-processamento dos volumes locais aparecer sem a câmera entrar no volume. Desmarcado, a câmera ou o Volume Trigger precisa entrar na caixa.")]
    [ShowIf(nameof(PostProcessing))]
    public bool ApplyVolumesOutsideTheirBounds;

    /// <summary>The camera's own effects, under every volume: an asset, or a profile embedded in the scene.</summary>
    public VolumeProfile? Profile;

    /// <summary>The layers of the volumes the camera listens to.</summary>
    public LayerMask VolumeMask = LayerMask.Everything;

    /// <summary>Where local volumes are measured from, the camera itself when empty.</summary>
    public GameObject? VolumeTrigger;

    public AntiAliasingMode AntiAliasing = AntiAliasingMode.None;
    [ShowIf(nameof(UsesFxaa))] public FxaaSettings Fxaa = new();
    [ShowIf(nameof(UsesSmaa))] public SmaaSettings Smaa = new();
    [ShowIf(nameof(UsesTaa))] public TaaSettings Taa = new();

    /// <summary>
    /// Renders into 16 bit float colour, which a <see cref="Rendering.Tonemapping"/> volume component maps to the display.
    /// Off renders into 8 bit sRGB, where light above 1 clips.
    /// </summary>
    public bool HDR = true;

    private bool UsesFxaa => AntiAliasing == AntiAliasingMode.FXAA;
    private bool UsesSmaa => AntiAliasing == AntiAliasingMode.SMAA;
    private bool UsesTaa => AntiAliasing == AntiAliasingMode.TAA;
    private bool UsesBackgroundColor => Background == CameraBackground.Color;

    [SerializeField] private CameraBackground background = CameraBackground.Skybox;

    /// <summary>What the camera clears to before drawing. None draws over what is there and is never the main camera.</summary>
    public CameraBackground Background
    {
        get => background;
        set { background = value; MainCameraChanged(); }
    }

    [ShowIf(nameof(UsesBackgroundColor))] public Color BackgroundColor = new(0f, 0f, 0f, 1f);
    public LayerMask CullingMask = LayerMask.Everything;

    /// <summary>
    /// Draws only renderables inside the camera frustum. Turn it off to inspect a scene from a camera that should
    /// see everything; the default is on.
    /// </summary>
    public bool EnableFrustumCulling = true;

    /// <summary>Draws the frustum lines in the game view as well as the scene view. Pair it with a Frustum Debug component.</summary>
    public bool DrawFrustumInGame;

    public enum ProjectionType { Perspective, Orthographic }
    public ProjectionType ProjectionMode = ProjectionType.Perspective;

    public float FieldOfView = 60f;

    /// <summary>
    /// Half the height of the orthographic view, in world units, so the view spans twice this from
    /// top to bottom and as much across as the target's aspect calls for.
    /// </summary>
    public float OrthographicSize = 5f;
    public float NearClipPlane = 0.1f;

    /// <summary>The farthest distance the camera draws and effects such as fog and shadows reach.</summary>
    public float FarClipPlane = 100f;

    /// <summary>The part of the target the camera draws into, as x, y, width and height from 0 to 1, y down from the top.</summary>
    public Float4 ViewportRect = new(0, 0, 1, 1);

    [SerializeField] private int depth = -1;

    /// <summary>Cameras draw lowest depth first, each over the ones before.</summary>
    public int Depth
    {
        get => depth;
        set { depth = value; MainCameraChanged(); }
    }

    /// <summary>
    /// The main camera of <see cref="SceneInstance.Active"/>, the scene whose code is running: the enabled camera with the
    /// highest <see cref="Depth"/> that draws to the screen. Null when there is none.
    /// </summary>
    public static Camera? Main => Resources.SceneInstance.Active.MainCamera;

    /// <summary>
    /// The render texture asset this camera draws into. None means it draws wherever the render it takes part in is
    /// going: the window in a player, the Game View or scene view texture in the editor.
    /// <para>
    /// A texture shown in the world by an Unlit material is light that the viewing camera exposes and tonemaps again. For a
    /// feed that should match the view around it, draw into a float target with no tonemapping or auto exposure at a fixed
    /// <see cref="EV100"/>, and set the material's emission_luminance to 1.2 times 2 to that EV100, which gives back the
    /// nits the camera saw. For a screen that shows a finished picture, draw into an sRGB target with tonemapping and set
    /// emission_luminance to the screen's brightness, about 200 to 1000 nits, which reads dim in daylight as a real one does.
    /// </para>
    /// </summary>
    public RenderTexture? Target
    {
        get => target;
        set { target = value; MainCameraChanged(); }
    }

    [SerializeField] private RenderTexture? target;

    // Moves whenever which camera is main could have changed, so each world finds it again only then.
    internal static int MainVersion => s_mainVersion;

    private static int s_mainVersion;

    internal static void MainCameraChanged() => Interlocked.Increment(ref s_mainVersion);

    public override void OnValidate() => MainCameraChanged();

    public override void OnAfterDeserialize() => MainCameraChanged();

    /// <summary>Resolution the camera renders at against its target, presented scaled to fit, times the quality level's.</summary>
    public float RenderScale = 1.0f;

    /// <summary>
    /// The exposure value at ISO 100 the camera sees light at, which lux, candela and nits are scaled by before they are
    /// drawn: about 15 for a sunny day, 12 for an overcast one, 7 indoors and 0 or lower at night. An Auto Exposure volume
    /// component takes over from it after the first frame.
    /// </summary>
    public float EV100 = 14f;

    /// <summary>
    /// The headset eyes this camera renders while XR is running. A perspective camera with no <see cref="Target"/>
    /// renders both eyes from its transform, which stands for the head, into the headset.
    /// </summary>
    public StereoTargetEyeMask StereoTargetEye = StereoTargetEyeMask.Both;

    public bool IsOrthographic => ProjectionMode == ProjectionType.Orthographic;

    private float _aspect;
    private bool _customAspect;

    /// <summary>Whether <see cref="Aspect"/> was set by hand rather than taken from the target.</summary>
    internal bool HasCustomAspect => _customAspect;
    private Float4x4 _projectionMatrix;
    private bool _customProjectionMatrix;

    [SerializeIgnore, NonSerialized, NotHeld] private readonly List<RenderView> _views = [];
    [SerializeIgnore, NonSerialized, NotHeld] private RenderView? _stereoView;
    [SerializeIgnore, NonSerialized, NotHeld] private ulong _viewsFrame = ulong.MaxValue;
    [SerializeIgnore, NonSerialized, NotHeld] private int _viewsUsed;
    [SerializeIgnore, NonSerialized, NotHeld] private readonly ExtensionSet<RenderFeature> _features = new();
    [SerializeIgnore, NonSerialized, NotHeld] private readonly ExtensionSet<RenderFeature> _previewFeatures = new();
    [SerializeIgnore, NonSerialized, NotHeld] private readonly List<RenderFeature> _activeFeatures = [];
    [SerializeIgnore, NonSerialized, NotHeld] private VolumeStack? _volumes;
    [SerializeIgnore, NonSerialized, NotHeld] private AntiAliasingFeatures? _antiAliasing;
    [NonSerialized, NotHeld] private readonly Dictionary<Type, object> _renderData = [];

    /// <summary>
    /// Data kept for this camera from one render to the next. One value per type, made by <paramref name="create"/>
    /// on first use and disposed with the camera.
    /// </summary>
    public T GetRenderData<T>(Func<T> create) where T : class
    {
        if (_renderData.TryGetValue(typeof(T), out object? data)) return (T)data;
        T made = create();
        _renderData[typeof(T)] = made;
        return made;
    }

    /// <summary>Disposes and forgets the render data of type <typeparamref name="T"/>, made again on its next use.</summary>
    public void ReleaseRenderData<T>() where T : class
    {
        if (_renderData.Remove(typeof(T), out object? data) && data is IDisposable disposable)
            disposable.Dispose();
    }

    internal override void JoinWorld(SceneInstance world)
    {
        if (!world.Cameras.Contains(this)) world.Cameras.Add(this);
        MainCameraChanged();
    }

    internal override void LeaveWorld(SceneInstance world)
    {
        world.Cameras.Remove(this);
        MainCameraChanged();
    }

    protected override void OnDispose()
    {
        foreach (object data in _renderData.Values)
        {
            try { (data as IDisposable)?.Dispose(); }
            catch (Exception e) { Debug.LogError($"Disposing render data of camera '{Name}' threw: {e.Message}"); }
        }
        _renderData.Clear();
        ReleaseVolumes();
        ReleaseViews();
        base.OnDispose();
    }

    /// <summary>The width the camera last rendered at, in pixels.</summary>
    public uint PixelWidth { get; private set; }

    /// <summary>The height the camera last rendered at, in pixels.</summary>
    public uint PixelHeight { get; private set; }

    public float Aspect
    {
        get => _aspect;
        set
        {
            _aspect = value;
            _customAspect = true;
        }
    }

    /// <summary>
    /// The projection matrix, depth 0 at the near plane to 1 at the far plane. Setting it overrides the projection
    /// computed from the field of view, aspect and clip planes.
    /// </summary>
    public Float4x4 ProjectionMatrix
    {
        get => _projectionMatrix;
        set
        {
            _projectionMatrix = value;
            _customProjectionMatrix = true;
        }
    }

    /// <summary>The world to view matrix of the camera's transform.</summary>
    public Float4x4 ViewMatrix => Float4x4.CreateLookTo(Transform.Position, Transform.Forward, Transform.Up);

    /// <summary>The volume settings blended for this camera on its last render.</summary>
    public VolumeStack Volumes => _volumes ??= new VolumeStack();

    /// <summary>Blends the volumes at the camera's trigger into <see cref="Volumes"/>.</summary>
    public void ResolveVolumes()
    {
        Float3 at = VolumeTrigger.IsValid() ? VolumeTrigger.Transform.Position : Transform.Position;
        Volumes.Resolve(GameObject.IsValid() ? GameObject.Scene : null, at, VolumeMask, Profile, ApplyVolumesOutsideTheirBounds);
    }

    /// <summary>Turns the camera's post-processing on or off.</summary>
    public void SetPostProcessing(bool enabled) => PostProcessing = enabled;

    /// <summary>Applies local volumes without the camera entering their boxes.</summary>
    public void SetApplyVolumesOutsideBounds(bool applyOutside) => ApplyVolumesOutsideTheirBounds = applyOutside;

    /// <summary>Sets the object local volumes are measured from, usually the player.</summary>
    public void SetVolumeTrigger(GameObject? trigger) => VolumeTrigger = trigger;

    /// <summary>Sets which layers of volumes the camera listens to.</summary>
    public void SetVolumeMask(LayerMask mask) => VolumeMask = mask;

    /// <summary>Sets the camera's own base profile, under every scene volume.</summary>
    public void SetProfile(VolumeProfile? profile) => Profile = profile;

    /// <summary>The blended component of a type from the last resolve.</summary>
    public T? GetVolume<T>() where T : VolumeComponent => Volumes.Get<T>();

    /// <summary>Whether an effect type runs after the last resolve.</summary>
    public bool IsVolumeActive<T>() where T : VolumeComponent => Volumes.IsActive<T>();

    /// <summary>Blends the volumes now and returns this camera's stack.</summary>
    public VolumeStack RefreshVolumes()
    {
        ResolveVolumes();
        return Volumes;
    }

    /// <summary>Frees the camera's effect features and forgets its blended components, made again on the next render.</summary>
    public void ReleaseVolumes()
    {
        _volumes?.Dispose();
        _volumes = null;
        _antiAliasing?.Dispose();
        _antiAliasing = null;
    }

    public override void DrawGizmos()
    {
        if (GameObject.HideFlags.HasFlag(HideFlags.NoGizmos)) return;

        Texture2D icon = Texture2D.LoadDefault(DefaultTexture.IconCamera);
        if (icon.IsValid()) Debug.DrawIcon(icon, Transform.Position, 0.5f, Color.White);
    }

    /// <summary>
    /// Draws the camera frustum only while the camera is selected. The icon stays in <see cref="DrawGizmos"/> so an
    /// unselected camera is still easy to find, while the selected one shows exactly what it sees, near and far.
    /// </summary>
    public override void DrawGizmosSelected()
    {
        if (GameObject.HideFlags.HasFlag(HideFlags.NoGizmos)) return;

        // The aspect of the camera's last render, 16:9 before it has rendered.
        float aspect = _aspect > 0 ? _aspect : 16f / 9f;
        Float4x4 viewProjectionMatrix = GetProjectionMatrix(aspect) * ViewMatrix;

        Frustum frustum = Frustum.FromMatrix(viewProjectionMatrix);
        Float3[] corners = frustum.GetCorners();

        // Corner indices from GetCorners():
        // 0: Near-Left-Bottom,  1: Near-Right-Bottom,  2: Near-Left-Top,  3: Near-Right-Top
        // 4: Far-Left-Bottom,   5: Far-Right-Bottom,   6: Far-Left-Top,   7: Far-Right-Top

        Color nearColor = new(0.30f, 0.80f, 1f, 1f);
        Color farColor = new(0.75f, 0.55f, 1f, 0.9f);
        Color edgeColor = new(0.45f, 0.65f, 1f, 0.85f);

        Debug.DrawLine(corners[0], corners[1], nearColor);
        Debug.DrawLine(corners[1], corners[3], nearColor);
        Debug.DrawLine(corners[3], corners[2], nearColor);
        Debug.DrawLine(corners[2], corners[0], nearColor);

        Debug.DrawLine(corners[4], corners[5], farColor);
        Debug.DrawLine(corners[5], corners[7], farColor);
        Debug.DrawLine(corners[7], corners[6], farColor);
        Debug.DrawLine(corners[6], corners[4], farColor);

        Debug.DrawLine(corners[0], corners[4], edgeColor);
        Debug.DrawLine(corners[1], corners[5], edgeColor);
        Debug.DrawLine(corners[2], corners[6], edgeColor);
        Debug.DrawLine(corners[3], corners[7], edgeColor);

        // The look direction and up axis make a camera that is nearly edge-on to the view still readable.
        Float3 position = Transform.Position;
        Debug.DrawLine(position, position + Transform.Forward * 1.25f, Color.Yellow);
        Debug.DrawLine(position, position + Transform.Up * 0.75f, new Color(0.45f, 1f, 0.45f, 1f));
    }

    /// <summary>
    /// Adds this camera's view to the frame through <see cref="Graphics.CameraPipeline"/>: the scene seen from the camera,
    /// drawn into its target with its effects. Nothing headless.
    /// </summary>
    public void Render(in CameraRenderOptions options = default)
    {
        using SceneInstance.SceneScope active = EnterOwnWorld();
        using Diagnostics.FrameStatScope stats = Diagnostics.FrameStats.Render.Scope();
        // A preview always draws through the forward path: a custom pipeline knows nothing of the caller's view, and
        // would overwrite the camera's screen size and history with the preview's.
        if (options.View != null) RenderForward(options);
        else Graphics.CameraPipeline.Render(this, options);
    }

    /// <summary>
    /// Tells the next frame the camera jumped, like a teleport or a scene switch, so motion and every effect's history
    /// start over instead of smearing the old view into the new one.
    /// </summary>
    public void Cut()
    {
        foreach (RenderView view in _views) view.Cut();
        _stereoView?.Cut();
        CutCount++;
    }

    /// <summary>How many times <see cref="Cut"/> has been called, so a caller's own view (a preview's) can cut too.</summary>
    internal int CutCount { get; private set; }

    /// <summary>Frees the camera's Graphite views, which keep its history, made again on its next render.</summary>
    public void ReleaseViews()
    {
        foreach (RenderView view in _views) view.Dispose();
        _views.Clear();
        _stereoView?.Dispose();
        _stereoView = null;
    }

    internal void RenderForward(in CameraRenderOptions options)
    {
        if (Graphics.Renderer == null || !GameObject.IsValid() || !GameObject.Scene.IsValid()) return;
        SceneInstance scene = GameObject.Scene;
        scene.Rendering.Sync();
        RenderWorld? world = scene.Rendering.World;
        if (world == null) return;

        if (options.View != null)
        {
            RenderTexture? into = options.FallbackTarget;
            if (into.IsNotValid()) return;
            float aspect = _customAspect ? _aspect : into.Width / (float)Maths.Max(1, into.Height);
            RenderView preview = BuildViewInto(world, into.Framebuffer, options.Kind, options.View, aspect);
            if (options.DependsOn != null) preview.DependsOn.AddRange(options.DependsOn);
            // Its own set: the camera's is held by the view the game drew it into this frame.
            preview.Features = BuildFeatures(options.Features, _previewFeatures);
            preview.Keywords = InfinityPipelineKeywords.Combine(options.Keywords);
            Graphics.AddView(preview);
            return;
        }

        RenderTexture? target = UpdateRenderData(options.FallbackTarget);
        RenderTexture? window = Graphics.WindowTarget;
        Graphite.Framebuffer? framebuffer = target.IsValid() ? target.Framebuffer : window.IsValid() ? window.Framebuffer : null;

        if (options.Kind == ViewKind.Game && XR.ShouldRenderStereo(this))
        {
            if (XR.ClaimEyes(this, out Graphite.Framebuffer eyes))
            {
                RenderView stereo = BuildView(world, eyes, options.Kind);
                stereo.Features = BuildFeatures(options.Features);
                stereo.Keywords = InfinityPipelineKeywords.Combine(options.Keywords);
                Graphics.AddView(stereo);
            }
            if (framebuffer != null) XR.MirrorEyes(this, framebuffer);
            return;
        }

        if (framebuffer == null) return;

        RenderView view = BuildView(world, framebuffer, options.Kind);
        XR.CoverMirror(framebuffer, view.Viewport);
        if (options.DependsOn != null) view.DependsOn.AddRange(options.DependsOn);
        bool gizmos = (options.DisplayGizmos && Application.IsEditor) || DrawFrustumInGame || Debug.RuntimeGizmos;
        view.Features = BuildFeatures(gizmos ? WithGizmos(options.Features) : options.Features);
        view.Keywords = InfinityPipelineKeywords.Combine(options.Keywords);
        if (gizmos)
            Debug.SubmitGizmos(GameObject.Scene, world, force: true);
        Graphics.AddView(view);
    }

    /// <summary>
    /// The camera's view drawing into <paramref name="framebuffer"/>, set up without effects, for hosts that draw a camera
    /// their own way, such as XR or a preview. The camera owns it. Each render of the camera in one frame gets a view of
    /// its own, in the order it renders, so each keeps its own history.
    /// </summary>
    public RenderView BuildView(RenderWorld world, Graphite.Framebuffer framebuffer, ViewKind kind = ViewKind.Game)
        => BuildViewInto(world, framebuffer, kind, null, _aspect);

    // Into a caller's view (a preview), the view covers the whole target at the given aspect.
    private RenderView BuildViewInto(RenderWorld world, Graphite.Framebuffer framebuffer, ViewKind kind, RenderView? into, float aspect)
    {
        bool stereo = into == null && framebuffer.ViewCount == 2;
        RenderView view = into ?? (stereo ? _stereoView ??= Graphics.Renderer!.CreateView(world, Name) : NextView(world));
        Float3 position = Transform.Position;
        view.World = world;
        view.Target = framebuffer;
        view.CullingMask = (uint)CullingMask.Mask;
        view.EnableCulling = EnableFrustumCulling;
        // A preview has no cameras drawn under it, so an overlay camera's clears to black rather than drawing over undefined pixels.
        bool previewOverlay = into != null && Background == CameraBackground.None;
        World2DSettings? world2D = World2DSettings.For(GameObject.Scene);
        // The editor's front-on 2D mode only affects the Scene view; a Game or XR view keeps its sky.
        bool flatWorld = (world2D.IsValid() && world2D!.HideSky)
            || (World2DSettings.EditorView2D && kind == ViewKind.SceneView)
            || GameObject.GetComponent<Camera2D>().IsValid();
        Color flatColor = world2D.IsValid() ? world2D.BackgroundColor : World2DSettings.DefaultBackgroundColor;
        // An explicit Camera Color wins over the 2D world's default, so a game camera can use its own
        // backdrop while the Scene view keeps the world's neutral 2D grey.
        Float4 clearColor = Background == CameraBackground.Color ? BackgroundColor.ToFloat4()
            : flatWorld ? flatColor.ToFloat4()
            : Background == CameraBackground.Skybox ? GameObject.Scene.Environment.SkyColor.ToFloat4()
            : previewOverlay ? new Float4(0, 0, 0, 1) : BackgroundColor.ToFloat4();
        view.ClearColor = clearColor;
        // A 2D world is flat: no sky, no procedural horizon and no cloud layer behind the sprites.
        view.Sky = !flatWorld && Background == CameraBackground.Skybox && GameObject.Scene.Rendering.HasSky;
        view.Overlay = Background == CameraBackground.None && !previewOverlay;
        view.Kind = kind;
        view.Viewport = stereo || into != null ? new Float4(0, 0, 1, 1) : ClampViewport(ViewportRect);
        view.RenderScale = Maths.Clamp(RenderScale * QualitySettings.Active.RenderScale, 0.1f, 2.0f);
        view.EV100 = EV100;
        view.Ldr = !HDR;
        view.Order = Depth;
        view.Features = null;
        view.Keywords = InfinityPipelineKeywords.Combine(null);
        view.DependsOn.Clear();

        // A two layer target is the headset's eyes, each layer drawn from its eye with the camera as the head
        if (stereo)
        {
            view.Camera = new ViewCamera([EyeLayer(XR.GetEyeView(XR.EyeDrawnInLayer(this, 0))), EyeLayer(XR.GetEyeView(XR.EyeDrawnInLayer(this, 1)))], NearClipPlane, FarClipPlane);
            return view;
        }
        view.Camera = new ViewCamera(new ViewLayer
        {
            View = Float4x4.CreateLookTo(Float3.Zero, Transform.Forward, Transform.Up),
            Projection = GraphiteProjection(aspect),
            Position = new Double3(position.X, position.Y, position.Z),
        }, NearClipPlane, FarClipPlane);
        return view;
    }

    private RenderView NextView(RenderWorld world)
    {
        if (_viewsFrame != Graphics.FrameIndex)
        {
            _viewsFrame = Graphics.FrameIndex;
            _viewsUsed = 0;
        }
        if (_viewsUsed == _views.Count) _views.Add(Graphics.Renderer!.CreateView(world, Name));
        return _views[_viewsUsed++];
    }

    private ViewLayer EyeLayer(in XRView eye)
    {
        Float3 position = Transform.TransformPoint(eye.Position);
        Quaternion rotation = Transform.Rotation * eye.Rotation;
        float width = eye.TanRight - eye.TanLeft, height = eye.TanUp - eye.TanDown;
        return new ViewLayer
        {
            View = Float4x4.CreateLookTo(Float3.Zero, Quaternion.Forward(rotation), Quaternion.Up(rotation)),
            Projection = new Float4x4(
                new Float4(2f / width, 0, 0, 0),
                new Float4(0, 2f / height, 0, 0),
                new Float4(-(eye.TanRight + eye.TanLeft) / width, -(eye.TanUp + eye.TanDown) / height, 0, 1),
                new Float4(0, 0, Maths.Max(NearClipPlane, 0.0001f), 0)),
            Position = new Double3(position.X, position.Y, position.Z),
        };
    }

    internal static Float4 ClampViewport(Float4 rect)
    {
        float x = Maths.Clamp(rect.X, 0, 0.999f), y = Maths.Clamp(rect.Y, 0, 0.999f);
        return new Float4(x, y, Maths.Clamp(rect.Z, 0.001f, 1 - x), Maths.Clamp(rect.W, 0.001f, 1 - y));
    }

    /// <summary>
    /// The projection Graphite draws with: reversed depth, 1 at the near plane falling toward 0 into the distance, with
    /// no far plane for a perspective camera. A hand set projection is turned around to match.
    /// </summary>
    private Float4x4 GraphiteProjection(float aspect)
    {
        if (_customProjectionMatrix)
        {
            Float4x4 p = _projectionMatrix;
            p.c0.Z = p.c0.W - p.c0.Z;
            p.c1.Z = p.c1.W - p.c1.Z;
            p.c2.Z = p.c2.W - p.c2.Z;
            p.c3.Z = p.c3.W - p.c3.Z;
            return p;
        }
        return ReversedProjection(aspect);
    }

    private Float4x4 ReversedProjection(float aspect)
    {
        float near = Maths.Max(NearClipPlane, 0.0001f);
        if (IsOrthographic)
        {
            float far = Maths.Max(FarClipPlane, near + 0.001f);
            float height = Maths.Max(OrthographicSize, 0.0001f);
            float range = 1f / (far - near);
            return new Float4x4(
                new Float4(1f / (height * aspect), 0, 0, 0),
                new Float4(0, 1f / height, 0, 0),
                new Float4(0, 0, -range, 0),
                new Float4(0, 0, far * range, 1));
        }

        float fov = Maths.Clamp(FieldOfView, 1f, 179f);
        float y = 1f / Maths.Tan(Maths.ToRadians(fov) * 0.5f);
        return new Float4x4(
            new Float4(y / aspect, 0, 0, 0),
            new Float4(0, y, 0, 0),
            new Float4(0, 0, 0, 1),
            new Float4(0, 0, near, 0));
    }

    // The features of the blended volumes and the anti aliasing, then the render's own
    private ExtensionSet<RenderFeature> BuildFeatures(IReadOnlyList<RenderFeature>? extra) => BuildFeatures(extra, _features);

    private readonly List<RenderFeature> _withGizmos = [];

    private List<RenderFeature> WithGizmos(IReadOnlyList<RenderFeature>? extra)
    {
        _withGizmos.Clear();
        if (extra != null) _withGizmos.AddRange(extra);
        _withGizmos.Add(Debug.GizmoFeature);
        return _withGizmos;
    }

    private ExtensionSet<RenderFeature> BuildFeatures(IReadOnlyList<RenderFeature>? extra, ExtensionSet<RenderFeature> set)
    {
        Renderer renderer = Graphics.Renderer!;
        _activeFeatures.Clear();
        if (PostProcessing)
        {
            ResolveVolumes();
            Volumes.CollectFeatures(renderer, this, _activeFeatures);
        }
        _antiAliasing ??= new AntiAliasingFeatures();
        RenderFeature? antiAliasing = _antiAliasing.Get(renderer, AntiAliasing, Fxaa, Smaa, Taa);
        if (antiAliasing != null) _activeFeatures.Add(antiAliasing);
        if (extra != null) _activeFeatures.AddRange(extra);

        List<RenderFeature> stale = [];
        foreach (RenderFeature feature in set)
            if (!_activeFeatures.Contains(feature)) stale.Add(feature);
        foreach (RenderFeature feature in stale) set.Remove(feature);
        foreach (RenderFeature feature in _activeFeatures)
            if (!set.Contains(feature)) set.Add(feature);
        return set;
    }

    /// <param name="fallbackTarget">Where this render goes when the camera has no <see cref="Target"/> of its own. Null means the window.</param>
    public RenderTexture? UpdateRenderData(RenderTexture? fallbackTarget = null)
    {
        RenderTexture? camTarget = Target;
        if (camTarget.IsNotValid()) camTarget = fallbackTarget;

        int width = camTarget.IsValid() ? camTarget.Width : Window.InternalWindow != null ? Window.InternalWindow.FramebufferSize.X : 1;
        int height = camTarget.IsValid() ? camTarget.Height : Window.InternalWindow != null ? Window.InternalWindow.FramebufferSize.Y : 1;
        Float4 rect = ClampViewport(ViewportRect);
        width = Maths.Max(1, (int)(width * rect.Z));
        height = Maths.Max(1, (int)(height * rect.W));

        // Screen points use the same space Input.MousePosition reports: target pixels when drawing into a
        // target (the editor's Game view included), window coordinates when drawing to the window.
        _screenSize = camTarget.IsValid()
            ? new Float2(camTarget.Width, camTarget.Height)
            : Window.InternalWindow != null ? new Float2(Window.InternalWindow.Size.X, Window.InternalWindow.Size.Y) : Float2.One;

        float renderScale = Maths.Clamp(RenderScale, 0.1f, 2.0f);
        PixelWidth = (uint)Maths.Max(1, (int)(width * renderScale));
        PixelHeight = (uint)Maths.Max(1, (int)(height * renderScale));

        if (!_customAspect)
            _aspect = width / (float)height;
        if (!_customProjectionMatrix)
            _projectionMatrix = GetProjectionMatrix(_aspect);

        return camTarget;
    }

    public void ResetAspect()
    {
        _aspect = PixelWidth / (float)Maths.Max(1u, PixelHeight);
        _customAspect = false;
    }

    /// <summary>Resets the projection matrix to the one computed from the field of view, aspect and clip planes.</summary>
    public void ResetProjectionMatrix()
    {
        _projectionMatrix = GetProjectionMatrix(_aspect);
        _customProjectionMatrix = false;
    }

    private Float2 _screenSize;

    /// <summary>
    /// The size of the space screen points are measured in, from the top left: the camera's target in pixels
    /// when it draws into one (including the editor's Game view), otherwise the window in window coordinates.
    /// Matches <see cref="Input.MousePosition"/>. Taken from the camera's last render, or the window before then.
    /// </summary>
    public Float2 ScreenSize
    {
        get
        {
            if (_screenSize.X > 0 && _screenSize.Y > 0) return _screenSize;
            if (Window.InternalWindow != null) return new Float2(Window.InternalWindow.Size.X, Window.InternalWindow.Size.Y);
            return Float2.One;
        }
    }

    /// <summary>The ray from the camera through <paramref name="screenPoint"/>, in <see cref="ScreenSize"/> space.</summary>
    public Ray ScreenPointToRay(Float2 screenPoint) => ScreenPointToRay(screenPoint, ScreenSize);

    /// <summary>The camera's current view frustum, for manual visibility tests and custom culling.</summary>
    public Frustum GetFrustum()
        => Frustum.FromMatrix(GetProjectionMatrix(_aspect > 0f ? _aspect : 16f / 9f) * ViewMatrix);

    /// <summary>True when a world-space box intersects the camera frustum.</summary>
    public bool IsVisible(AABB bounds) => GetFrustum().Intersects(bounds);

    /// <summary>True when a world-space sphere intersects the camera frustum.</summary>
    public bool IsVisible(Float3 center, float radius) => GetFrustum().Intersects(new Sphere(center, radius));

    /// <summary>
    /// Converts a world point to a screen point. X and Y are pixels from the top left of <see cref="ScreenSize"/>,
    /// Z is the distance in front of the camera along its forward axis, negative when the point is behind it.
    /// </summary>
    public Float3 WorldToScreenPoint(Float3 worldPoint) => WorldToScreenPoint(worldPoint, ScreenSize);

    /// <inheritdoc cref="WorldToScreenPoint(Float3)"/>
    public Float3 WorldToScreenPoint(Float3 worldPoint, Float2 screenSize)
    {
        Float4 clip = Float4x4.TransformPoint(new Float4(worldPoint, 1f), ScreenViewProjection(screenSize));
        float w = Maths.Abs(clip.W) < 1e-6f ? 1e-6f : clip.W;
        float depth = Float3.Dot(worldPoint - Transform.Position, Transform.Forward);

        return new Float3(
            (clip.X / w + 1f) * 0.5f * screenSize.X,
            (1f - clip.Y / w) * 0.5f * screenSize.Y,
            depth);
    }

    /// <summary>
    /// Converts a screen point to a world point. X and Y are pixels from the top left of <see cref="ScreenSize"/>,
    /// Z is how far in front of the camera along its forward axis the world point lies.
    /// </summary>
    public Float3 ScreenToWorldPoint(Float3 screenPoint) => ScreenToWorldPoint(screenPoint, ScreenSize);

    /// <inheritdoc cref="ScreenToWorldPoint(Float3)"/>
    public Float3 ScreenToWorldPoint(Float3 screenPoint, Float2 screenSize)
    {
        Ray ray = ScreenPointToRay(new Float2(screenPoint.X, screenPoint.Y), screenSize);
        Float3 forward = Transform.Forward;
        float startDepth = Float3.Dot(ray.Origin - Transform.Position, forward);
        float along = Float3.Dot(ray.Direction, forward);
        return ray.Origin + ray.Direction * ((screenPoint.Z - startDepth) / along);
    }

    private Float4x4 ScreenViewProjection(Float2 screenSize) => GetProjectionMatrix(screenSize.X / screenSize.Y) * ViewMatrix;

    public Ray ScreenPointToRay(Float2 screenPoint, Float2 screenSize)
    {
        Float2 ndc = new(
            (screenPoint.X / screenSize.X) * 2.0f - 1.0f,
            1.0f - (screenPoint.Y / screenSize.Y) * 2.0f
        );

        Float4 nearPointNDC = new(ndc.X, ndc.Y, 0.0f, 1.0f);
        Float4 farPointNDC = new(ndc.X, ndc.Y, 1.0f, 1.0f);

        Float4x4 inverseViewProjectionMatrix = ScreenViewProjection(screenSize).Invert();

        Float4 nearPointWorld = Float4x4.TransformPoint(nearPointNDC, inverseViewProjectionMatrix);
        Float4 farPointWorld = Float4x4.TransformPoint(farPointNDC, inverseViewProjectionMatrix);

        nearPointWorld /= nearPointWorld.W;
        farPointWorld /= farPointWorld.W;

        Float3 rayOrigin = new(nearPointWorld.X, nearPointWorld.Y, nearPointWorld.Z);
        Float3 rayDirection = Float3.Normalize(new Float3(farPointWorld.X, farPointWorld.Y, farPointWorld.Z) - rayOrigin);

        return new Ray(rayOrigin, rayDirection);
    }

    // The projection from the field of view, or orthographic size, and clip planes, depth 0 near to 1 far
    private Float4x4 GetProjectionMatrix(float aspect)
    {
        if (FieldOfView <= 0)
            FieldOfView = 1f;
        if (FieldOfView >= 180)
            FieldOfView = 179f;

        float near = Maths.Max(NearClipPlane, 0.0001f);
        float far = Maths.Max(FarClipPlane, near + 0.001f);
        if (ProjectionMode == ProjectionType.Orthographic)
            return Float4x4.CreateOrtho(OrthographicSize * 2f * aspect, OrthographicSize * 2f, near, far);
        return Float4x4.CreatePerspectiveFov(Maths.ToRadians(FieldOfView), aspect, near, far);
    }
}
