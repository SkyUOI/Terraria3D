using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D;

namespace Terraria3D.world;

public enum FluidType
{
    None,
    Water,
    Lava,
    Honey,
    Shimmer,
}

/// <summary>
/// Manages both static 3D fluid bodies (ponds, underground lakes, Underworld lava sea) and
/// a cellular falling/spreading liquid simulation (water, lava, honey).
/// Supports vanilla liquid mixing (Water + Lava -> Obsidian, Water + Honey -> Honey Block,
/// Lava + Honey -> Crispy Honey Block), buoyancy, drowning oxygen drain, lava burn and honey regen.
/// </summary>
public partial class FluidSystem : Node3D
{
    public sealed record FluidVolume(string Name, FluidType Type, Aabb Bounds, MeshInstance3D? Mesh);

    private struct SimCell
    {
        public FluidType Type;
        public int Level;

        public SimCell(FluidType type, int level)
        {
            Type = type;
            Level = level;
        }
    }

    public const float CellSize = Constants.BlockSize;
    public const int MaxCellLevel = 8;
    private const int MaxSimCells = 2048;
    private const double SimTickSeconds = 0.12;
    /// <summary>Dedicated render layer for lightweight fluid coverage/viscosity proxy
    /// meshes sampled by IngameEffectOverlays' WaterDistortion pipeline. The main camera
    /// excludes this layer; the coverage SubViewport camera renders only this layer.</summary>
    public const uint FluidCoverageLayerMask = 1u << 17;

    private readonly List<FluidVolume> _volumes = new();
    private float _honeyTickTimer;
    private double _breathTickAccumulator;
    private FluidType _lastPlayerFluid = FluidType.None;
    private bool _aetherShimmerAdded;
    private float _playerShimmerBuff;
    private float _playerShimmerTime;
    private uint _playerBaseCollisionMask;
    private bool _playerMaskOverridden;

    /// <summary>True while the player has vanilla Shimmering (buff 353) phase-sink state.</summary>
    public bool PlayerShimmering => _playerShimmerBuff > 0f;
    public float PlayerShimmerBuffSeconds => _playerShimmerBuff;
    public int ShimmerPhaseEvents { get; private set; }
    public int ShimmerUnstuckEvents { get; private set; }
    public string AetherFluidVolumeName => "AetherShimmer";
    public bool HasFluidVolume(string name)
    {
        foreach (var volume in _volumes)
            if (volume.Name == name) return true;
        return false;
    }
    public int FluidVolumeType(string name)
    {
        foreach (var volume in _volumes)
            if (volume.Name == name) return (int)volume.Type;
        return 0;
    }

    // ── Cellular liquid simulation ────────────────────────────────────
    private readonly Dictionary<Vector3I, SimCell> _cells = new();
    private readonly Dictionary<FluidType, MultiMeshInstance3D> _simVisuals = new();
    private readonly Dictionary<FluidType, MultiMeshInstance3D> _simCoverageVisuals = new();
    private readonly Dictionary<FluidType, ShaderMaterial> _coverageMaterials = new();
    private Shader? _coverageShader;
    private readonly List<(Vector3I Pos, int ModelId)> _pendingSolidEdits = new();
    private double _simAccumulator;
    private bool _simVisualsBuilt;

    public Main? MainScene { get; set; }
    public IReadOnlyList<FluidVolume> Volumes => _volumes;
    public int SimulationCellCount => _cells.Count;
    public int SimulationTickCount { get; private set; }
    public int MixEvents { get; private set; }
    public string LastMixResult { get; private set; } = string.Empty;
    public int LavaDamageEvents { get; private set; }
    public int DrownDamageEvents { get; private set; }
    public int SimulationTotalLevel
    {
        get
        {
            int total = 0;
            foreach (var (_, cell) in _cells) total += cell.Level;
            return total;
        }
    }

    public void AddFluidBox(string name, int fluidType, Vector3 center, Vector3 size) =>
        AddVolume(name, (FluidType)fluidType, center, size);

    public int GetFluidTypeAt(Vector3 worldPos) => (int)GetFluidAt(worldPos);

    public string MixFluids(int a, int b) => CombineFluids((FluidType)a, (FluidType)b) ?? string.Empty;

