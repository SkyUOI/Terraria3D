using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Fallen Star nightfall adaptation (Star.NightSetup, WorldGen star fall rate,
/// Projectile 12 landing and Item 75 pickup):
/// - Each dusk rolls Star.starfallBoost: 1/10 -> 3.00..5.00, else 1/3 -> 1.00..1.50.
/// - Each 60Hz night tick has 10 * worldWidthFactor * starfallBoost / 8000 chance
///   (standard 4200-tile world factor 1) to spawn a falling Projectile_12 star.
/// - 3D falling stars use the authentic Projectile_12 gold star sprite with additive
///   glow/trail and warm light, bias toward the player's forward arc for 3D readability,
///   land on the surface with Item_10 sound + blue/gold dust and spawn an animated
///   8-frame Item_75 FallenStarPickup that enters the player's inventory.
/// </summary>
public partial class WorldEventManager
{
    public float StarfallBoost { get; private set; } = 1f;
    public float FallenStarBoostOverrideForTest { get; set; } = -1f;
    public float FallenStarSpawnChancePerTick => 10f * StarfallBoost / 8000f;
    public int FallenStarsSpawned { get; private set; }
    public int FallenStarsLanded { get; private set; }
    public int FallenStarsCollected { get; private set; }
    public int ActiveFallenStars => _fallenStars.Count;

    private sealed class FallenStarState
    {
        public Node3D Node = null!;
        public Vector3 Velocity;
        public float Age;
        public float BaseScale = 1f;
        public float PulseSeed;
    }

    private readonly List<FallenStarState> _fallenStars = new();
    private Node3D _fallenStarLayer = null!;
    private Mesh? _fallenStarMesh;
    private Mesh? _fallenStarGlowMesh;
    private Mesh? _fallenStarTrailMesh;
    private StandardMaterial3D? _fallenStarMaterial;
    private StandardMaterial3D? _fallenStarGlowMaterial;
    private StandardMaterial3D? _fallenStarTrailMaterial;
    private double _fallenStarTickAccumulator;

    private void BuildFallenStars()
    {
        _fallenStarLayer = new Node3D { Name = "FallenStarLayer" };
        AddChild(_fallenStarLayer);
        _fallenStarMesh = new QuadMesh { Size = new Vector2(0.62f, 0.68f) };
        _fallenStarGlowMesh = new QuadMesh { Size = new Vector2(1.5f, 1.65f) };
        _fallenStarTrailMesh = new BoxMesh { Size = new Vector3(0.10f, 1.15f, 0.10f) };
        var texture = LocalAssets.Image("Projectile_12");
        if (texture != null)
        {
            _fallenStarMaterial = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = new Color(1f, 0.95f, 0.8f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
        _fallenStarGlowMaterial = BuildFallenStarGlowMaterial();
        _fallenStarTrailMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.84f, 0.35f, 0.48f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
    }

    private static StandardMaterial3D BuildFallenStarGlowMaterial()
    {
        const int size = 32;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp(1f - Mathf.Sqrt(dx * dx + dy * dy), 0f, 1f);
                image.SetPixel(x, y, new Color(1f, 0.86f, 0.4f, d * d * 0.55f));
            }
        }
        return new StandardMaterial3D
        {
            AlbedoTexture = ImageTexture.CreateFromImage(image),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    /// <summary>Vanilla Star.NightSetup: 1/10 3.00..5.00 boost, else 1/3 1.00..1.50 boost.</summary>
    public void SetupFallenStarNight()
    {
        float boost = 1f;
        if (GD.RandRange(0, 9) == 0)
            boost = GD.RandRange(300, 500) * 0.01f;
        else if (GD.RandRange(0, 2) == 0)
            boost = GD.RandRange(100, 150) * 0.01f;
        if (FallenStarBoostOverrideForTest >= 0f)
            boost = FallenStarBoostOverrideForTest;
        StarfallBoost = boost;
    }

    /// <summary>Spawn one falling Projectile 12 star around the player.</summary>
    public bool SpawnFallenStar()
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        var player = main?.Player;
        if (terrain == null || player == null || !GodotObject.IsInstanceValid(player))
            return false;
        if (_fallenStarMaterial == null || _fallenStarMesh == null || _fallenStarLayer == null)
            return false;

        Vector3 localPlayer = terrain.ToLocal(player.GlobalPosition);
        Vector3 forwardWorld = -player.GlobalBasis.Z;
        float baseYaw = Mathf.Atan2(forwardWorld.Z, forwardWorld.X);
        float angle = baseYaw + Mathf.DegToRad((float)GD.RandRange(-55.0, 55.0));
        float radius = (float)GD.RandRange(12.0, 38.0);
        float spawnX = localPlayer.X + Mathf.Cos(angle) * radius;
        float spawnZ = localPlayer.Z + Mathf.Sin(angle) * radius;
        float spawnY;
        if (WorldPlan.RemixTerrainActive)
        {
            // Remix relocates the surface band under the upper rock roof; spawn the star
            // inside the 28-block headroom (or above the player when higher) and let it
            // fall to the relocated surface.
            float altitude = (float)GD.RandRange(14.0, 20.0);
            float targetSurface = BiomeDetector.GetPlayableSurfaceHeight(spawnX, spawnZ);
            spawnY = Mathf.Max(localPlayer.Y + 2.0f, targetSurface + 2.0f) + altitude;
        }
        else
        {
            float altitude = (float)GD.RandRange(44.0, 64.0);
            spawnY = localPlayer.Y + altitude;
        }
        Vector3 spawnLocal = new(spawnX, spawnY, spawnZ);

        float vx = GD.RandRange(-100, 100) / 100f;
        float vy = GD.RandRange(100, 300) / 100f;
        float mag = Mathf.Sqrt(vx * vx + vy * vy);
        const float fallSpeed = 12.5f;
        float horizontal = Mathf.Abs(vx) / mag * fallSpeed;
        Vector3 velocity = new(
            Mathf.Cos(angle) * horizontal,
            -vy / mag * fallSpeed,
            Mathf.Sin(angle) * horizontal);

        var node = new Node3D { Name = "FallingStar" };
        node.AddChild(new MeshInstance3D
        {
            Name = "Sprite",
            Mesh = _fallenStarMesh,
            MaterialOverride = _fallenStarMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        if (_fallenStarTrailMaterial != null && _fallenStarTrailMesh != null)
        {
            Vector3 axis = velocity.Normalized();
            Vector3 xAxis = axis.Cross(Vector3.Up);
            if (xAxis.LengthSquared() < 0.0001f) xAxis = Vector3.Right;
            xAxis = xAxis.Normalized();
            Vector3 zAxis = xAxis.Cross(axis).Normalized();
            node.AddChild(new MeshInstance3D
            {
                Name = "Trail",
                Mesh = _fallenStarTrailMesh,
                MaterialOverride = _fallenStarTrailMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(new Basis(xAxis, axis, zAxis), -axis * 0.55f),
            });
        }
        if (_fallenStarGlowMaterial != null && _fallenStarGlowMesh != null)
        {
            node.AddChild(new MeshInstance3D
            {
                Name = "Glow",
                Mesh = _fallenStarGlowMesh,
                MaterialOverride = _fallenStarGlowMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        node.AddChild(new OmniLight3D
        {
            Name = "StarLight",
            LightColor = new Color(1f, 0.86f, 0.4f),
            LightEnergy = 1.5f,
            OmniRange = 6f,
            ShadowEnabled = false,
        });
        float baseScale = (float)GD.RandRange(1.0, 1.4);
        node.Scale = Vector3.One * baseScale;
        _fallenStarLayer.AddChild(node);
        node.GlobalPosition = terrain.ToGlobal(spawnLocal);
        _fallenStars.Add(new FallenStarState
        {
            Node = node,
            Velocity = velocity,
            BaseScale = baseScale,
            PulseSeed = (float)GD.RandRange(0.0, Mathf.Tau),
        });
        FallenStarsSpawned++;
        return true;
    }

    private void TickFallenStars(float dt)
    {
        if (_fallenStarLayer == null) return;
        var cycle = Cycle;
        if (cycle != null && cycle.IsNight && _fallenStarMaterial != null)
        {
            _fallenStarTickAccumulator += dt * 60.0;
            int guard = 0;
            while (_fallenStarTickAccumulator >= 1.0 && guard < 4)
            {
                _fallenStarTickAccumulator -= 1.0;
                guard++;
                // WorldGen night starfall: Main.rand.Next(8000) < 10 * worldFactor(1) * boost.
                if (GD.Randf() < FallenStarSpawnChancePerTick)
                    SpawnFallenStar();
            }
            if (_fallenStarTickAccumulator > 4.0)
                _fallenStarTickAccumulator = 4.0;
        }

        var terrain = MainScene?.Terrain;
        for (int i = _fallenStars.Count - 1; i >= 0; i--)
        {
            var star = _fallenStars[i];
            if (!GodotObject.IsInstanceValid(star.Node))
            {
                _fallenStars.RemoveAt(i);
                continue;
            }
            star.Age += dt;
            star.Node.GlobalPosition += star.Velocity * dt;
            float pulse = 1f + Mathf.Sin(star.Age * 16f + star.PulseSeed) * 0.08f;
            star.Node.Scale = Vector3.One * star.BaseScale * pulse;

            bool hitGround = false;
            Vector3 impactWorld = star.Node.GlobalPosition;
            if (terrain != null)
            {
                Vector3 local = terrain.ToLocal(star.Node.GlobalPosition);
                int surface = BiomeDetector.GetPlayableSurfaceHeight(local.X, local.Z);
                if (local.Y <= surface + 1.0f)
                {
                    hitGround = true;
                    impactWorld = terrain.ToGlobal(new Vector3(local.X, surface + 1.0f, local.Z));
                }
            }
            if (!hitGround && star.Age < 10f) continue;

            _fallenStars.RemoveAt(i);
            star.Node.QueueFree();
            if (hitGround)
                LandFallenStar(impactWorld);
        }
    }

    private void LandFallenStar(Vector3 worldPos)
    {
        FallenStarsLanded++;
        SoundManager.PlayLegacyNamedCue("Item_10");
        // Vanilla projectile 12 impact: cornflower-blue and gold dust ring.
        DeerclopsDustBurst.Spawn(this, worldPos, 6, new Color("9fd4ff"), 2.2f, 0.55f, 0.45f,
            0.13f, "fallen_star_dust");
        DeerclopsDustBurst.Spawn(this, worldPos, 4, new Color("ffe07a"), 2.0f, 0.5f, 0.45f,
            0.12f, "fallen_star_dust");
        var pickup = new FallenStarPickup
        {
            Name = "FallenStarPickup",
            Target = MainScene?.Player,
            Amount = 1,
        };
        _fallenStarLayer.AddChild(pickup);
        pickup.GlobalPosition = worldPos + Vector3.Up * 0.25f;
    }

    public void RecordFallenStarCollected(int amount = 1) =>
        FallenStarsCollected += Math.Max(0, amount);
}
