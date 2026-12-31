using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// 360-degree vanilla Terraria sky backdrop dome attached to DayCycle.
/// Renders authentic Background_0 sky gradient, Sun/Moon (with exact vanilla moon phase),
/// twinkling pixel stars, two parallax layers of drifting Cloud_*.png pixel clouds, and
/// seamlessly cross-fading layered biome Background_*.png horizon panoramas.
/// Keeps ProceduralSkyMaterial untouched on WorldEnvironment for full test compatibility.
/// </summary>
public partial class TerrariaSkyBackdrop : Node3D
{
    private const float DefaultDomeRadius = 500f;
    /// <summary>Vanilla Main.DrawSurfaceBG cloudBG[0]=112 bgScale = 1.65f.</summary>
    public const float OvercastFarBgScale = 1.65f;
    /// <summary>Vanilla Main.DrawSurfaceBG cloudBG[1]=113 bgScale = 1.85f.</summary>
    public const float OvercastNearBgScale = 1.85f;
    /// <summary>Vanilla SceneMetrics.AssumedConstantScreenSize.X for DrawSurfaceBG layer density.</summary>
    public const float OvercastReferenceScreenWidth = 1920f;
    /// <summary>Reference horizontal FOV; 360 degrees = 4 screens at 90 degrees.</summary>
    public const float OvercastReferenceHorizontalFovDegrees = 90f;
    /// <summary>Vanilla Main.maxScreenH reference height for DrawSurfaceBG pixel placement.</summary>
    public const float OvercastReferenceScreenHeight = 1200f;
    /// <summary>Surface-view DrawSurfaceBG num3 = -(screenPosition.Y - 300)/(worldSurface*16) ~= -0.8.</summary>
    public const float OvercastReferenceNum3 = -0.8f;
    public const float OvercastFarTopPixels = OvercastReferenceNum3 * 900f + 600f;
    public const float OvercastNearTopPixels = OvercastReferenceNum3 * 1100f + 750f;
    // Vanilla worldSurface reference depth in tiles and normal surface eye-camera height in voxels.
    public const float OvercastReferenceSurfaceTiles = 360f;
    public const float OvercastReferenceCameraVoxels = 1.25f;
    public const float OvercastReferenceMaxTilesY = 1800f;
    /// <summary>Reference local playable surface voxel row used to normalize worldSurface.</summary>
    public const float OvercastLocalSurfaceBaseline = 52f;
    public const int OvercastPushTopHackNormal = 30;
    public const int OvercastPushTopHackDrunk = -180;
    public const int OvercastPushTopHackVampire = -100;
    public const int OvercastPushTopHackShimmerOcean = -240;
    public const float OvercastFarBgParallax = 0.09f;
    public const float OvercastNearBgParallax = 0.12f;
    private static readonly string[] SupportedBiomes =
    [
        "Forest", "Corruption", "Crimson", "Desert", "Snow", "Ocean", "Jungle", "Hallow", "Underworld"
    ];

    private MeshInstance3D? _dome;
    private ShaderMaterial? _material;
    private MeshInstance3D? _overcastLayer;
    private ShaderMaterial? _overcastMaterial;
    private readonly Dictionary<string, Texture2D> _panoramas = new(StringComparer.Ordinal);
    private readonly Texture2D?[] _moons = new Texture2D?[9];

    private string _primaryBiome = "Forest";
    private string _secondaryBiome = "Forest";
    private float _biomeBlend;
    private float _cloudScrollFar;
    private float _cloudScrollNear;
    private float _overcastScrollFar;
    private float _overcastScrollNear;
    private int _activeMoonStyle;
    private int _cachedSurfaceSeed = int.MinValue;
    private float _cachedAverageSurface = OvercastLocalSurfaceBaseline;

