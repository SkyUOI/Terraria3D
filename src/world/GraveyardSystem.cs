using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Graveyard mini-biome and Ecto Mist presentation:
/// <list type="bullet">
/// <item><c>SceneMetrics</c>: GraveyardTileMin 16 / GraveyardTileMax 36 / threshold 28,
/// Tombstones (tile 85) minus half of Sunflower tiles (tile 27).</item>
/// <item><c>SceneState.UpdateGraveyard</c>: GraveyardVisualIntensity eases between
/// tiles 16..36 and drives the desaturated "Graveyard" screen filter with progress 0..0.75.</item>
/// </list>
/// In the free-camera 3D world the 2D 169x124 scan rectangle maps to a horizontal X/Z
/// box (X +/-84, Z +/-62) with the same +/-62 vertical band. Each placed Tombstone
/// counts its 2x2 footprint as 4 tiles and each Sunflower subtracts half of its 2x4
/// footprint (4), so seven tombstones (28 tiles) activate the biome exactly like vanilla.
/// </summary>
public partial class GraveyardSystem : Node
{
    public const int TileMin = 16;
    public const int TileMax = 36;
    public const int TileThreshold = 28;
    public const int ScanHalfX = 84;
    public const int ScanHalfZ = 62;
    public const int ScanHalfY = 62;

    private const float ScanInterval = 0.2f;
    private const float VisualUpPerTick = 0.02f;
    private const float VisualDownPerTick = 0.1f;
    private const float FilterMaxProgress = 0.75f;

    /// <summary>SceneState.UpdateGraveyard passes UseIntensity(1.2f) to FilterGraveyard.</summary>
    public const float FilterIntensity = 1.2f;

    public Main MainScene { get; set; } = null!;

    /// <summary>Weighted tombstone tile count (tombstone cells - sunflower cells / 2).</summary>
    public int GraveyardTileCount { get; private set; }
    public bool ZoneActive { get; private set; }
    public float VisualIntensity { get; private set; }
    public float FilterProgress { get; private set; }
    /// <summary>Normalized screen-space center corresponding to vanilla UseTargetPosition(metrics.Center).</summary>
    public Vector2 FilterTargetPosition { get; private set; } = new(0.5f, 0.5f);
    public bool FilterVisible => _filterLayer?.Visible == true;
    public ShaderMaterial? FilterMaterialForTest => _filterMaterial;

    private CanvasLayer? _filterLayer;
    private ShaderMaterial? _filterMaterial;
    private float _scanTimer;
    private bool _hasScanned;

    private static bool IsTombstone(string id) => id is
        "Tombstone" or "GraveMarker" or "CrossGraveMarker" or "Headstone" or "Gravestone" or
        "Obelisk" or "RichGravestone1" or "RichGravestone2" or "RichGravestone3" or
        "RichGravestone4" or "RichGravestone5";

