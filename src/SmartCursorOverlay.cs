using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D;

/// <summary>
/// 3D world-space renderer for vanilla Terraria's Smart Cursor highlight
/// (<c>Main.DrawSmartCursor</c>):
/// - Translucent golden fill (<c>rgb(1.0, 0.9, 0.1)</c>)
/// - Crisp bright-gold outer border (<c>rgb(1.0, 0.95, 0.3)</c>)
/// - Animated direction-lock arrow when continuity is locked (platforms/stairs),
///   pulsing with vanilla's 0.9s sine cycle only when the next cell is open.
/// </summary>
public partial class SmartCursorOverlay : Node3D
{
    private MeshInstance3D _fillBox = null!;
    private BoxMesh _fillBoxMesh = null!;
    private StandardMaterial3D _fillMat = null!;
    private ImmediateMesh _borderMesh = null!;
    private MeshInstance3D _borderInstance = null!;
    private StandardMaterial3D _borderMat = null!;
    private ImmediateMesh _arrowMesh = null!;
    private MeshInstance3D _arrowInstance = null!;
    private StandardMaterial3D _arrowMat = null!;

    private float _elapsed;

    public bool IsShowing => Visible;
    public SmartCursorTargetKind ActiveKind { get; private set; } = SmartCursorTargetKind.None;
    public Vector3I HighlightedCell { get; private set; }
    public Vector3I HighlightedNormal { get; private set; }
    public Vector3I LockedDirection { get; private set; }
    public bool ArrowVisible => _arrowInstance != null && _arrowInstance.Visible;

    public override void _Ready()
    {
        base._Ready();

        _fillMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            // Vanilla Main.DrawSmartCursor inner fill: (1f, 0.9f, 0.1f), semi-transparent in 3D.
            AlbedoColor = new Color(1.0f, 0.9f, 0.1f, 0.42f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = false,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableReceiveShadows = true,
        };
        _fillBoxMesh = new BoxMesh { Size = Vector3.One * (Constants.BlockSize * 1.02f) };
        _fillBox = new MeshInstance3D
        {
            Name = "SmartCursorFill",
            Mesh = _fillBoxMesh,
            MaterialOverride = _fillMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_fillBox);

        _borderMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            // Vanilla Main.DrawSmartCursor outer border: (1f, 0.95f, 0.3f), full alpha.
            AlbedoColor = new Color(1.0f, 0.95f, 0.3f, 1.0f),
            NoDepthTest = false,
            DisableReceiveShadows = true,
        };
        _borderMesh = new ImmediateMesh();
        _borderInstance = new MeshInstance3D
        {
            Name = "SmartCursorBorder",
            Mesh = _borderMesh,
            MaterialOverride = _borderMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_borderInstance);

