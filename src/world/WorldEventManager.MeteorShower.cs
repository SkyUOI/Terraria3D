using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Meteor Shower adaptation (WorldGen.StartMeteorShower / meteorShowerCount,
/// Main.HandleMeteorFall fallback, Projectile 1078 AI_199_MeteorOre and its death drops):
/// - Failed natural meteor drops roll 1/3 to start a shower.
/// - Count is genRand.Next(650, 751) * 4 (2600..3000) and broadcasts Legacy.LegacyWorldGen.92.
/// - At night each 60Hz tick has a 1/4 chance to spawn a falling 3-frame Projectile_1078
///   meteor; impacts play 1..3 meteor_shower_0..5 cues, pink dust/red light and drop
///   2..6 Meteorite at 1/16 chance (SpawnManager.SpawnDroppedItem).
/// - Dawn clears the shower. Player/enemy damage and OnFire from projectile 1078 are not
///   applied in this 3D mapping.
/// </summary>
public partial class WorldEventManager
{
    public bool IsMeteorShower { get; private set; }
    public int MeteorShowerCount { get; private set; }
    public int MeteorShowerStarsSpawned { get; private set; }
    public int MeteorShowerImpacts { get; private set; }
    public int MeteorShowerDropsSpawned { get; private set; }
    public int MeteorShowerSoundCues { get; private set; }
    public int MeteorShowerEnemyHits { get; private set; }
    public int MeteorShowerPlayerHits { get; private set; }
    public int MeteorShowerActiveStars => _meteorShowerStars.Count;
    public float MeteorShowerNaturalRollOverrideForTest { get; set; } = -1f;
    public float MeteorShowerDropRollOverrideForTest { get; set; } = -1f;

    private sealed class MeteorShowerStarState
    {
        public Node3D Node = null!;
        public Vector3 Velocity;
        public float Age;
        public float BaseScale = 1f;
        public float PulseSeed;
    }

    private sealed class MeteorShowerFlashState
    {
        public OmniLight3D Light = null!;
        public float Age;
        public float Duration = 0.35f;
        public float Energy = 3f;
    }

    private readonly List<MeteorShowerStarState> _meteorShowerStars = new();
    private readonly List<MeteorShowerFlashState> _meteorShowerFlashes = new();
    private Node3D _meteorShowerLayer = null!;
    private Mesh? _meteorShowerMesh;
    private Mesh? _meteorShowerGlowMesh;
    private Mesh? _meteorShowerTrailMesh;
    private StandardMaterial3D[] _meteorShowerMaterials = Array.Empty<StandardMaterial3D>();
    private StandardMaterial3D? _meteorShowerGlowMaterial;
    private StandardMaterial3D? _meteorShowerTrailMaterial;
    private double _meteorShowerTickAccumulator;

    private void BuildMeteorShower()
    {
        _meteorShowerLayer = new Node3D { Name = "MeteorShowerLayer" };
        AddChild(_meteorShowerLayer);
        _meteorShowerMesh = new QuadMesh { Size = new Vector2(0.95f, 1.07f) };
        _meteorShowerGlowMesh = new QuadMesh { Size = new Vector2(1.7f, 1.9f) };
        _meteorShowerTrailMesh = new BoxMesh { Size = new Vector3(0.14f, 1.8f, 0.14f) };
        _meteorShowerTrailMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.38f, 0.28f, 0.5f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
        BuildMeteorShowerGlowMaterial();
        var texture = LocalAssets.Image("Projectile_1078");
        if (texture == null) return;
        var sheet = texture.GetImage();
        if (sheet == null || sheet.IsEmpty()) return;
        int frameWidth = sheet.GetWidth();
        int frameHeight = sheet.GetHeight() / 3;
        if (frameWidth <= 0 || frameHeight <= 0) return;
        _meteorShowerMaterials = new StandardMaterial3D[3];
        for (int frame = 0; frame < 3; frame++)
        {
            // StandardMaterial3D ignores AtlasTexture remapping, so bake each
            // 16x18 Projectile_1078 strip frame into its own ImageTexture.
            var frameImage = sheet.GetRegion(new Rect2I(0, frame * frameHeight, frameWidth, frameHeight));
            _meteorShowerMaterials[frame] = new StandardMaterial3D
            {
                AlbedoTexture = ImageTexture.CreateFromImage(frameImage),
                AlbedoColor = new Color(1f, 0.9f, 0.86f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
    }

    private void BuildMeteorShowerGlowMaterial()
    {
        // Soft radial pink additive halo so falling meteors read clearly at night.
        const int size = 32;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp(1f - Mathf.Sqrt(dx * dx + dy * dy), 0f, 1f);
                float a = d * d * 0.55f;
                image.SetPixel(x, y, new Color(1f, 0.45f, 0.35f, a));
            }
        }
        _meteorShowerGlowMaterial = new StandardMaterial3D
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

    public bool StartMeteorShower()
    {
        if (Cycle == null || !Cycle.IsNight) return false;
        if (IsMeteorShower) return false;
        IsMeteorShower = true;
        // WorldGen.StartMeteorShower: genRand.Next(650, 751) * 4 = 2600..3000.
        MeteorShowerCount = GD.RandRange(650, 750) * 4;
        _meteorShowerTickAccumulator = 0;
        string message = TranslationServer.Translate("Legacy.LegacyWorldGen.92").ToString();
        if (message == "Legacy.LegacyWorldGen.92")
            message = "A meteor shower is happening!";
        MainScene?.MainGameUi?.PushStatusMessage(message, new Color("32ff82"));
        GD.Print($"[Event] {message} ({MeteorShowerCount} meteors)");
        return true;
    }

    public void StopMeteorShower()
    {
        IsMeteorShower = false;
        MeteorShowerCount = 0;
        _meteorShowerTickAccumulator = 0;
        foreach (var star in _meteorShowerStars)
            if (GodotObject.IsInstanceValid(star.Node)) star.Node.QueueFree();
        _meteorShowerStars.Clear();
        foreach (var flash in _meteorShowerFlashes)
            if (GodotObject.IsInstanceValid(flash.Light)) flash.Light.QueueFree();
        _meteorShowerFlashes.Clear();
    }

    private void RollMeteorShowerAfterFailedMeteor()
    {
        float roll = MeteorShowerNaturalRollOverrideForTest >= 0f
            ? MeteorShowerNaturalRollOverrideForTest
            : GD.Randf();
        // Main.HandleMeteorFall: failed drop -> rand.Next(3) == 0 starts the shower.
        if (roll < 1f / 3f)
            StartMeteorShower();
    }

    /// <summary>Spawn one falling Projectile 1078 meteor near the player and decrement the count.</summary>
    public bool SpawnMeteorShowerStar()
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        var player = main?.Player;
        if (!IsMeteorShower || MeteorShowerCount <= 0 || terrain == null || player == null ||
            !GodotObject.IsInstanceValid(player) || _meteorShowerMaterials.Length == 0 ||
            _meteorShowerMesh == null)
            return false;

        Vector3 localPlayer = terrain.ToLocal(player.GlobalPosition);
        // 2D vanilla showers are always visible on screen; in 3D bias spawn yaw into
        // the player's forward hemisphere (plus/minus 60 degrees) to preserve readability.
        Vector3 forwardWorld = -player.GlobalBasis.Z;
        float baseYaw = Mathf.Atan2(forwardWorld.Z, forwardWorld.X);
        float angle = baseYaw + Mathf.DegToRad((float)GD.RandRange(-60.0, 60.0));
        float radius = (float)GD.RandRange(16.0, 42.0);
        float spawnX = localPlayer.X + Mathf.Cos(angle) * radius;
        float spawnZ = localPlayer.Z + Mathf.Sin(angle) * radius;
        float spawnY;
        if (WorldPlan.RemixTerrainActive)
        {
            float altitude = (float)GD.RandRange(12.0, 18.0);
            float targetSurface = BiomeDetector.GetPlayableSurfaceHeight(spawnX, spawnZ);
            spawnY = Mathf.Max(localPlayer.Y + 2.0f, targetSurface + 2.0f) + altitude;
        }
        else
        {
            float altitude = (float)GD.RandRange(36.0, 62.0);
            spawnY = localPlayer.Y + altitude;
        }
        Vector3 spawnLocal = new(spawnX, spawnY, spawnZ);

        float vx = GD.RandRange(-100, 100) / 100f;
        float vy = GD.RandRange(100, 300) / 100f;
        float mag = Mathf.Sqrt(vx * vx + vy * vy);
        const float fallSpeed = 15.5f;
        float horizontal = Mathf.Abs(vx) / mag * fallSpeed;
        Vector3 velocity = new(
            Mathf.Cos(angle) * horizontal,
            -vy / mag * fallSpeed,
            Mathf.Sin(angle) * horizontal);

        var material = _meteorShowerMaterials[GD.RandRange(0, 2)];
        var node = new Node3D { Name = "MeteorShowerStar" };
        var sprite = new MeshInstance3D
        {
            Name = "Sprite",
            Mesh = _meteorShowerMesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        node.AddChild(sprite);
        if (_meteorShowerTrailMaterial != null && _meteorShowerTrailMesh != null)
        {
            Vector3 axis = velocity.Normalized();
            Vector3 xAxis = axis.Cross(Vector3.Up);
            if (xAxis.LengthSquared() < 0.0001f) xAxis = Vector3.Right;
            xAxis = xAxis.Normalized();
            Vector3 zAxis = xAxis.Cross(axis).Normalized();
            var trail = new MeshInstance3D
            {
                Name = "Trail",
                Mesh = _meteorShowerTrailMesh,
                MaterialOverride = _meteorShowerTrailMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(new Basis(xAxis, axis, zAxis), -axis * 0.85f),
            };
            node.AddChild(trail);
        }
        if (_meteorShowerGlowMaterial != null && _meteorShowerGlowMesh != null)
        {
            var glow = new MeshInstance3D
            {
                Name = "Glow",
                Mesh = _meteorShowerGlowMesh,
                MaterialOverride = _meteorShowerGlowMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            node.AddChild(glow);
        }
        float baseScale = (float)GD.RandRange(1.15, 1.55);
        node.Scale = Vector3.One * baseScale;
        _meteorShowerLayer.AddChild(node);
        node.GlobalPosition = terrain.ToGlobal(spawnLocal);
        _meteorShowerStars.Add(new MeteorShowerStarState
        {
            Node = node,
            Velocity = velocity,
            BaseScale = baseScale,
            PulseSeed = (float)GD.RandRange(0.0, Mathf.Tau),
        });
        MeteorShowerCount--;
        MeteorShowerStarsSpawned++;
        return true;
    }

    private void TickMeteorShower(float dt)
    {
        if (_meteorShowerLayer == null) return;
        var cycle = Cycle;
        if (cycle != null && !cycle.IsNight && (IsMeteorShower || _meteorShowerStars.Count > 0))
            StopMeteorShower();

        if (IsMeteorShower && cycle != null && cycle.IsNight && MeteorShowerCount > 0)
        {
            _meteorShowerTickAccumulator += dt * 60.0;
            int guard = 0;
            while (_meteorShowerTickAccumulator >= 1.0 && guard < 4)
            {
                _meteorShowerTickAccumulator -= 1.0;
                guard++;
                // WorldGen.meteorShowerCount update: Main.rand.Next(4) == 0.
                if (GD.Randf() < 0.25f)
                    SpawnMeteorShowerStar();
            }
            if (_meteorShowerTickAccumulator > 4.0)
                _meteorShowerTickAccumulator = 4.0;
        }

        UpdateMeteorShowerStars(dt);
        UpdateMeteorShowerFlashes(dt);
        if (IsMeteorShower && MeteorShowerCount <= 0 && _meteorShowerStars.Count == 0)
            IsMeteorShower = false;
    }

    private void UpdateMeteorShowerStars(float dt)
    {
        var terrain = MainScene?.Terrain;
        for (int i = _meteorShowerStars.Count - 1; i >= 0; i--)
        {
            var star = _meteorShowerStars[i];
            if (!GodotObject.IsInstanceValid(star.Node))
            {
                _meteorShowerStars.RemoveAt(i);
                continue;
            }
            star.Age += dt;
            star.Node.GlobalPosition += star.Velocity * dt;
            float pulse = 1f + Mathf.Sin(star.Age * 18f + star.PulseSeed) * 0.08f;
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
            if (!hitGround && star.Age < 8f) continue;

            _meteorShowerStars.RemoveAt(i);
            star.Node.QueueFree();
            if (hitGround)
                ImpactMeteorShowerStar(impactWorld, star.BaseScale);
        }
    }

    private void ImpactMeteorShowerStar(Vector3 worldPos, float scale = 1f)
    {
        MeteorShowerImpacts++;
        // Projectile.Kill type 1078: rand.Next(1,4) tracked meteor_shower sounds.
        int cues = GD.RandRange(1, 3);
        for (int i = 0; i < cues; i++)
        {
            SoundManager.Play($"meteor_shower_{GD.RandRange(0, 5)}", -2f, 0.25f);
            MeteorShowerSoundCues++;
        }
        DeerclopsDustBurst.Spawn(this, worldPos, 10, new Color("ff8a72"), 2.8f, 0.65f, 0.55f,
            0.16f, "meteor_shower_dust");

        if (_meteorShowerLayer != null)
        {
            var light = new OmniLight3D
            {
                Name = "MeteorShowerFlash",
                LightColor = new Color(1f, 0.32f, 0.22f),
                LightEnergy = 3.2f,
                OmniRange = 6.5f,
                ShadowEnabled = false,
            };
            _meteorShowerLayer.AddChild(light);
            light.GlobalPosition = worldPos + Vector3.Up * 0.6f;
            _meteorShowerFlashes.Add(new MeteorShowerFlashState { Light = light, Energy = 3.2f });
        }

        // Projectile.Kill type 1078: rand.Next(16) == 0 -> Item 116 Meteorite, stack rand.Next(2,7).
        float roll = MeteorShowerDropRollOverrideForTest >= 0f
            ? MeteorShowerDropRollOverrideForTest
            : GD.Randf();
        if (roll < 1f / 16f)
        {
            int amount = GD.RandRange(2, 6);
            if (MainScene?.SpawnManager?.SpawnDroppedItem("Meteorite", amount,
                    worldPos + Vector3.Up * 0.35f) != null)
                MeteorShowerDropsSpawned++;
        }

        ApplyMeteorShowerImpactDamage(worldPos, scale);
    }

    /// <summary>
    /// Projectile.Kill type 1078 calls Damage() with a 192*scale pixel hitbox and
    /// OnHit/StatusPlayer add OnFire buff 24 for rand.Next(300, 600) ticks. WorldGen
    /// spawns the meteor with damage 50 / 40 (Expert) / 35 (Master).
    /// </summary>
    private void ApplyMeteorShowerImpactDamage(Vector3 worldPos, float scale)
    {
        var main = MainScene;
        if (main == null) return;
        int damage = main.WorldDifficulty switch
        {
            "Master" => 35,
            "Expert" => 40,
            _ => 50,
        };
        // 192*scale px = 12*scale tiles diameter -> 6*scale tiles radius in 3D block units.
        float radius = 6f * Mathf.Max(0.5f, scale) * Constants.BlockSize;
        float radiusSq = radius * radius;
        if (main.GetTree() is { } tree)
        {
            foreach (string group in new[] { "enemy", "boss" })
            {
                foreach (Node node in tree.GetNodesInGroup(group))
                {
                    if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
                        continue;
                    Vector3 delta = entity.GlobalPosition - worldPos;
                    if (delta.LengthSquared() > radiusSq) continue;
                    Vector3 dir = delta.LengthSquared() > 0.0001f ? delta.Normalized() : Vector3.Up;
                    entity.TakeDamage(damage, dir, 5f, DamageType.Contact);
                    if (!entity.IsDead)
                        entity.ApplyEntityDebuff("OnFire", (float)GD.RandRange(5.0f, 10.0f));
                    MeteorShowerEnemyHits++;
                }
            }
        }
        var player = main.Player;
        if (player != null && GodotObject.IsInstanceValid(player) && !player.IsDead && !player.Godmode)
        {
            Vector3 delta = player.GlobalPosition - worldPos;
            if (delta.LengthSquared() <= radiusSq)
            {
                Vector3 dir = delta.LengthSquared() > 0.0001f ? delta.Normalized() : Vector3.Up;
                player.TakeDamage(damage, dir, 5f, DamageType.Contact);
                player.ApplyBuff("OnFire", (float)GD.RandRange(5.0f, 10.0f));
                MeteorShowerPlayerHits++;
            }
        }
    }

    /// <summary>Regression helper: trigger one meteor impact at a world position.</summary>
    public void ImpactMeteorShowerStarForTest(Vector3 worldPos, float scale = 1f) =>
        ImpactMeteorShowerStar(worldPos, scale);

    private void UpdateMeteorShowerFlashes(float dt)
    {
        for (int i = _meteorShowerFlashes.Count - 1; i >= 0; i--)
        {
            var flash = _meteorShowerFlashes[i];
            flash.Age += dt;
            float t = flash.Age / flash.Duration;
            if (t >= 1f || !GodotObject.IsInstanceValid(flash.Light))
            {
                if (GodotObject.IsInstanceValid(flash.Light)) flash.Light.QueueFree();
                _meteorShowerFlashes.RemoveAt(i);
                continue;
            }
            float fade = 1f - t;
            flash.Light.LightEnergy = flash.Energy * fade * fade;
        }
    }
}