    public FluidVolume AddVolume(string name, FluidType type, Vector3 center, Vector3 size)
    {
        var bounds = new Aabb(center - size * 0.5f, size);
        bool isOcean = name is "WestOcean" or "EastOcean";
        string biome = isOcean ? "Ocean" : ResolveFluidBiomeAt(center);
        float waveAmp = ComputeVolumeWaveAmplitude(type, isOcean);
        float shoreX = isOcean ? (center.X >= 0f ? bounds.Position.X : bounds.End.X) : 0f;
        float outerX = isOcean ? (center.X >= 0f ? bounds.End.X : Math.Abs(bounds.Position.X)) : 0f;
        float halfZ = isOcean ? size.Z * 0.5f : 0f;
        var material = CreateFluidMaterial(
            type,
            simulation: false,
            biome: biome,
            isOcean: isOcean,
            waveAmplitude: waveAmp,
            oceanShoreX: shoreX,
            oceanOuterX: outerX,
            oceanHalfZ: halfZ,
            edgeDampCenter: isOcean ? Vector2.Zero : new Vector2(center.X, center.Z),
            edgeDampHalf: isOcean ? Vector2.Zero : new Vector2(size.X * 0.5f, size.Z * 0.5f),
            horizonFadeStart: isOcean ? 115f : 0f,
            horizonFadeEnd: isOcean ? 185f : 0f);
        int subW = isOcean
            ? Math.Clamp((int)(size.X / 1.4f), 8, 40)
            : Math.Clamp((int)(size.X / 1.0f), 2, 16);
        int subD = isOcean
            ? Math.Clamp((int)(size.Z / 2.8f), 16, 64)
            : Math.Clamp((int)(size.Z / 1.0f), 2, 16);
        var boxMesh = new BoxMesh
        {
            Size = size,
            SubdivideWidth = subW,
            SubdivideDepth = subD,
        };
        var mesh = new MeshInstance3D
        {
            Name = name,
            Position = center,
            Mesh = boxMesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = isOcean ? 8f : 2f,
        };
        AddChild(mesh);
        mesh.AddChild(new MeshInstance3D
        {
            Name = name + "_Coverage",
            Mesh = boxMesh,
            MaterialOverride = GetCoverageMaterial(type),
            Layers = FluidCoverageLayerMask,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = isOcean ? 8f : 2f,
        });

        if (type == FluidType.Lava)
        {
            mesh.AddChild(new OmniLight3D
            {
                LightColor = new Color(1f, 0.42f, 0.12f),
                LightEnergy = 2.2f,
                OmniRange = Math.Max(size.X, size.Z) + 4f,
                ShadowEnabled = false,
            });
        }
        else if (type == FluidType.Shimmer)
        {
            // Vanilla Shimmer emits a bright pinkish-purple glow; light the Aether cavern.
            mesh.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.88f, 0.52f, 1f),
                LightEnergy = 4.5f,
                OmniRange = Math.Max(size.X, size.Z) * 1.35f + 7f,
                ShadowEnabled = false,
            });
        }

        var vol = new FluidVolume(name, type, bounds, mesh);
        _volumes.Add(vol);
        return vol;
    }

    private sealed record TrackedFluidMaterial(ShaderMaterial Material, FluidType Type, string Biome, bool IsOcean);

    private sealed record TrackedSeabedShelf(
        MeshInstance3D Mesh,
        StandardMaterial3D Material,
        int SideSign,
        float InnerWorldX,
        float WaterTopWorldY);

    private static Shader? _waterShader;
    private static Shader? _underwaterShader;
    private readonly List<TrackedFluidMaterial> _waterMaterials = new();
    private readonly List<TrackedSeabedShelf> _seabedShelves = new();
    private MeshInstance3D? _underwaterQuad;
    private ShaderMaterial? _underwaterMaterial;
    private double _waterAtmosphereTimer;
    private bool _lastWaterBloodMoon;

    public bool IsCameraSubmerged { get; private set; }
    public FluidType ActiveSubmergedFluid { get; private set; } = FluidType.None;
    public int ActiveSubmergedFluidType => (int)ActiveSubmergedFluid;
    public bool UnderwaterOverlayActive =>
        _underwaterQuad != null && GodotObject.IsInstanceValid(_underwaterQuad) && _underwaterQuad.Visible;
    public int OceanHorizonMeshCount { get; private set; }

    private static float ComputeVolumeWaveAmplitude(FluidType type, bool isOcean) =>
        type == FluidType.Honey ? 0f : (isOcean ? 0.045f : 0.014f);

    /// <summary>
    /// Adds purely visual horizon ocean surface skirts and a gentle descending outer seabed
    /// shelf beyond bounded world edges so the Ocean stretches seamlessly into pano_ocean
    /// instead of ending abruptly at BoundHalfX. Does not alter gameplay FluidVolume bounds.
    /// </summary>
    private static ImageTexture? _seabedSandTexture;

    private static ImageTexture GetOrCreateSeabedSandTexture()
    {
        if (_seabedSandTexture != null) return _seabedSandTexture;
        const int sz = 16;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgb8);
        Color[] sandPalette =
        [
            new Color("c9b263"),
            new Color("bfa455"),
            new Color("b3984a"),
            new Color("a48940"),
            new Color("d3bd6e"),
        ];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                uint h = (uint)(x * 374761393 + y * 668265263) ^ 0x5A4D1u;
                h = (h ^ (h >> 13)) * 1274126177u;
                img.SetPixel(x, y, sandPalette[(h >> 16) % (uint)sandPalette.Length]);
            }
        _seabedSandTexture = ImageTexture.CreateFromImage(img);
        return _seabedSandTexture;
    }

    public void AddOceanHorizonExtension(
        string name,
        FluidType type,
        int sideSign,
        float innerWorldX,
        float outerWorldX,
        float waterTopWorldY,
        float seabedTopWorldY,
        float halfWorldZ)
    {
        if (sideSign == 0) return;
        const float seawardSpan = 220f;
        const float flankSpanZ = 200f;
        float shoreSignedX = sideSign > 0 ? innerWorldX : -innerWorldX;
        // Horizon skirt stays on exact Y=waterTopWorldY (waveAmplitude=0) while the playable
        // ocean damps its vertex waves cleanly to 0 at the shared seam -> zero T-junction crack!
        var skirtMat = CreateFluidMaterial(
            type,
            simulation: false,
            biome: "Ocean",
            isOcean: true,
            waveAmplitude: 0f,
            oceanShoreX: shoreSignedX,
            horizonFadeStart: 105f,
            horizonFadeEnd: 215f);

        void AddSurfacePlane(string suffix, float minX, float maxX, float minZ, float maxZ, int subW, int subD)
        {
            float sx = maxX - minX;
            float sz = maxZ - minZ;
            if (sx <= 0.01f || sz <= 0.01f) return;
            var plane = new PlaneMesh
            {
                Size = new Vector2(sx, sz),
                SubdivideWidth = subW,
                SubdivideDepth = subD,
            };
            var mi = new MeshInstance3D
            {
                Name = $"{name}_{suffix}",
                Position = new Vector3((minX + maxX) * 0.5f, waterTopWorldY, (minZ + maxZ) * 0.5f),
                Mesh = plane,
                MaterialOverride = skirtMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                ExtraCullMargin = 64f,
            };
            AddChild(mi);
            mi.AddChild(new MeshInstance3D
            {
                Name = $"{name}_{suffix}_Coverage",
                Mesh = plane,
                MaterialOverride = GetCoverageMaterial(type),
                Layers = FluidCoverageLayerMask,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                ExtraCullMargin = 64f,
            });
            OceanHorizonMeshCount++;
        }

        float totalHalfZ = halfWorldZ + flankSpanZ;
        if (sideSign > 0)
        {
            AddSurfacePlane("HorizonSeaward", outerWorldX, outerWorldX + seawardSpan, -totalHalfZ, totalHalfZ, 12, 16);
            AddSurfacePlane("HorizonNorth", innerWorldX, outerWorldX, -totalHalfZ, -halfWorldZ, 4, 12);
            AddSurfacePlane("HorizonSouth", innerWorldX, outerWorldX, halfWorldZ, totalHalfZ, 4, 12);
        }
        else
        {
            AddSurfacePlane("HorizonSeaward", -outerWorldX - seawardSpan, -outerWorldX, -totalHalfZ, totalHalfZ, 12, 16);
            AddSurfacePlane("HorizonNorth", -outerWorldX, -innerWorldX, -totalHalfZ, -halfWorldZ, 4, 12);
            AddSurfacePlane("HorizonSouth", -outerWorldX, -innerWorldX, halfWorldZ, totalHalfZ, 4, 12);
        }

        // Visual-only outer sandy seabed continuation (pixel-tiled to match voxel Sand) so swimming near BoundHalfX never exposes a void cliff.
        const float shelfSpanX = 64f;
        const float shelfDropY = 4.5f;
        float shelfHalfZ = halfWorldZ + 48f;
        float x0 = sideSign > 0 ? outerWorldX : -outerWorldX;
        float x1 = x0 + sideSign * shelfSpanX;
        float y0 = seabedTopWorldY;
        float y1 = seabedTopWorldY - shelfDropY;
        float uSpan = shelfSpanX / Constants.BlockSize;
        float vSpan = (shelfHalfZ * 2f) / Constants.BlockSize;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 v00 = new(x0, y0, -shelfHalfZ);
        Vector3 v01 = new(x0, y0, shelfHalfZ);
        Vector3 v10 = new(x1, y1, -shelfHalfZ);
        Vector3 v11 = new(x1, y1, shelfHalfZ);
        Vector2 uv00 = new(0f, 0f);
        Vector2 uv01 = new(0f, vSpan);
        Vector2 uv10 = new(uSpan, 0f);
        Vector2 uv11 = new(uSpan, vSpan);
        st.SetNormal(Vector3.Up);
        if (sideSign > 0)
        {
            st.SetUV(uv00); st.AddVertex(v00); st.SetUV(uv10); st.AddVertex(v10); st.SetUV(uv11); st.AddVertex(v11);
            st.SetUV(uv00); st.AddVertex(v00); st.SetUV(uv11); st.AddVertex(v11); st.SetUV(uv01); st.AddVertex(v01);
        }
        else
        {
            st.SetUV(uv00); st.AddVertex(v00); st.SetUV(uv11); st.AddVertex(v11); st.SetUV(uv10); st.AddVertex(v10);
            st.SetUV(uv00); st.AddVertex(v00); st.SetUV(uv01); st.AddVertex(v01); st.SetUV(uv11); st.AddVertex(v11);
        }
        var shelfMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = GetOrCreateSeabedSandTexture(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            AlbedoColor = new Color(0.95f, 0.93f, 0.88f),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var shelf = new MeshInstance3D
        {
            Name = $"{name}_SeabedShelf",
            Mesh = st.Commit(),
            MaterialOverride = shelfMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = 32f,
            Visible = false,
        };
        AddChild(shelf);
        _seabedShelves.Add(new TrackedSeabedShelf(shelf, shelfMat, sideSign, innerWorldX, waterTopWorldY));
        OceanHorizonMeshCount++;
    }

    private string ResolveFluidBiomeAt(Vector3 worldPos)
    {
        int vx = Mathf.FloorToInt(worldPos.X / CellSize);
        int vz = Mathf.FloorToInt(worldPos.Z / CellSize);
        if (WorldPlan.IsInOceanBandVoxelX(vx)) return "Ocean";
        return BiomeDetector.GetGenerationBiome(vx, vz);
    }

    /// <summary>Vanilla Liquid_0..13 biome water palette calibrated to Sea.png and Snow.png.</summary>
    public static (Color Deep, Color Shallow, Color Crest) GetBiomeWaterPalette(string biome, bool bloodMoon = false)
    {
        if (bloodMoon)
            return (new Color("7c0f14"), new Color("d41c1d"), new Color("ff8086"));
        return biome switch
        {
            // Snow.png: bright glacial teal-cyan water
            "Snow" => (new Color("0b4c7a"), new Color("279dce"), new Color("a8ecff")),
            // Jungle: tropical turquoise water (Liquid_3)
            "Jungle" => (new Color("0c625b"), new Color("18a89a"), new Color("8ff0df")),
            // Desert: warm oasis emerald-amber water (Liquid_6/12)
            "Desert" => (new Color("1e6e58"), new Color("35b88e"), new Color("b0f2d4")),
            // Corruption: deep violet water (Liquid_2)
            "Corruption" => (new Color("2c1a5c"), new Color("4b2e90"), new Color("a68ce8")),
            // Crimson: blood-rose water (Liquid_10)
            "Crimson" => (new Color("681f31"), new Color("bf4961"), new Color("f09aa8")),
            // Hallow: magenta water (Liquid_4)
            "Hallow" => (new Color("6b127c"), new Color("bf23d5"), new Color("f4a6ff")),
            // Sea.png & Forest: deep cobalt ocean blue (Liquid_0/13) with crisp cyan crest
            _ => (new Color("0a2a88"), new Color("1752c2"), new Color("8cd8ff")),
        };
    }

    private Material CreateFluidMaterial(
        FluidType type,
        bool simulation = false,
        string biome = "Forest",
        bool isOcean = false,
        float waveAmplitude = 0f,
        float oceanShoreX = 0f,
        float oceanOuterX = 0f,
        float oceanHalfZ = 0f,
        Vector2? edgeDampCenter = null,
        Vector2? edgeDampHalf = null,
        float horizonFadeStart = 0f,
        float horizonFadeEnd = 0f)
    {
        _waterShader ??= GD.Load<Shader>("res://src/world/terraria_water.gdshader");
        if (_waterShader != null)
        {
            var (deep, shallow, crest) = GetBiomeWaterPalette(biome);
            var mat = new ShaderMaterial { Shader = _waterShader };
            mat.SetShaderParameter("fluid_kind", type switch
            {
                FluidType.Lava => 1,
                FluidType.Honey => 2,
                FluidType.Shimmer => 3,
                _ => 0,
            });
            mat.SetShaderParameter("deep_color", new Vector3(deep.R, deep.G, deep.B));
            mat.SetShaderParameter("shallow_color", new Vector3(shallow.R, shallow.G, shallow.B));
            mat.SetShaderParameter("crest_color", new Vector3(crest.R, crest.G, crest.B));
            mat.SetShaderParameter("base_alpha", type switch
            {
                FluidType.Lava => 0.94f,
                FluidType.Honey => 0.84f,
                FluidType.Shimmer => 0.82f,
                _ => simulation ? 0.82f : 0.78f,
            });
            mat.SetShaderParameter("wave_amplitude", waveAmplitude * GameSettings.WaveQualityScale);
            mat.SetShaderParameter("is_ocean_surface", isOcean ? 1f : 0f);
            mat.SetShaderParameter("ocean_shore_x", oceanShoreX);
            mat.SetShaderParameter("ocean_outer_x", oceanOuterX);
            mat.SetShaderParameter("ocean_half_z", oceanHalfZ);
            mat.SetShaderParameter("edge_damp_center", edgeDampCenter ?? Vector2.Zero);
            mat.SetShaderParameter("edge_damp_half", edgeDampHalf ?? Vector2.Zero);
            mat.SetShaderParameter("horizon_fade_start", horizonFadeStart);
            mat.SetShaderParameter("horizon_fade_end", horizonFadeEnd);
            _waterMaterials.Add(new TrackedFluidMaterial(mat, type, biome, isOcean));
            return mat;
        }

        Color col = type switch
        {
            FluidType.Lava => new Color(0.98f, 0.34f, 0.08f, simulation ? 0.90f : 0.88f),
            FluidType.Honey => new Color(0.95f, 0.72f, 0.14f, simulation ? 0.86f : 0.82f),
            FluidType.Shimmer => new Color(0.88f, 0.52f, 1.0f, simulation ? 0.82f : 0.76f),
            _ => new Color(0.14f, 0.52f, 0.92f, simulation ? 0.72f : 0.62f),
        };
        return new StandardMaterial3D
        {
            AlbedoColor = col,
            Roughness = 0.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private void EnsureUnderwaterOverlay()
    {
        if (_underwaterQuad != null && GodotObject.IsInstanceValid(_underwaterQuad)) return;
        _underwaterShader ??= GD.Load<Shader>("res://src/world/underwater_volume.gdshader");
        if (_underwaterShader == null) return;
        _underwaterMaterial = new ShaderMaterial
        {
            Shader = _underwaterShader,
            RenderPriority = 20,
        };
        _underwaterQuad = new MeshInstance3D
        {
            Name = "UnderwaterVolumeQuad",
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
            MaterialOverride = _underwaterMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = 16384f,
            Visible = false,
        };
        AddChild(_underwaterQuad);
    }

    private bool TryFindCameraFluid(
        Vector3 camPos,
        out FluidType type,
        out float surfaceY,
        out string biome,
        out float waveAmplitude)
    {
        type = FluidType.None;
        surfaceY = 0f;
        biome = "Forest";
        waveAmplitude = 0f;

        const float waterlineMargin = 0.30f;
        var camCell = WorldToCell(camPos);
        bool remixCentralDry = WorldFeatures.IsInRemixCentralClearedCell(camCell.X, camCell.Y, camCell.Z);

        // 1. Static fluid volumes (oceans, ponds, sky lakes, beehive honey, shimmer, underworld lava).
        if (!remixCentralDry)
        {
            float bestTop = float.NegativeInfinity;
            foreach (var v in _volumes)
            {
                if (v.Type == FluidType.None) continue;
                var b = v.Bounds;
                if (camPos.X < b.Position.X || camPos.X > b.End.X ||
                    camPos.Z < b.Position.Z || camPos.Z > b.End.Z)
                    continue;
                if (camPos.Y < b.Position.Y || camPos.Y > b.End.Y + waterlineMargin)
                    continue;
                if (b.End.Y > bestTop)
                {
                    bestTop = b.End.Y;
                    type = v.Type;
                    surfaceY = b.End.Y;
                    bool isOcean = v.Name is "WestOcean" or "EastOcean";
                    biome = isOcean ? "Ocean" : ResolveFluidBiomeAt(camPos);
                    waveAmplitude = ComputeVolumeWaveAmplitude(v.Type, isOcean);
                }
            }
            if (type != FluidType.None)
                return true;
        }

        // 2. Cellular simulated liquid cells around the camera.
        for (int dy = 0; dy >= -1; dy--)
        {
            var probeCell = camCell + new Vector3I(0, dy, 0);
            if (!_cells.TryGetValue(probeCell, out var sim) || sim.Level <= 0) continue;
            float cellBottom = CellBottomCenter(probeCell).Y;
            float cellTop = cellBottom + SimulatedCellSurfaceHeight(sim.Level);
            if (camPos.Y >= cellBottom && camPos.Y <= cellTop + 0.18f)
            {
                type = sim.Type;
                surfaceY = cellTop;
                biome = ResolveFluidBiomeAt(camPos);
                waveAmplitude = 0f;
                return true;
            }
        }

        // 3. Underworld global lava sea fallback (matches GetFluidAt).
        float lavaTop = WorldPlan.RemixTerrainActive ? -206.5f : -85f;
        if (!remixCentralDry && camPos.Y <= lavaTop + 0.25f)
        {
            type = FluidType.Lava;
            surfaceY = lavaTop;
            biome = "Underworld";
            waveAmplitude = 0f;
            return true;
        }

        return false;
    }

    /// <summary>Immediately refresh the volumetric underwater overlay for the active Camera3D.</summary>
    public void UpdateUnderwaterOverlayNow()
    {
        EnsureUnderwaterOverlay();
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null || !GodotObject.IsInstanceValid(cam))
        {
            IsCameraSubmerged = false;
            ActiveSubmergedFluid = FluidType.None;
            if (_underwaterQuad != null && GodotObject.IsInstanceValid(_underwaterQuad))
                _underwaterQuad.Visible = false;
            return;
        }

        Vector3 camPos = cam.GlobalPosition;
        // Show the visual outer seabed continuation only when the camera is swimming near or
        // inside that Ocean basin so distant Sky Islands never see an unwatered seabed shelf.
        for (int i = _seabedShelves.Count - 1; i >= 0; i--)
        {
            var shelf = _seabedShelves[i];
            if (shelf.Mesh == null || !GodotObject.IsInstanceValid(shelf.Mesh))
            {
                _seabedShelves.RemoveAt(i);
                continue;
            }
            bool onSide = shelf.SideSign > 0
                ? camPos.X >= shelf.InnerWorldX - 6f
                : camPos.X <= -shelf.InnerWorldX + 6f;
            shelf.Mesh.Visible = onSide && camPos.Y <= shelf.WaterTopWorldY + 1.5f;
        }

        if (!TryFindCameraFluid(camPos, out FluidType type, out float surfaceY, out string biome, out float waveAmp))
        {
            IsCameraSubmerged = false;
            ActiveSubmergedFluid = FluidType.None;
            if (_underwaterQuad != null && GodotObject.IsInstanceValid(_underwaterQuad))
                _underwaterQuad.Visible = false;
            return;
        }

        ActiveSubmergedFluid = type;
        IsCameraSubmerged = camPos.Y <= surfaceY + 0.05f;
        if (_underwaterQuad == null || _underwaterMaterial == null) return;

        var cycle = MainScene?.DayCycleNode;
        bool bloodMoon = cycle != null && cycle.BloodMoonActive && cycle.IsNight;
        float daylight = 1f;
        Color tint = new(1f, 0.98f, 0.95f);
        if (cycle != null)
        {
            bool isSurface = cycle.CurrentDepth == DepthLayer.Surface;
            float dayFactor = cycle.IsNight ? 0.30f : 1.0f;
            float eclipseFactor = 1f - 0.55f * Mathf.Clamp(cycle.EclipseDarknessBlend, 0f, 1f);
            daylight = isSurface && !cycle.IsNight ? Mathf.Clamp(eclipseFactor, 0f, 1f) : 0f;
            tint = bloodMoon
                ? new Color(0.75f, 0.26f, 0.28f)
                : new Color(dayFactor * eclipseFactor, dayFactor * 0.98f * eclipseFactor, dayFactor * 0.95f * eclipseFactor);
            if (!isSurface)
                tint *= 0.45f;
        }

        var (deep, shallow, crest) = GetBiomeWaterPalette(biome, bloodMoon);
        _underwaterMaterial.SetShaderParameter("fluid_kind", type switch
        {
            FluidType.Lava => 1,
            FluidType.Honey => 2,
            FluidType.Shimmer => 3,
            _ => 0,
        });
        _underwaterMaterial.SetShaderParameter("surface_y", surfaceY);
        _underwaterMaterial.SetShaderParameter("wave_amplitude", waveAmp * GameSettings.WaveQualityScale);
        _underwaterMaterial.SetShaderParameter("cam_near", Math.Max(0.02f, cam.Near));
        _underwaterMaterial.SetShaderParameter("deep_color", new Vector3(deep.R, deep.G, deep.B));
        _underwaterMaterial.SetShaderParameter("shallow_color", new Vector3(shallow.R, shallow.G, shallow.B));
        _underwaterMaterial.SetShaderParameter("crest_color", new Vector3(crest.R, crest.G, crest.B));
        _underwaterMaterial.SetShaderParameter("light_tint", new Vector3(tint.R, tint.G, tint.B));
        _underwaterMaterial.SetShaderParameter("daylight", daylight);
        _underwaterMaterial.SetShaderParameter("fog_density", type switch
        {
            FluidType.Lava => 0.46f,
            FluidType.Honey => 0.30f,
            FluidType.Shimmer => 0.12f,
            _ => 0.115f,
        });
        _underwaterMaterial.SetShaderParameter("base_tint", type switch
        {
            FluidType.Lava => 0.62f,
            FluidType.Honey => 0.50f,
            FluidType.Shimmer => 0.28f,
            _ => 0.22f,
        });
        _underwaterMaterial.SetShaderParameter("max_fog_alpha", type switch
        {
            FluidType.Lava => 0.992f,
            FluidType.Honey => 0.992f,
            FluidType.Shimmer => 0.985f,
            _ => 0.992f,
        });
        _underwaterQuad.Visible = true;
    }

    private void SyncFluidAtmosphere(double delta)
    {
        _waterAtmosphereTimer += delta;
        if (_waterAtmosphereTimer < 0.25) return;
        _waterAtmosphereTimer = 0;
        var cycle = MainScene?.DayCycleNode;
        if (cycle == null || (_waterMaterials.Count == 0 && _seabedShelves.Count == 0)) return;

        bool bloodMoon = cycle.BloodMoonActive && cycle.IsNight;
        float dayFactor = cycle.IsNight ? 0.32f : 1.0f;
        float eclipseFactor = 1f - 0.55f * Mathf.Clamp(cycle.EclipseDarknessBlend, 0f, 1f);
        Color tint = bloodMoon
            ? new Color(0.75f, 0.26f, 0.28f)
            : new Color(dayFactor * eclipseFactor, dayFactor * 0.98f * eclipseFactor, dayFactor * 0.95f * eclipseFactor);
        Color skyHor = cycle.SkyHorizonColorForTest;
        bool isSurface = cycle.CurrentDepth == DepthLayer.Surface;
        float fogStrength = isSurface ? 0.50f : 0.55f;
        Color inlandFog = isSurface ? skyHor : new Color(0.03f, 0.03f, 0.04f);
        // Matches pano_ocean.png cobalt sea color beneath the horizon so 3D Ocean melts invisibly into the backdrop.
        Color oceanHorizonFog = isSurface
            ? (bloodMoon ? new Color("5a1016") : new Color("163f9e") * tint)
            : new Color(0.02f, 0.03f, 0.05f);
        bool paletteChanged = bloodMoon != _lastWaterBloodMoon;
        _lastWaterBloodMoon = bloodMoon;

        for (int i = _waterMaterials.Count - 1; i >= 0; i--)
        {
            var entry = _waterMaterials[i];
            if (entry.Material == null || !GodotObject.IsInstanceValid(entry.Material))
            {
                _waterMaterials.RemoveAt(i);
                continue;
            }
            if (paletteChanged && entry.Type == FluidType.Water)
            {
                var (deep, shallow, crest) = GetBiomeWaterPalette(entry.Biome, bloodMoon);
                entry.Material.SetShaderParameter("deep_color", new Vector3(deep.R, deep.G, deep.B));
                entry.Material.SetShaderParameter("shallow_color", new Vector3(shallow.R, shallow.G, shallow.B));
                entry.Material.SetShaderParameter("crest_color", new Vector3(crest.R, crest.G, crest.B));
            }
            Color fog = entry.IsOcean ? oceanHorizonFog : inlandFog;
            float strength = entry.IsOcean ? (isSurface ? 0.85f : 0.65f) : fogStrength;
            entry.Material.SetShaderParameter("light_tint", new Vector3(tint.R, tint.G, tint.B));
            entry.Material.SetShaderParameter("horizon_fog_color", new Vector3(fog.R, fog.G, fog.B));
            entry.Material.SetShaderParameter("sky_reflect_color", new Vector3(skyHor.R, skyHor.G, skyHor.B));
            entry.Material.SetShaderParameter("horizon_fog_strength", strength);
        }

        Color shelfCol = new Color(0.95f, 0.93f, 0.88f) * tint;
        for (int i = _seabedShelves.Count - 1; i >= 0; i--)
        {
            var shelfMat = _seabedShelves[i].Material;
            if (shelfMat == null || !GodotObject.IsInstanceValid(shelfMat))
            {
                _seabedShelves.RemoveAt(i);
                continue;
            }
            shelfMat.AlbedoColor = shelfCol;
        }
    }

    public override void _Ready()
    {
        base._Ready();
        EnsureSimVisuals();
        EnsureUnderwaterOverlay();
        EnsureAetherShimmerVolume();
    }

    /// <summary>
    /// Register the deterministic Aether/Shimmer pool static volume matching the cells carved
    /// by WorldFeatures.GenerateAether (21x21 cells, 4 cells deep, top cell = AetherFloorY).
    /// </summary>
    private void EnsureAetherShimmerVolume()
    {
        if (_aetherShimmerAdded || MainScene?.Terrain == null) return;
        _aetherShimmerAdded = true;
        int cx = WorldFeatures.AetherCenterX, cz = WorldFeatures.AetherCenterZ;
        int floorY = WorldFeatures.AetherFloorY;
        int half = WorldFeatures.AetherPoolHalfXZ;
        int depth = WorldFeatures.AetherPoolDepth;
        Vector3 center = MainScene.Terrain.ToGlobal(new Vector3(
            cx + 0.5f, floorY + 1f - depth * 0.5f, cz + 0.5f));
        float width = (half * 2 + 1) * Constants.BlockSize - 0.12f;
        float height = depth * Constants.BlockSize - 0.06f;
        AddVolume("AetherShimmer", FluidType.Shimmer, center, new Vector3(width, height, width));
    }

    private void EnsureSimVisuals()
    {
        if (_simVisualsBuilt) return;
        _simVisualsBuilt = true;
        var box = new BoxMesh { Size = Vector3.One };
        foreach (FluidType type in new[] { FluidType.Water, FluidType.Lava, FluidType.Honey, FluidType.Shimmer })
        {
            var mm = new MultiMesh
            {
                Mesh = box,
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                InstanceCount = 0,
            };
            var instance = new MultiMeshInstance3D
            {
                Name = $"Simulated{type}",
                Multimesh = mm,
                MaterialOverride = CreateFluidMaterial(type, simulation: true),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(instance);
            _simVisuals[type] = instance;
            var coverage = new MultiMeshInstance3D
            {
                Name = $"Simulated{type}Coverage",
                Multimesh = mm,
                MaterialOverride = GetCoverageMaterial(type),
                Layers = FluidCoverageLayerMask,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                Visible = false,
            };
            AddChild(coverage);
            _simCoverageVisuals[type] = coverage;
        }
    }

    /// <summary>Vanilla LiquidRenderer.VISCOSITY_MASK values normalized to 0..1.</summary>
    public static float CoverageViscosityMask(FluidType type) => type switch
    {
        FluidType.Lava => 200f / 255f,
        FluidType.Honey => 240f / 255f,
        _ => 0f,
    };

    /// <summary>3D-mapped fluid coverage/viscosity/depth proxy material. Red/green
    /// encode normalized 16-bit linear view-space depth, blue encodes the vanilla
    /// VISCOSITY_MASK (water/shimmer 0, lava 200/255, honey 240/255), alpha 1 marks
    /// liquid coverage for the WaterDistortion coverage composite.</summary>
    private ShaderMaterial GetCoverageMaterial(FluidType type)
    {
        if (_coverageMaterials.TryGetValue(type, out var existing)) return existing;
        _coverageShader ??= new Shader
        {
            Code = """
                shader_type spatial;
                render_mode unshaded, cull_disabled;
                uniform float viscosity = 0.0;
                uniform float inv_depth_range = 0.0009765625;
                void fragment() {
                    float d = clamp(-VERTEX.z * inv_depth_range, 0.0, 1.0);
                    float v = floor(d * 65535.0 + 0.5);
                    float hi = floor(v / 256.0) / 255.0;
                    float lo = mod(v, 256.0) / 255.0;
                    ALBEDO = vec3(hi, lo, viscosity);
                }
                """,
        };
        float viscosity = CoverageViscosityMask(type);
        var mat = new ShaderMaterial { Shader = _coverageShader };
        mat.SetShaderParameter("viscosity", viscosity);
        mat.SetShaderParameter("inv_depth_range", 1f / 1024f);
        _coverageMaterials[type] = mat;
        return mat;
    }

    /// <summary>Update proxy depth encoding range shared with the coverage composite.</summary>
    public void SetCoverageDepthRange(float depthRange)
    {
        float inv = 1f / Mathf.Max(depthRange, 0.1f);
        foreach (var material in _coverageMaterials.Values)
            material.SetShaderParameter("inv_depth_range", inv);
    }

    public FluidType GetFluidAt(Vector3 worldPos)
    {
        var cell = WorldToCell(worldPos);
        bool remixCentralDry = WorldFeatures.IsInRemixCentralClearedCell(cell.X, cell.Y, cell.Z);
        // Underworld global lava sea deep below the caverns. Remix relocates the surface
        // and ocean band down near the Underworld; the explicit UnderworldLava volume
        // covers the fortress sea, while this fallback only triggers deep below the
        // starting mound floor (local Y <= -413 => world Y <= -206.5) so the Underworld
        // spawn terrace is not treated as immersed in lava. FinishRemixWorld's central
        // Underworld clearing drains generated static liquids inside the central band,
        // while simulation cells placed later still win inside that band.
        if (WorldPlan.RemixTerrainActive)
        {
            if (!remixCentralDry && worldPos.Y < -206.5f)
                return FluidType.Lava;
        }
        else if (worldPos.Y < -85f)
        {
            return FluidType.Lava;
        }

        if (_cells.TryGetValue(cell, out var sim) && sim.Level > 0)
            return sim.Type;
        if (remixCentralDry)
            return FluidType.None;

        foreach (var v in _volumes)
        {
            if (v.Bounds.HasPoint(worldPos))
                return v.Type;
        }
        return FluidType.None;
    }

    public static Vector3I WorldToCell(Vector3 worldPos) => new(
        Mathf.FloorToInt(worldPos.X / CellSize),
        Mathf.FloorToInt(worldPos.Y / CellSize),
        Mathf.FloorToInt(worldPos.Z / CellSize));

    private Vector3 CellBottomCenter(Vector3I cell)
    {
        if (MainScene?.Terrain != null)
            return MainScene.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f));
        return new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f) * CellSize;
    }

    // ── Cellular simulation API ───────────────────────────────────────

    public bool AddSimulationSource(Vector3 worldPos, int fluidType, int level = MaxCellLevel) =>
        AddSimulationSource(worldPos, (FluidType)fluidType, level);

    public bool AddSimulationSource(Vector3 worldPos, FluidType type, int level = MaxCellLevel)
    {
        if (type == FluidType.None || level <= 0) return false;
        EnsureSimVisuals();
        var cell = WorldToCell(worldPos);
        level = Math.Clamp(level, 1, MaxCellLevel);

        if (IsSolidCell(cell))
            return false;

        if (_cells.TryGetValue(cell, out var existing))
        {
            if (existing.Type == type)
            {
                existing.Level = Math.Min(MaxCellLevel, existing.Level + level);
                _cells[cell] = existing;
                RebuildSimulationVisuals();
                return true;
            }
            string? mixed = CombineFluids(existing.Type, type);
            if (mixed == null) return false;
            _cells.Remove(cell);
            LastMixResult = mixed;
            MixEvents++;
            TryPlaceSolidAt(cell, mixed);
            RebuildSimulationVisuals();
            return true;
        }

        if (_cells.Count >= MaxSimCells) return false;
        _cells[cell] = new SimCell(type, level);
        RebuildSimulationVisuals();
        return true;
    }

    public int GetSimulationFluidTypeAt(Vector3 worldPos) =>
        _cells.TryGetValue(WorldToCell(worldPos), out var cell) ? (int)cell.Type : 0;

    public int GetSimulationLevelAt(Vector3 worldPos) =>
        _cells.TryGetValue(WorldToCell(worldPos), out var cell) ? cell.Level : 0;

    public IEnumerable<(Vector3I Cell, int Type, int Level)> ExportSimulationCells()
    {
        foreach (var (cell, state) in _cells)
            if (state.Level > 0)
                yield return (cell, (int)state.Type, state.Level);
    }

    public void SetSimulationCell(Vector3I cell, int fluidType, int level) =>
        SetSimulationCell(cell, (FluidType)fluidType, level);

    public void SetSimulationCell(Vector3I cell, FluidType type, int level)
    {
        EnsureSimVisuals();
        if (type == FluidType.None || level <= 0) _cells.Remove(cell);
        else _cells[cell] = new SimCell(type, Math.Clamp(level, 1, MaxCellLevel));
        RebuildSimulationVisuals();
    }

    public void ClearSimulation()
    {
        _cells.Clear();
        _pendingSolidEdits.Clear();
        LastMixResult = string.Empty;
        RebuildSimulationVisuals();
    }

    /// <summary>Remove the topmost simulated liquid cell at a world position (used by buckets).</summary>
    public bool ConsumeSimulationAt(Vector3 worldPos)
    {
        if (!_cells.Remove(WorldToCell(worldPos))) return false;
        RebuildSimulationVisuals();
        return true;
    }

    public static bool IsBucketableFluid(FluidType type) =>
        type is FluidType.Water or FluidType.Lava or FluidType.Honey;

    /// <summary>
    /// Empty Bucket scoop (vanilla Player.ItemCheck_UseBuckets): a bucket can hold Water, Lava or
    /// Honey but never Shimmer, and tiny puddles fail the 3x3 sum check (vanilla liquid > 100/255).
    /// Scooping drains the target cell and enough neighboring cells to fill one 255-unit bucket.
    /// </summary>
    public bool TryScoopLiquid(Vector3 worldPos, out FluidType scoopedType)
    {
        scoopedType = FluidType.None;
        var cell = WorldToCell(worldPos);
        if (_cells.TryGetValue(cell, out var target) && target.Level > 0)
        {
            if (!IsBucketableFluid(target.Type)) return false;
            int total = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (_cells.TryGetValue(cell + new Vector3I(dx, dy, dz), out var around) &&
                            around.Type == target.Type)
                            total += around.Level;
            // MaxCellLevel=8 represents 255 vanilla units; >100 units is >=4 eighth-cells.
            if (total * 255 < 101 * MaxCellLevel) return false;

            scoopedType = target.Type;
            int capacity = MaxCellLevel;
            int drained = Math.Min(target.Level, capacity);
            target.Level -= drained;
            if (target.Level <= 0) _cells.Remove(cell);
            else _cells[cell] = target;
            for (int dx = -1; dx <= 1 && drained < capacity; dx++)
                for (int dy = -1; dy <= 1 && drained < capacity; dy++)
                    for (int dz = -1; dz <= 1 && drained < capacity; dz++)
                    {
                        if (dx == 0 && dy == 0 && dz == 0) continue;
                        var neighbor = cell + new Vector3I(dx, dy, dz);
                        if (!_cells.TryGetValue(neighbor, out var state) ||
                            state.Type != scoopedType || state.Level <= 0) continue;
                        int take = Math.Min(state.Level, capacity - drained);
                        state.Level -= take;
                        drained += take;
                        if (state.Level <= 0) _cells.Remove(neighbor);
                        else _cells[neighbor] = state;
                    }
            RebuildSimulationVisuals();
            return true;
        }

        FluidType staticType = GetFluidAt(worldPos);
        if (!IsBucketableFluid(staticType)) return false;
        scoopedType = staticType;
        return true;
    }

    /// <summary>Script-friendly wrapper returning the bucketable FluidType id (0 when scoop fails).</summary>
    public int TryScoopLiquidAt(Vector3 worldPos)
    {
        return TryScoopLiquid(worldPos, out FluidType fluid) ? (int)fluid : 0;
    }

    public void RunSimulationSteps(int steps)
    {
        for (int i = 0; i < Math.Max(0, steps); i++)
            SimulationTick();
    }

    public override void _ExitTree()
    {
        _waterMaterials.Clear();
        _seabedShelves.Clear();
        _underwaterMaterial = null;
        _underwaterQuad = null;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        EnsureAetherShimmerVolume();
        SyncFluidAtmosphere(delta);
        UpdateUnderwaterOverlayNow();
        PumpPendingSolidEdits();
        if (MainScene != null && MainScene.SpatialIndex.HasLiveCrates())
            PlacedHouseItem.CheckLavaDamage(MainScene);
        if (_cells.Count == 0) return;
        _simAccumulator += delta;
        bool changed = false;
        while (_simAccumulator >= SimTickSeconds)
        {
            _simAccumulator -= SimTickSeconds;
            changed |= SimulationTick();
        }
        if (changed) RebuildSimulationVisuals();
    }

    private bool IsSolidCell(Vector3I cell)
    {
        if (MainScene?.Terrain == null) return false;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        try
        {
            return tool.GetVoxel(cell) != 0;
        }
        finally
        {
            tool.Dispose();
        }
    }

    private readonly Dictionary<FluidType, List<(Vector3I Pos, int Level)>> _simVisualBuckets = new();

    private bool SimulationTick()
    {
        if (_cells.Count == 0) return false;
        SimulationTickCount++;
        if (MainScene?.Terrain == null)
        {
            // Still simulate free-falling liquid when no terrain is bound.
            return SimulationTickCore(null);
        }
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return SimulationTickCore(null);
        try
        {
            return SimulationTickCore(tool);
        }
        finally
        {
            tool.Dispose();
        }
    }

    private bool TryDestroyLavaThornAt(VoxelTool? tool, Vector3I cell) =>
        tool != null && MainScene?.Thorns?.TryDestroyThornByLava(tool, cell) == true;

    private bool SimulationTickCore(VoxelTool? tool)
    {
        bool changed = false;

        // Prune cells that became solid (a player placed a block inside water). Vanilla
        // Liquid.AddWater/CheckLavaDeath removes lava-death tiles in a lava cell first.
        List<Vector3I>? solidCells = null;
        foreach (var (pos, cell) in _cells)
        {
            if (tool != null && tool.GetVoxel(pos) != 0)
            {
                if (cell.Type == FluidType.Lava && TryDestroyLavaThornAt(tool, pos))
                    continue;
                solidCells ??= new();
                solidCells.Add(pos);
            }
        }
        if (solidCells != null)
        {
            foreach (var pos in solidCells) _cells.Remove(pos);
            changed = true;
        }

        var keys = new List<Vector3I>(_cells.Keys);
        keys.Sort((a, b) =>
        {
            int y = a.Y.CompareTo(b.Y);
            if (y != 0) return y;
            int x = a.X.CompareTo(b.X);
            return x != 0 ? x : a.Z.CompareTo(b.Z);
        });
        var touched = new HashSet<Vector3I>();
        Vector3I[] horizontalDirs = [Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];

        foreach (var pos in keys)
        {
            if (touched.Contains(pos)) continue;
            if (!_cells.TryGetValue(pos, out var cell) || cell.Level <= 0) continue;
            if (tool != null && tool.GetVoxel(pos) != 0)
            {
                if (cell.Type == FluidType.Lava && TryDestroyLavaThornAt(tool, pos))
                    continue;
                _cells.Remove(pos);
                changed = true;
                continue;
            }

            bool movedDown = false;
            var below = pos + Vector3I.Down;
            bool belowSolid = tool != null && tool.GetVoxel(below) != 0;
            if (!belowSolid)
            {
                if (_cells.TryGetValue(below, out var bcell))
                {
                    if (bcell.Type == cell.Type)
                    {
                        int space = MaxCellLevel - bcell.Level;
                        if (space > 0)
                        {
                            int move = Math.Min(cell.Level, space);
                            bcell.Level += move;
                            cell.Level -= move;
                            _cells[below] = bcell;
                            touched.Add(below);
                            changed = true;
                            movedDown = true;
                            if (cell.Level <= 0)
                            {
                                _cells.Remove(pos);
                                touched.Add(pos);
                                continue;
                            }
                            _cells[pos] = cell;
                        }
                    }
                    else
                    {
                        if (TryMixAt(below, cell.Type, tool))
                        {
                            _cells.Remove(pos);
                            touched.Add(pos);
                            changed = true;
                            continue;
                        }
                    }
                }
                else
                {
                    // Free-fall into the empty cell below.
                    _cells[below] = new SimCell(cell.Type, cell.Level);
                    _cells.Remove(pos);
                    touched.Add(below);
                    touched.Add(pos);
                    changed = true;
                    continue;
                }
            }

            // Only spread sideways when the cell is supported (or its fall is blocked).
            if (cell.Level > 1)
            {
                // First resolve contacts with a different liquid: vanilla LiquidCheck turns
                // touching Water/Lava/Honey/Shimmer into Obsidian/HoneyBlock/CrispyHoneyBlock/
                // ShimmerBlock rather than merging the two liquids.
                foreach (var dir in horizontalDirs)
                {
                    if (cell.Level <= 1) break;
                    var nb = pos + dir;
                    if (tool != null && tool.GetVoxel(nb) != 0) continue;
                    if (!_cells.TryGetValue(nb, out var ncell) || ncell.Type == cell.Type) continue;
                    if (TryMixAt(nb, cell.Type, tool))
                    {
                        cell.Level -= 1;
                        changed = true;
                    }
                }

                // Vanilla Liquid.Update equilibrates adjacent columns. Collect lower same-type
                // neighbors and empty cells above supports, then pour the mobile volume (levels
                // above 1) into the lowest candidates one unit at a time. This keeps X/Z spread
                // symmetric, settles surfaces to a <=1 level difference, and conserves volume.
                var equalize = new List<(Vector3I Cell, int Level)>();
                foreach (var dir in horizontalDirs)
                {
                    var nb = pos + dir;
                    if (tool != null && tool.GetVoxel(nb) != 0) continue;
                    if (_cells.TryGetValue(nb, out var ncell))
                    {
                        if (ncell.Type == cell.Type && ncell.Level < cell.Level - 1)
                            equalize.Add((nb, ncell.Level));
                    }
                    else if (_cells.Count + equalize.Count < MaxSimCells)
                    {
                        equalize.Add((nb, 0));
                    }
                }
                if (equalize.Count > 0 && cell.Level > 1)
                {
                    int total = cell.Level;
                    foreach (var (_, level) in equalize) total += level;
                    int desired = Math.Max(1, total / (equalize.Count + 1));
                    int mobile = Math.Max(0, cell.Level - desired);
                    for (int unit = 0; unit < mobile && cell.Level > 1; unit++)
                    {
                        int bestIndex = -1;
                        int bestLevel = int.MaxValue;
                        for (int i = 0; i < equalize.Count; i++)
                        {
                            int liveLevel = _cells.TryGetValue(equalize[i].Cell, out var live)
                                ? live.Level
                                : equalize[i].Level;
                            if (liveLevel >= MaxCellLevel) continue;
                            if (liveLevel < bestLevel)
                            {
                                bestLevel = liveLevel;
                                bestIndex = i;
                            }
                        }
                        if (bestIndex < 0) break;
                        var target = equalize[bestIndex];
                        if (_cells.TryGetValue(target.Cell, out var existing))
                        {
                            existing.Level = Math.Min(MaxCellLevel, existing.Level + 1);
                            _cells[target.Cell] = existing;
                            equalize[bestIndex] = (target.Cell, existing.Level);
                        }
                        else
                        {
                            _cells[target.Cell] = new SimCell(cell.Type, 1);
                            equalize[bestIndex] = (target.Cell, 1);
                        }
                        cell.Level--;
                        touched.Add(target.Cell);
                        changed = true;
                    }
                }
            }

            if (cell.Level <= 0) _cells.Remove(pos);
            else _cells[pos] = cell;
            touched.Add(pos);
            _ = movedDown;
        }
        return changed;
    }

    private bool TryMixAt(Vector3I targetCell, FluidType incomingType, VoxelTool? tool)
    {
        if (!_cells.TryGetValue(targetCell, out var existing)) return false;
        string? result = CombineFluids(existing.Type, incomingType);
        if (result == null) return false;

        _cells.Remove(targetCell);
        LastMixResult = result;
        MixEvents++;
        TryPlaceSolidAt(targetCell, result, tool);
        SoundManager.PlaySplash();
        return true;
    }

    private bool TryPlaceSolidAt(Vector3I cell, string blockId, VoxelTool? tool = null)
    {
        int model = Blocks.Model(blockId);
        if (model <= 0 || MainScene?.Terrain == null) return false;
        bool ownsTool = tool == null;
        tool ??= MainScene.Terrain.GetVoxelTool();
        if (tool == null)
        {
            _pendingSolidEdits.Add((cell, model));
            return false;
        }
        try
        {
            if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One)))
            {
                _pendingSolidEdits.Add((cell, model));
                return false;
            }
            tool.SetVoxel(cell, (ulong)model);
            MainScene.MossSystem?.NotifyBlockChanged(cell, model);
            MainScene.Trees?.NotifyBlockChanged(cell, model);
            MainScene.Persistence?.RecordVoxelEdit(cell, model);
            MainScene.Network?.NotifyLocalVoxelEdit(cell, model);
            return true;
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    private void PumpPendingSolidEdits()
    {
        if (_pendingSolidEdits.Count == 0 || MainScene?.Terrain == null) return;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            for (int i = _pendingSolidEdits.Count - 1; i >= 0; i--)
            {
                var (pos, model) = _pendingSolidEdits[i];
                if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) continue;
                tool.SetVoxel(pos, (ulong)model);
                MainScene.MossSystem?.NotifyBlockChanged(pos, model);
                MainScene.Trees?.NotifyBlockChanged(pos, model);
                MainScene.Persistence?.RecordVoxelEdit(pos, model);
                MainScene.Network?.NotifyLocalVoxelEdit(pos, model);
                _pendingSolidEdits.RemoveAt(i);
            }
        }
        finally
        {
            tool.Dispose();
        }
    }

    private static float SimulatedCellSurfaceHeight(int level)
    {
        float frac = level / (float)MaxCellLevel;
        return CellSize * Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
    }

    /// <summary>
    /// Highest liquid top surface overlapping the player's footprint that the feet cross this tick.
    /// Mirrors vanilla Collision.WaterCollision with waterWalk=true (top-of-liquid snap, no fallThrough).
    /// </summary>
    /// <summary>Test helper returning fluid type (1 Water/2 Lava/3 Honey/4 Shimmer) or 0.</summary>
    public int WaterWalkingSurfaceTypeForTest(Vector3 worldCenter, float feetY, float nextFeetY,
        float footprintRadius, bool allowLava = true) =>
        TryGetWaterWalkingSurface(worldCenter, feetY, nextFeetY, footprintRadius,
            out _, out FluidType type, allowLava) ? (int)type : 0;

    public bool TryGetWaterWalkingSurface(Vector3 worldCenter, float feetY, float nextFeetY, float footprintRadius,
        out float surfaceY, out FluidType type, bool allowLava = true)
    {
        float maxTop = feetY + 0.08f;
        float minTop = nextFeetY - 0.04f;
        float bestY = float.NegativeInfinity;
        FluidType bestType = FluidType.None;

        void Consider(float top, FluidType fluid)
        {
            if (fluid == FluidType.None || (fluid == FluidType.Lava && !allowLava) ||
                top > maxTop || top < minTop || top <= bestY) return;
            bestY = top;
            bestType = fluid;
        }

        // Underworld global lava sea (same y threshold as GetFluidAt).
        Consider(-85f, FluidType.Lava);

        float r = Mathf.Max(0f, footprintRadius);
        foreach (var v in _volumes)
        {
            if (v.Type == FluidType.None) continue;
            if (worldCenter.X + r < v.Bounds.Position.X || worldCenter.X - r > v.Bounds.End.X ||
                worldCenter.Z + r < v.Bounds.Position.Z || worldCenter.Z - r > v.Bounds.End.Z)
                continue;
            Consider(v.Bounds.End.Y, v.Type);
        }

        if (_cells.Count > 0)
        {
            int cxMin = Mathf.FloorToInt((worldCenter.X - r) / CellSize);
            int cxMax = Mathf.FloorToInt((worldCenter.X + r) / CellSize);
            int czMin = Mathf.FloorToInt((worldCenter.Z - r) / CellSize);
            int czMax = Mathf.FloorToInt((worldCenter.Z + r) / CellSize);
            int cyMid = Mathf.FloorToInt(feetY / CellSize);
            for (int cy = cyMid - 1; cy <= cyMid + 1; cy++)
                for (int cx = cxMin; cx <= cxMax; cx++)
                    for (int cz = czMin; cz <= czMax; cz++)
                    {
                        var cellPos = new Vector3I(cx, cy, cz);
                        if (!_cells.TryGetValue(cellPos, out var cell) || cell.Level <= 0) continue;
                        var center = CellBottomCenter(cellPos);
                        float half = CellSize * 0.5f;
                        if (worldCenter.X + r < center.X - half || worldCenter.X - r > center.X + half ||
                            worldCenter.Z + r < center.Z - half || worldCenter.Z - r > center.Z + half)
                            continue;
                        Consider(center.Y + SimulatedCellSurfaceHeight(cell.Level), cell.Type);
                    }
        }

        surfaceY = bestY;
        type = bestType;
        return bestType != FluidType.None;
    }

    private void RebuildSimulationVisuals()
    {
        if (!_simVisualsBuilt) EnsureSimVisuals();
        foreach (var type in _simVisuals.Keys)
        {
            if (!_simVisualBuckets.TryGetValue(type, out var bucket))
            {
                bucket = new List<(Vector3I Pos, int Level)>();
                _simVisualBuckets[type] = bucket;
            }
            bucket.Clear();
        }
        foreach (var (pos, cell) in _cells)
        {
            if (cell.Level > 0 && _simVisualBuckets.TryGetValue(cell.Type, out var bucket))
                bucket.Add((pos, cell.Level));
        }
        foreach (var (type, instance) in _simVisuals)
        {
            var list = _simVisualBuckets[type];
            var mm = instance.Multimesh;
            mm.InstanceCount = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var (pos, level) = list[i];
                float frac = level / (float)MaxCellLevel;
                float height = CellSize * Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
                Vector3 origin = CellBottomCenter(pos) + Vector3.Up * (height * 0.5f);
                var basis = Basis.FromScale(new Vector3(CellSize * 0.94f, height, CellSize * 0.94f));
                mm.SetInstanceTransform(i, new Transform3D(basis, origin));
            }
            instance.Visible = list.Count > 0;
            if (_simCoverageVisuals.TryGetValue(type, out var coverage))
                coverage.Visible = list.Count > 0;
        }
    }

    /// <summary>
    /// Classic Terraria liquid mixing (Liquid.GetLiquidMergeTypes / CreateLiquidMergeTile):
    /// Water + Lava -> Obsidian (56), Water + Honey -> HoneyBlock (229),
    /// Lava + Honey -> CrispyHoneyBlock (230), and any liquid touching Shimmer -> ShimmerBlock (659).
    /// </summary>
    public static string? CombineFluids(FluidType a, FluidType b)
    {
        if (a == b || a == FluidType.None || b == FluidType.None) return null;
        if ((a == FluidType.Shimmer) != (b == FluidType.Shimmer)) return "ShimmerBlock";
        if ((a == FluidType.Water && b == FluidType.Lava) || (a == FluidType.Lava && b == FluidType.Water))
            return "Obsidian";
        if ((a == FluidType.Water && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Water))
            return "HoneyBlock";
        if ((a == FluidType.Lava && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Lava))
            return "CrispyHoneyBlock";
        return null;
    }

    public static bool IsPlayerSplashWetFluid(FluidType fluid) =>
        fluid is FluidType.Water or FluidType.Honey or FluidType.Shimmer;

    /// <summary>Player entering liquid: water 0, honey 1 (default), shimmer 2.</summary>
    public static int EnterSplashStyle(FluidType fluid) => fluid switch
    {
        FluidType.Water => 0,
        FluidType.Honey => 1,
        FluidType.Shimmer => 2,
        _ => -1,
    };

    /// <summary>Player exiting liquid: water 0, honey 1 (default), shimmer 3.</summary>
    public static int ExitSplashStyle(FluidType fluid) => fluid switch
    {
        FluidType.Water => 0,
        FluidType.Honey => 1,
        FluidType.Shimmer => 3,
        _ => -1,
    };

    private bool PlayerHasDivingHelmet(Player player) =>
        player.Equipment.HasAccessory("DivingHelmet") ||
        player.Equipment.HasAccessory("DivingGear") ||
        player.Equipment.HasAccessory("JellyfishDivingGear") ||
        player.Equipment.HasAccessory("ArcticDivingGear");

    /// <summary>Apply fluid physics &amp; status effects to the player every physics tick.</summary>
    public FluidType ProcessPlayerFluid(Player player, float dt)
    {
        float delta = Math.Max(0f, dt);
        var bodyFluid = GetFluidAt(player.GlobalPosition);
        var headFluid = GetFluidAt(player.GlobalPosition + Vector3.Up * 0.55f);
        if (bodyFluid != FluidType.None && player.HasBuff("Stinky"))
            player.RemoveBuff("Stinky");

        // Vanilla Player.Update wet transition: splash on enter/exit only for
        // water/honey/shimmer (never lava), with per-fluid SoundID.Splash styles.
        bool wasWetSplash = IsPlayerSplashWetFluid(_lastPlayerFluid);
        bool isWetSplash = IsPlayerSplashWetFluid(bodyFluid);
        if (!wasWetSplash && isWetSplash)
        {
            int style = EnterSplashStyle(bodyFluid);
            if (style >= 0)
                SoundManager.PlaySplash(style, player.GlobalPosition);
        }
        else if (wasWetSplash && !isWetSplash)
        {
            int style = ExitSplashStyle(_lastPlayerFluid);
            if (style >= 0)
                SoundManager.PlaySplash(style, player.GlobalPosition);
        }
        _lastPlayerFluid = bodyFluid;

        // Breath / Oxygen meter (0..200). Vanilla CheckDrowning: submerged water/honey
        // (never lava or shimmer) drains 1 breath every breathCDMax=7 ticks (42 with a
        // Diving Helmet), dealing 2 direct damage at zero breath; air restores 3 per tick
        // (180/s). Gills counts as breathing normally.
        // Vanilla CheckDrowning: accMerman in wet non-lava liquid clears the drowning flag.
        bool submerged = (headFluid == FluidType.Water || headFluid == FluidType.Honey) &&
            !player.HasBuff("Gills") && !player.MermanActiveForFluid(bodyFluid);
        if (submerged)
        {
            double interval = (PlayerHasDivingHelmet(player) ? 42.0 : 7.0) / 60.0;
            _breathTickAccumulator += delta;
            while (_breathTickAccumulator >= interval)
            {
                _breathTickAccumulator -= interval;
                player.Breath = Math.Max(0f, player.Breath - 1f);
                if (player.Breath <= 0f)
                {
                    player.ApplyDrowningDamage(2);
                    DrownDamageEvents++;
                }
            }
        }
        else
        {
            _breathTickAccumulator = 0;
            player.Breath = Math.Min(Player.MaxBreath, player.Breath + delta * 180f);
        }

        // Lava contact (vanilla Player.Update lavaTime/lavaMax + Lava immunity cooldown):
        // Lava Charm/Waders/Terraspark/Skull/Rose accessories supply 420-tick charge each;
        // Obsidian Rose reduces damage 80->35 and On Fire! 420->210 ticks; Lava Waders /
        // Terraspark / Water Walking surface support avoids lavaWet while standing on top.
        // Entering water/honey/shimmer extinguishes On Fire!.
        bool onLavaSurface = player.OnLiquidSurface && player.SurfaceLiquidType == FluidType.Lava;
        bool inLava = bodyFluid == FluidType.Lava ||
            (onLavaSurface && !player.SupportsLavaWalkingSurface);
        LavaDamageEvents += player.ProcessLavaContact(inLava, delta);

        if (bodyFluid is FluidType.Water or FluidType.Honey or FluidType.Shimmer &&
            !player.IsLavaImmune && player.HasBuff("OnFire"))
            player.RemoveBuff("OnFire");

        // Honey healing regeneration
        if (bodyFluid == FluidType.Honey && player.Health < player.EffectiveMaxHealth)
        {
            _honeyTickTimer += delta;
            if (_honeyTickTimer >= 0.5f)
            {
                _honeyTickTimer = 0f;
                player.Health = Math.Min(player.EffectiveMaxHealth, player.Health + 1);
            }
        }
        else
        {
            _honeyTickTimer = 0f;
        }

        UpdateShimmerPhase(player, bodyFluid, headFluid, delta);
        return bodyFluid;
    }

    // ── Shimmer contact: vanilla buff 353 phase-sink ────────────────────
    private bool IsWorldSolid(Vector3 worldPos)
    {
        if (MainScene?.Terrain == null) return false;
        return IsSolidCell(WorldToCell(worldPos));
    }

    /// <summary>
    /// Vanilla Player buff 353 (Shimmering): while submerged in Shimmer the player gains a
    /// 60-tick Shimmering buff and ignores tile collisions (position += velocity * 0.375,
    /// Player.cs lines 14664/22900); embedded in blocks the buff refreshes to 6 ticks until
    /// TryToShimmerUnstuck finds a Shimmer-free spot after 20s with input (or 60s idle).
    /// In this 3D adaptation we disable the CharacterBody3D collision mask while shimmering
    /// and cap phase velocity; leaving Shimmer decays the buff before restoring collisions.
    /// </summary>
    private void UpdateShimmerPhase(Player player, FluidType bodyFluid, FluidType headFluid, float delta)
    {
        if (player.IsDead) return;
        bool inShimmer = bodyFluid == FluidType.Shimmer || headFluid == FluidType.Shimmer;
        if (inShimmer)
        {
            if (_playerShimmerBuff <= 0f)
                ShimmerPhaseEvents++;
            _playerShimmerBuff = 1f;
        }
        else if (_playerShimmerBuff > 0f)
        {
            bool embedded = IsWorldSolid(player.GlobalPosition) ||
                IsWorldSolid(player.GlobalPosition - Vector3.Up * 0.5f);
            if (embedded)
                _playerShimmerBuff = Math.Max(_playerShimmerBuff, 0.1f);
            _playerShimmerBuff = Math.Max(0f, _playerShimmerBuff - delta);
        }

        if (_playerShimmerBuff > 0f)
        {
            if (!_playerMaskOverridden)
            {
                _playerBaseCollisionMask = player.CollisionMask;
                _playerMaskOverridden = true;
            }
            _playerShimmerTime += delta;
            player.CollisionMask = 0;
            // Phase movement ignores blocks but is slow (vanilla 0.375 movement multiplier).
            var velocity = player.Velocity;
            velocity.Y = Mathf.Clamp(velocity.Y, -4.5f, 1.4f);
            player.Velocity = velocity;
            bool pressing = Input.IsActionPressed("move_left") || Input.IsActionPressed("move_right") ||
                Input.IsActionPressed("move_forward") || Input.IsActionPressed("move_back") ||
                Input.IsActionPressed("jump");
            if (_playerShimmerTime >= 60f || (pressing && _playerShimmerTime >= 20f))
                UnstuckShimmerPlayer(player);
        }
        else
        {
            if (_playerMaskOverridden)
            {
                player.CollisionMask = _playerBaseCollisionMask;
                _playerMaskOverridden = false;
            }
            if (_playerShimmerTime > 0f)
            {
                _playerShimmerTime = 0f;
                if (IsWorldSolid(player.GlobalPosition) ||
                    IsWorldSolid(player.GlobalPosition - Vector3.Up * 0.5f))
                    UnstuckShimmerPlayer(player);
            }
        }
    }

    /// <summary>Vanilla Player.ShimmerUnstuck: teleport to the closest non-Shimmer free spot.</summary>
    public void UnstuckShimmerPlayer()
    {
        if (MainScene?.Player is Player player)
            UnstuckShimmerPlayer(player);
    }

    private void UnstuckShimmerPlayer(Player player)
    {
        _playerShimmerBuff = 0f;
        _playerShimmerTime = 0f;
        if (_playerMaskOverridden)
        {
            player.CollisionMask = _playerBaseCollisionMask;
            _playerMaskOverridden = false;
        }
        if (MainScene?.Terrain == null) return;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            Vector3 local = MainScene.Terrain.ToLocal(player.GlobalPosition);
            Vector3I origin = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            for (int radius = 0; radius <= 24; radius++)
                for (int dy = 0; dy <= 16; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                        for (int dz = -radius; dz <= radius; dz++)
                        {
                            if (radius > 0 && Math.Abs(dx) != radius && Math.Abs(dz) != radius) continue;
                            var cell = origin + new Vector3I(dx, dy, dz);
                            if (tool.GetVoxel(cell) != 0 || tool.GetVoxel(cell + Vector3I.Up) != 0) continue;
                            if (tool.GetVoxel(cell + Vector3I.Down) == 0) continue;
                            Vector3 world = MainScene.Terrain.ToGlobal(new Vector3(
                                cell.X + 0.5f, cell.Y + 1.02f, cell.Z + 0.5f));
                            if (GetFluidAt(world) == FluidType.Shimmer) continue;
                            player.GlobalPosition = world;
                            player.Velocity = Vector3.Zero;
                            ShimmerUnstuckEvents++;
                            return;
                        }
            // Fallback: lift out of the current column.
            player.GlobalPosition += Vector3.Up * 3f;
            player.Velocity = Vector3.Zero;
            ShimmerUnstuckEvents++;
        }
        finally
        {
            tool.Dispose();
        }
    }
}