        _arrowMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.96f, 0.42f, 1.0f),
            NoDepthTest = true,
            DisableReceiveShadows = true,
        };
        _arrowMesh = new ImmediateMesh();
        _arrowInstance = new MeshInstance3D
        {
            Name = "SmartCursorArrow",
            Mesh = _arrowMesh,
            MaterialOverride = _arrowMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_arrowInstance);

        Visible = false;
    }

    public void UpdateOverlay(Player? player, float delta)
    {
        _elapsed += delta;
        if (player == null || player.IsDead || !player.SmartCursorShowing || player.MainScene?.Terrain == null)
        {
            HideOverlay();
            return;
        }

        var result = player.SmartCursorTarget;
        if (!result.Showing)
        {
            HideOverlay();
            return;
        }

        var terrain = player.MainScene.Terrain;
        ActiveKind = result.Kind;
        HighlightedCell = result.VoxelPos;
        HighlightedNormal = result.WallNormal;
        LockedDirection = result.LockedDirection ?? Vector3I.Zero;

        Vector3 cellCenter = terrain.ToGlobal((Vector3)result.VoxelPos + Vector3.One * 0.5f);
        bool isWallFace = result.Kind is SmartCursorTargetKind.PlaceWall or SmartCursorTargetKind.HammerWall
                              or SmartCursorTargetKind.PaintWall &&
                          result.WallNormal != Vector3I.Zero;

        if (isWallFace)
            BuildWallFaceHighlight(cellCenter, result.WallNormal);
        else
            BuildVoxelCubeHighlight(cellCenter);

        if (result.LockedDirection is { } lockedDir && lockedDir != Vector3I.Zero &&
            IsDirectionNextCellOpen(terrain, result.VoxelPos + lockedDir))
            BuildDirectionArrow(cellCenter, lockedDir);
        else
            HideArrow();

        Visible = true;
    }

    /// <summary>
    /// Vanilla <c>Main.DrawSmartCursor</c>: draw the direction-lock arrow only when the next
    /// cell in the locked direction is empty or replaceable/cuttable.
    /// </summary>
    private static bool IsDirectionNextCellOpen(VoxelTerrain terrain, Vector3I nextCell)
    {
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        int nextModel = (int)tool.GetVoxel(nextCell);
        return nextModel == 0 || Blocks.IsCuttableModel(nextModel);
    }

    private void HideOverlay()
    {
        if (Visible)
        {
            _borderMesh?.ClearSurfaces();
            HideArrow();
            Visible = false;
        }
        ActiveKind = SmartCursorTargetKind.None;
        LockedDirection = Vector3I.Zero;
    }

    private void HideArrow()
    {
        if (_arrowInstance != null && _arrowInstance.Visible)
        {
            _arrowMesh?.ClearSurfaces();
            _arrowInstance.Visible = false;
        }
    }

    private void BuildVoxelCubeHighlight(Vector3 center)
    {
        float s = Constants.BlockSize;
        _fillBoxMesh.Size = Vector3.One * (s * 1.02f);
        _fillBox.GlobalPosition = center;

        float h = s * 0.525f;
        Vector3[] c =
        [
            center + new Vector3(-h, -h, -h),
            center + new Vector3( h, -h, -h),
            center + new Vector3( h, -h,  h),
            center + new Vector3(-h, -h,  h),
            center + new Vector3(-h,  h, -h),
            center + new Vector3( h,  h, -h),
            center + new Vector3( h,  h,  h),
            center + new Vector3(-h,  h,  h),
        ];

        _borderMesh.ClearSurfaces();
        _borderMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _borderMat);
        // Bottom ring
        AddEdge(c[0], c[1]); AddEdge(c[1], c[2]); AddEdge(c[2], c[3]); AddEdge(c[3], c[0]);
        // Top ring
        AddEdge(c[4], c[5]); AddEdge(c[5], c[6]); AddEdge(c[6], c[7]); AddEdge(c[7], c[4]);
        // Vertical pillars
        AddEdge(c[0], c[4]); AddEdge(c[1], c[5]); AddEdge(c[2], c[6]); AddEdge(c[3], c[7]);
        _borderMesh.SurfaceEnd();
    }

    private void BuildWallFaceHighlight(Vector3 solidCenter, Vector3I normal)
    {
        float s = Constants.BlockSize;
        Vector3 n = new Vector3(normal.X, normal.Y, normal.Z).Normalized();
        Vector3 faceCenter = solidCenter + n * (s * 0.5f + 0.025f);

        Vector3 size = Mathf.Abs(n.X) > 0.5f
            ? new Vector3(0.024f, s * 1.02f, s * 1.02f)
            : Mathf.Abs(n.Y) > 0.5f
                ? new Vector3(s * 1.02f, 0.024f, s * 1.02f)
                : new Vector3(s * 1.02f, s * 1.02f, 0.024f);
        _fillBoxMesh.Size = size;
        _fillBox.GlobalPosition = faceCenter;

        Vector3 axisU, axisV;
        if (Mathf.Abs(n.Y) > 0.5f) { axisU = Vector3.Right; axisV = Vector3.Forward; }
        else if (Mathf.Abs(n.X) > 0.5f) { axisU = Vector3.Forward; axisV = Vector3.Up; }
        else { axisU = Vector3.Right; axisV = Vector3.Up; }

        float h = s * 0.525f;
        Vector3 p0 = faceCenter - axisU * h - axisV * h + n * 0.008f;
        Vector3 p1 = faceCenter + axisU * h - axisV * h + n * 0.008f;
        Vector3 p2 = faceCenter + axisU * h + axisV * h + n * 0.008f;
        Vector3 p3 = faceCenter - axisU * h + axisV * h + n * 0.008f;

        _borderMesh.ClearSurfaces();
        _borderMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _borderMat);
        AddEdge(p0, p1); AddEdge(p1, p2); AddEdge(p2, p3); AddEdge(p3, p0);
        _borderMesh.SurfaceEnd();
    }

    private void BuildDirectionArrow(Vector3 cellCenter, Vector3I lockedDir)
    {
        // Vanilla Main.DrawSmartCursor arrow pulse: 0.9s period sine wave.
        float phase = (_elapsed / 0.9f) % 1.0f;
        float bob = (2f - 2f * MathF.Sin(phase * MathF.PI)) * (Constants.BlockSize / 16f);

        Vector3 dir = new Vector3(lockedDir.X, lockedDir.Y, lockedDir.Z).Normalized();
        Vector3 start = cellCenter + dir * (Constants.BlockSize * 0.65f + bob);
        Vector3 tip = start + dir * (Constants.BlockSize * 0.55f);

        Vector3 upRef = Mathf.Abs(dir.Y) < 0.9f ? Vector3.Up : Vector3.Right;
        Vector3 side = dir.Cross(upRef).Normalized();
        Vector3 perp = side.Cross(dir).Normalized();
        float wing = Constants.BlockSize * 0.22f;
        Vector3 baseBack = tip - dir * (Constants.BlockSize * 0.24f);

        _arrowMesh.ClearSurfaces();
        _arrowMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _arrowMat);
        // Shaft
        _arrowMesh.SurfaceAddVertex(start);
        _arrowMesh.SurfaceAddVertex(tip);
        // Arrowhead wings (two perpendicular fins so it reads clearly from any 3D angle)
        _arrowMesh.SurfaceAddVertex(tip); _arrowMesh.SurfaceAddVertex(baseBack + side * wing);
        _arrowMesh.SurfaceAddVertex(tip); _arrowMesh.SurfaceAddVertex(baseBack - side * wing);
        _arrowMesh.SurfaceAddVertex(tip); _arrowMesh.SurfaceAddVertex(baseBack + perp * wing);
        _arrowMesh.SurfaceAddVertex(tip); _arrowMesh.SurfaceAddVertex(baseBack - perp * wing);
        _arrowMesh.SurfaceEnd();
        _arrowInstance.Visible = true;
    }

    private void AddEdge(Vector3 a, Vector3 b)
    {
        _borderMesh.SurfaceAddVertex(a);
        _borderMesh.SurfaceAddVertex(b);
    }
}

