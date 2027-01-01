using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>Screen-space 2D weather overlay below the HUD using the vanilla Dust.png atlas.</summary>
public partial class WeatherOverlay : Control
{
    public WorldEventManager? Manager { get; set; }
    public int ActiveParticleCount => _particles.Count;
    public int SkySlimeCount => _skySlimes.Count;
    public bool SlimeSkyVisible => _skySlimes.Count > 0;
    public int PartyBalloonCount => _partyBalloons.Count;
    public float EclipseOverlayAlpha { get; private set; }
    public float BloodMoonOverlayAlpha { get; private set; }
    public float BlackoutOverlayAlpha { get; private set; }
    public float BlizzardOverlayStrength { get; private set; }
    public float BlizzardSkyOpacity { get; private set; }
    public float SandstormSkyOpacity { get; private set; }
    public float SandstormOverlayStrength { get; private set; }
    public int SandstormDustTargetCount { get; private set; }
    public int SandstormEmitAttemptCount { get; private set; }
    public int SandstormPassDivisor { get; private set; }
    public int SandstormMaxExtraDust { get; private set; }
    public int SandDustCount { get; private set; }
    public int LastMaxDustToDraw { get; private set; } = 6000;
    public float LastDustDensityCount { get; private set; }

    /// <summary>Vanilla Main.maxDustToDraw from gfxQuality.</summary>
    public static int ComputeMaxDustToDraw(float gfxQuality)
    {
        float q = Mathf.Clamp(gfxQuality, 0f, 1f);
        int max = (int)(6000f * (q * 0.7f + 0.3f));
        if (q < 0.9f) max = (int)(max * q);
        return Math.Max(1000, max);
    }

    /// <summary>Vanilla Dust.Update dCount threshold from active/maxDustToDraw ratio.</summary>
    public static float ComputeDustDensityCount(int activeDust, int maxDustToDraw)
    {
        if (maxDustToDraw <= 0) return 0f;
        if (activeDust > maxDustToDraw * 0.9) return 0.9f;
        if (activeDust > maxDustToDraw * 0.8) return 0.8f;
        if (activeDust > maxDustToDraw * 0.7) return 0.7f;
        if (activeDust > maxDustToDraw * 0.6) return 0.6f;
        if (activeDust > maxDustToDraw * 0.5) return 0.5f;
        return 0f;
    }

    private static float DensityScaleStep(float dCount) => dCount switch
    {
        0.5f => 0.001f,
        0.6f => 0.0025f,
        0.7f => 0.005f,
        0.8f => 0.01f,
        0.9f => 0.02f,
        _ => 0f,
    };

    private static float DensityRemoveThreshold(float dCount) => dCount switch
    {
        0.5f => 0.11f,
        0.6f => 0.13f,
        0.7f => 0.16f,
        0.8f => 0.22f,
        0.9f => 0.25f,
        _ => 0.1f,
    };