    public string ActiveBiome => _biomeBlend > 0.5f ? _secondaryBiome : _primaryBiome;
    public bool IsInitialized => _material != null;
    public int LoadedPanoramaCount => _panoramas.Count;
    public float OvercastOpacity { get; private set; }
    public float OvercastScrollFar => _overcastScrollFar;
    public float OvercastScrollNear => _overcastScrollNear;
    /// <summary>Horizontal repeats around the 360-degree sky for cloudBG[0]/[1], derived from vanilla
    /// DrawSurfaceBG scaled texture width (backgroundWidth * bgScale) vs reference screen width.</summary>
    public float OvercastFarRepeats { get; private set; } =
        (360f / OvercastReferenceHorizontalFovDegrees) * OvercastReferenceScreenWidth /
        (2048f * OvercastFarBgScale);
    public float OvercastNearRepeats { get; private set; } =
        (360f / OvercastReferenceHorizontalFovDegrees) * OvercastReferenceScreenWidth /
        (1024f * OvercastNearBgScale);
    // Vanilla DrawSurfaceBG screen-space placement on the 1920x1200 reference canvas.
    public float OvercastFarScreenRepeats { get; private set; } =
        OvercastReferenceScreenWidth / (2048f * OvercastFarBgScale);
    public float OvercastNearScreenRepeats { get; private set; } =
        OvercastReferenceScreenWidth / (1024f * OvercastNearBgScale);
    public float OvercastFarHeightFraction { get; private set; } =
        434f * OvercastFarBgScale / OvercastReferenceScreenHeight;
    public float OvercastNearHeightFraction { get; private set; } =
        550f * OvercastNearBgScale / OvercastReferenceScreenHeight;
    public float OvercastFarTop { get; private set; } =
        OvercastFarTopPixels / OvercastReferenceScreenHeight;
    public float OvercastNearTop { get; private set; } =
        OvercastNearTopPixels / OvercastReferenceScreenHeight;
    /// <summary>Dynamic surface-view num3 computed from the active camera's local altitude.</summary>
    public float OvercastNum3 { get; private set; } = OvercastReferenceNum3;
    public float OvercastScAdj { get; private set; }
    public int OvercastPushTopHack { get; private set; } = OvercastPushTopHackNormal;
    public float OvercastSurfaceTiles { get; private set; } = OvercastReferenceSurfaceTiles;
    public float OvercastMaxTilesY { get; private set; } = OvercastReferenceMaxTilesY;
    public float OvercastFarCameraOffset { get; private set; }
    public float OvercastNearCameraOffset { get; private set; }
    /// <summary>Actual rendered SimpleOverlay Landscape branch opacities on the sky backdrop.</summary>
    public float StormBackgroundOverlayOpacity { get; private set; }
    public float StormBackgroundOverlayIntensity { get; private set; }
    /// <summary>Exact vanilla ScreenShader.fx Filter*Background shader uniforms.</summary>
    public Vector2 StormBackgroundOverlayImageSize { get; private set; } = new(256f, 256f);
    public Vector2 StormBackgroundOverlayScreenPosition { get; private set; }
    public Vector2 StormBackgroundOverlayTargetPosition { get; private set; }
    public Vector2 StormBackgroundOverlayDirection { get; private set; }
    public float StormBackgroundOverlaySwirlFrequency { get; private set; } = 0.407436669f;
    public float StormBackgroundOverlayDirectionScale { get; private set; } = 0.01f;
    public float StormBackgroundOverlayColorBoost { get; private set; } = 1.4f;
    public float StormBackgroundOverlayOpacityScale { get; private set; } = 0.2f;
    public bool HasOvercastTextures { get; private set; }
    public bool OvercastLayer2DReady => _overcastLayer != null;
    public bool OvercastLayerVisible => _overcastLayer?.Visible == true;

    public override void _Ready()
    {
        base._Ready();
        if (DisplayServer.GetName() == "headless")
        {
            // Still track logical biome state for headless unit tests without allocating GPU meshes.
            return;
        }
        BuildSkyDome();
    }