/// <summary>
/// 3D world-space renderer for vanilla Terraria 1.4.6.2 Smart Interact silhouette outlines
/// (<c>TileDrawing.GetTileOutlineInfo</c> + <c>Colors.GetSelectionGlowColor</c>):
/// - Primary selected target: bright golden-yellow silhouette outline <c>rgb(1.0, 0.98, 0.33)</c>
/// - Nearby unselected candidates: subtle silver-white silhouette outline <c>rgb(0.58, 0.58, 0.58)</c>
/// Solid 3D meshes (chests, doors, pylons, furniture) use watertight inverted-hull outlines built
/// with angle-weighted smoothed normals. Alpha-cutout billboard sprites (NPCs, Money Trough, Void Lens,
/// Eternia Stand, Defender's Forge) use an 8-neighbor alpha-silhouette pixel outline.
/// </summary>
public partial class SmartInteractOverlay : Node3D
{
    private const int MaxSmoothCacheEntries = 128;
    private const int MaxNearbyTargets = 12;

    /// <summary>Vanilla <c>Colors.GetSelectionGlowColor(true, L)</c> -> (L, L, L/3).</summary>
    public static readonly Color SelectedOutlineColor = new(1.0f, 0.98f, 0.33f, 1.0f);

    /// <summary>Vanilla <c>Colors.GetSelectionGlowColor(false, L)</c> -> (L/2, L/2, L/2).</summary>
    public static readonly Color NearbyOutlineColor = new(0.58f, 0.58f, 0.58f, 1.0f);