    public void AddDustDensityProbeParticlesForTest(int count)
    {
        Vector2 center = Size;
        if (center.X <= 0f || center.Y <= 0f) center = new Vector2(32f, 32f);
        else center *= 0.5f;
        for (int i = 0; i < count; i++)
        {
            _particles.Add(new WeatherParticle
            {
                DustId = 76,
                Sub = 0,
                Kind = 1,
                Position = center,
                Velocity = Vector2.Zero,
                Scale = 1f,
                Alpha = 0f,
                Tint = new Color(1f, 1f, 1f, 0f),
            });
        }
    }
    public float FirstSandDustScaleForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 0) return p.Scale;
            return 0f;
        }
    }
    public Vector2 FirstSandDustVelocityForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 0) return p.Velocity;
            return Vector2.Zero;
        }
    }
    public void AddSandParticleForTest(Vector2 position, float scale, Vector2 velocity)
    {
        _particles.Add(new WeatherParticle
        {
            DustId = 268,
            Sub = 0,
            Kind = 0,
            Position = position,
            Velocity = velocity,
            Scale = scale,
            Alpha = 1f,
            Tint = SandstormPalette[0],
        });
    }
    /// <summary>Vanilla Main.snowing density gate and formulas for tests.</summary>
    public bool SnowingActive { get; private set; }
    public int SnowDustTargetCount { get; private set; }
    public int SnowDustCount { get; private set; }
    public float SnowDustSpawnChance { get; private set; }
    public float FirstSnowDustScaleForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 2) return p.Scale;
            return 0f;
        }
    }
    public float FirstSnowDustRotationForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 2) return p.Rotation;
            return 0f;
        }
    }
    public Vector2 FirstSnowDustPositionForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 2) return p.Position;
            return Vector2.Zero;
        }
    }
    public Vector2 FirstSnowDustVelocityForTest
    {
        get
        {
            foreach (var p in _particles)
                if (p.Kind == 2) return p.Velocity;
            return Vector2.Zero;
        }
    }
    public float SnowPlayerVelocityYOffsetPixelsForTest { get; private set; }
    public Vector2 LastSnowSpawnBasePositionForTest { get; private set; }
    public Vector2 LastSnowSpawnPositionForTest { get; private set; }
    public float SnowSpawnHorizontalOverrideForTest { get; set; } = -1f;
    public float DeerclopsBlizzardEffectForTest => _deerclopsBlizzardSmoothedEffect;
    public bool HasSnowProjection
    {
        get
        {
            var main = Manager?.MainScene;
            return main?.Terrain != null && main.Player != null &&
                GodotObject.IsInstanceValid(main.Player) && main.IsInsideTree() &&
                main.GetViewport()?.GetCamera3D() != null;
        }
    }

    // Vanilla AuroraSky fade state: Activate resets leaving, Deactivate starts a
    // 0.5/s fade out; otherwise opacity rises 0.3/s to 1.
    public bool AuroraSkyActive => _auroraActive;
    public bool AuroraSkyLeaving => _auroraLeaving;
    public float AuroraOpacity => _auroraOpacity;
    public Color AuroraLastSkyColor => _lastAuroraSkyColor;
    public int AuroraLastPolygonCount =>
        _auroraLayerPolygonCounts[0] + _auroraLayerPolygonCounts[1] +
        _auroraLayerPolygonCounts[2];
    public Texture2D? AuroraNoiseTextureForTest => _auroraNoiseTexture;
    public Texture2D? AuroraShapeTextureForTest => _auroraShapeTexture;
    public bool AuroraLayerReadyForTest => _auroraLayer != null && _auroraMaterial != null;
    public string AuroraShaderCodeForTest => _auroraMaterial?.Shader?.Code ?? string.Empty;
    public bool AuroraViewportReadyForTest => _auroraViewport != null && _auroraLayer != null;
    public bool AuroraRibbonLayersReadyForTest =>
        _auroraLayers[0] != null && _auroraLayers[1] != null && _auroraLayers[2] != null;
    public Vector4 AuroraShaderSpecificDataForRibbonForTest(int index) =>
        index >= 0 && index < _auroraMaterials.Length && _auroraMaterials[index] != null
            ? (Vector4)_auroraMaterials[index]!.GetShaderParameter("u_shader_specific_data")
            : Vector4.Zero;
    public bool AuroraSkyBackdropDrawEnabledForTest { get; private set; }
    public Vector2I AuroraViewportSizeForTest => _auroraViewport?.Size ?? Vector2I.Zero;
    public Vector2 AuroraMoonNormalizedPositionForTest => _lastAuroraMoonNormalizedPosition;
    public int AuroraRibbonCountForCurrentPhase
    {
        get
        {
            int phase = Manager?.MainScene?.DayCycleNode?.MoonPhase ?? 0;
            return AuroraRibbonCountForMoonPhase(phase);
        }
    }
    public float AuroraSaturationForCurrentPhase
    {
        get
        {
            int phase = Manager?.MainScene?.DayCycleNode?.MoonPhase ?? 0;
            return AuroraSaturationForMoonPhase(phase);
        }
    }
    public float AuroraOpacityScaleForCurrentPhase
    {
        get
        {
            int phase = Manager?.MainScene?.DayCycleNode?.MoonPhase ?? 0;
            return AuroraOpacityScaleForMoonPhase(phase);
        }
    }

    public static int AuroraRibbonCountForMoonPhase(int moonPhase) => NormalizeMoonPhase(moonPhase) switch
    {
        0 => 3, // Full
        1 => 2, // ThreeQuartersAtLeft
        2 => 3, // HalfAtLeft
        3 => 0, // QuarterAtLeft: DrawAuroraSky returns
        4 => 3, // Empty
        5 => 2, // QuarterAtRight
        6 => 0, // HalfAtRight: DrawAuroraSky returns
        7 => 3, // ThreeQuartersAtRight
        _ => 1,
    };
    public static float AuroraSaturationForMoonPhase(int moonPhase) =>
        NormalizeMoonPhase(moonPhase) is 5 or 7 ? 0.5f : 1f;
    public static float AuroraOpacityScaleForMoonPhase(int moonPhase) =>
        NormalizeMoonPhase(moonPhase) is 2 or 7 ? 0.5f : 1f;
    private static int NormalizeMoonPhase(int moonPhase) => ((moonPhase % 8) + 8) % 8;

    /// <summary>Vanilla AuroraSky.DrawAuroraSky per-ribbon UseShaderSpecificData.</summary>
    public static Vector4 AuroraShaderSpecificDataForMoonPhase(int moonPhase, int ribbonIndex)
    {
        int phase = NormalizeMoonPhase(moonPhase);
        bool flag = phase == 0; // Full
        bool flag2 = phase is 2 or 4 or 7; // HalfAtLeft / Empty / ThreeQuartersAtRight
        bool flag3 = phase is 2 or 7;
        bool flag4 = flag3;
        bool flag5 = phase is 1 or 5; // ThreeQuartersAtLeft / QuarterAtRight
        var specificData = new Vector4(0f, 0f, 0f, 0f);
        if (ribbonIndex == 0) specificData.Y = 0f;
        if (ribbonIndex == 1) specificData.Y = 0.7f;
        if (ribbonIndex == 2) specificData.Y = 0.8f;
        if (flag4) specificData.X = 0.3f;
        if (flag2)
        {
            if (ribbonIndex != 0) specificData.Y = 0.4f + ribbonIndex * 0.2f;
            if (!flag3) specificData.Z = 0.2f;
        }
        if (flag && ribbonIndex != 0) specificData.Y = 0.4f;
        if (flag5 && ribbonIndex == 0) specificData.Y = 0.3f;
        if (flag5 && ribbonIndex == 1) specificData.Y = 0.5f;
        if (flag && ribbonIndex == 0) specificData.Y = 0.5f;
        if (flag2 && ribbonIndex == 0) specificData.Y = 0.7f;
        return specificData;
    }

    /// <summary>Vanilla Main.time for the current cycle clock: day 0..54000, night 0..32400.</summary>
    public static float AuroraVanillaNightTime(float minutes)
    {
        float m = ((minutes % 1440f) + 1440f) % 1440f;
        return (m >= 1170f ? m - 1170f : m + 270f) * 60f;
    }

    /// <summary>Vanilla AuroraSky.Draw night-edge remap: opacity * Remap(time,0,180,0,1) *
    /// Remap(time,num-180,num,1,0), with day returning 0 and draw skipped at <=0.01.</summary>
    public static float ComputeAuroraDrawOpacity(float minutes, float opacity)
    {
        float m = ((minutes % 1440f) + 1440f) % 1440f;
        bool dayTime = m >= 270f && m < 1170f;
        if (dayTime) return 0f;
        float vanillaTime = AuroraVanillaNightTime(m);
        float remapIn = Mathf.Clamp(vanillaTime / 180f, 0f, 1f);
        float remapOut = Mathf.Clamp((32400f - vanillaTime) / 180f, 0f, 1f);
        return opacity * remapIn * remapOut;
    }

    private void EnsureAuroraLayer()
    {
        if (_auroraLayer != null && GodotObject.IsInstanceValid(_auroraLayer)) return;
        _auroraNoiseTexture = LocalAssets.Image("weather/AuroraNoise");
        _auroraShapeTexture = LocalAssets.Image("weather/AuroraShape");
        var shader = new Shader
        {
            Code = """
                shader_type canvas_item;
                render_mode blend_add, unshaded;
                uniform sampler2D noise_tex : repeat_enable, filter_linear;
                uniform sampler2D shape_tex : repeat_enable, filter_linear;
                uniform float u_time = 0.0;
                uniform vec4 u_shader_specific_data = vec4(0.0);
                uniform vec3 u_color = vec3(1.0);
                uniform vec3 u_secondary_color = vec3(1.0);
                uniform float u_opacity = 1.0;

                float aurora_saturate(float x) {
                    return clamp(x, 0.0, 1.0);
                }

                void fragment() {
                    // Exact port of vanilla PixelShader.effect shader 5 (Aurora pass)
                    // and its PRES block (PixelShader.effect shader 5 @ 0x23fc):
                    //   r1.x = 2*uTime + uShaderSpecificData.y
                    //   oc0..oc3.x = (-0.01, 0.01, -0.02, 0.02) * r1.x
                    float preshader_phase = 2.0 * u_time + u_shader_specific_data.y;
                    float c0 = -0.01 * preshader_phase;
                    float c1 = 0.01 * preshader_phase;
                    float c2 = -0.02 * preshader_phase;
                    float c3 = 0.02 * preshader_phase;
                    float progress = UV.x;
                    float width_ratio = UV.y; // VertexStrip t0.y / t0.z
                    float zdist = progress + u_shader_specific_data.y;
                    // 20x and 6x noise taps on Extra_286, shape on Extra_287.
                    vec2 uv_hi = vec2(zdist * 20.0 + c2, c3);
                    vec2 uv_lo = vec2(zdist * 6.0 + c0, c1);
                    vec2 uv_shape = vec2(progress, width_ratio);
                    float hi = texture(noise_tex, uv_hi).r;
                    float lo = texture(noise_tex, uv_lo).r;
                    float shape = texture(shape_tex, uv_shape).r;
                    float hi3 = hi * hi * hi;
                    float shape_mask = aurora_saturate(hi3 * -0.7 + 1.0);
                    float spec = u_shader_specific_data.y;
                    float l1 = mix(width_ratio + 0.1, 1.0, shape_mask);
                    float base1 = l1 + spec * (1.0 - l1);
                    float scaled_width = width_ratio * spec;
                    float l1b = mix(scaled_width, 1.0, base1);
                    float factor1 = l1b * 0.9 + 0.1;
                    float lo4 = lo * lo;
                    lo4 *= lo4;
                    float band2 = max(1.0 - lo4, 0.0);
                    float base2 = band2 + spec * (1.0 - band2);
                    float l2b = mix(scaled_width, 1.0, base2);
                    float factor2 = l2b * 0.7 + 0.3;
                    float width_band = aurora_saturate(width_ratio * 3.0);
                    float shape_pow = pow(shape, 1.2);
                    float factor = factor1 * factor2 * width_band * shape_pow;
                    vec3 vertex_rgb = COLOR.rgb;
                    vec3 bright = vertex_rgb +
                        clamp(vertex_rgb * u_shader_specific_data.x, vec3(0.0), vec3(1.0));
                    // Vanilla oC0.w = 0 with an additive sky blend state; Godot blend_add
                    // multiplies source by alpha, so emit alpha 1.0 to add the exact RGB.
                    COLOR = vec4(factor * bright, 1.0);
                }
                """,
        };
        _auroraViewport = new SubViewport
        {
            Name = "AuroraSkyViewport",
            Size = new Vector2I(512, 512),
            TransparentBg = true,
            Disable3D = true,
            HandleInputLocally = false,
            RenderTargetClearMode = SubViewport.ClearMode.Always,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        AddChild(_auroraViewport);
        for (int i = 0; i < _auroraLayers.Length; i++)
        {
            var material = new ShaderMaterial { Shader = shader };
            ConfigureAuroraMaterial(material);
            var layer = new Control
            {
                Name = i == 0 ? "AuroraSkyLayer" : $"AuroraSkyLayer{i}",
                MouseFilter = MouseFilterEnum.Ignore,
                Material = material,
                Position = Vector2.Zero,
                Size = new Vector2(512f, 512f),
            };
            _auroraViewport.AddChild(layer);
            _auroraLayers[i] = layer;
            _auroraMaterials[i] = material;
            int ribbonIndex = i;
            layer.Draw += () => DrawAuroraLayer(ribbonIndex);
        }
        _auroraLayer = _auroraLayers[0];
        _auroraMaterial = _auroraMaterials[0];
    }

    private void ConfigureAuroraMaterial(ShaderMaterial material)
    {
        if (_auroraNoiseTexture != null)
            material.SetShaderParameter("noise_tex", _auroraNoiseTexture);
        if (_auroraShapeTexture != null)
            material.SetShaderParameter("shape_tex", _auroraShapeTexture);
        material.SetShaderParameter("u_color", new Vector3(1f, 1f, 1f));
        material.SetShaderParameter("u_secondary_color", new Vector3(1f, 1f, 1f));
        material.SetShaderParameter("u_opacity", 1f);
        material.SetShaderParameter("u_shader_specific_data", Vector4.Zero);
    }

    private void DrawAuroraLayer(int ribbonIndex)
    {
        var layer = ribbonIndex >= 0 && ribbonIndex < _auroraLayers.Length
            ? _auroraLayers[ribbonIndex] : null;
        if (layer == null) return;
        Vector2 viewport = layer.Size;
        if (viewport.X <= 1f || viewport.Y <= 1f) viewport = Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        DrawAuroraSky(ribbonIndex, viewport);
    }

    /// <summary>Current-frame AuroraSky.Draw gate: night, moon-phase drawable, and
    /// effective night-edge opacity > 0.01. Also refreshes vanilla _lastSkyColor used
    /// by AuroraSky.ModifyTileColor from the first ribbon sample point (i=0, num9=19).</summary>
    private bool AuroraShouldDrawNow(out float drawOpacity)
    {
        drawOpacity = 0f;
        var cycle = Manager?.MainScene?.DayCycleNode;
        if (cycle == null || !cycle.IsNight || _auroraOpacity <= 0f) return false;
        drawOpacity = ComputeAuroraDrawOpacity((float)cycle.Minutes, _auroraOpacity);
        if (drawOpacity <= 0.01f) return false;
        int phase = NormalizeMoonPhase(cycle.MoonPhase);
        if (AuroraRibbonCountForMoonPhase(phase) == 0) return false;
        _lastAuroraSkyColor = ComputeAuroraSampleSkyColor(phase);
        return true;
    }

    private Color ComputeAuroraSampleSkyColor(int moonPhase)
    {
        float num5 = _auroraGlobalSeconds / 60f;
        float num10 = 19f / 140f;
        float hue = (float)((double)num5 +
            Math.Cos((double)num10 * Math.PI * 2.0) * 0.1) % 1f;
        return AuroraHslToRgb(hue, AuroraSaturationForMoonPhase(moonPhase), 0.5f);
    }

    /// <summary>Updates the offscreen Aurora viewport and hands its texture to the
    /// sky dome, which composites it behind 3D terrain instead of over the world.</summary>
    private void UpdateAuroraViewport(Vector2 viewport)
    {
        bool shouldDraw = AuroraShouldDrawNow(out _);
        AuroraSkyBackdropDrawEnabledForTest = shouldDraw;
        _lastAuroraMoonNormalizedPosition = shouldDraw
            ? ComputeAuroraMoonNormalizedPosition(viewport)
            : new Vector2(-10f, -10f);
        if (_auroraViewport != null)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(viewport.X));
            int h = Mathf.Max(1, Mathf.RoundToInt(viewport.Y));
            var desired = new Vector2I(w, h);
            if (_auroraViewport.Size != desired) _auroraViewport.Size = desired;
            int phase = NormalizeMoonPhase(
                Manager?.MainScene?.DayCycleNode?.MoonPhase ?? 0);
            int ribbonCount = AuroraRibbonCountForMoonPhase(phase);
            for (int i = 0; i < _auroraLayers.Length; i++)
            {
                var layer = _auroraLayers[i];
                var material = _auroraMaterials[i];
                if (layer == null || material == null) continue;
                bool visible = shouldDraw && i < ribbonCount;
                layer.Size = new Vector2(w, h);
                layer.Visible = visible;
                material.SetShaderParameter("u_time", _auroraGlobalSeconds);
                material.SetShaderParameter("u_shader_specific_data",
                    AuroraShaderSpecificDataForMoonPhase(phase, i));
                if (visible) layer.QueueRedraw();
                else _auroraLayerPolygonCounts[i] = 0;
            }
            _auroraViewport.RenderTargetUpdateMode = shouldDraw
                ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        }
        var backdrop = Manager?.MainScene?.DayCycleNode?.SkyBackdrop;
        backdrop?.SetAuroraOverlay(_auroraViewport?.GetTexture(), shouldDraw);
    }

    public float AuroraFullMoonOcclusionForVirtualPointForTest(Vector2 virtualPoint)
    {
        Vector2 moonPx = _lastAuroraMoonNormalizedPosition * new Vector2(1920f, 1080f);
        float distance = virtualPoint.DistanceTo(moonPx);
        return AuroraRemap(distance, 29f, 60f, 0f, 1f);
    }

    /// <summary>Actual projected moon position for AuroraSky full-moon clip:
    /// sky-dome celestial direction transformed by the active Camera3D into the same
    /// 1920x1080 virtual reference coordinates used by DrawAuroraSky ribbons.</summary>
    private Vector2 ComputeAuroraMoonNormalizedPosition(Vector2 viewport)
    {
        var camera = Manager?.MainScene?.GetViewport()?.GetCamera3D();
        Vector3 direction = Manager?.MainScene?.DayCycleNode?.SkyBackdrop?.CelestialDirection
            ?? Vector3.Zero;
        if (camera == null || !GodotObject.IsInstanceValid(camera) ||
            viewport.X <= 0f || viewport.Y <= 0f || direction.LengthSquared() < 0.0001f)
            return new Vector2(-10f, -10f);
        direction = direction.Normalized();
        Vector3 forward = (-camera.GlobalTransform.Basis.Z).Normalized();
        if (direction.Dot(forward) <= 0.01f)
            return new Vector2(-10f, -10f);
        Vector3 worldPoint = camera.GlobalPosition + direction * 500f;
        if (camera.IsPositionBehind(worldPoint))
            return new Vector2(-10f, -10f);
        Vector2 actualPixel = camera.UnprojectPosition(worldPoint);
        var cameraViewport = camera.GetViewport();
        Vector2 actualSize = cameraViewport != null
            ? cameraViewport.GetVisibleRect().Size : viewport;
        if (actualSize.X <= 0f || actualSize.Y <= 0f)
            return new Vector2(-10f, -10f);
        Vector2 logicalPixel = new(
            actualPixel.X / actualSize.X * viewport.X,
            actualPixel.Y / actualSize.Y * viewport.Y);
        float scale = viewport.X / 1920f;
        if (scale <= 0f) return new Vector2(-10f, -10f);
        Vector2 virtualPixel = logicalPixel / scale;
        return new Vector2(virtualPixel.X / 1920f, virtualPixel.Y / 1080f);
    }

    /// <summary>Vanilla AuroraSky.ModifyTileColor: when opacity > 0 and MoonPhase !=
    /// QuarterAtLeft, lerp tileColor toward _lastSkyColor (alpha 255) by opacity*intensity.</summary>
    public Color ApplyAuroraTileColor(Color tileColor, float intensity)
    {
        if (_auroraOpacity <= 0f) return tileColor;
        int phase = NormalizeMoonPhase(Manager?.MainScene?.DayCycleNode?.MoonPhase ?? 0);
        if (phase == 3) return tileColor; // QuarterAtLeft
        Color last = _lastAuroraSkyColor;
        last.A = 1f;
        return tileColor.Lerp(last, Mathf.Clamp(_auroraOpacity * intensity, 0f, 1f));
    }

    /// <summary>Vanilla Main.ApplyColorOfTheSkiesToTiles:
    /// channel = (R + G + B + 7*channel) / 10 in byte space.</summary>
    public static Color ComputeTileColorFromSkies(Color skies)
    {
        int r = Mathf.Clamp(Mathf.RoundToInt(skies.R * 255f), 0, 255);
        int g = Mathf.Clamp(Mathf.RoundToInt(skies.G * 255f), 0, 255);
        int b = Mathf.Clamp(Mathf.RoundToInt(skies.B * 255f), 0, 255);
        int tr = (r + g + b + r * 7) / 10;
        int tg = (r + g + b + g * 7) / 10;
        int tb = (r + g + b + b * 7) / 10;
        return new Color(tr / 255f, tg / 255f, tb / 255f, 1f);
    }

    private void UpdateAuroraState(float dt)
    {
        bool active = Manager?.AuroraActive == true;
        if (active && !_auroraActive)
        {
            _auroraActive = true;
            _auroraLeaving = false;
        }
        else if (!active && _auroraActive)
        {
            _auroraLeaving = true;
        }
        float step = Mathf.Max(0f, dt);
        if (step > 0f)
        {
            _auroraGlobalSeconds += step;
            if (_auroraGlobalSeconds >= 3600f) _auroraGlobalSeconds %= 3600f;
        }
        if (!_auroraActive) return;
        if (_auroraLeaving)
        {
            // Exact AuroraSky.Update: opacity -= dt*0.5; active clears when < 0.
            _auroraOpacity -= step * 0.5f;
            if (_auroraOpacity < 0f)
            {
                _auroraActive = false;
                _auroraOpacity = 0f;
            }
        }
        else
        {
            _auroraOpacity += step * 0.3f;
            if (_auroraOpacity > 1f) _auroraOpacity = 1f;
        }
    }

    public void ResetAuroraStateForTest()
    {
        _auroraActive = false;
        _auroraLeaving = false;
        _auroraOpacity = 0f;
        _lastAuroraSkyColor = Colors.Black;
    }

    public void SetAuroraOpacityForTest(float opacity)
    {
        _auroraOpacity = Mathf.Clamp(opacity, 0f, 1f);
    }

    public void SetAuroraGlobalSecondsForTest(float seconds)
    {
        _auroraGlobalSeconds = ((seconds % 3600f) + 3600f) % 3600f;
        for (int i = 0; i < _auroraMaterials.Length; i++)
            _auroraMaterials[i]?.SetShaderParameter("u_time", _auroraGlobalSeconds);
    }
    public void ClearWeatherParticlesForTest() => _particles.Clear();
    public void AddSnowParticleForTest(Vector2 position, float scale, Vector2 velocity,
        float fadeIn = 0f)
    {
        _particles.Add(new WeatherParticle
        {
            DustId = 76,
            Sub = 0,
            Kind = 2,
            Position = position,
            Velocity = velocity,
            Scale = scale,
            Alpha = 1f,
            FadeIn = fadeIn,
            Tint = new Color(1f, 1f, 1f, 0.9f),
        });
    }
    public bool StormNoiseFilterVisible => _stormNoiseRect?.Visible == true;
    public float StormNoiseFilterOpacity { get; private set; }
    public float StormNoiseOverlayOpacity { get; private set; }
    public float StormNoiseFilterIntensity { get; private set; }
    public Vector2 StormNoiseFilterPosition { get; private set; }
    public Vector2 StormNoiseFilterDirection { get; private set; }
    public Vector2 StormNoiseFilterImageSize { get; private set; } = new(256f, 256f);
    /// <summary>uTargetPosition after ScreenShaderData.Apply subtracts offScreenRange 192.</summary>
    public Vector2 StormNoiseFilterTargetPosition { get; private set; }
    /// <summary>uScreenPosition after ScreenShaderData.Apply subtracts offScreenRange 192.</summary>
    public Vector2 StormNoiseFilterScreenPosition { get; private set; }
    public float StormNoiseFilterSwirlFrequency { get; private set; } = SandstormSwirlFrequency;
    public float StormNoiseFilterDirectionScale { get; private set; } = SandstormDirectionScale;
    public float StormNoiseFilterColorBoost { get; private set; } = SandstormForegroundColorBoost;
    public float StormNoiseFilterFeather { get; private set; } = SandstormForegroundFeather;
    public float StormNoiseFilterVignetteOffset { get; private set; } = SandstormVignetteRadiusOffset;
    public bool HasBlackoutPostProcess => BlackoutOverlayAlpha > 0.001f;

    // Exact ScreenShader.fx ps_2_0 preshader + def constants for vanilla
    // FilterSandstormForeground/Background and FilterBlizzardForeground/Background.
    public const float VanillaOffScreenRange = 192f;
    public const float SandstormSwirlFrequency = 0.407436669f;
    public const float BlizzardSwirlFrequency = 0.814873338f;
    public const float SandstormDirectionScale = 0.01f;
    public const float BlizzardDirectionScale = 0.06f;
    public const float SandstormForegroundColorBoost = 1.2f;
    public const float BlizzardForegroundColorBoost = 1.2f;
    public const float SandstormForegroundFeather = 0.4f;
    public const float BlizzardForegroundFeather = 0.6f;
    public const float SandstormVignetteRadiusOffset = 0f;
    public const float BlizzardVignetteRadiusOffset = 0f;
    public const float SandstormBackgroundColorBoost = 1.4f;
    public const float BlizzardBackgroundColorBoost = 1.2f;
    public const float SandstormBackgroundOpacityScale = 0.2f;
    public const float BlizzardBackgroundOpacityScale = 0.6f;

    private sealed class WeatherParticle
    {
        public int DustId;
        public int Sub;
        public int Kind; // 0 = sandstorm dust, 1 = windy dust/leaves
        public Vector2 Position;
        public Vector2 Velocity;
        public float Scale;
        public float Alpha;
        public float FadeIn;
        public float Rotation;
        public Color Tint;
    }

    private sealed class SkySlime
    {
        public int Variant;
        public Vector2 Position;
        public float Speed;
        public float Scale;
        public float FrameTime;
    }

    private sealed class PartyBalloon
    {
        public int Variant;
        public Vector2 Position;
        public float Speed;
        public float Scale;
        public float FrameTime;
    }

    private const int SkySlimeTargetCount = 24;
    private const int PartyBalloonTargetCount = 18;
    private readonly List<WeatherParticle> _particles = new();
    private readonly List<SkySlime> _skySlimes = new();
    private readonly List<PartyBalloon> _partyBalloons = new();
    private readonly Texture2D?[] _slimeTextures = new Texture2D?[4];
    private readonly Texture2D?[] _partyTextures = new Texture2D?[3];
    private Texture2D? _dust;
    private ColorRect? _stormNoiseRect;
    private ShaderMaterial? _stormNoiseMaterial;
    private Vector2 _sandstormNoisePosition;
    private Vector2 _blizzardNoisePosition;
    private float _blizzardNoiseWindSpeed = 0.1f;
    private float _deerclopsBlizzardSmoothedEffect;
    private int _stormNoiseTextureWidth = 256;
    private int _stormNoiseTextureHeight = 256;
    private GradientTexture2D? _blackoutVignette;
    private float _mistPhase;
    private float _spawnAccumulator;
    private float _windPhase;
    private bool _hadVisuals;
    private bool _auroraActive;
    private bool _auroraLeaving;
    private float _auroraOpacity;
    private float _auroraGlobalSeconds;
    private Color _lastAuroraSkyColor = Colors.Black;
    private Vector2 _lastAuroraMoonNormalizedPosition = new(-10f, -10f);
    private SubViewport? _auroraViewport;
    private Control? _auroraLayer;
    private ShaderMaterial? _auroraMaterial;
    private readonly Control?[] _auroraLayers = new Control?[3];
    private readonly ShaderMaterial?[] _auroraMaterials = new ShaderMaterial?[3];
    private readonly int[] _auroraLayerPolygonCounts = new int[3];
    private Texture2D? _auroraNoiseTexture;
    private Texture2D? _auroraShapeTexture;
    private int _boltSeed = 17;

    private static readonly Color[] SandstormPalette =
    [
        new(200f / 255f, 160f / 255f, 20f / 255f, 180f / 255f),
        new(103f / 255f, 98f / 255f, 122f / 255f, 180f / 255f),
        new(135f / 255f, 43f / 255f, 34f / 255f, 180f / 255f),
        new(213f / 255f, 196f / 255f, 197f / 255f, 180f / 255f),
    ];

    public override void _Ready()
    {
        base._Ready();
        _dust = LocalAssets.Image("Dust");
        EnsureAuroraLayer();
        for (int i = 0; i < _slimeTextures.Length; i++)
            _slimeTextures[i] = LocalAssets.Image($"Misc/Sky_Slime_{i + 1}");
        for (int i = 0; i < _partyTextures.Length; i++)
            _partyTextures[i] = LocalAssets.Image($"Extra_{69 + i}");
        var stormNoise = LocalAssets.Image("StormNoise");
        var stormShader = GD.Load<Shader>("res://src/world/weather_noise_filter.gdshader");
        if (stormNoise != null && stormShader != null)
        {
            _stormNoiseTextureWidth = Mathf.Max(1, stormNoise.GetWidth());
            _stormNoiseTextureHeight = Mathf.Max(1, stormNoise.GetHeight());
            StormNoiseFilterImageSize = new Vector2(_stormNoiseTextureWidth, _stormNoiseTextureHeight);
            _stormNoiseMaterial = new ShaderMaterial { Shader = stormShader };
            _stormNoiseMaterial.SetShaderParameter("noise_tex", stormNoise);
            _stormNoiseRect = new ColorRect
            {
                Name = "StormNoiseFilter",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                Material = _stormNoiseMaterial,
                Visible = false,
            };
            AddChild(_stormNoiseRect);
        }
        var gradient = new Gradient
        {
            Offsets = [0f, 0.18f, 0.52f, 1f],
            Colors = [
                new Color(0f, 0f, 0f, 0f),
                new Color(0f, 0f, 0f, 0.16f),
                new Color(0f, 0f, 0f, 0.74f),
                new Color(0f, 0f, 0f, 0.97f),
            ],
        };
        _blackoutVignette = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 256,
            Height = 256,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
        };
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private void SpawnSkySlime(Vector2 viewport, bool anywhere = false)
    {
        int variant = GD.Randf() < 1f / 60f ? 3 : GD.Randf() < 1f / 30f ? 2 : GD.RandRange(0, 1);
        float y = anywhere
            ? (float)GD.RandRange(-viewport.Y * 0.1, viewport.Y * 0.9)
            : (float)GD.RandRange(-viewport.Y * 0.35, -24f);
        _skySlimes.Add(new SkySlime
        {
            Variant = variant,
            Position = new Vector2((float)GD.RandRange(-24f, viewport.X + 24f), y),
            Speed = (float)GD.RandRange(100f, 165f),
            Scale = (float)GD.RandRange(1.9, 3.1),
            FrameTime = (float)GD.RandRange(0f, 0.4f),
        });
    }

    private void UpdateSkySlimes(float dt, Vector2 viewport, bool active, float windSign, float windAbs)
    {
        if (active)
        {
            while (_skySlimes.Count < SkySlimeTargetCount)
                SpawnSkySlime(viewport, anywhere: _skySlimes.Count == 0);
        }
        for (int i = _skySlimes.Count - 1; i >= 0; i--)
        {
            var slime = _skySlimes[i];
            slime.FrameTime += dt;
            slime.Position.Y += slime.Speed * dt;
            slime.Position.X += (windSign * 14f * windAbs +
                Mathf.Sin(_windPhase * 1.7f + slime.FrameTime * 2.1f) * 8f) * dt;
            Texture2D? texture = slime.Variant >= 0 && slime.Variant < _slimeTextures.Length
                ? _slimeTextures[slime.Variant] : null;
            float frameHeight = texture != null ? texture.GetHeight() / 4f : 24f;
            float height = frameHeight * slime.Scale;
            if (slime.Position.Y > viewport.Y + height + 20f)
            {
                if (active)
                {
                    slime.Position = new Vector2((float)GD.RandRange(-24f, viewport.X + 24f),
                        (float)GD.RandRange(-viewport.Y * 0.35, -24f));
                    slime.FrameTime = 0f;
                }
                else
                {
                    _skySlimes.RemoveAt(i);
                }
            }
        }
    }

    private void UpdatePartyBalloons(float dt, Vector2 viewport, bool active, float windSign, float windAbs)
    {
        if (active)
        {
            while (_partyBalloons.Count < PartyBalloonTargetCount)
            {
                int variant = GD.RandRange(0, 19) == 0 ? 2 : GD.RandRange(0, 1);
                _partyBalloons.Add(new PartyBalloon
                {
                    Variant = variant,
                    Position = new Vector2((float)GD.RandRange(-30f, viewport.X + 30f),
                        (float)GD.RandRange(viewport.Y * 0.1f, viewport.Y * 0.95f)),
                    Speed = (float)GD.RandRange(28f, 68f),
                    Scale = (float)GD.RandRange(1.8f, 2.9f),
                    FrameTime = (float)GD.RandRange(0f, 0.5f),
                });
            }
        }
        for (int i = _partyBalloons.Count - 1; i >= 0; i--)
        {
            var balloon = _partyBalloons[i];
            balloon.FrameTime += dt;
            balloon.Position.Y -= balloon.Speed * dt;
            balloon.Position.X += (windSign * 18f * windAbs +
                Mathf.Sin(_windPhase * 1.3f + balloon.FrameTime * 1.9f) * 10f) * dt;
            Texture2D? texture = balloon.Variant >= 0 && balloon.Variant < _partyTextures.Length
                ? _partyTextures[balloon.Variant] : null;
            float height = texture != null ? texture.GetHeight() / 3f * balloon.Scale : 60f;
            if (balloon.Position.Y < -height - 10f)
            {
                if (active)
                {
                    balloon.Position = new Vector2((float)GD.RandRange(-30f, viewport.X + 30f),
                        (float)GD.RandRange(viewport.Y * 0.6f, viewport.Y + 30f));
                    balloon.FrameTime = 0f;
                }
                else
                {
                    _partyBalloons.RemoveAt(i);
                }
            }
        }
    }

    public void Tick(float dt)
    {
        if (Manager == null) return;
        Vector2 viewport = Size;
        if (viewport.X <= 0f || viewport.Y <= 0f)
        {
            var vp = IsInsideTree() ? GetViewport() : null;
            viewport = vp != null
                ? vp.GetVisibleRect().Size : new Vector2(1920f, 1080f);
            if (viewport.X <= 0f || viewport.Y <= 0f)
                viewport = new Vector2(1920f, 1080f);
            Size = viewport;
        }
        UpdateAuroraState(dt);
        UpdateAuroraViewport(viewport);
        bool stormEffects = GameSettings.StormEffects;
        bool blizzard = stormEffects && Manager.BlizzardActive;
        float outsideWeather = Mathf.Clamp(Manager.OutsideWeatherEffectIntensity, 0f, 1f);
        // Vanilla SceneState.Update blizzard visual intensity: min(1, cloudAlpha*2) *
        // outsideWeatherEffectIntensity.
        BlizzardOverlayStrength = blizzard
            ? Mathf.Clamp(Manager.CloudAlpha * 2f, 0f, 1f) * outsideWeather
            : 0f;
        // Vanilla Sandstorm.ShowSandstormVisuals requires Happening && ZoneSandstorm
        // && IsDesertVariant[bgStyle] && bgDelay < 50.
        bool sandstorm = stormEffects && !blizzard && Manager.ShowSandstormVisuals;
        SandstormOverlayStrength = sandstorm
            ? Mathf.Clamp(Manager.SandstormSeverity * 1.5f, 0f, 1f)
            : 0f;
        // Vanilla BlizzardSky/SandstormSky CustomSky.Update opacity fades 1 per second.
        float skyStep = Mathf.Max(0f, dt);
        BlizzardSkyOpacity = Mathf.MoveToward(BlizzardSkyOpacity, blizzard ? 1f : 0f, skyStep);
        SandstormSkyOpacity = Mathf.MoveToward(SandstormSkyOpacity, sandstorm ? 1f : 0f, skyStep);
        UpdateStormNoiseFilter(dt, blizzard, sandstorm);
        bool windy = stormEffects && !blizzard && Manager.IsWindyDay && !sandstorm;
        bool slimeRain = Manager.IsSlimeRain;
        bool eclipse = Manager.IsSolarEclipse || Manager.EclipseLight > 0.001f;
        bool party = Manager.IsPartyActive;
        EclipseOverlayAlpha = Mathf.Clamp(Manager.EclipsePostProcessDarkness, 0f, 1f);
        BloodMoonOverlayAlpha = Mathf.Clamp(Manager.BloodMoonPostProcessAlpha, 0f, 1f);
        BlackoutOverlayAlpha = Mathf.Clamp(Manager.BlackoutPostProcessAlpha, 0f, 1f);
        _mistPhase += dt * 0.55f;
        // Vanilla Sandstorm.EmitDust: if |windSpeedCurrent| < 0.01 no dust; target
        // ~= 1000*(screenWidth/1920) * (gfxQuality*0.5+0.5) + 100*(screenWidth/1920).
        float windCurrentAbs = Mathf.Abs(Manager.WindSpeedCurrent);
        float gfxQuality = Mathf.Clamp(Manager.GfxQuality, 0f, 1f);
        int targetSand = 0;
        float sandNum7 = 1000f * (viewport.X / 1920f);
        float sandBudget = sandNum7 * (gfxQuality * 0.5f + 0.5f) + sandNum7 * 0.1f;
        if (sandstorm && windCurrentAbs >= 0.01f)
            targetSand = Mathf.Max(1, Mathf.RoundToInt(sandBudget));
        SandstormDustTargetCount = targetSand;
        int targetWind = windy ? 72 : 0;
        // Vanilla Main.snowing: active whenever SnowTileCount > 0 && SurfaceAtmospherics
        // (remixWorld returns early); independent of Blizzard/rain.
        float cloudAlpha = Mathf.Clamp(Manager.CloudAlpha, 0f, 1f);
        int snowTiles = Manager.EffectiveSnowTileCount;
        SnowingActive = !WorldPlan.RemixTerrainActive && snowTiles > 0 &&
            Manager.SurfaceAtmospherics;
        float snowChance = 0f;
        int snowCap = 0;
        bool deerclopsNear = Manager.IsDeerclopsNearScreen();
        if (SnowingActive)
        {
            float snowRatio = Mathf.Clamp(
                snowTiles / (float)WorldEventManager.SnowTileMax, 0f, 1f);
            snowChance = Mathf.Pow(snowRatio, 4f - cloudAlpha * 3f);
            int num4 = (int)(500f * (viewport.X / 1920f));
            num4 = (int)(num4 * (1f + 2f * cloudAlpha));
            // Vanilla Main.snowing Deerclops modifier: flag => num /= 20, num4 /= 3.
            if (deerclopsNear)
            {
                snowChance /= 20f;
                num4 /= 3;
            }
            // Vanilla snowDust limit: num4*(gfxQuality*0.5+0.5) + num4*0.1.
            float snowLimit = num4 * (gfxQuality * 0.5f + 0.5f) + num4 * 0.1f;
            snowCap = Mathf.Max(0, Mathf.CeilToInt(snowLimit));
        }
        SnowDustSpawnChance = snowChance;
        SnowDustTargetCount = snowCap;
        SnowPlayerVelocityYOffsetPixelsForTest = SnowPlayerVelocityYDownPixelsPerTick();
        int currentSand = 0, currentWind = 0, currentSnow = 0;
        foreach (var p in _particles)
        {
            if (p.Kind == 0) currentSand++;
            else if (p.Kind == 1) currentWind++;
            else currentSnow++;
        }
        _windPhase += dt;
        float windSign = Math.Sign(Manager.WindSpeedCurrent);
        if (windSign == 0f) windSign = Math.Sign(Manager.WindSpeedTarget);
        if (windSign == 0f) windSign = 1f;
        float windAbs = Math.Max(0.15f, Math.Abs(Manager.WindSpeedCurrent));
        UpdateSkySlimes(dt, viewport, slimeRain, windSign, windAbs);
        UpdatePartyBalloons(dt, viewport, party, windSign, windAbs);
        if (currentWind < targetWind)
        {
            _spawnAccumulator += dt * 36f;
            int toSpawn = Math.Min(8, targetWind - currentWind);
            for (int i = 0; i < toSpawn; i++)
                SpawnWindParticle(viewport, windSign, windAbs);
        }
        var snowTerrain = Manager.MainScene?.Terrain;
        using var snowTool = snowTerrain?.GetVoxelTool();
        if (snowTool != null)
            snowTool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;

        float ticks = Mathf.Max(0f, dt * 60f);
        bool sandstormVisuals = Manager.ShowSandstormVisuals;
        int sandAttempts = 0;
        int sandPassDivisor = 0;
        int sandMaxExtra = 0;
        if (sandstormVisuals && windCurrentAbs >= 0.01f)
        {
            int desertCount = Manager.EffectiveDesertSandTileCount;
            if (desertCount >= 100)
            {
                float num4 = 2000f / desertCount;
                float value = Mathf.Clamp(3f / num4, 0.77f, 1f);
                sandPassDivisor = Mathf.Max(0, (int)num4 / 4);
                float amount = (value - 0.77f) / 0.23000002f;
                sandMaxExtra = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, 10f, amount)));
                float num9 = sandBudget - currentSand;
                if (num9 > 0f)
                {
                    float severity = Mathf.Clamp(Manager.SandstormSeverity, 0f, 1f);
                    sandAttempts = Mathf.Max(0, Mathf.CeilToInt(20f * severity * ticks));
                    for (int attempt = 0; attempt < sandAttempts && currentSand < targetSand; attempt++)
                    {
                        // Vanilla: if (Main.rand.Next(num5 / 4) != 0) continue.
                        if (RandomSandNext(sandPassDivisor) != 0) continue;
                        Vector2 position = RollSandSpawnPosition(viewport, windSign);
                        // Vanilla EmitDust tile lookup: InWorld(..., 10) && wall == 0.
                        if (IsSandstormSpawnBlockedAtScreen(position)) continue;
                        // Vanilla inner j loop: spawn, then if rand.Next(maxValue2) != 0
                        // decrement j (repeat) after shifting position by
                        // RandomVector2(-10,10) + velocity * -1.1.
                        while (currentSand < targetSand)
                        {
                            SpawnSandParticleAt(position, windSign, windAbs,
                                desertCount, value, severity, out Vector2 velocityPx);
                            currentSand++;
                            if (currentSand >= targetSand) break;
                            if (RandomSandNext(sandMaxExtra) == 0) break;
                            position += new Vector2(
                                (float)GD.RandRange(-10.0, 10.0),
                                (float)GD.RandRange(-10.0, 10.0)) + velocityPx * -1.1f;
                        }
                    }
                }
            }
        }
        SandstormEmitAttemptCount = sandAttempts;
        SandstormPassDivisor = sandPassDivisor;
        SandstormMaxExtraDust = sandMaxExtra;

        if (SnowingActive && snowChance > 0f && currentSnow < snowCap)
        {
            // Vanilla Main.snowing loop: num5 = 1 + 50*cloudAlpha attempts per tick;
            // each attempt spawns with probability pow(SnowTileCount/SnowTileMax, 4-3*cloudAlpha)
            // while snowDust stays below num4*(gfxQuality*0.5+0.5)+num4*0.1.
            int attempts = Mathf.Clamp(
                Mathf.CeilToInt((1f + 50f * cloudAlpha) * ticks), 0, 6000);
            for (int i = 0; i < attempts && currentSnow < snowCap; i++)
            {
                if (GD.Randf() >= snowChance) continue;
                if (SpawnSnowParticle(viewport, snowTool))
                    currentSnow++;
            }
        }
        float snowFallPx = SnowPlayerVelocityYDownPixelsPerTick();
        int maxDustToDraw = ComputeMaxDustToDraw(gfxQuality);
        float dustDensityCount = ComputeDustDensityCount(_particles.Count, maxDustToDraw);
        LastMaxDustToDraw = maxDustToDraw;
        LastDustDensityCount = dustDensityCount;
        float densityScaleStep = DensityScaleStep(dustDensityCount);
        float densityRemoveThreshold = DensityRemoveThreshold(dustDensityCount);
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            // Vanilla Dust.Update moves every dust by its current velocity before
            // running type branches (collision/sine use the updated position).
            p.Position += p.Velocity * dt;
            if (p.Kind == 0)
            {
                // Vanilla Dust.cs type 268: velocity *= 1.0050251; scale += 0.01
                // (and -0.05 when !ShowSandstormVisuals); falling player drag;
                // solid collision (only when fadeIn == 0) scale *= 0.9 / velocity *= 0.25,
                // else Y sine fall at the moved position.
                p.Velocity *= Mathf.Pow(1.0050251f, ticks);
                p.Scale += sandstormVisuals ? 0.01f * ticks : -0.05f * ticks;
                if (snowFallPx > 0f)
                {
                    float vyPx = p.Velocity.Y / 60f;
                    if (p.FadeIn == 0f && vyPx < snowFallPx)
                    {
                        vyPx = Mathf.Lerp(vyPx, snowFallPx, 1f - Mathf.Pow(0.96f, ticks));
                        p.Velocity = new Vector2(p.Velocity.X, vyPx * 60f);
                    }
                    p.Position.Y += snowFallPx * 0.2f * ticks;
                }
                if (p.FadeIn == 0f &&
                    IsSolidCollisionAtScreen(p.Position, snowTool,
                        Manager.SandstormTileBlockingOverrideForTest))
                {
                    p.Scale *= Mathf.Pow(0.9f, ticks);
                    p.Velocity *= Mathf.Pow(0.25f, ticks);
                }
                else
                {
                    p.Velocity.Y = (Mathf.Sin(p.Position.X * 0.004398f) * 2f + 3f) * 60f;
                }
            }
            else if (p.Kind == 2)
            {
                // Vanilla Dust.cs Dust 76: scale += 0.009 per update tick;
                // falling-player velocity lerp/position shift; solid collision damping
                // at the moved position.
                p.Scale += 0.009f * ticks;
                if (snowFallPx > 0f)
                {
                    float vyPx = p.Velocity.Y / 60f;
                    if (p.FadeIn == 0f && vyPx < snowFallPx)
                    {
                        float lerp = 1f - Mathf.Pow(0.96f, ticks);
                        vyPx = Mathf.Lerp(vyPx, snowFallPx, lerp);
                        p.Velocity = new Vector2(p.Velocity.X, vyPx * 60f);
                    }
                    p.Position.Y += snowFallPx * 0.2f * ticks;
                }
                if (IsSolidCollisionAtScreen(p.Position, snowTool,
                        Manager.SnowTileBlockingOverrideForTest))
                {
                    p.Scale *= Mathf.Pow(0.9f, ticks);
                    p.Velocity *= Mathf.Pow(0.25f, ticks);
                }
            }
            // Vanilla Dust.Update rotation update: all dust except types 79, 268, 304.
            if (p.Kind != 0)
                p.Rotation += p.Velocity.X * 0.5f * dt;
            // Vanilla Dust.Update generic fadeIn/scale tail (all non-304 dust types):
            // fadeIn>0: scale += 0.03/tick until scale > fadeIn (then fadeIn=0),
            // otherwise scale -= 0.01/tick.
            if (p.Kind == 0 || p.Kind == 2)
            {
                if (p.FadeIn > 0f && p.FadeIn < 100f)
                {
                    p.Scale += 0.03f * ticks;
                    if (p.Scale > p.FadeIn) p.FadeIn = 0f;
                }
                else
                {
                    p.Scale -= 0.01f * ticks;
                }
            }
            if (densityScaleStep > 0f)
                p.Scale -= densityScaleStep * ticks;
            if (p.Kind == 1)
                p.Velocity.Y += Mathf.Sin(_windPhase * 2.6f + p.Position.X * 0.01f) * 12f * dt;
            // Vanilla Dust.Update removes dust below the screen bottom or when its
            // scale decays; it does not cull active dust by horizontal screen bounds
            // (DrawDust alone culls drawing outside an expanded rectangle).
            bool remove = p.Kind == 0
                ? (p.Scale <= 0f || p.Position.Y > viewport.Y)
                : p.Kind == 1
                    ? (p.Position.X < -60f || p.Position.X > viewport.X + 60f)
                    : p.Position.Y > viewport.Y;
            if (p.Scale < densityRemoveThreshold || p.Scale > 10f)
                remove = true;
            if (remove) _particles.RemoveAt(i);
        }
        int snowCountAfter = 0;
        int sandCountAfter = 0;
        foreach (var p in _particles)
        {
            if (p.Kind == 2) snowCountAfter++;
            else if (p.Kind == 0) sandCountAfter++;
        }
        SnowDustCount = snowCountAfter;
        SandDustCount = sandCountAfter;
        bool hasVisuals = blizzard || sandstorm || windy || slimeRain || eclipse || party ||
            _auroraActive ||
            BlizzardSkyOpacity > 0.001f || SandstormSkyOpacity > 0.001f ||
            StormNoiseFilterVisible ||
            BloodMoonOverlayAlpha > 0.001f || BlackoutOverlayAlpha > 0.001f ||
            _skySlimes.Count > 0 || _partyBalloons.Count > 0 ||
            Manager.LightningFlash > 0.001f || Manager.ActiveStormLightningCount > 0 ||
            Manager.ActiveStormLightningWindupParticleCount > 0 ||
            _particles.Count > 0;
        if (hasVisuals || _hadVisuals)
            QueueRedraw();
        _hadVisuals = hasVisuals;
    }

    private static float AuroraRemap(float value, float fromMin, float fromMax,
        float toMin, float toMax)
    {
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    private static byte AuroraRoundedByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(value, MidpointRounding.ToEven), 0, 255);

    private static double AuroraHue2Rgb(double c, double t1, double t2)
    {
        if (c < 0.0) c += 1.0;
        if (c > 1.0) c -= 1.0;
        if (6.0 * c < 1.0) return t1 + (t2 - t1) * 6.0 * c;
        if (2.0 * c < 1.0) return t2;
        if (3.0 * c < 2.0) return t1 + (t2 - t1) * (2.0 / 3.0 - c) * 6.0;
        return t1;
    }

    /// <summary>Exact Terraria Main.hslToRgb byte-rounded conversion.</summary>
    private static Color AuroraHslToRgb(float hue, float saturation, float luminosity)
    {
        if (saturation == 0f)
        {
            byte grey = AuroraRoundedByte(Math.Round((double)luminosity * 255.0,
                MidpointRounding.ToEven));
            return new Color(grey / 255f, grey / 255f, grey / 255f, 1f);
        }
        double num = hue;
        double num2 = luminosity < 0.5f
            ? luminosity * (1.0 + saturation)
            : luminosity + saturation - luminosity * saturation;
        double t = 2.0 * luminosity - num2;
        double c = AuroraHue2Rgb(num + 1.0 / 3.0, t, num2);
        double c2 = AuroraHue2Rgb(num, t, num2);
        double c3 = AuroraHue2Rgb(num - 1.0 / 3.0, t, num2);
        byte r = AuroraRoundedByte(Math.Round(c * 255.0, MidpointRounding.ToEven));
        byte g = AuroraRoundedByte(Math.Round(c2 * 255.0, MidpointRounding.ToEven));
        byte b = AuroraRoundedByte(Math.Round(c3 * 255.0, MidpointRounding.ToEven));
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    /// <summary>XNA Color * float channel scale (clamped byte channels).</summary>
    private static Color AuroraScaleColor(Color c, float scale)
    {
        byte r = (byte)Math.Clamp((int)(c.R * 255f * scale), 0, 255);
        byte g = (byte)Math.Clamp((int)(c.G * 255f * scale), 0, 255);
        byte b = (byte)Math.Clamp((int)(c.B * 255f * scale), 0, 255);
        byte a = (byte)Math.Clamp((int)(c.A * 255f * scale), 0, 255);
        return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
    }

    /// <summary>Port of AuroraSky.DrawAuroraSky vertex/ribbon geometry and colors for
    /// one ribbon layer; each ribbon has its own ShaderMaterial carrying vanilla
    /// UseShaderSpecificData (one shader Apply per ribbon in vanilla).</summary>
    private void DrawAuroraSky(int ribbonIndex, Vector2 viewport)
    {
        var cycle = Manager?.MainScene?.DayCycleNode;
        if (cycle == null || !cycle.IsNight || _auroraOpacity <= 0f) return;
        float minutes = (float)cycle.Minutes;
        float skyOpacity = ComputeAuroraDrawOpacity(minutes, _auroraOpacity);
        if (skyOpacity <= 0.01f) return;
        int moonPhase = NormalizeMoonPhase(cycle.MoonPhase);
        int ribbonCount = AuroraRibbonCountForMoonPhase(moonPhase);
        if (ribbonCount == 0) return;
        if (ribbonIndex < 0 || ribbonIndex >= ribbonCount) return;
        var layer = _auroraLayers[ribbonIndex];
        if (layer == null) return;

        bool flag = moonPhase == 0; // Full
        bool flag2 = moonPhase is 2 or 4 or 7; // HalfAtLeft / Empty / ThreeQuartersAtRight
        bool flag3 = moonPhase is 2 or 7; // flag4 shares these phases
        bool flag4 = flag3;
        bool flag5 = moonPhase is 1 or 5; // ThreeQuartersAtLeft / QuarterAtRight
        float num3 = 1f;
        float num4 = flag4 ? 0.5f : 1f;
        float saturation = AuroraSaturationForMoonPhase(moonPhase);

        float num5 = _auroraGlobalSeconds / 60f;
        Vector2 vector = new(1920f, 1080f);
        Vector2 moon = ComputeAuroraMoonNormalizedPosition(viewport);
        _lastAuroraMoonNormalizedPosition = moon;
        float screenScale = viewport.X / vector.X;
        if (screenScale <= 0f) return;

        int auroraPolygonCount = 0;
        Vector2 prevV = default, prevV2 = default;
        Vector2 prevUv = default, prevUv2 = default;
        Color prevColor = default, prevColor2 = default;
        bool hasPrev = false;

        int i = ribbonIndex;
        {
            int num6 = 140;
            float num7 = 2.5f;
            float num8 = 0f;
            float luminosity = 1f;
            // Specific data was uploaded to this ribbon's material in UpdateAuroraViewport.
            if (flag4) luminosity = 1f;
            if (flag2)
            {
                num7 = 1f;
                num8 += 0.33f;
            }
            _ = num7;

            hasPrev = false;
            for (int num9 = num6; num9 >= 0; num9--)
            {
                float num10 = num9 / (float)num6;
                float num11 = num10;
                if (flag5 && i == 1)
                    num10 = AuroraRemap(num10, 0f, 1f, 50f / num6, 90f / num6);
                float amount = num10;
                if (!flag) amount = 1f - num10;
                float num12 = Mathf.Lerp(0.4f, 0.1f, num10);
                float num13 = 0.4f + num5;
                float num14 = 3f;
                float num15 = 0.5f + (float)Math.Cos((double)num10 * Math.PI * num14 +
                    num13) * 0.4f * Mathf.Lerp(1f, 0.3f, amount);
                float num16 = AuroraRemap(Mathf.Abs((float)Math.Sin((double)num10 *
                    Math.PI * num14 + num13)), 0f, 0.98f, 0f, 1f);
                float num17 = Mathf.Lerp(0.2f, 0.05f, amount) * num3;
                float num18 = 0.5f - 0.5f * (float)Math.Cos(num10 * (Mathf.Pi * 2f));
                float num19 = num5;

                if (flag5)
                {
                    float num20 = num5 * 0.16f;
                    num12 += (1f - num10) * 0.05f;
                    num17 += 0.05f;
                    if (i == 1)
                    {
                        num12 = 0.5f + (float)Math.Cos(num20 * (Mathf.Pi * 2f) * 0.15f +
                            num10 * 60f) * 0.03f;
                        float num21 = num10 + num20;
                        num15 = 0.5f + (float)Math.Cos(num21 * Math.PI * 2.0) * 1.4f *
                            Mathf.Lerp(1f, 0.3f, num10);
                        num15 += (float)Math.Sin(num20 * (Mathf.Pi * 2f)) *
                            Mathf.Lerp(0.4f, 0.13f, num10);
                        num12 -= (float)Math.Cos(num20 * (Mathf.Pi * 2f) * 3f +
                            num10 * 5f) * 0.06f;
                        num17 += 0.15f;
                        num15 = num11 * 1.1f;
                        num16 = 1f - (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                            Mathf.Pi / 2f) * 0.35f - 0.35f;
                        num12 = (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                            Mathf.Pi / 2f) * 0.0125f + 0.55f;
                        num17 = 0.16f * num3 + 0.05f + (float)Math.Sin(
                            num11 * (Mathf.Pi * 2f) * 2f) * 0.025f;
                        num17 += 0.2f;
                    }
                    if (i == 0)
                    {
                        float num22 = AuroraRemap(num10, 0f, 0.3f, 0f, 1f);
                        num18 *= num22 * num22 * num22;
                        num17 -= 0.1f;
                        num17 += 0.8f * num10 * num10;
                    }
                }

                if (flag && i == 0)
                {
                    float num23 = num5 * 0.16f;
                    num12 = 0.5f + (float)Math.Cos(num23 * (Mathf.Pi * 2f) * 0.15f +
                        num10 * 60f) * 0.03f;
                    float num24 = num10 + num23;
                    num15 = 0.5f + (float)Math.Cos(num24 * Math.PI * 2.0) * 1.4f *
                        Mathf.Lerp(1f, 0.3f, num10);
                    num15 += (float)Math.Sin(num23 * (Mathf.Pi * 2f)) *
                        Mathf.Lerp(0.4f, 0.13f, num10);
                    num17 += ((float)Math.Sin(num23 * (Mathf.Pi * 2f)) + 1.0f) *
                        Mathf.Lerp(0.24f, 0.15f, num10) * num3;
                    num12 -= (float)Math.Cos(num23 * (Mathf.Pi * 2f) * 3f +
                        num10 * 5f) * 0.06f;
                    num15 = num11 * 1.1f;
                    num12 = (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                        Mathf.Pi / 2f + num5 * 2f + Mathf.Pi) * 0.025f + 0.55f;
                    num17 = 0.16f * num3 + 0.05f + (float)Math.Sin(
                        num11 * (Mathf.Pi * 2f) * 2f + num5 * 2f) * 0.02f;
                    num16 = 1f - (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                        Mathf.Pi / 2f) * 0.35f - 0.35f;
                }

                if (flag2)
                {
                    float num25 = num5 * 0.16f;
                    if (i == 0)
                    {
                        num12 = 0.5f + (float)Math.Cos(num25 * (Mathf.Pi * 2f) * 0.15f +
                            num10 * 60f) * 0.03f;
                        float num26 = num10 + num25;
                        num15 = 0.5f + (float)Math.Cos(num26 * Math.PI * 2.0) * 1.4f *
                            Mathf.Lerp(1f, 0.3f, num10);
                        num15 += (float)Math.Sin(num25 * (Mathf.Pi * 2f)) *
                            Mathf.Lerp(0.4f, 0.13f, num10);
                        num12 -= (float)Math.Cos(num25 * (Mathf.Pi * 2f) * 3f +
                            num10 * 5f) * 0.06f;
                        num17 += 0.15f;
                        num15 = num11 * 1.1f;
                        num16 = 1f - (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                            Mathf.Pi / 2f) * 0.35f - 0.35f;
                        num12 = (float)Math.Sin(num11 * (Mathf.Pi * 2f) * 2f +
                            Mathf.Pi / 2f) * 0.025f + 0.55f;
                        num17 = 0.16f * num3 + 0.05f + (float)Math.Sin(
                            num11 * (Mathf.Pi * 2f) * 2f) * 0.05f;
                    }
                    else
                    {
                        // Vanilla RibbonCount is 3 for flag2 phases, so i is 1 or 2 here.
                        num12 = Mathf.Lerp(0.3f, 0.3f, num10);
                        float value = (float)Math.Cos(num5 * (Mathf.Pi * 2f));
                        if (i == 1) num17 += 0.5f * num10;
                        num12 -= (float)Math.Cos(num10 * (Mathf.Pi * 2f) +
                            num5 * 2f) * 0.07f;
                        num16 = AuroraRemap(Mathf.Abs(value), 0f, 0.98f, 0f, 1f);
                        num16 = 1f;
                        num15 = num10;
                        num19 += 0.35f;
                        if (!flag3) num19 -= 0.35f;
                        num18 *= 0.55f;
                        if (i == 2)
                        {
                            num12 -= (float)Math.Cos(num5 * (Mathf.Pi * 2f) * 0.35f +
                                num10 * 13.73f) * 0.04f * (1f - num10) + 0.04f;
                            num12 -= 0.03f;
                        }
                    }
                }

                if (flag3)
                {
                    num19 = num5 + i * 0.05f;
                    num7 = 0.5f;
                    num8 = 0.02f;
                }
                if (flag2 && !flag3)
                {
                    luminosity = 1f;
                    num8 = 0.45f;
                }
                if (flag && i != 0)
                {
                    num18 = Math.Max(num18 * 2f, num10);
                    if (num18 > 1f) num18 = 1f;
                    num15 = Mathf.Lerp(num15, moon.X, num10);
                    num12 += 0.05f;
                    num12 = Mathf.Lerp(num12, moon.Y + 0.025f, num10);
                    num18 *= 0.5f;
                }

                Vector2 v = vector * new Vector2(num15, num12);
                Vector2 v2 = vector * new Vector2(num15, num12 - num17);
                if (!flag)
                {
                    float num27 = _auroraGlobalSeconds * 0.1f;
                    float a1 = (num27 + 0.3f) * (Mathf.Pi * 2f);
                    float a2 = (num27 * 0.8f + 0.67f) * (Mathf.Pi * 2f);
                    v += new Vector2((float)Math.Cos(a1), (float)Math.Sin(a1)) * 2f;
                    v2 += new Vector2((float)Math.Cos(a2), (float)Math.Sin(a2)) * 2f;
                    v2.Y += (float)Math.Sin((num27 + num10) * (Mathf.Pi * 2f) * 3f) *
                        15f - 15f;
                    v.Y += (float)Math.Sin((num27 + num10) * (Mathf.Pi * 2f) * 0.5f) * 1f;
                    v2.Y += (float)Math.Sin((num27 + num10) * (Mathf.Pi * 2f) * 0.5f) * 1f;
                    v.X += (float)Math.Sin((num27 + num10) * (Mathf.Pi * 2f) * 1f) * 3f;
                    v2.X += (float)Math.Sin((num27 + num10) * (Mathf.Pi * 2f) * 0.75f) * 3f;
                }

                float hue = (float)((double)num19 +
                    Math.Cos(num10 * (Mathf.Pi * 2f)) * 0.1) % 1f;
                Color color = AuroraHslToRgb(hue, saturation, 0.5f);
                float hue2 = (float)((double)num19 +
                    Math.Cos(num10 * (Mathf.Pi * 2f)) * 0.1 + (double)num8) % 1f;
                Color color2 = AuroraHslToRgb(hue2, saturation, luminosity);
                if (i == 0 && num9 == 19)
                    _lastAuroraSkyColor = color;

                float num28 = num16 * skyOpacity * num18 * num4;
                if (flag)
                {
                    float fromValue2 = (vector * new Vector2(num15,
                        num12 - num17 * 0.25f)).DistanceTo(vector * moon);
                    num28 *= AuroraRemap(fromValue2, 29f, 60f, 0f, 1f);
                    float num29 = 505f;
                    float num30 = 1f - num10;
                    num30 *= num30 * num30;
                    if (i == 1)
                    {
                        v.X -= num29 * num30;
                        v2.X -= num29 * num30;
                        num28 -= num10 * num10 * 0.36f;
                    }
                    if (i == 2)
                    {
                        v.X += num29 * num30;
                        v2.X += num29 * num30;
                        num28 -= num10 * num10 * 0.36f;
                    }
                }

                Vector2 screenV = v * screenScale;
                Vector2 screenV2 = v2 * screenScale;
                // VertexStrip.AddVertexPair texcoords: v gets (progress, width), v2
                // gets (progress, 0); normalized y 1/0 preserves thickness for the
                // Aurora shape texture.
                Vector2 uvV = new(num10, 1f);
                Vector2 uvV2 = new(num10, 0f);
                Color vertexColor = AuroraScaleColor(color, num28);
                Color vertexColor2 = AuroraScaleColor(color2, num28);
                if (hasPrev)
                {
                    layer.DrawPolygon(
                        new Vector2[] { prevV, prevV2, screenV2, screenV },
                        new Color[] { prevColor, prevColor2, vertexColor2, vertexColor },
                        new Vector2[] { prevUv, prevUv2, uvV2, uvV },
                        null);
                    auroraPolygonCount++;
                }
                prevV = screenV;
                prevV2 = screenV2;
                prevUv = uvV;
                prevUv2 = uvV2;
                prevColor = vertexColor;
                prevColor2 = vertexColor2;
                hasPrev = true;
            }
        }
        _auroraLayerPolygonCounts[ribbonIndex] = auroraPolygonCount;
    }

    private void DrawStormLightningStrikes()
    {
        var manager = Manager;
        if (manager == null || manager.ActiveStormLightningCount == 0) return;
        var camera = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (camera == null) return;
        foreach (var strike in manager.ActiveStormLightningStrikes)
        {
            var path = strike.WorldPath;
            if (path.Length < 2) continue;
            // Vanilla StormLightningParticle is a brief bright bolt; gameplay projectile
            // remains alive 240 ticks (AI_203), while our screen bolt fades over its first ~84 ticks.
            float alpha = Mathf.Clamp(
                1f - strike.AgeTicks / Mathf.Max(1f, strike.LifetimeTicks * 0.35f), 0f, 1f);
            if (alpha <= 0.001f) continue;
            var screen = new List<Vector2>(path.Length);
            bool valid = true;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 world = path[i];
                if (camera.IsPositionBehind(world))
                {
                    valid = false;
                    break;
                }
                screen.Add(camera.UnprojectPosition(world));
            }
            if (!valid || screen.Count < 2) continue;
            var points = screen.ToArray();
            // Vanilla Projectile.GetLightningColor(1091): (80,220,220), or green
            // (80,220,80) when both moreLightning and noLightning seeds are active.
            Color lightning = strike.LightningColor;
            DrawPolyline(points, new Color(lightning.R * 0.5f, lightning.G * 0.62f, lightning.B * 0.72f, alpha * 0.42f), 10f, true);
            DrawPolyline(points, new Color(Mathf.Lerp(lightning.R, 1f, 0.55f), Mathf.Lerp(lightning.G, 1f, 0.35f), Mathf.Lerp(lightning.B, 1f, 0.35f), alpha * 0.95f), 4f, true);
        }
    }

    private void DrawStormLightningWindupParticles()
    {
        var manager = Manager;
        if (manager == null || manager.ActiveStormLightningWindupParticleCount == 0) return;
        var camera = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (camera == null) return;
        var texture = LocalAssets.Image("Projectile_916");
        if (texture == null) return;
        float frameHeight = texture.GetHeight() / 6f;
        Rect2 frameRect = new(0f, 0f, texture.GetWidth(), frameHeight);
        const float pixelWorldSize = 0.03125f;
        Vector3 cameraRight = camera.GlobalTransform.Basis.X;
        Vector3 cameraUp = camera.GlobalTransform.Basis.Y;
        foreach (var particle in manager.ActiveStormLightningWindupParticles)
        {
            if (camera.IsPositionBehind(particle.WorldPosition)) continue;
            Vector2 screen = camera.UnprojectPosition(particle.WorldPosition);
            float t = particle.NormalizedAge;
            float alpha = Mathf.Clamp(t, 0f, 1f) * Mathf.Clamp((1f - t) / 0.1f, 0f, 1f);
            if (alpha <= 0.0001f) continue;
            float angle = 0f;
            if (particle.WorldVelocityPerSecond.LengthSquared() > 0.0001f)
            {
                Vector3 ahead = particle.WorldPosition + particle.WorldVelocityPerSecond * 0.02f;
                if (!camera.IsPositionBehind(ahead))
                    angle = (camera.UnprojectPosition(ahead) - screen).Angle();
            }
            // World-anchored vanilla sprite size: 22px * (1.5, 0.75) at 16 px = 1 voxel.
            Vector3 edgeX = particle.WorldPosition +
                cameraRight * (frameRect.Size.X * 1.5f * pixelWorldSize * particle.Scale);
            Vector3 edgeY = particle.WorldPosition +
                cameraUp * (frameRect.Size.Y * 0.75f * pixelWorldSize * particle.Scale);
            if (camera.IsPositionBehind(edgeX) || camera.IsPositionBehind(edgeY)) continue;
            Vector2 size = new(
                (camera.UnprojectPosition(edgeX) - screen).Length(),
                (camera.UnprojectPosition(edgeY) - screen).Length());
            Color color = particle.Tint;
            color.A = alpha;
            var region = new Rect2(0f, particle.Frame * frameHeight, texture.GetWidth(), frameHeight);
            DrawSetTransform(screen, angle, Vector2.One);
            DrawTextureRectRegion(texture, new Rect2(-size * 0.5f, size), region, color);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    private void UpdateStormNoiseFilter(float dt, bool blizzard, bool sandstorm)
    {
        if (_stormNoiseRect == null || _stormNoiseMaterial == null) return;
        Color skies = Manager?.MainScene?.DayCycleNode?.ColorOfTheSkies ?? Colors.White;
        float outside = Mathf.Clamp(Manager?.OutsideWeatherEffectIntensity ?? 1f, 0f, 1f);
        if (blizzard || BlizzardSkyOpacity > 0.001f)
        {
            // SceneState.Update blizzard filter/overlay with Deerclops smoothed effect:
            // MoveTowards(effect, flag9 ? 1 : 0, 0.0033333334) per tick;
            // num11 = min(1, cloudAlpha*2) * outside;
            // num12 = outside * 0.4*min(1,cloudAlpha*2)*0.9 + 0.1;
            // both lerped 50% toward *0.5 by the smoothed effect.
            bool deerclops = Manager?.IsDeerclopsNearScreen() ?? false;
            _deerclopsBlizzardSmoothedEffect = Mathf.MoveToward(
                _deerclopsBlizzardSmoothedEffect, deerclops ? 1f : 0f,
                0.0033333334f * Mathf.Max(0f, dt * 60f));
            float strength = Mathf.Clamp(Manager?.CloudAlpha ?? 0f, 0f, 1f) * 2f;
            strength = Mathf.Clamp(strength, 0f, 1f);
            float filterAmount = strength * outside;
            float intensity = outside * 0.4f * strength * 0.9f + 0.1f;
            filterAmount = Mathf.Lerp(filterAmount, filterAmount * 0.5f,
                _deerclopsBlizzardSmoothedEffect);
            intensity = Mathf.Lerp(intensity, intensity * 0.5f,
                _deerclopsBlizzardSmoothedEffect);
            float filterOpacity = BlizzardSkyOpacity * filterAmount;
            float overlayOpacity = BlizzardSkyOpacity * (1f - filterAmount);
            // BlizzardShaderData.Update wind smoothing and panned noise target.
            float wind = Manager?.WindSpeedCurrent ?? 0f;
            if (wind >= 0f && wind <= 0.1f) wind = 0.1f;
            else if (wind <= 0f && wind >= -0.1f) wind = -0.1f;
            float frameWeight = 1f - Mathf.Pow(0.95f, Mathf.Max(0f, dt) * 60f);
            _blizzardNoiseWindSpeed = Mathf.Lerp(_blizzardNoiseWindSpeed, wind, frameWeight);
            Vector2 direction = ComputeBlizzardNoiseDirection(_blizzardNoiseWindSpeed);
            _blizzardNoisePosition += direction * dt;
            _blizzardNoisePosition = new Vector2(
                Mathf.PosMod(_blizzardNoisePosition.X, 10f),
                Mathf.PosMod(_blizzardNoisePosition.Y, 10f));
            ApplyStormNoiseFilter(
                new Color(1f, 1f, 1f), new Color(0.7f, 0.7f, 1f),
                new Vector2(3f, 0.75f), _blizzardNoisePosition, intensity, filterOpacity,
                overlayOpacity, skies, direction, blizzard: true);
        }
        else if (sandstorm || SandstormSkyOpacity > 0.001f)
        {
            // SceneState.Update sandstorm filter/overlay:
            // filter opacity = min(1, severity*1.5) * outside * effectOpacity;
            // overlay opacity = min(1, severity*1.5) * (1 - outside) * effectOpacity;
            // filter intensity = outside * 0.4 * min(1, severity).
            float severity = Mathf.Clamp(Manager?.SandstormSeverity ?? 0f, 0f, 1f);
            float strength = Mathf.Min(1f, severity * 1.5f);
            float filterOpacity = SandstormSkyOpacity * strength * outside;
            float overlayOpacity = SandstormSkyOpacity * strength * (1f - outside);
            float intensity = outside * 0.4f * Mathf.Min(1f, severity);
            // SandstormShaderData.Update panned noise target.
            Vector2 direction = ComputeSandstormNoiseDirection(Manager?.WindSpeedCurrent ?? 0f);
            _sandstormNoisePosition += direction * dt;
            _sandstormNoisePosition = new Vector2(
                Mathf.PosMod(_sandstormNoisePosition.X, 10f),
                Mathf.PosMod(_sandstormNoisePosition.Y, 10f));
            ApplyStormNoiseFilter(
                new Color(1.1f, 1f, 0.5f), new Color(0.7f, 0.5f, 0.3f),
                Vector2.One, _sandstormNoisePosition, intensity, filterOpacity,
                overlayOpacity, skies, direction, blizzard: false);
        }
        else
        {
            StormNoiseFilterOpacity = 0f;
            StormNoiseOverlayOpacity = 0f;
            StormNoiseFilterIntensity = 0f;
            if (_stormNoiseRect != null) _stormNoiseRect.Visible = false;
            Manager?.MainScene?.DayCycleNode?.SkyBackdrop?.SetStormBackgroundOverlay(
                0f, 0f, Colors.White, Colors.White,
                new Vector2(256f, 256f), new Vector2(1920f, 1200f),
                Vector2.Zero, Vector2.Zero, Vector2.Zero, false, Colors.White);
        }
    }

    /// <summary>Vanilla SandstormShaderData.Update direction vector.</summary>
    public static Vector2 ComputeSandstormNoiseDirection(float windSpeedCurrent)
    {
        Vector2 vector = new Vector2(-windSpeedCurrent, -1f) * new Vector2(20f, 0.1f);
        if (vector.LengthSquared() > 0.000001f) vector = vector.Normalized();
        return vector * new Vector2(2f, 0.2f);
    }

    /// <summary>Vanilla BlizzardShaderData.Update direction vector from smoothed windSpeed.</summary>
    public static Vector2 ComputeBlizzardNoiseDirection(float smoothedWindSpeed)
    {
        Vector2 vector = new Vector2(-smoothedWindSpeed, -1f) * new Vector2(10f, 2f);
        if (vector.LengthSquared() > 0.000001f) vector = vector.Normalized();
        return vector * new Vector2(0.8f, 0.6f);
    }

    /// <summary>
    /// Map the active 3D camera into the side-view screenPosition pixel space vanilla
    /// ScreenShaderData derives from Main.screenPosition (16 px per tile, Y downward).
    /// </summary>
    private Vector2 ResolveStormNoiseRawScreenPosition(Vector2 viewport) =>
        ResolveVanillaScreenPosition(viewport);

    public Vector2 ResolveVanillaScreenPosition(Vector2 viewport)
    {
        var main = Manager?.MainScene;
        var cam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (main != null && main.Terrain != null && cam != null && GodotObject.IsInstanceValid(cam))
        {
            Vector3 local = main.Terrain.ToLocal(cam.GlobalPosition);
            return new Vector2(
                local.X * 16f - viewport.X * 0.5f,
                -local.Y * 16f - viewport.Y * 0.5f);
        }
        return new Vector2(-viewport.X * 0.5f, -viewport.Y * 0.5f);
    }

    private void ApplyStormNoiseFilter(
        Color primary, Color secondary, Vector2 imageScale, Vector2 position,
        float intensity, float opacity, float overlayOpacity, Color skies,
        Vector2 direction, bool blizzard)
    {
        StormNoiseFilterOpacity = Mathf.Clamp(opacity, 0f, 1f);
        StormNoiseOverlayOpacity = Mathf.Clamp(overlayOpacity, 0f, 1f);
        StormNoiseFilterIntensity = intensity;
        StormNoiseFilterPosition = position;
        StormNoiseFilterDirection = direction;
        StormNoiseFilterImageSize = new Vector2(
            Mathf.Max(1f, _stormNoiseTextureWidth * imageScale.X),
            Mathf.Max(1f, _stormNoiseTextureHeight * imageScale.Y));
        Vector2 offscreen = new(VanillaOffScreenRange, VanillaOffScreenRange);
        StormNoiseFilterTargetPosition = position - offscreen;
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f) viewport = new Vector2(1920f, 1200f);
        StormNoiseFilterScreenPosition = ResolveStormNoiseRawScreenPosition(viewport) - offscreen;
        StormNoiseFilterSwirlFrequency = blizzard ? BlizzardSwirlFrequency : SandstormSwirlFrequency;
        StormNoiseFilterDirectionScale = blizzard ? BlizzardDirectionScale : SandstormDirectionScale;
        StormNoiseFilterColorBoost = blizzard ? BlizzardForegroundColorBoost : SandstormForegroundColorBoost;
        StormNoiseFilterFeather = blizzard ? BlizzardForegroundFeather : SandstormForegroundFeather;
        StormNoiseFilterVignetteOffset = blizzard ? BlizzardVignetteRadiusOffset : SandstormVignetteRadiusOffset;
        // SimpleOverlay Landscape branch: actually rendered on the sky backdrop behind terrain.
        Manager?.MainScene?.DayCycleNode?.SkyBackdrop?.SetStormBackgroundOverlay(
            StormNoiseOverlayOpacity, intensity, primary, secondary,
            StormNoiseFilterImageSize, viewport, StormNoiseFilterScreenPosition,
            StormNoiseFilterTargetPosition, direction, blizzard, skies);
        if (_stormNoiseRect == null || _stormNoiseMaterial == null) return;
        _stormNoiseRect.Position = Vector2.Zero;
        _stormNoiseRect.Size = viewport;
        _stormNoiseRect.Visible = StormNoiseFilterOpacity > 0.001f;
        _stormNoiseMaterial.SetShaderParameter("primary_color",
            new Vector3(primary.R, primary.G, primary.B));
        _stormNoiseMaterial.SetShaderParameter("secondary_color",
            new Vector3(secondary.R, secondary.G, secondary.B));
        _stormNoiseMaterial.SetShaderParameter("image_size", StormNoiseFilterImageSize);
        _stormNoiseMaterial.SetShaderParameter("screen_resolution", viewport);
        _stormNoiseMaterial.SetShaderParameter("screen_position", StormNoiseFilterScreenPosition);
        _stormNoiseMaterial.SetShaderParameter("target_position", StormNoiseFilterTargetPosition);
        _stormNoiseMaterial.SetShaderParameter("direction_x", direction.X);
        _stormNoiseMaterial.SetShaderParameter("intensity", intensity);
        _stormNoiseMaterial.SetShaderParameter("opacity", StormNoiseFilterOpacity);
        _stormNoiseMaterial.SetShaderParameter("sky_tint", new Vector3(skies.R, skies.G, skies.B));
        _stormNoiseMaterial.SetShaderParameter("swirl_frequency", StormNoiseFilterSwirlFrequency);
        _stormNoiseMaterial.SetShaderParameter("direction_scale", StormNoiseFilterDirectionScale);
        _stormNoiseMaterial.SetShaderParameter("color_boost", StormNoiseFilterColorBoost);
        _stormNoiseMaterial.SetShaderParameter("feather", StormNoiseFilterFeather);
        _stormNoiseMaterial.SetShaderParameter("vignette_radius_offset", StormNoiseFilterVignetteOffset);
    }

    /// <summary>
    /// Vanilla Sandstorm.EmitDust WeightedRandom palette: weights are the nearby tile
    /// counts of normal / corrupt / crimson / hallow sand groups. If all are zero the
    /// first (normal sand) entry is returned, matching WeightedRandom's default path.
    /// </summary>
    public int PickSandstormPaletteIndex(int roll = -1)
    {
        int w0 = Manager?.PlayerSandstormYellowTileCount ?? 0;
        int w1 = Manager?.PlayerSandstormPurpleTileCount ?? 0;
        int w2 = Manager?.PlayerSandstormCrimsonTileCount ?? 0;
        int w3 = Manager?.PlayerSandstormHallowTileCount ?? 0;
        int total = w0 + w1 + w2 + w3;
        if (total <= 0) return 0;
        int pick = roll < 0 ? GD.RandRange(0, total - 1) : Math.Clamp(roll, 0, total - 1);
        if (pick < w0) return 0;
        if (pick < w0 + w1) return 1;
        if (pick < w0 + w1 + w2) return 2;
        return 3;
    }

    /// <summary>Uniform integer Next(maxValue) matching Terraria UnifiedRandom.Next(0) == 0.</summary>
    private static int RandomSandNext(int maxExclusive)
    {
        if (maxExclusive <= 0) return 0;
        return GD.RandRange(0, maxExclusive - 1);
    }

    private static Vector2 RollSandSpawnPosition(Vector2 viewport, float windSign)
    {
        float x = (float)GD.RandRange(0.0, viewport.X + 1000f) - 500f;
        float y = (float)GD.RandRange(-50.0, 0.0);
        if (GD.RandRange(0, 2) == 0 && windSign > 0f)
            x = (float)GD.RandRange(0.0, 500.0) - 500f;
        else if (GD.RandRange(0, 2) == 0 && windSign < 0f)
            x = (float)GD.RandRange(0.0, 500.0) + viewport.X;
        if (x < 0f || x > viewport.X)
            y += (float)GD.RandRange(0.0, viewport.Y * 0.9f);
        return new Vector2(x, y);
    }

    private void SpawnSandParticleAt(Vector2 position, float windSign, float windAbs,
        int desertCount, float value, float severity, out Vector2 velocityPx)
    {
        // Vanilla Sandstorm.EmitDust Dust 268 spawn geometry, velocity and weighted palette.
        float num3 = windSign * Mathf.Lerp(0.9f, 1f, Mathf.Clamp(windAbs, 0f, 1f));
        float num12 = Mathf.Lerp(0.2f, 0.35f, severity);
        float num13 = Mathf.Lerp(0.5f, 0.7f, severity);
        // Dust.NewDust(position, 10, 10, 268): +rand.Next(6)+4 px position jitter and
        // base scale 1 + rand(-20,21)*0.01 before snowing/sandstorm scaling.
        float baseScale = 1f + GD.RandRange(-20, 20) * 0.01f;
        float velocityY = (2f + (float)GD.RandRange(0.0, 0.2f)) * baseScale * 0.35f;
        float velocityX = (num3 * 5f + (float)GD.RandRange(0.0, 1.0) +
            num3 * num13 * 20f) * (1f + num12 * 0.5f) * (1f + num12) * value;
        velocityY *= (1f + num12 * 0.5f) * (1f + num12) * value;
        velocityPx = new Vector2(velocityX, velocityY);
        Vector2 dustPos = position + new Vector2(
            GD.RandRange(0, 5) + 4, GD.RandRange(0, 5) + 4);
        int paletteIndex = PickSandstormPaletteIndex();
        Color baseColor = SandstormPalette[paletteIndex];
        _particles.Add(new WeatherParticle
        {
            DustId = 268,
            Sub = GD.RandRange(0, 2),
            Kind = 0,
            Position = dustPos,
            Velocity = velocityPx * 60f,
            Scale = 0.9f,
            Alpha = 1f,
            FadeIn = num13 * 0.2f,
            Tint = new Color(baseColor.R, baseColor.G, baseColor.B, baseColor.A),
        });
    }

    private static bool IsInWorldWithMargin(Vector3I cell, int margin) =>
        cell.X >= WorldPlan.MinWorldX + margin && cell.X <= WorldPlan.MaxWorldX - margin &&
        cell.Y >= WorldPlan.MinWorldY + margin && cell.Y <= WorldPlan.SkyCeilingY - margin &&
        cell.Z >= WorldPlan.MinWorldZ + margin && cell.Z <= WorldPlan.MaxWorldZ - margin;

    private bool IsSandstormSpawnBlockedAtScreen(Vector2 screenPoint)
    {
        int overrideValue = Manager?.SandstormTileBlockingOverrideForTest ?? -1;
        if (overrideValue == 1) return true;
        if (overrideValue == 0) return false;
        if (!TryProjectSnowScreenPoint(screenPoint, out Vector3I cell))
            return true;
        if (!IsInWorldWithMargin(cell, 10)) return true;
        return Manager?.HasAnyWallAtCell(cell) == true;
    }

    public bool IsSandstormSpawnBlockedForTest(Vector2 screenPoint) =>
        IsSandstormSpawnBlockedAtScreen(screenPoint);

    private void SpawnWindParticle(Vector2 viewport, float windSign, float windAbs)
    {
        float x = windSign > 0f
            ? (float)GD.RandRange(-50f, viewport.X)
            : (float)GD.RandRange(0f, viewport.X + 50f);
        float y = (float)GD.RandRange(viewport.Y * 0.12f, viewport.Y * 0.96f);
        float speedX = windSign * (140f + 340f * windAbs) * (float)GD.RandRange(0.85, 1.2);
        var color = new Color(0.82f, 0.94f, 0.68f, (float)GD.RandRange(0.45f, 0.82f));
        _particles.Add(new WeatherParticle
        {
            DustId = 76,
            Sub = GD.RandRange(0, 2),
            Kind = 1,
            Position = new Vector2(x, y),
            Velocity = new Vector2(speedX, (float)GD.RandRange(-18f, 34f)),
            Scale = (float)GD.RandRange(1.35, 2.45),
            Alpha = (float)GD.RandRange(0.55, 0.9),
            Tint = color,
        });
    }

    private float SnowPlayerVelocityYDownPixelsPerTick()
    {
        var player = Manager?.MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return 0f;
        float vy = player.Velocity.Y;
        return vy < 0f ? -vy / PlayerMovementRules.PxPerTickToWorldPerSec : 0f;
    }

    /// <summary>
    /// Camera-projected 3D weather plane: screen points are unprojected onto a
    /// camera-facing plane 4 world units (8 voxels) ahead of the active Camera3D,
    /// then converted to actual world X/Y/Z voxel cells via terrain.ToLocal. The
    /// previous screen-aligned 16px virtual grid tied to the player's local Z slice
    /// is removed; snow/sand spawn/wall/solid probes use real 3D cells.
    /// </summary>
    public const float WeatherProjectionDepth = 4f;
    public float WeatherProjectionDepthForTest => WeatherProjectionDepth;

    private bool TryGetWeatherProjection(out Camera3D camera, out Vector2 viewport)
    {
        camera = null!;
        viewport = Size;
        var main = Manager?.MainScene;
        if (main?.Terrain == null || !main.IsInsideTree()) return false;
        camera = main.GetViewport()?.GetCamera3D() ?? null!;
        if (camera == null || !GodotObject.IsInstanceValid(camera)) return false;
        if (viewport.X <= 0f || viewport.Y <= 0f)
        {
            var vp = IsInsideTree() ? GetViewport() : null;
            viewport = vp != null ? vp.GetVisibleRect().Size : new Vector2(1920f, 1080f);
        }
        return viewport.X > 0f && viewport.Y > 0f;
    }

    /// <summary>Shared camera-projected weather plane mapping used by snow/sand checks
    /// and Rain.Update screen-plane 2x2px collision rectangles. Screen coordinates are
    /// relative to <paramref name="screenSize"/> with +Y down; depth is fixed at
    /// WeatherProjectionDepth world units ahead of the camera.</summary>
    public static bool TryProjectWeatherScreenPoint(Camera3D? camera, Vector2 screenSize,
        Vector2 screenPoint, out Vector3 world) =>
        WeatherPlaneMapping.TryProjectScreenPoint(camera, screenSize, screenPoint,
            WeatherProjectionDepth, out world);

    private WeatherPlaneMapping? CreateWeatherPlaneMapping()
    {
        if (!TryGetWeatherProjection(out Camera3D camera, out Vector2 viewport)) return null;
        return WeatherPlaneMapping.TryCreate(camera, Manager?.MainScene?.Terrain,
            viewport, WeatherProjectionDepth);
    }

    private bool TryProjectScreenToWeatherWorld(Vector2 screenPoint, out Vector3 world)
    {
        world = default;
        var mapping = CreateWeatherPlaneMapping();
        return mapping != null && mapping.TryScreenToWorld(screenPoint, out world);
    }

    public Vector3 ProjectSnowScreenPointWorldForTest(Vector2 screenPoint) =>
        TryProjectScreenToWeatherWorld(screenPoint, out Vector3 world) ? world : Vector3.Zero;

    private bool TryProjectSnowScreenPoint(Vector2 screenPoint, out Vector3I cell)
    {
        cell = default;
        var mapping = CreateWeatherPlaneMapping();
        return mapping != null && mapping.TryScreenPointToTileCell(screenPoint, out cell);
    }

    private bool TryProjectSnowRawScreenPoint(Vector2 screenPoint, out Vector3I cell)
    {
        cell = default;
        var mapping = CreateWeatherPlaneMapping();
        return mapping != null && mapping.TryScreenPointToCell(screenPoint, out cell);
    }

    private bool IsSnowSpawnBlockedAtScreen(Vector2 screenPoint, VoxelTool? tool)
    {
        int overrideValue = Manager?.SnowTileBlockingOverrideForTest ?? -1;
        if (overrideValue == 1) return true;
        if (overrideValue == 0) return false;
        if (!TryProjectSnowScreenPoint(screenPoint, out Vector3I cell))
            return true;
        if (!WorldPlan.IsWithinWorldBounds(cell.X, cell.Y, cell.Z)) return true;
        if (tool != null)
        {
            tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
            if (tool.GetVoxel(cell) != 0) return true;
        }
        return Manager?.HasAnyWallAtCell(cell) == true;
    }

    private bool IsSolidCollisionAtScreen(Vector2 screenPoint, VoxelTool? tool,
        int overrideValue)
    {
        if (overrideValue == 0) return false;
        if (overrideValue == 1) return true;
        if (tool == null) return false;
        var mapping = CreateWeatherPlaneMapping();
        if (mapping == null) return false;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        // Vanilla Collision.SolidCollision(position - (5,5), 10, 10) via explicit
        // 16px vanilla tile-index mapping: enumerate overlapped tile indices, map
        // each 16x16 tile footprint back through the camera weather plane and clip
        // it against local voxel cells.
        var cells = new List<Vector3I>(8);
        mapping.CollectIntersectingCellsByTile(
            new Rect2(screenPoint - new Vector2(5f, 5f), new Vector2(10f, 10f)), cells);
        foreach (Vector3I cell in cells)
        {
            if (!WorldPlan.IsWithinWorldBounds(cell.X, cell.Y, cell.Z)) continue;
            if (Blocks.IsSolidModel((int)tool.GetVoxel(cell))) return true;
        }
        return false;
    }

    private bool IsSnowSolidCollisionAtScreen(Vector2 screenPoint, VoxelTool? tool) =>
        IsSolidCollisionAtScreen(screenPoint, tool,
            Manager?.SnowTileBlockingOverrideForTest ?? -1);

    public Vector3I ProjectSnowScreenPointVoxelForTest(Vector2 screenPoint) =>
        TryProjectSnowScreenPoint(screenPoint, out Vector3I cell)
            ? cell : new Vector3I(int.MinValue, int.MinValue, int.MinValue);

    public Vector3I ProjectSnowRawScreenPointVoxelForTest(Vector2 screenPoint) =>
        TryProjectSnowRawScreenPoint(screenPoint, out Vector3I cell)
            ? cell : new Vector3I(int.MinValue, int.MinValue, int.MinValue);

    public Godot.Collections.Array<Vector2I> SnowScreenPointVanillaTileForTest(
        Vector2 screenPoint)
    {
        var result = new Godot.Collections.Array<Vector2I>();
        var mapping = CreateWeatherPlaneMapping();
        if (mapping != null && mapping.TryScreenPointToVanillaTile(screenPoint,
                out Vector2I tile))
            result.Add(tile);
        return result;
    }

    public Godot.Collections.Array<Vector3I> SnowScreenRectCellsForTest(Vector2 center,
        float width = 10f, float height = 10f)
    {
        var result = new Godot.Collections.Array<Vector3I>();
        var mapping = CreateWeatherPlaneMapping();
        if (mapping == null) return result;
        var cells = new List<Vector3I>(8);
        mapping.CollectIntersectingCellsByTile(
            new Rect2(center - new Vector2(width, height) * 0.5f,
                new Vector2(width, height)), cells);
        foreach (Vector3I cell in cells) result.Add(cell);
        return result;
    }

    public Godot.Collections.Array<Vector2I> SnowScreenRectVanillaTilesForTest(
        Vector2 center, float width = 10f, float height = 10f)
    {
        var result = new Godot.Collections.Array<Vector2I>();
        var mapping = CreateWeatherPlaneMapping();
        if (mapping == null) return result;
        var tiles = new List<Vector2I>(6);
        mapping.CollectVanillaTilesForScreenRect(
            new Rect2(center - new Vector2(width, height) * 0.5f,
                new Vector2(width, height)), tiles, clampToSolidCollisionRange: true);
        foreach (Vector2I tile in tiles) result.Add(tile);
        return result;
    }

    public Vector3I VanillaTileCellForTest(Vector2I tile)
    {
        var mapping = CreateWeatherPlaneMapping();
        return mapping != null && mapping.TryVanillaTileToCell(tile, out Vector3I cell)
            ? cell : new Vector3I(int.MinValue, int.MinValue, int.MinValue);
    }

    public Godot.Collections.Array<Vector3I> SnowCellsForVanillaTileForTest(Vector2I tile)
    {
        var result = new Godot.Collections.Array<Vector3I>();
        var mapping = CreateWeatherPlaneMapping();
        if (mapping == null) return result;
        var cells = new List<Vector3I>(4);
        mapping.CollectCellsForVanillaTile(tile, cells);
        foreach (Vector3I cell in cells) result.Add(cell);
        return result;
    }

    public bool IsSnowScreenPointBlockedForTest(Vector2 screenPoint)
    {
        using var tool = Manager?.MainScene?.Terrain?.GetVoxelTool();
        return IsSnowSpawnBlockedAtScreen(screenPoint, tool);
    }

    public bool IsSnowSolidCollisionAtScreenForTest(Vector2 screenPoint)
    {
        using var tool = Manager?.MainScene?.Terrain?.GetVoxelTool();
        return IsSnowSolidCollisionAtScreen(screenPoint, tool);
    }

    public bool SpawnSnowParticleForTest()
    {
        using var tool = Manager?.MainScene?.Terrain?.GetVoxelTool();
        Vector2 vp = Size;
        if (vp.X <= 0f || vp.Y <= 0f)
        {
            var viewport = GetViewport();
            vp = viewport != null
                ? viewport.GetVisibleRect().Size : new Vector2(1920f, 1080f);
        }
        return SpawnSnowParticle(vp, tool);
    }

    private bool SpawnSnowParticle(Vector2 viewport, VoxelTool? snowTool)
    {
        // Vanilla Main.snowing Dust 76 spawn geometry, velocity branches, scale and
        // cloudAlpha multipliers. Screen-space 3D overlay maps scaledPosition to (0,0).
        float cloudAlpha = Mathf.Clamp(Manager?.CloudAlpha ?? 0f, 0f, 1f);
        float wind = Manager?.WindSpeedCurrent ?? 0f;
        bool raining = Manager?.IsRaining == true;
        float x = (float)GD.RandRange(0, (int)viewport.X + 1499) - 750f;
        float y = -(float)GD.RandRange(0, 49);
        // Vanilla: if (player.velocity.Y > 0) num7 -= (int)player.velocity.Y.
        float fallPx = SnowPlayerVelocityYDownPixelsPerTick();
        if (fallPx > 0f) y -= (int)fallPx;
        if (GD.RandRange(0, 4) == 0)
            x = (float)GD.RandRange(0, 499) - 500f;
        else if (GD.RandRange(0, 4) == 0)
            x = (float)GD.RandRange(0, 499) + viewport.X;
        if (SnowSpawnHorizontalOverrideForTest >= 0f)
            x = SnowSpawnHorizontalOverrideForTest;
        if (x < 0f || x > viewport.X)
        {
            int yRange = Math.Max(1, (int)(viewport.Y * 0.8f));
            y += (float)GD.RandRange(0, yRange - 1) + (int)(viewport.Y * 0.1f);
        }
        // Vanilla tile check: only spawn where the tile is inactive and wall == 0.
        if (IsSnowSpawnBlockedAtScreen(new Vector2(x, y), snowTool))
            return false;
        LastSnowSpawnBasePositionForTest = new Vector2(x, y);
        // Vanilla Dust.NewDust(position, 10, 10, 76): position jitter
        // rand.Next(width/height - 4) + 4 = +4..9 px on both axes.
        Vector2 dustPosition = new(
            x + GD.RandRange(4, 9),
            y + GD.RandRange(4, 9));
        LastSnowSpawnPositionForTest = dustPosition;
        // Dust.NewDust base scale 1 + rand(-20,21)*0.01, then snowing + cloudAlpha*0.2.
        float scale = 1f + GD.RandRange(-20, 20) * 0.01f;
        scale += cloudAlpha * 0.2f;
        float velocityY = (3f + GD.RandRange(0, 29) * 0.1f) * scale;
        float velocityX;
        if (!raining)
        {
            // !Main.raining: wind + rand(-10,10)*0.1 + wind*15.
            velocityX = wind + GD.RandRange(-10, 10) * 0.1f + wind * 15f;
        }
        else
        {
            // raining: sqrt(|wind|)*sign(wind)*(cloudAlpha+0.5)*10 + rand(-0.1,0.1);
            // velocity.Y *= 0.5.
            float windSign = wind > 0f ? 1f : (wind < 0f ? -1f : 0f);
            velocityX = Mathf.Sqrt(Mathf.Abs(wind)) * windSign *
                (cloudAlpha + 0.5f) * 10f + (float)GD.RandRange(-0.1f, 0.1f);
            velocityY *= 0.5f;
        }
        velocityY *= 1f + 0.3f * cloudAlpha;
        scale += cloudAlpha * 0.2f;
        if (Manager?.IsDeerclopsNearScreen() == true)
            scale -= 0.5f;
        float velocityScale = 1f + cloudAlpha * 0.5f;
        // px/tick -> px/second for the screen-space overlay integration.
        const float tickToSecond = 60f;
        _particles.Add(new WeatherParticle
        {
            DustId = 76,
            Sub = GD.RandRange(0, 2),
            Kind = 2,
            Position = dustPosition,
            Velocity = new Vector2(
                velocityX * velocityScale * tickToSecond,
                velocityY * velocityScale * tickToSecond),
            Scale = scale,
            Alpha = 1f,
            Tint = new Color(1f, 1f, 1f, 0.9f),
        });
        return true;
    }

    public override void _Draw()
    {
        if (Manager == null) return;
        Vector2 viewport = Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;

        float eclipseLight = EclipseOverlayAlpha > 0.001f
            ? EclipseOverlayAlpha
            : Mathf.Clamp(Manager.EclipseLight, 0f, 1f);
        if (eclipseLight > 0.001f)
        {
            // Main eclipse sky colors: R * (1 - 0.925*light), G * (1 - 0.96*light), B * (1 - light).
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.02f, 0.025f, 0.05f, 0.40f * eclipseLight));
            Color edge = new(0.01f, 0.015f, 0.03f, 0.18f * eclipseLight);
            DrawRect(new Rect2(0f, 0f, viewport.X * 0.10f, viewport.Y), edge);
            DrawRect(new Rect2(viewport.X * 0.90f, 0f, viewport.X * 0.10f, viewport.Y), edge);
            DrawRect(new Rect2(0f, 0f, viewport.X, viewport.Y * 0.08f), edge);
        }
        if (BloodMoonOverlayAlpha > 0.001f)
        {
            float blood = BloodMoonOverlayAlpha;
            // Blood Moon red fog filter + drifting crimson mist bands and vignette edges.
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.45f, 0.02f, 0.05f, 0.09f * blood));
            Color edge = new(0.20f, 0.01f, 0.025f, 0.22f * blood);
            DrawRect(new Rect2(0f, 0f, viewport.X * 0.14f, viewport.Y), edge);
            DrawRect(new Rect2(viewport.X * 0.86f, 0f, viewport.X * 0.14f, viewport.Y), edge);
            DrawRect(new Rect2(0f, 0f, viewport.X, viewport.Y * 0.10f), edge);
            DrawRect(new Rect2(0f, viewport.Y * 0.90f, viewport.X, viewport.Y * 0.10f), edge);
            for (int i = 0; i < 5; i++)
            {
                float y = viewport.Y * (0.48f + 0.105f * i) + Mathf.Sin(_mistPhase + i * 1.3f) * 16f;
                DrawRect(new Rect2(-40f, y, viewport.X + 80f, viewport.Y * 0.09f),
                    new Color(0.62f, 0.03f, 0.07f, 0.035f * blood));
            }
        }
        float severity = Mathf.Clamp(Manager.SandstormSeverity, 0f, 1f);
        Color skies = Manager.MainScene?.DayCycleNode?.ColorOfTheSkies ?? Colors.White;
        // Vanilla BlizzardSky.Draw: ColorOfTheSkies * opacity * 0.7 * min(1, cloudAlpha*2).
        float blizzardSkyStrength = Mathf.Clamp(Manager.CloudAlpha * 2f, 0f, 1f);
        if (BlizzardSkyOpacity > 0.001f && blizzardSkyStrength > 0.001f)
        {
            float t = BlizzardSkyOpacity * 0.7f * blizzardSkyStrength;
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(skies.R, skies.G, skies.B, 1f) * t);
        }
        // Vanilla SandstormSky.Draw: (0.85,0.66,0.33)*0.8*ColorOfTheSkies * opacity * min(1, severity*1.5).
        float sandstormSkyStrength = Mathf.Min(1f, severity * 1.5f);
        if (GameSettings.StormEffects && Manager.SandstormZoneVisible &&
            SandstormSkyOpacity > 0.001f && sandstormSkyStrength > 0.001f)
        {
            float t = SandstormSkyOpacity * sandstormSkyStrength;
            var sandColor = new Color(
                0.85f * 0.8f * skies.R,
                0.66f * 0.8f * skies.G,
                0.33f * 0.8f * skies.B,
                0.8f);
            DrawRect(new Rect2(Vector2.Zero, viewport), sandColor * t);
        }
        if (_dust != null && GameSettings.StormEffects)
        {
            foreach (var p in _particles)
            {
                int column = p.DustId % 100;
                int band = p.DustId / 100;
                var source = new Rect2(column * 10f, (band * 3 + p.Sub) * 10f, 8f, 8f);
                float size = 8f * p.Scale;
                var tint = p.Tint;
                tint.A = p.Tint.A * p.Alpha;
                if (Mathf.Abs(p.Rotation) > 0.0001f)
                {
                    DrawSetTransform(p.Position, p.Rotation, Vector2.One);
                    DrawTextureRectRegion(_dust,
                        new Rect2(Vector2.One * -size * 0.5f, Vector2.One * size),
                        source, tint);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }
                else
                {
                    var destination = new Rect2(p.Position - Vector2.One * size * 0.5f,
                        Vector2.One * size);
                    DrawTextureRectRegion(_dust, destination, source, tint);
                }
            }
        }
        if (Manager.IsPartyActive || _partyBalloons.Count > 0)
        {
            foreach (var balloon in _partyBalloons)
            {
                if (balloon.Variant < 0 || balloon.Variant >= _partyTextures.Length) continue;
                var texture = _partyTextures[balloon.Variant];
                if (texture == null) continue;
                float frameWidth = texture.GetWidth() / 3f;
                float frameHeight = texture.GetHeight() / 3f;
                int frame = ((int)(balloon.FrameTime * 4.3f)) % 3;
                var source = new Rect2(frame * frameWidth, 0f, frameWidth, frameHeight);
                var destination = new Rect2(balloon.Position,
                    new Vector2(frameWidth, frameHeight) * balloon.Scale);
                DrawTextureRectRegion(texture, destination, source, new Color(1f, 1f, 1f, 0.95f));
            }
        }
        if (Manager.IsSlimeRain || _skySlimes.Count > 0)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport), new Color(0.35f, 0.72f, 0.35f, 0.07f));
            foreach (var slime in _skySlimes)
            {
                if (slime.Variant < 0 || slime.Variant >= _slimeTextures.Length) continue;
                var texture = _slimeTextures[slime.Variant];
                if (texture == null) continue;
                float frameWidth = texture.GetWidth();
                float frameHeight = texture.GetHeight() / 4f;
                int frame = ((int)(slime.FrameTime * 10f)) % 4;
                var source = new Rect2(0f, frame * frameHeight, frameWidth, frameHeight);
                var destination = new Rect2(slime.Position,
                    new Vector2(frameWidth, frameHeight) * slime.Scale);
                DrawTextureRectRegion(texture, destination, source, new Color(1f, 1f, 1f, 0.92f));
            }
        }
        float flash = Mathf.Clamp(Manager.LightningFlash, 0f, 1f);
        if (!GameSettings.FlashyEffectsWorld) flash *= 0.22f;
        if (flash > 0.001f)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.9f, 0.94f, 1f, flash * 0.55f));
            if (GameSettings.FlashyEffectsWorld && Manager.LightningBoltVisible && flash > 0.2f)
            {
                var points = new Vector2[9];
                float baseX = viewport.X * (0.25f + ((_boltSeed * 37) % 50) / 100f);
                for (int i = 0; i < points.Length; i++)
                {
                    float t = i / (float)(points.Length - 1);
                    float jitter = i == 0 || i == points.Length - 1
                        ? 0f
                        : (((_boltSeed * (i + 3) * 17) % 90) - 45f);
                    points[i] = new Vector2(
                        baseX + jitter + (float)Math.Sin(i * 1.7f) * 18f,
                        viewport.Y * 0.06f + t * viewport.Y * 0.62f);
                }
                DrawPolyline(points, new Color(0.95f, 0.97f, 1f, flash * 0.95f), 4f, true);
                DrawPolyline(points, new Color(0.55f, 0.75f, 1f, flash * 0.5f), 10f, true);
                _boltSeed = (_boltSeed * 13 + 7) % 997;
            }
        }
        DrawStormLightningStrikes();
        DrawStormLightningWindupParticles();
        if (BlackoutOverlayAlpha > 0.001f && _blackoutVignette != null)
        {
            // Torch God Blackout: darken the view into a soft vignette around the player
            // while keeping nearby torch light readable (vanilla player.blackout).
            DrawTextureRect(_blackoutVignette, new Rect2(Vector2.Zero, viewport), false,
                new Color(1f, 1f, 1f, BlackoutOverlayAlpha));
        }
    }
}