    private static Texture2D? LoadStyleTex(string name)
    {
        string path = $"res://resources/images/world_style/{name}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    private void BuildOvercastLayer2D(Texture2D? overcastFar, Texture2D? overcastNear)
    {
        if (overcastFar == null || overcastNear == null) return;
        var overcastShader = GD.Load<Shader>("res://src/world/terraria_overcast_layer_2d.gdshader");
        if (overcastShader == null) return;
        var mat = new ShaderMaterial { Shader = overcastShader };
        mat.SetShaderParameter("overcast_far", overcastFar);
        mat.SetShaderParameter("overcast_near", overcastNear);
        mat.SetShaderParameter("overcast_far_screen_repeat", OvercastFarScreenRepeats);
        mat.SetShaderParameter("overcast_near_screen_repeat", OvercastNearScreenRepeats);
        mat.SetShaderParameter("overcast_far_height", OvercastFarHeightFraction);
        mat.SetShaderParameter("overcast_near_height", OvercastNearHeightFraction);
        mat.SetShaderParameter("overcast_far_top", OvercastFarTop);
        mat.SetShaderParameter("overcast_near_top", OvercastNearTop);
        mat.SetShaderParameter("overcast_far_camera_offset", OvercastFarCameraOffset);
        mat.SetShaderParameter("overcast_near_camera_offset", OvercastNearCameraOffset);
        mat.SetShaderParameter("overcast_opacity", 0f);
        _overcastMaterial = mat;
        _overcastLayer = new MeshInstance3D
        {
            Name = "OvercastLayer2D",
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = 4096f,
            Visible = false,
        };
        AddChild(_overcastLayer);
    }

    private void UpdateOvercastLayer2D(DepthLayer depth, float undergroundDim, Color tint)
    {
        if (_overcastLayer == null || _overcastMaterial == null) return;
        bool visible = depth != DepthLayer.Underworld && OvercastOpacity > 0.005f && undergroundDim < 0.95f;
        _overcastLayer.Visible = visible;
        if (!visible) return;
        var cam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (cam == null || !GodotObject.IsInstanceValid(cam)) return;
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        float domeScale = _dome?.Scale.X ?? 1f;
        float domeRadius = DefaultDomeRadius * domeScale;
        float aspect = viewport.X / viewport.Y;
        float tanHalfV = Mathf.Tan(Mathf.DegToRad(cam.Fov * 0.5f));
        float tanCoverageY = tanHalfV * 1.06f;
        float tanCoverageX = tanCoverageY * aspect;
        // Plane distance chosen so even the farthest screen corner stays inside 0.85 of
        // the sky dome while remaining far beyond normal 3D terrain render distance.
        float cornerFactor = Mathf.Sqrt(1f + tanCoverageX * tanCoverageX +
            tanCoverageY * tanCoverageY);
        float distance = domeRadius * 0.85f / Mathf.Max(1f, cornerFactor);
        float halfHeight = distance * tanCoverageY;
        float halfWidth = distance * tanCoverageX;
        Basis basis = cam.GlobalTransform.Basis;
        Vector3 center = cam.GlobalPosition - basis.Z * distance;
        _overcastLayer.GlobalTransform = new Transform3D(
            basis * Basis.FromScale(new Vector3(halfWidth, halfHeight, 1f)), center);
        _overcastMaterial.SetShaderParameter("overcast_opacity", OvercastOpacity * (1f - undergroundDim));
        _overcastMaterial.SetShaderParameter("overcast_scroll_far", _overcastScrollFar);
        _overcastMaterial.SetShaderParameter("overcast_scroll_near", _overcastScrollNear);
        _overcastMaterial.SetShaderParameter("overcast_far_screen_repeat", OvercastFarScreenRepeats);
        _overcastMaterial.SetShaderParameter("overcast_near_screen_repeat", OvercastNearScreenRepeats);
        _overcastMaterial.SetShaderParameter("overcast_far_height", OvercastFarHeightFraction);
        _overcastMaterial.SetShaderParameter("overcast_near_height", OvercastNearHeightFraction);
        _overcastMaterial.SetShaderParameter("overcast_far_top", OvercastFarTop);
        _overcastMaterial.SetShaderParameter("overcast_near_top", OvercastNearTop);
        _overcastMaterial.SetShaderParameter("overcast_far_camera_offset", OvercastFarCameraOffset);
        _overcastMaterial.SetShaderParameter("overcast_near_camera_offset", OvercastNearCameraOffset);
        _overcastMaterial.SetShaderParameter("overcast_tint", new Vector3(tint.R, tint.G, tint.B));
    }

    private void BuildSkyDome()
    {
        var shader = GD.Load<Shader>("res://src/world/terraria_sky_dome.gdshader");
        if (shader == null) return;

        var mat = new ShaderMaterial { Shader = shader };
        if (LoadStyleTex("sky_gradient") is { } grad)
            mat.SetShaderParameter("sky_gradient", grad);
        if (LoadStyleTex("clouds_far") is { } cFar)
            mat.SetShaderParameter("clouds_far", cFar);
        if (LoadStyleTex("clouds_near") is { } cNear)
            mat.SetShaderParameter("clouds_near", cNear);
        var overcastFar = LoadStyleTex("overcast_far");
        var overcastNear = LoadStyleTex("overcast_near");
        if (overcastFar != null)
        {
            OvercastFarRepeats = (360f / OvercastReferenceHorizontalFovDegrees) *
                OvercastReferenceScreenWidth /
                (Mathf.Max(1, overcastFar.GetWidth()) * OvercastFarBgScale);
            OvercastFarScreenRepeats = OvercastReferenceScreenWidth /
                (Mathf.Max(1, overcastFar.GetWidth()) * OvercastFarBgScale);
            OvercastFarHeightFraction =
                Mathf.Max(1, overcastFar.GetHeight()) * OvercastFarBgScale /
                OvercastReferenceScreenHeight;
        }
        if (overcastNear != null)
        {
            OvercastNearRepeats = (360f / OvercastReferenceHorizontalFovDegrees) *
                OvercastReferenceScreenWidth /
                (Mathf.Max(1, overcastNear.GetWidth()) * OvercastNearBgScale);
            OvercastNearScreenRepeats = OvercastReferenceScreenWidth /
                (Mathf.Max(1, overcastNear.GetWidth()) * OvercastNearBgScale);
            OvercastNearHeightFraction =
                Mathf.Max(1, overcastNear.GetHeight()) * OvercastNearBgScale /
                OvercastReferenceScreenHeight;
        }
        if (ResourceLoader.Exists("res://resources/images/StormNoise.png"))
            mat.SetShaderParameter("storm_noise_tex",
                GD.Load<Texture2D>("res://resources/images/StormNoise.png"));
        HasOvercastTextures = overcastFar != null && overcastNear != null;
        BuildOvercastLayer2D(overcastFar, overcastNear);
        if (LoadStyleTex("Sun") is { } sun)
            mat.SetShaderParameter("sun_texture", sun);

        for (int i = 0; i < _moons.Length; i++)
            _moons[i] = LoadStyleTex($"Moon_{i}");
        if (_moons[0] != null)
            mat.SetShaderParameter("moon_texture", _moons[0]);

        foreach (string biome in SupportedBiomes)
        {
            string file = biome switch
            {
                "Corruption" => "pano_corrupt",
                "Crimson" => "pano_crimson",
                "Desert" => "pano_desert",
                "Snow" => "pano_snow",
                "Ocean" => "pano_ocean",
                "Jungle" => "pano_jungle",
                "Hallow" => "pano_hallow",
                "Underworld" => "pano_underworld",
                _ => "pano_forest",
            };
            if (LoadStyleTex(file) is { } tex)
                _panoramas[biome] = tex;
        }

        if (_panoramas.TryGetValue("Forest", out var forestTex))
        {
            mat.SetShaderParameter("pano_primary", forestTex);
            mat.SetShaderParameter("pano_secondary", forestTex);
        }

        var sphere = new SphereMesh
        {
            Radius = DefaultDomeRadius,
            Height = DefaultDomeRadius * 2f,
            RadialSegments = 48,
            Rings = 24,
        };
        _dome = new MeshInstance3D
        {
            Name = "SkyDomeMesh",
            Mesh = sphere,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = 4096f,
        };
        AddChild(_dome);
        _material = mat;
    }

    public void UpdateAtmosphere(
        float delta,
        string targetBiome,
        DepthLayer depth,
        double minutes,
        bool isNight,
        int moonPhase,
        float daylight,
        float twilight,
        Color skyTint,
        Color panoramaTint,
        Color cloudColor,
        Color celestialColor,
        Vector3 celestialDir,
        bool rainActive,
        bool bloodMoonActive,
        float eclipseLight,
        float windSpeed,
        float cloudBackgroundAlpha,
        bool snapTransition = false)
    {
        if (depth == DepthLayer.Underworld)
            targetBiome = "Underworld";
        if (!_panoramas.ContainsKey(targetBiome) && Array.IndexOf(SupportedBiomes, targetBiome) < 0)
            targetBiome = "Forest";

        if (snapTransition)
        {
            _primaryBiome = targetBiome;
            _secondaryBiome = targetBiome;
            _biomeBlend = 0f;
            BindPanoramaTextures();
        }
        else if (targetBiome != _secondaryBiome)
        {
            if (_biomeBlend >= 0.5f)
                _primaryBiome = _secondaryBiome;
            _secondaryBiome = targetBiome;
            _biomeBlend = _primaryBiome == _secondaryBiome ? 0f : 0.001f;
            BindPanoramaTextures();
        }
        else if (_primaryBiome != _secondaryBiome)
        {
            _biomeBlend = Mathf.MoveToward(_biomeBlend, 1f, Mathf.Max(0.001f, delta) * 1.4f);
            if (_biomeBlend >= 0.999f)
            {
                _primaryBiome = _secondaryBiome;
                _biomeBlend = 0f;
                BindPanoramaTextures();
            }
        }

        // Advance cloud drift proportional to vanilla wind speed with a gentle baseline breeze.
        float driftBase = 0.0035f + windSpeed * 0.014f;
        _cloudScrollFar = (_cloudScrollFar + delta * driftBase * 0.55f) % 1f;
        _cloudScrollNear = (_cloudScrollNear + delta * driftBase * 1.0f) % 1f;
        if (_cloudScrollFar < 0f) _cloudScrollFar += 1f;
        if (_cloudScrollNear < 0f) _cloudScrollNear += 1f;
        // Vanilla Main.SetBackColor/DrawSurfaceBG cloudBGX scrolling:
        // cloudBGX += windSpeedCurrent * bgParallax(.09/.12) * 9 * dayRate (60 ticks/s).
        // Converted to UV fraction of scaled texture width (2048*1.65 / 1024*1.85).
        float ovFarRate = windSpeed * 0.09f * 9f * 60f / (2048f * 1.65f);
        float ovNearRate = windSpeed * 0.12f * 9f * 60f / (1024f * 1.85f);
        _overcastScrollFar = Mathf.PosMod(_overcastScrollFar + delta * ovFarRate, 1f);
        _overcastScrollNear = Mathf.PosMod(_overcastScrollNear + delta * ovNearRate, 1f);
        OvercastOpacity = Mathf.Clamp(cloudBackgroundAlpha, 0f, 1f);
        UpdateOvercastDynamicPlacement();

        // Follow whichever Camera3D is currently rendering (player camera or showcase free_cam).
        if (_dome != null && IsInsideTree())
        {
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null && GodotObject.IsInstanceValid(cam))
            {
                _dome.GlobalPosition = cam.GlobalPosition;
                float safeScale = cam.Far < 580f ? Mathf.Max(0.15f, (cam.Far * 0.88f) / DefaultDomeRadius) : 1f;
                _dome.Scale = Vector3.One * safeScale;
            }
        }

        if (_material == null) return;

        float nightAmount = 1f - daylight;
        float starAlpha = Mathf.Clamp((nightAmount - 0.35f) / 0.65f, 0f, 1f) * (rainActive ? 0.25f : 1f) * (1f - eclipseLight * 0.6f);
        float undergroundDim = depth switch
        {
            DepthLayer.Underground => 0.72f,
            DepthLayer.Cavern => 0.98f,
            _ => 0f,
        };
        float cloudOpacity = depth == DepthLayer.Underworld
            ? 0f
            : Mathf.Clamp((rainActive ? 1.0f : 0.95f) * (1f - undergroundDim), 0f, 1f);
        UpdateOvercastLayer2D(depth, undergroundDim, panoramaTint);

        _material.SetShaderParameter("pano_blend", _biomeBlend);
        _material.SetShaderParameter("sky_tint", new Vector3(skyTint.R, skyTint.G, skyTint.B));
        _material.SetShaderParameter("night_amount", nightAmount);
        _material.SetShaderParameter("twilight_amount", twilight * (1f - eclipseLight));
        _material.SetShaderParameter("cloud_color", new Vector3(cloudColor.R, cloudColor.G, cloudColor.B));
        _material.SetShaderParameter("cloud_opacity", cloudOpacity);
        _material.SetShaderParameter("cloud_scroll_far", _cloudScrollFar);
        _material.SetShaderParameter("cloud_scroll_near", _cloudScrollNear);
        Color nadirA = BiomeNadirColor(_primaryBiome);
        Color nadirB = BiomeNadirColor(_secondaryBiome);
        Color nadir = nadirA.Lerp(nadirB, _biomeBlend);
        _material.SetShaderParameter("panorama_tint", new Vector3(panoramaTint.R, panoramaTint.G, panoramaTint.B));
        _material.SetShaderParameter("nadir_color", new Vector3(nadir.R, nadir.G, nadir.B));
        _material.SetShaderParameter("underground_dim", undergroundDim);
        _material.SetShaderParameter("is_underworld", depth == DepthLayer.Underworld);
        _material.SetShaderParameter("celestial_dir", celestialDir.Normalized());
        _material.SetShaderParameter("celestial_color", new Vector3(celestialColor.R, celestialColor.G, celestialColor.B));
        _material.SetShaderParameter("is_moon", isNight);
        _material.SetShaderParameter("moon_phase", (float)(moonPhase & 7));
        _material.SetShaderParameter("star_alpha", starAlpha);
        _material.SetShaderParameter("blood_moon_amount", bloodMoonActive && isNight ? 1f : 0f);
    }