    private readonly Dictionary<ulong, ArrayMesh> _smoothMeshCache = new();
    private readonly Queue<ulong> _smoothMeshOrder = new();
    private readonly List<MeshInstance3D> _hullPool = new();
    private readonly List<MeshInstance3D> _spritePool = new();
    private readonly List<QuadMesh> _spriteQuadPool = new();
    private readonly List<ShaderMaterial> _spriteMatPool = new();
    private readonly List<MeshInstance3D> _collectedMeshes = new(8);

    private Shader? _hullShader;
    private Shader? _spriteShader;
    private ShaderMaterial? _selected3dMat;
    private ShaderMaterial? _nearby3dMat;
    private ImmediateMesh? _fallbackBorderMesh;
    private MeshInstance3D? _fallbackBorderInstance;
    private StandardMaterial3D? _fallbackSelectedMat;
    private StandardMaterial3D? _fallbackNearbyMat;

    private int _hullUsed;
    private int _spriteUsed;

    public bool IsShowing => Visible;
    public SmartInteractKind ActiveKind { get; private set; } = SmartInteractKind.None;
    public string ActiveKindName => ActiveKind.ToString();
    public int HighlightedCellCount { get; private set; }
    public Vector3I[] HighlightedCells { get; private set; } = Array.Empty<Vector3I>();
    public Color OutlineColor => SelectedOutlineColor;
    public Color SecondaryOutlineColor => NearbyOutlineColor;
    public Color BorderColor => SelectedOutlineColor;
    public int OutlineMeshCount { get; private set; }
    public int NearbyOutlineCount { get; private set; }
    public bool UsesBoxOverlay { get; private set; }

