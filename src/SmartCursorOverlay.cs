using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// 3D world-space renderer for vanilla Terraria's Smart Cursor highlight
/// (<c>Main.DrawSmartCursor</c>):
/// - Translucent golden fill (<c>rgb(1.0, 0.9, 0.1)</c>)
/// - Crisp bright-gold outer border (<c>rgb(1.0, 0.95, 0.3)</c>)
/// - Animated direction-lock arrow when continuity is locked (platforms/stairs),
///   pulsing with vanilla's 0.9s sine cycle.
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

        if (result.LockedDirection is { } lockedDir && lockedDir != Vector3I.Zero)
            BuildDirectionArrow(cellCenter, lockedDir);
        else
            HideArrow();

        Visible = true;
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
/// 3D world-space renderer for vanilla Terraria's Smart Interact cyan highlight
/// (<c>Main.DrawSmartInteract</c>): translucent cyan fill rgb(0.1, 0.9, 1.0) and bright
/// cyan outline rgb(0.3, 0.95, 1.0). Multi-tile chests/doors/pylons light every footprint
/// cell; NPCs and Potion of Return gates get a cyan bounds box.
/// </summary>
public partial class SmartInteractOverlay : Node3D
{
    private ImmediateMesh _fillMesh = null!;
    private MeshInstance3D _fillInstance = null!;
    private StandardMaterial3D _fillMaterial = null!;
    private ImmediateMesh _borderMesh = null!;
    private MeshInstance3D _borderInstance = null!;
    private StandardMaterial3D _borderMaterial = null!;

    public bool IsShowing => Visible;
    public SmartInteractKind ActiveKind { get; private set; } = SmartInteractKind.None;
    public string ActiveKindName => ActiveKind.ToString();
    public int HighlightedCellCount { get; private set; }
    public Vector3I[] HighlightedCells { get; private set; } = System.Array.Empty<Vector3I>();
    public Color FillColor => _fillMaterial != null ? _fillMaterial.AlbedoColor : new Color(0.1f, 0.9f, 1.0f, 0.32f);
    public Color BorderColor => _borderMaterial != null ? _borderMaterial.AlbedoColor : new Color(0.3f, 0.95f, 1.0f, 1.0f);

    public override void _Ready()
    {
        base._Ready();
        _fillMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.1f, 0.9f, 1.0f, 0.32f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = false,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableReceiveShadows = true,
        };
        _fillMesh = new ImmediateMesh();
        _fillInstance = new MeshInstance3D
        {
            Name = "SmartInteractFill",
            Mesh = _fillMesh,
            MaterialOverride = _fillMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_fillInstance);

        _borderMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.3f, 0.95f, 1.0f, 1.0f),
            NoDepthTest = false,
            DisableReceiveShadows = true,
        };
        _borderMesh = new ImmediateMesh();
        _borderInstance = new MeshInstance3D
        {
            Name = "SmartInteractBorder",
            Mesh = _borderMesh,
            MaterialOverride = _borderMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_borderInstance);
        Visible = false;
    }

    public void UpdateOverlay(Player? player, float delta)
    {
        if (player == null || player.IsDead || !player.SmartInteractShowing || player.MainScene?.Terrain == null)
        {
            HideOverlay();
            return;
        }

        SmartInteractTarget target = player.SmartInteractTarget;
        ActiveKind = target.Kind;
        HighlightedCells = target.Cells;
        HighlightedCellCount = target.Cells.Length;
        _fillMesh.ClearSurfaces();
        _borderMesh.ClearSurfaces();

        if (target.Cells.Length > 0)
        {
            var terrain = player.MainScene.Terrain;
            float half = Constants.BlockSize * 0.5f * 1.02f;
            _fillMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, _fillMaterial);
            foreach (Vector3I cell in target.Cells)
            {
                Vector3 center = terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
                AddBoxFaces(_fillMesh, center, Vector3.One * half);
            }
            _fillMesh.SurfaceEnd();

            _borderMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _borderMaterial);
            foreach (Vector3I cell in target.Cells)
            {
                Vector3 center = terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
                AddBoxEdges(_borderMesh, center, Vector3.One * half);
            }
            _borderMesh.SurfaceEnd();
        }
        else
        {
            Vector3 half = target.WorldSize * (0.5f * 1.04f);
            if (half.LengthSquared() < 1e-4f) half = Vector3.One * (Constants.BlockSize * 0.55f);
            _fillMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, _fillMaterial);
            AddBoxFaces(_fillMesh, target.WorldCenter, half);
            _fillMesh.SurfaceEnd();
            _borderMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _borderMaterial);
            AddBoxEdges(_borderMesh, target.WorldCenter, half);
            _borderMesh.SurfaceEnd();
        }
        Visible = true;
    }

    private void HideOverlay()
    {
        if (Visible)
        {
            _fillMesh?.ClearSurfaces();
            _borderMesh?.ClearSurfaces();
            Visible = false;
        }
        ActiveKind = SmartInteractKind.None;
        HighlightedCellCount = 0;
        HighlightedCells = System.Array.Empty<Vector3I>();
    }

    private static void AddBoxFaces(ImmediateMesh mesh, Vector3 c, Vector3 h)
    {
        // 8 corners: (-x,-y,-z) ... (+x,+y,+z)
        Vector3 p000 = c + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = c + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p110 = c + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p010 = c + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p001 = c + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = c + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p111 = c + new Vector3(h.X, h.Y, h.Z);
        Vector3 p011 = c + new Vector3(-h.X, h.Y, h.Z);

        // -Z / +Z
        AddQuad(mesh, p000, p100, p110, p010);
        AddQuad(mesh, p001, p011, p111, p101);
        // -X / +X
        AddQuad(mesh, p000, p010, p011, p001);
        AddQuad(mesh, p100, p101, p111, p110);
        // -Y / +Y
        AddQuad(mesh, p000, p001, p101, p100);
        AddQuad(mesh, p010, p110, p111, p011);
    }

    private static void AddQuad(ImmediateMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        mesh.SurfaceAddVertex(a); mesh.SurfaceAddVertex(b); mesh.SurfaceAddVertex(c);
        mesh.SurfaceAddVertex(a); mesh.SurfaceAddVertex(c); mesh.SurfaceAddVertex(d);
    }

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