    public static float ResolveOvercastMaxTilesY(string worldSize) => worldSize switch
    {
        "Small" => 1200f,
        "Large" => 2400f,
        _ => 1800f,
    };

    public float ComputeMaxTilesYForTest(string worldSize) => ResolveOvercastMaxTilesY(worldSize);

    /// <summary>Vanilla DrawSurfaceBG pushBGTopHack (gameMenu num8=0 in gameplay).</summary>
    public static int ResolveOvercastPushTopHack(
        bool drunkWorld, bool tenthAnniversaryWorld, bool remixWorld,
        bool vampireSeed, bool notTheBeesWorld)
    {
        if (!drunkWorld) return OvercastPushTopHackNormal;
        // Main.onlyShimmerOceanWorldsGeneration: drunk && tenth && !remix && !everything && !notTheBees.
        if (tenthAnniversaryWorld && !remixWorld && !notTheBeesWorld)
            return OvercastPushTopHackShimmerOcean;
        if (vampireSeed) return OvercastPushTopHackVampire;
        return notTheBeesWorld ? OvercastPushTopHackNormal : OvercastPushTopHackDrunk;
    }

    public int ComputePushTopHackForTest(
        bool drunkWorld, bool tenthAnniversaryWorld, bool remixWorld,
        bool vampireSeed, bool notTheBeesWorld) =>
        ResolveOvercastPushTopHack(
            drunkWorld, tenthAnniversaryWorld, remixWorld, vampireSeed, notTheBeesWorld);