    public override void _Ready()
    {
        base._Ready();
        _filterLayer = new CanvasLayer
        {
            Name = "GraveyardFilterLayer",
            // Below weather (-1) and the HUD (default layer 0): the shader grades the 3D
            // world backbuffer without touching UI, matching vanilla's world render filter.
            Layer = -2,
            Visible = false,
        };
        _filterMaterial = CreateFilterMaterial(LocalAssets.Image("DSTNoise"));
        var filterRect = new ColorRect
        {
            Name = "GraveyardFilter",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _filterMaterial,
        };
        _filterLayer.AddChild(filterRect);
        filterRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_filterLayer);
        RefreshNow();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        _scanTimer -= (float)delta;
        if (!_hasScanned || _scanTimer <= 0f)
        {
            _scanTimer = ScanInterval;
            RefreshNow();
        }
        StepVisual((float)delta);
    }

    /// <summary>Rescan placed furniture around the local player immediately.</summary>
    public void RefreshNow()
    {
        if (MainScene == null || !IsInsideTree()) return;
        var player = MainScene.Player;
        if (player == null) return;
        Vector3 local = MainScene.Terrain != null
            ? MainScene.Terrain.ToLocal(player.GlobalPosition)
            : player.GlobalPosition;
        var center = new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));

        int tombstoneCells = 0;
        int sunflowerCells = 0;
        foreach (Node node in GetTree().GetNodesInGroup("floor_models"))
        {
            if (node is not PlacedHouseItem item || item.IsQueuedForDeletion() || item.GetParent() != MainScene)
                continue;
            bool tombstone = IsTombstone(item.FurnitureId);
            bool sunflower = item.FurnitureId == "Sunflower";
            if (!tombstone && !sunflower) continue;
            Vector2I cells = item.ModelCells;
            if (cells == Vector2I.Zero) continue;
            if (Math.Abs(item.VoxelPos.Y - center.Y) > ScanHalfY) continue;
            if (Math.Abs(item.VoxelPos.Z - center.Z) > ScanHalfZ) continue;
            int baseX = item.VoxelPos.X - (cells.X - 1) / 2;
            int insideColumns = 0;
            for (int x = 0; x < cells.X; x++)
                if (Math.Abs(baseX + x - center.X) <= ScanHalfX)
                    insideColumns++;
            int insideCells = insideColumns * cells.Y;
            if (tombstone) tombstoneCells += insideCells;
            else sunflowerCells += insideCells;
        }

        GraveyardTileCount = Math.Max(0, tombstoneCells - sunflowerCells / 2);
        ZoneActive = GraveyardTileCount >= TileThreshold;
        _hasScanned = true;
    }

    /// <summary>Advance the vanilla SceneState.UpdateGraveyard intensity easing.</summary>
    private void StepVisual(float delta)
    {
        float target = Mathf.Clamp(
            (GraveyardTileCount - TileMin) / (float)(TileMax - TileMin), 0f, 1f);
        float rate = target > VisualIntensity ? VisualUpPerTick : VisualDownPerTick;
        // SceneState calls MoveTowards once per 60 Hz tick.
        VisualIntensity = Mathf.MoveToward(VisualIntensity, target, rate * Math.Max(0f, delta) * 60f);
        FilterProgress = Mathf.Lerp(0f, FilterMaxProgress, VisualIntensity);
        UpdateFilterTargetPosition();
        if (_filterMaterial != null)
        {
            _filterMaterial.SetShaderParameter("progress", FilterProgress);
            _filterMaterial.SetShaderParameter("intensity", FilterIntensity);
        }
        if (_filterLayer != null)
            _filterLayer.Visible = VisualIntensity > 0.0001f;
    }

    private void UpdateFilterTargetPosition()
    {
        Vector2 target = new(0.5f, 0.5f);
        if (IsInsideTree() && MainScene?.Player is { } player && GodotObject.IsInstanceValid(player))
        {
            var camera = GetViewport()?.GetCamera3D();
            Vector2 size = GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero;
            if (camera != null && size.X > 0.5f && size.Y > 0.5f)
            {
                Vector2 screen = camera.UnprojectPosition(player.GlobalPosition + Vector3.Up * 0.5f);
                target = new Vector2(
                    Mathf.Clamp(screen.X / size.X, 0f, 1f),
                    Mathf.Clamp(screen.Y / size.Y, 0f, 1f));
            }
        }
        FilterTargetPosition = target;
        _filterMaterial?.SetShaderParameter("target_position", target);
    }

    /// <summary>Deterministic test helper for the per-tick intensity easing.</summary>
    public void AdvanceVisualForTest(float seconds) => StepVisual(seconds);

    /// <summary>Vanilla AggregateTileCounts formula: tombstones (85) - sunflowers (27) / 2.</summary>
    public int ComputeTileCountForTest(int tombstoneCells, int sunflowerCells) =>
        Math.Max(0, tombstoneCells - sunflowerCells / 2);

    private static ShaderMaterial CreateFilterMaterial(Texture2D? noise)
    {
        const string code = """
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform sampler2D noise_tex : filter_linear, repeat_enable;
uniform float progress = 0.0;
uniform float intensity = 1.2;
uniform vec2 target_position = vec2(0.5, 0.5);

void fragment() {
	vec2 uv = SCREEN_UV;
	vec3 col = texture(screen_tex, uv).rgb;
	float lum = dot(col, vec3(0.299, 0.587, 0.114));
	// ScreenShaderData("FilterGraveyard") receives progress = Lerp(0, 0.75, intensity),
	// intensity = 1.2 and target position from SceneState.UpdateGraveyard.
	float strength = clamp(progress * intensity, 0.0, 1.0);
	vec3 desaturated = vec3(lum) * vec3(0.93, 0.96, 1.0);
	vec2 mist_uv = vec2(uv.x * 0.55 - TIME * 0.012, uv.y * 0.30);
	float mist_a = texture(noise_tex, mist_uv).r;
	float mist_b = texture(noise_tex, mist_uv * 2.3 + vec2(0.37, TIME * 0.007)).g;
	float mist = smoothstep(0.32, 0.78, mist_a * 0.65 + mist_b * 0.35);
	float desat = clamp(strength, 0.0, 0.9);
	vec3 graded = mix(col, desaturated, desat);
	vec2 centered = uv - target_position;
	float focus = smoothstep(0.85, 0.05, length(centered));
	graded = mix(graded, vec3(0.46, 0.49, 0.53), strength * (0.14 + mist * 0.26 + focus * 0.08));
	graded *= 1.0 - strength * 0.085;
	graded *= 1.0 - dot(centered, centered) * strength * 0.32;
	COLOR = vec4(clamp(graded, 0.0, 1.0), 1.0);
}
""";
        var material = new ShaderMaterial
        {
            Shader = new Shader
            {
                ResourceName = "GraveyardMistShader",
                Code = code,
            },
        };
        if (noise != null)
            material.SetShaderParameter("noise_tex", noise);
        material.SetShaderParameter("progress", 0f);
        material.SetShaderParameter("intensity", FilterIntensity);
        material.SetShaderParameter("target_position", new Vector2(0.5f, 0.5f));
        return material;
    }
}
