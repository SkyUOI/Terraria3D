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
        bool isWallFace = result.Kind is SmartCursorTargetKind.PlaceWall or SmartCursorTargetKind.HammerWall &&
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