    public override void _Ready()
    {
        base._Ready();

        _hullShader = ResourceLoader.Load<Shader>("res://src/smart_interact_outline.gdshader");
        _spriteShader = ResourceLoader.Load<Shader>("res://src/smart_interact_sprite_outline.gdshader");

        if (_hullShader != null)
        {
            _selected3dMat = new ShaderMaterial { Shader = _hullShader };
            _selected3dMat.SetShaderParameter("outline_color", SelectedOutlineColor);
            _selected3dMat.SetShaderParameter("outline_width_px", 3.0f);
            _selected3dMat.SetShaderParameter("min_world_thickness", 0.014f);
            _selected3dMat.SetShaderParameter("max_world_thickness", 0.050f);

            _nearby3dMat = new ShaderMaterial { Shader = _hullShader };
            _nearby3dMat.SetShaderParameter("outline_color", NearbyOutlineColor);
            _nearby3dMat.SetShaderParameter("outline_width_px", 2.0f);
            _nearby3dMat.SetShaderParameter("min_world_thickness", 0.010f);
            _nearby3dMat.SetShaderParameter("max_world_thickness", 0.034f);
        }

        _fallbackSelectedMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = SelectedOutlineColor,
            NoDepthTest = false,
            DisableReceiveShadows = true,
        };
        _fallbackNearbyMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = NearbyOutlineColor,
            NoDepthTest = false,
            DisableReceiveShadows = true,
        };
        _fallbackBorderMesh = new ImmediateMesh();
        _fallbackBorderInstance = new MeshInstance3D
        {
            Name = "SmartInteractFallbackOutline",
            Mesh = _fallbackBorderMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_fallbackBorderInstance);

        Visible = false;
    }

    public override void _ExitTree()
    {
        _smoothMeshCache.Clear();
        _smoothMeshOrder.Clear();
        _hullPool.Clear();
        _spritePool.Clear();
        _spriteQuadPool.Clear();
        _spriteMatPool.Clear();
        _collectedMeshes.Clear();
        _fallbackBorderMesh?.ClearSurfaces();
        _selected3dMat = null;
        _nearby3dMat = null;
        _fallbackSelectedMat = null;
        _fallbackNearbyMat = null;
        _hullShader = null;
        _spriteShader = null;
        base._ExitTree();
    }

    public void UpdateOverlay(Player? player, float delta)
    {
        if (player == null || player.IsDead || !player.SmartInteractShowing || player.MainScene?.Terrain == null)
        {
            HideOverlay();
            return;
        }

        SmartInteractTarget target = player.SmartInteractTarget;
        if (!target.Showing || (target.TargetNode != null &&
            (!GodotObject.IsInstanceValid(target.TargetNode) || target.TargetNode.IsQueuedForDeletion())))
        {
            HideOverlay();
            return;
        }

        _hullUsed = 0;
        _spriteUsed = 0;
        _fallbackBorderMesh?.ClearSurfaces();
        bool drewFallback = false;

        ActiveKind = target.Kind;
        HighlightedCells = target.Cells;
        HighlightedCellCount = target.Cells.Length;

        int primaryMeshes = DrawTargetOutline(target, selected: true, ref drewFallback);
        OutlineMeshCount = primaryMeshes;
        UsesBoxOverlay = primaryMeshes == 0 && drewFallback;

        int nearbyOutlined = 0;
        var nearby = player.SmartInteractNearbyTargets;
        ulong primaryId = target.TargetNode != null && GodotObject.IsInstanceValid(target.TargetNode)
            ? target.TargetNode.GetInstanceId() : 0UL;
        for (int i = 0; i < nearby.Count && nearbyOutlined < MaxNearbyTargets; i++)
        {
            SmartInteractTarget sec = nearby[i];
            if (!sec.Showing) continue;
            if (sec.TargetNode != null)
            {
                if (!GodotObject.IsInstanceValid(sec.TargetNode) || sec.TargetNode.IsQueuedForDeletion())
                    continue;
                if (primaryId != 0UL && sec.TargetNode.GetInstanceId() == primaryId)
                    continue;
            }
            if (DrawTargetOutline(sec, selected: false, ref drewFallback) > 0)
                nearbyOutlined++;
        }
        NearbyOutlineCount = nearbyOutlined;

        for (int i = _hullUsed; i < _hullPool.Count; i++)
            _hullPool[i].Visible = false;
        for (int i = _spriteUsed; i < _spritePool.Count; i++)
            _spritePool[i].Visible = false;

        if (_fallbackBorderInstance != null)
            _fallbackBorderInstance.Visible = drewFallback;

        Visible = true;
    }

    private void HideOverlay()
    {
        for (int i = 0; i < _hullPool.Count; i++)
            _hullPool[i].Visible = false;
        for (int i = 0; i < _spritePool.Count; i++)
            _spritePool[i].Visible = false;
        _fallbackBorderMesh?.ClearSurfaces();
        if (_fallbackBorderInstance != null)
            _fallbackBorderInstance.Visible = false;

        Visible = false;
        ActiveKind = SmartInteractKind.None;
        HighlightedCellCount = 0;
        HighlightedCells = Array.Empty<Vector3I>();
        OutlineMeshCount = 0;
        NearbyOutlineCount = 0;
        UsesBoxOverlay = false;
    }

    private int DrawTargetOutline(in SmartInteractTarget target, bool selected, ref bool drewFallback)
    {
        _collectedMeshes.Clear();
        if (target.TargetNode != null)
        {
            if (!GodotObject.IsInstanceValid(target.TargetNode) || target.TargetNode.IsQueuedForDeletion())
                return 0;
            if (target.TargetNode is Node3D target3d && !target3d.IsVisibleInTree())
                return 0;
            CollectVisibleMeshes(target.TargetNode, _collectedMeshes);
        }

        int drawn = 0;
        for (int i = 0; i < _collectedMeshes.Count; i++)
        {
            MeshInstance3D meshInst = _collectedMeshes[i];
            if (TryEmitSpriteOutline(meshInst, selected))
                drawn++;
            else if (TryEmitHullOutline(meshInst, selected))
                drawn++;
        }

        if (drawn == 0 && _fallbackBorderMesh != null)
        {
            // Golden/silver wireframe-only fallback (never a filled cyan/blue cube).
            Vector3 half = target.WorldSize * (0.5f * 1.03f);
            if (half.LengthSquared() < 1e-4f)
                half = Vector3.One * (Constants.BlockSize * 0.55f);
            Material? mat = selected ? _fallbackSelectedMat : _fallbackNearbyMat;
            _fallbackBorderMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, mat);
            AddBoxEdges(_fallbackBorderMesh, target.WorldCenter, half);
            _fallbackBorderMesh.SurfaceEnd();
            drewFallback = true;
        }

        return drawn;
    }

    private void CollectVisibleMeshes(Node root, List<MeshInstance3D> output)
    {
        if (root == this || !GodotObject.IsInstanceValid(root) || root.IsQueuedForDeletion())
            return;
        if (root is Node3D n3 && !n3.Visible)
            return;
        if (root is MeshInstance3D meshInst && meshInst.Mesh != null && meshInst.Visible)
            output.Add(meshInst);
        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            CollectVisibleMeshes(root.GetChild(i), output);
    }

    private bool TryEmitSpriteOutline(MeshInstance3D meshInst, bool selected)
    {
        if (_spriteShader == null || meshInst.Mesh is not QuadMesh qm)
            return false;

        StandardMaterial3D? mat = (meshInst.MaterialOverride as StandardMaterial3D)
            ?? (meshInst.GetActiveMaterial(0) as StandardMaterial3D);
        if (mat?.AlbedoTexture == null)
            return false;
        if (mat.Transparency is not (BaseMaterial3D.TransparencyEnum.AlphaScissor
            or BaseMaterial3D.TransparencyEnum.Alpha
            or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass))
            return false;

        Texture2D tex = mat.AlbedoTexture;
        Vector2 texSize = tex.GetSize();
        float padPx = selected ? 2.0f : 1.5f;
        Vector2 uvPad = new(
            padPx / MathF.Max(1f, texSize.X),
            padPx / MathF.Max(1f, texSize.Y));

        EnsureSpriteSlot(_spriteUsed);
        MeshInstance3D outlineInst = _spritePool[_spriteUsed];
        QuadMesh outlineQuad = _spriteQuadPool[_spriteUsed];
        ShaderMaterial outlineMat = _spriteMatPool[_spriteUsed];
        _spriteUsed++;

        outlineQuad.Size = qm.Size * (Vector2.One + uvPad * 2f);
        outlineMat.SetShaderParameter("sprite_tex", tex);
        outlineMat.SetShaderParameter("uv_pad", uvPad);
        outlineMat.SetShaderParameter("outline_color", selected ? SelectedOutlineColor : NearbyOutlineColor);
        outlineMat.SetShaderParameter("outline_radius_px", selected ? 1.5f : 1.0f);
        outlineMat.SetShaderParameter("alpha_threshold",
            mat.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? mat.AlphaScissorThreshold : 0.45f);
        outlineMat.SetShaderParameter("fixed_y_billboard",
            mat.BillboardMode == BaseMaterial3D.BillboardModeEnum.FixedY);

        outlineInst.GlobalTransform = meshInst.GlobalTransform;
        outlineInst.Visible = true;
        return true;
    }

    private bool TryEmitHullOutline(MeshInstance3D meshInst, bool selected)
    {
        ShaderMaterial? mat = selected ? _selected3dMat : _nearby3dMat;
        if (mat == null || meshInst.Mesh == null)
            return false;

        ArrayMesh? smooth = GetOrBuildSmoothOutlineMesh(meshInst.Mesh);
        if (smooth == null)
            return false;

        EnsureHullSlot(_hullUsed);
        MeshInstance3D outlineInst = _hullPool[_hullUsed++];
        outlineInst.Mesh = smooth;
        outlineInst.MaterialOverride = mat;
        outlineInst.GlobalTransform = meshInst.GlobalTransform;
        outlineInst.Visible = true;
        return true;
    }

    private void EnsureHullSlot(int index)
    {
        while (_hullPool.Count <= index)
        {
            var inst = new MeshInstance3D
            {
                Name = $"SmartInteractHull_{_hullPool.Count}",
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(inst);
            _hullPool.Add(inst);
        }
    }

    private void EnsureSpriteSlot(int index)
    {
        while (_spritePool.Count <= index)
        {
            var quad = new QuadMesh();
            var mat = new ShaderMaterial { Shader = _spriteShader };
            var inst = new MeshInstance3D
            {
                Name = $"SmartInteractSprite_{_spritePool.Count}",
                Mesh = quad,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(inst);
            _spritePool.Add(inst);
            _spriteQuadPool.Add(quad);
            _spriteMatPool.Add(mat);
        }
    }

    private ArrayMesh? GetOrBuildSmoothOutlineMesh(Mesh sourceMesh)
    {
        ulong key = sourceMesh.GetInstanceId();
        if (_smoothMeshCache.TryGetValue(key, out ArrayMesh? cached))
            return cached;

        ArrayMesh? built = BuildSmoothOutlineMesh(sourceMesh);
        if (built == null)
            return null;

        while (_smoothMeshCache.Count >= MaxSmoothCacheEntries && _smoothMeshOrder.Count > 0)
        {
            ulong evict = _smoothMeshOrder.Dequeue();
            _smoothMeshCache.Remove(evict);
        }
        _smoothMeshCache[key] = built;
        _smoothMeshOrder.Enqueue(key);
        return built;
    }

    private static ArrayMesh? BuildSmoothOutlineMesh(Mesh sourceMesh)
    {
        var result = new ArrayMesh();
        int surfaceCount = sourceMesh.GetSurfaceCount();
        bool addedAny = false;

        for (int s = 0; s < surfaceCount; s++)
        {
            Godot.Collections.Array arrays;
            if (sourceMesh is ArrayMesh am)
            {
                if (am.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles)
                    continue;
                arrays = am.SurfaceGetArrays(s);
            }
            else if (sourceMesh is PrimitiveMesh pm)
            {
                if (s > 0) break;
                arrays = pm.GetMeshArrays();
            }
            else
            {
                continue;
            }

            if (arrays.Count <= (int)Mesh.ArrayType.Vertex)
                continue;

            Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if (verts.Length < 3)
                continue;

            Vector3[]? origNorms = arrays.Count > (int)Mesh.ArrayType.Normal
                ? arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()
                : null;
            int[]? indices = arrays.Count > (int)Mesh.ArrayType.Index
                ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array()
                : null;

            bool hasOrigNorms = origNorms != null && origNorms.Length == verts.Length;
            bool hasIndices = indices != null && indices.Length >= 3;
            int triCount = (hasIndices ? indices!.Length : verts.Length) / 3;
            if (triCount == 0)
                continue;

            // Compute mesh AABB center as a last-resort fallback for canceling thin fins.
            Vector3 minB = verts[0];
            Vector3 maxB = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                if (v.X < minB.X) minB.X = v.X;
                if (v.Y < minB.Y) minB.Y = v.Y;
                if (v.Z < minB.Z) minB.Z = v.Z;
                if (v.X > maxB.X) maxB.X = v.X;
                if (v.Y > maxB.Y) maxB.Y = v.Y;
                if (v.Z > maxB.Z) maxB.Z = v.Z;
            }
            Vector3 meshCenter = (minB + maxB) * 0.5f;

            // Accumulate angle-weighted smoothed normals merged by quantized position so
            // hard-normal voxel corners extrude cleanly without splitting apart.
            var smoothAccum = new Dictionary<Vector3I, Vector3>(verts.Length);

            void AccumulateCorner(int vi, Vector3 faceNormal, float angle)
            {
                if (angle <= 1e-5f) return;
                Vector3 n = hasOrigNorms && origNorms![vi].LengthSquared() > 1e-4f
                    ? origNorms[vi].Normalized()
                    : faceNormal;
                if (n.LengthSquared() < 1e-4f) return;
                Vector3I qKey = QuantizePosition(verts[vi]);
                if (smoothAccum.TryGetValue(qKey, out Vector3 prev))
                    smoothAccum[qKey] = prev + n * angle;
                else
                    smoothAccum[qKey] = n * angle;
            }

            for (int t = 0; t < triCount; t++)
            {
                int i0 = hasIndices ? indices![t * 3] : t * 3;
                int i1 = hasIndices ? indices![t * 3 + 1] : t * 3 + 1;
                int i2 = hasIndices ? indices![t * 3 + 2] : t * 3 + 2;
                if (i0 < 0 || i1 < 0 || i2 < 0 ||
                    i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length)
                    continue;

                Vector3 p0 = verts[i0];
                Vector3 p1 = verts[i1];
                Vector3 p2 = verts[i2];
                Vector3 e01 = p1 - p0;
                Vector3 e02 = p2 - p0;
                Vector3 e12 = p2 - p1;
                if (e01.LengthSquared() < 1e-8f || e02.LengthSquared() < 1e-8f || e12.LengthSquared() < 1e-8f)
                    continue;

                // Godot 4 front faces are CW (pack_voxels.gd.txt emits (v0, v2, v1) outward).
                Vector3 geoNormal = e02.Cross(e01);
                if (geoNormal.LengthSquared() > 1e-10f)
                    geoNormal = geoNormal.Normalized();

                float a0 = e01.AngleTo(e02);
                float a1 = (-e01).AngleTo(e12);
                float a2 = (-e02).AngleTo(-e12);

                AccumulateCorner(i0, geoNormal, a0);
                AccumulateCorner(i1, geoNormal, a1);
                AccumulateCorner(i2, geoNormal, a2);
            }

            var smoothNorms = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3I qKey = QuantizePosition(verts[i]);
                if (smoothAccum.TryGetValue(qKey, out Vector3 acc) && acc.LengthSquared() > 1e-4f)
                    smoothNorms[i] = acc.Normalized();
                else if (hasOrigNorms && origNorms![i].LengthSquared() > 1e-4f)
                    smoothNorms[i] = origNorms[i].Normalized();
                else
                {
                    Vector3 fromCenter = verts[i] - meshCenter;
                    smoothNorms[i] = fromCenter.LengthSquared() > 1e-5f ? fromCenter.Normalized() : Vector3.Up;
                }
            }

            var outArrays = new Godot.Collections.Array();
            outArrays.Resize((int)Mesh.ArrayType.Max);
            outArrays[(int)Mesh.ArrayType.Vertex] = verts;
            outArrays[(int)Mesh.ArrayType.Normal] = smoothNorms;
            if (hasIndices)
                outArrays[(int)Mesh.ArrayType.Index] = indices;

            result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, outArrays);
            addedAny = true;
        }

        return addedAny ? result : null;
    }

    private static Vector3I QuantizePosition(Vector3 v) => new(
        Mathf.RoundToInt(v.X * 1000f),
        Mathf.RoundToInt(v.Y * 1000f),
        Mathf.RoundToInt(v.Z * 1000f));

    private static void AddBoxEdges(ImmediateMesh mesh, Vector3 c, Vector3 h)
    {
        Vector3 p000 = c + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = c + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p110 = c + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p010 = c + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p001 = c + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = c + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p111 = c + new Vector3(h.X, h.Y, h.Z);
        Vector3 p011 = c + new Vector3(-h.X, h.Y, h.Z);
        Edge(mesh, p000, p100); Edge(mesh, p100, p110); Edge(mesh, p110, p010); Edge(mesh, p010, p000);
        Edge(mesh, p001, p101); Edge(mesh, p101, p111); Edge(mesh, p111, p011); Edge(mesh, p011, p001);
        Edge(mesh, p000, p001); Edge(mesh, p100, p101); Edge(mesh, p110, p111); Edge(mesh, p010, p011);
    }

    private static void Edge(ImmediateMesh mesh, Vector3 a, Vector3 b)
    {
        mesh.SurfaceAddVertex(a);
        mesh.SurfaceAddVertex(b);
    }
}
