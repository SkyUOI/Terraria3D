using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla Player.rulerGrid (Mechanical Ruler / LaserRuler 2799 carried or equipped):
/// draws a 3D world-space tile grid around the targeted block face.
/// </summary>
public partial class RulerGridOverlay : Node3D
{
    private const int HalfCells = 6;

    private ImmediateMesh _immediate = null!;
    private MeshInstance3D _mesh = null!;
    private StandardMaterial3D _material = null!;

    public int GridLineCount { get; private set; }
    public int GridVertexCount { get; private set; }
    public Vector3I TargetCell { get; private set; }
    public Vector3I TargetNormal { get; private set; }
    public float GridCellSize { get; private set; } = Constants.BlockSize;

    public override void _Ready()
    {
        _immediate = new ImmediateMesh();
        _material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1f, 1f, 1f, 0.82f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = false,
            DisableReceiveShadows = true,
        };
        _mesh = new MeshInstance3D
        {
            Name = "RulerGridMesh",
            Mesh = _immediate,
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
        Visible = false;
    }

    public void UpdateGrid(Player? player)
    {
        // Vanilla DrawInterface_6_TileGridOption: MouseShowBuildingGrid && !SmartCursorIsUsed,
        // plus the Mechanical Ruler accessory path.
        if (player == null || !player.BuildingGridActive || player.SmartCursorWanted)
        {
            ClearGrid();
            return;
        }
        bool hasTarget = player.RulerGridActive
            ? player.TryGetRulerGridTarget(out var cell, out var normal)
            : player.TryGetBuildingGridTarget(out cell, out normal);
        if (!hasTarget)
        {
            ClearGrid();
            return;
        }
        BuildGrid(player, cell, normal);
    }

    private void ClearGrid()
    {
        if (Visible && _mesh != null)
        {
            _immediate.ClearSurfaces();
            GridLineCount = 0;
            GridVertexCount = 0;
        }
        Visible = false;
    }

    private void BuildGrid(Player player, Vector3I cell, Vector3I normal)
    {
        var terrain = player.MainScene?.Terrain;
        if (terrain == null || _mesh == null)
        {
            ClearGrid();
            return;
        }
        TargetCell = cell;
        TargetNormal = normal;
        Vector3 axisNormal = new(normal.X, normal.Y, normal.Z);
        if (axisNormal.LengthSquared() < 0.5f)
        {
            ClearGrid();
            return;
        }
        axisNormal = axisNormal.Normalized();
        Vector3 center = terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f) +
            axisNormal * (Constants.BlockSize * 0.5f + 0.012f);

        Vector3 axisU, axisV;
        if (Mathf.Abs(axisNormal.Y) > 0.5f)
        {
            axisU = Vector3.Right;
            axisV = Vector3.Forward;
        }
        else if (Mathf.Abs(axisNormal.X) > 0.5f)
        {
            axisU = Vector3.Forward;
            axisV = Vector3.Up;
        }
        else
        {
            axisU = Vector3.Right;
            axisV = Vector3.Up;
        }

        GridCellSize = Constants.BlockSize;
        float halfExtent = HalfCells * GridCellSize;
        _immediate.ClearSurfaces();
        _immediate.SurfaceBegin(Mesh.PrimitiveType.Lines, _material);
        int lines = 0;
        for (int i = -HalfCells; i <= HalfCells; i++)
        {
            float offset = i * GridCellSize;
            Vector3 a = center + axisU * offset - axisV * halfExtent;
            Vector3 b = center + axisU * offset + axisV * halfExtent;
            _immediate.SurfaceAddVertex(a);
            _immediate.SurfaceAddVertex(b);
            Vector3 c = center - axisU * halfExtent + axisV * offset;
            Vector3 d = center + axisU * halfExtent + axisV * offset;
            _immediate.SurfaceAddVertex(c);
            _immediate.SurfaceAddVertex(d);
            lines += 2;
        }
        _immediate.SurfaceEnd();
        GridLineCount = lines;
        GridVertexCount = lines * 2;
        Visible = true;
    }
}