    private static readonly System.Reflection.PropertyInfo? VampireWorldProperty =
        typeof(WorldPlan).GetProperty("VampireWorld",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

    private static bool IsVampireWorldRuntime() =>
        VampireWorldProperty?.GetValue(null) is true;

    private float ResolveOvercastSurfaceTiles()
    {
        int seed = WorldPlan.Seed;
        if (seed != _cachedSurfaceSeed)
        {
            _cachedSurfaceSeed = seed;
            int halfX = WorldPlan.IsBounded ? Math.Min(WorldPlan.BoundHalfX - 4, 128) : 128;
            int halfZ = WorldPlan.IsBounded ? Math.Min(WorldPlan.BoundHalfZ - 4, 128) : 128;
            int samples = 0;
            float sum = 0f;
            const int step = 32;
            for (int z = -halfZ; z <= halfZ; z += step)
                for (int x = -halfX; x <= halfX; x += step)
                {
                    sum += BiomeDetector.GetPlayableSurfaceHeight(x, z);
                    samples++;
                }
            _cachedAverageSurface = samples > 0
                ? sum / samples
                : OvercastLocalSurfaceBaseline;
        }
        float surfaceTiles = _cachedAverageSurface *
            (OvercastReferenceSurfaceTiles / OvercastLocalSurfaceBaseline);
        return Mathf.Clamp(surfaceTiles, 120f, 600f);
    }

    /// <summary>
    /// Vanilla Main.DrawSurfaceBG dynamic placement:
    /// - num3 = -(screenPosition.Y - 300)/(worldSurface*16), shifted by camera altitude
    ///   relative to the local playable surface and normalized to the worldSurface reference.
    /// - bgTopY = num3*900/1100 + 600/750 + scAdj + pushBGTopHack.
    /// - horizontal u = screenX/width + IEEERemainder(screenPosX*parallax,width)/width
    ///   + 1.5 - cloudBGX/width (1.5 mod 1 -> +0.5 phase).
    /// </summary>
    private void UpdateOvercastDynamicPlacement()
    {
        float num3 = OvercastReferenceNum3;
        float cameraLocalX = 0f;
        var main = GetParent()?.GetParent() as Main ?? GetTree()?.CurrentScene as Main;
        var cam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (main?.Terrain is { } terrain && cam != null && GodotObject.IsInstanceValid(cam))
        {
            Vector3 local = terrain.ToLocal(cam.GlobalPosition);
            cameraLocalX = local.X;
            int vx = Mathf.FloorToInt(local.X);
            int vz = Mathf.FloorToInt(local.Z);
            int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
            float altitude = local.Y - (surface + 1f);
            float relative = altitude - OvercastReferenceCameraVoxels;
            num3 = Mathf.Clamp(
                OvercastReferenceNum3 + relative / OvercastSurfaceTiles, -1.6f, 0.4f);
        }
        OvercastNum3 = num3;
        OvercastMaxTilesY = ResolveOvercastMaxTilesY(WorldPlan.WorldSize);
        OvercastSurfaceTiles = ResolveOvercastSurfaceTiles();

        // Main.ComputeScAdj(screenY, screenHeight) with dynamic worldSurface/maxTilesY.
        float worldSurfacePx = OvercastSurfaceTiles * 16f;
        float screenPositionY = 300f - num3 * worldSurfacePx;
        float screenHeight = OvercastReferenceScreenHeight;
        float maxTilesY = OvercastMaxTilesY;
        float adj = worldSurfacePx / Mathf.Max(1f, screenPositionY + screenHeight);
        float depthTerm = maxTilesY * 0.15f * 16f - screenPositionY;
        if (depthTerm < 0f) depthTerm = 0f;
        depthTerm *= 0.00025f;
        adj *= 0.45f - depthTerm * depthTerm;
        OvercastScAdj = maxTilesY <= 1200f
            ? adj * -500f
            : maxTilesY <= 1800f
                ? adj * -300f
                : adj * -150f;
        OvercastPushTopHack = ResolveOvercastPushTopHack(
            WorldPlan.DrunkWorld, WorldPlan.TenthAnniversaryWorld, WorldPlan.RemixWorld,
            IsVampireWorldRuntime(), WorldPlan.NotTheBeesWorld);
        OvercastFarTop = (num3 * 900f + 600f + OvercastScAdj + OvercastPushTopHack) /
            OvercastReferenceScreenHeight;
        OvercastNearTop = (num3 * 1100f + 750f + OvercastScAdj + OvercastPushTopHack) /
            OvercastReferenceScreenHeight;

        float cameraPixelX = cameraLocalX * 16f;
        float farWidth = 2048f * OvercastFarBgScale;
        float nearWidth = 1024f * OvercastNearBgScale;
        OvercastFarCameraOffset = 0.5f +
            (float)Math.IEEERemainder(cameraPixelX * OvercastFarBgParallax, farWidth) / farWidth;
        OvercastNearCameraOffset = 0.5f +
            (float)Math.IEEERemainder(cameraPixelX * OvercastNearBgParallax, nearWidth) / nearWidth;
    }

    /// <summary>
    /// Vanilla Overlays.Scene[Sandstorm/Blizzard] SimpleOverlay Landscape branch rendered
    /// on the sky backdrop behind all 3D terrain/walls/entities. Values come from
    /// WeatherOverlay's SceneState inside/outside filter/overlay split plus the exact
    /// ScreenShader.fx FilterSandstormBackground/FilterBlizzardBackground uniforms.
    /// </summary>
    public void SetStormBackgroundOverlay(
        float opacity, float intensity, Color primary, Color secondary,
        Vector2 imageSize, Vector2 screenResolution, Vector2 screenPosition,
        Vector2 targetPosition, Vector2 direction, bool blizzard, Color skyTint)
    {
        StormBackgroundOverlayOpacity = Mathf.Clamp(opacity, 0f, 1f);
        StormBackgroundOverlayIntensity = Mathf.Max(0f, intensity);
        StormBackgroundOverlayImageSize = imageSize;
        StormBackgroundOverlayScreenPosition = screenPosition;
        StormBackgroundOverlayTargetPosition = targetPosition;
        StormBackgroundOverlayDirection = direction;
        StormBackgroundOverlaySwirlFrequency = blizzard
            ? WeatherOverlay.BlizzardSwirlFrequency
            : WeatherOverlay.SandstormSwirlFrequency;
        StormBackgroundOverlayDirectionScale = blizzard
            ? WeatherOverlay.BlizzardDirectionScale
            : WeatherOverlay.SandstormDirectionScale;
        StormBackgroundOverlayColorBoost = blizzard
            ? WeatherOverlay.BlizzardBackgroundColorBoost
            : WeatherOverlay.SandstormBackgroundColorBoost;
        StormBackgroundOverlayOpacityScale = blizzard
            ? WeatherOverlay.BlizzardBackgroundOpacityScale
            : WeatherOverlay.SandstormBackgroundOpacityScale;
        if (_material == null) return;
        _material.SetShaderParameter("storm_overlay_opacity", StormBackgroundOverlayOpacity);
        _material.SetShaderParameter("storm_overlay_primary",
            new Vector3(primary.R, primary.G, primary.B));
        _material.SetShaderParameter("storm_overlay_secondary",
            new Vector3(secondary.R, secondary.G, secondary.B));
        _material.SetShaderParameter("storm_overlay_image_size", imageSize);
        _material.SetShaderParameter("storm_overlay_screen_resolution", screenResolution);
        _material.SetShaderParameter("storm_overlay_screen_position", screenPosition);
        _material.SetShaderParameter("storm_overlay_target_position", targetPosition);
        _material.SetShaderParameter("storm_overlay_direction_x", direction.X);
        _material.SetShaderParameter("storm_overlay_swirl_frequency", StormBackgroundOverlaySwirlFrequency);
        _material.SetShaderParameter("storm_overlay_direction_scale", StormBackgroundOverlayDirectionScale);
        _material.SetShaderParameter("storm_overlay_color_boost", StormBackgroundOverlayColorBoost);
        _material.SetShaderParameter("storm_overlay_opacity_scale", StormBackgroundOverlayOpacityScale);
        _material.SetShaderParameter("storm_overlay_sky_tint",
            new Vector3(skyTint.R, skyTint.G, skyTint.B));
    }

    public void SetMoonStyle(int style)
    {
        _activeMoonStyle = Math.Clamp(style, 0, _moons.Length - 1);
        if (_material != null && _moons[_activeMoonStyle] is { } tex)
            _material.SetShaderParameter("moon_texture", tex);
    }

    private static Color BiomeNadirColor(string biome) => biome switch
    {
        "Corruption" => new Color("3c3654"),
        "Crimson" => new Color("603e42"),
        "Desert" => new Color("d6c993"),
        "Snow" => new Color("86b6e2"),
        "Ocean" => new Color("163e9e"),
        "Jungle" => new Color("2c6e2a"),
        "Hallow" => new Color("365680"),
        "Underworld" => new Color("260c10"),
        _ => new Color("26664a"),
    };

    private void BindPanoramaTextures()
    {
        if (_material == null) return;
        if (_panoramas.TryGetValue(_primaryBiome, out var a))
            _material.SetShaderParameter("pano_primary", a);
        if (_panoramas.TryGetValue(_secondaryBiome, out var b))
            _material.SetShaderParameter("pano_secondary", b);
    }
}
