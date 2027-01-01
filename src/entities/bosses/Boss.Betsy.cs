using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

public partial class Boss
{
    // ===== Betsy (NPC 551), vanilla 1.4.6.2 AI_110_Betsy (Old One's Army Tier 3) =====
    private const float BetsyPixelMeters = 0.03125f;
    private const float BetsyPxPerTickToMetersPerSecond = BetsyPixelMeters * 60f;

    private void CaptureBetsyBaseStats()
    {
        if (_betsyStatsCaptured) return;
        _betsyStatsCaptured = true;
    }

    private int BetsyHazardDamage(int classicBase)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private BetsyBossProjectile? SpawnBetsyProjectile(string kind, Vector3 origin, Vector3 velocity, int damage,
        float lifeSeconds, string spriteName, System.Action<BetsyBossProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BetsyBossProjectile
        {
            Name = kind == "FlameBreath" ? "BetsyFlameBreath" : "BetsyFireball",
            Kind = kind,
            Damage = damage,
            Radius = kind == "FlameBreath" ? 1.0f : 0.5f,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            Velocity = velocity,
            BoltColor = new Color(1f, 0.62f, 0.22f),
            SpriteName = spriteName,
            SpriteFrames = 1,
            DisableTerrainCollision = true,
            OwnerBoss = this,
            FixedOrigin = origin,
            FixedDirection = kind == "FlameBreath" ? BetsyFacingDirection : velocity,
        };
        configure?.Invoke(projectile);
        projectile.AddToGroup("dd2_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private BossHazardProjectile? SpawnDd2Projectile(string name, string sprite, Vector3 origin, Vector3 velocity,
        int damage, float lifeSeconds, float radius = 0.5f)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = name,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            Velocity = velocity,
            BoltColor = new Color(0.7f, 0.35f, 1f),
            SpriteName = sprite,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            DisableTerrainCollision = true,
        };
        projectile.AddToGroup("dd2_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        Dd2BossProjectilesSpawned++;
        return projectile;
    }

    private void PlayDd2BossSound(string baseSoundName)
    {
        SoundManager.PlayTrackedSoundBySoundName(baseSoundName, GlobalPosition);
    }

    private void SpawnDd2Dust(Vector3 worldPos, int count, Color color, float speed = 1.8f)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, worldPos, count, color, speed, 0.65f, 0.45f, 0.13f, "dd2_boss_dust");
        Dd2BossDustBurstsSpawned++;
    }

    private void PlayDd2BossDamageSfx()
    {
        if (IsDead) return;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            PlayDd2BossSound("dd2_dark_mage_hurt");
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 3, new Color(0.65f, 0.36f, 1f), 1.1f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_hurt");
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 4, new Color(1f, 0.56f, 0.28f), 1.2f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_hurt");
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition, 3, new Color(1f, 0.42f, 0.22f), 1.3f);
        }
    }

    private void PlayDd2BossDeathSfx()
    {
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            PlayDd2BossSound("dd2_dark_mage_death");
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 12, new Color(0.68f, 0.38f, 1f), 2.4f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_death");
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 14, new Color(1f, 0.56f, 0.28f), 2.6f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_death");
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 18, new Color(1f, 0.42f, 0.22f), 3.0f);
        }
    }

    /// <summary>
    /// Old One's Army event bosses: Dark Mage 564/565 (AI_109) and Ogre 576/577
    /// (AI_107 Ogre branch).
    /// </summary>
    private void TickOldOnesArmyBoss(float dt)
    {
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            TickAi109DarkMage(dt);
            return;
        }
        if (TypeId is "Ogre" or "OgreT3")
            TickAi107Ogre(dt);
    }

    private const float BetsyWingPixel = 0.022f;

    private void SetupBetsyWings()
    {
        // Vanilla Main.DrawNPCDirect NPC 551 layout:
        // Extra_82 (2 cols x 5 rows, 168x362 px frames) is the right/back wing anchored at
        // frame pixel (16,176); Extra_81 (266x388 px frames) is the left/front wing anchored
        // at (215,170). Both animate through 9 frames (localAI[0] / 4 % 9).
        var rightRaw = LocalAssets.RawImage("Extra_82");
        var leftRaw = LocalAssets.RawImage("Extra_81");
        if (rightRaw == null || leftRaw == null) return;
        int rightW = rightRaw.GetWidth() / 2;
        int rightH = rightRaw.GetHeight() / 5;
        int leftW = leftRaw.GetWidth() / 2;
        int leftH = leftRaw.GetHeight() / 5;
        for (int i = 0; i < 10; i++)
        {
            int col = i / 5;
            int row = i % 5;
            _betsyWingRightFrames[i] = ImageTexture.CreateFromImage(
                rightRaw.GetRegion(new Rect2I(col * rightW, row * rightH, rightW, rightH)));
            _betsyWingLeftFrames[i] = ImageTexture.CreateFromImage(
                leftRaw.GetRegion(new Rect2I(col * leftW, row * leftH, leftW, leftH)));
        }
        _betsyWingRightMat = new StandardMaterial3D
        {
            AlbedoTexture = _betsyWingRightFrames[0],
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        _betsyWingLeftMat = new StandardMaterial3D
        {
            AlbedoTexture = _betsyWingLeftFrames[0],
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        _betsyWingRight = new MeshInstance3D
        {
            Name = "BetsyWingRight",
            Mesh = new QuadMesh { Size = new Vector2(rightW, rightH) * BetsyWingPixel },
            MaterialOverride = _betsyWingRightMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _betsyWingLeft = new MeshInstance3D
        {
            Name = "BetsyWingLeft",
            Mesh = new QuadMesh { Size = new Vector2(leftW, leftH) * BetsyWingPixel },
            MaterialOverride = _betsyWingLeftMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        bool has3dModel = GetNodeOrNull<Node3D>("Model/Model3D") != null;
        _betsyWingRight.Visible = !has3dModel;
        _betsyWingLeft.Visible = !has3dModel;
        AddChild(_betsyWingRight);
        AddChild(_betsyWingLeft);
    }

    private void UpdateBetsyWings()
    {
        if (_betsyWingLeft == null || _betsyWingRight == null) return;
        // Vanilla localAI[0] advances by num2 each AI_110 tick and wing frame is
        // (int)localAI[0] / 4 % 9.
        int wingFrame = _ai110Active
            ? Mathf.Clamp((int)(_ai110State.LocalAi0 / 4f) % 9, 0, 8)
            : Mathf.Clamp((int)(_betsyAnimClock * 15f) % 9, 0, 8);
        if (wingFrame != _betsyWingFrame)
        {
            _betsyWingFrame = wingFrame;
            if (_betsyWingRightMat != null)
                _betsyWingRightMat.AlbedoTexture = _betsyWingRightFrames[wingFrame];
            if (_betsyWingLeftMat != null)
                _betsyWingLeftMat.AlbedoTexture = _betsyWingLeftFrames[wingFrame];
        }
        var camera = GetViewport()?.GetCamera3D();
        Vector3 screenRight = Vector3.Right;
        Vector3 awayFromCamera = Vector3.Back;
        if (camera != null)
        {
            screenRight = camera.GlobalBasis.X;
            screenRight.Y = 0f;
            if (screenRight.LengthSquared() > 0.0001f)
                screenRight = screenRight.Normalized();
            awayFromCamera = GlobalPosition - camera.GlobalPosition;
            awayFromCamera.Y = 0f;
            if (awayFromCamera.LengthSquared() > 0.0001f)
                awayFromCamera = awayFromCamera.Normalized();
        }
        // Pixel offsets relative to the main 302x170 frame center at Boss GlobalPosition
        // (vanilla origin vector15=(150.5,78); frame center=(151,85)):
        // Extra_82 wing-frame center (+147,-28) px; Extra_81 wing-frame center (-62,-17) px.
        // Screen y is down positive, world Up is +Y. Extra_82 is drawn behind the body and
        // Extra_81 in front (vanilla draw order: Extra_82, body, Extra_81).
        Vector3 center = GlobalPosition;
        _betsyWingRight.GlobalPosition = center + screenRight * (147f * BetsyWingPixel)
            + Vector3.Up * (28f * BetsyWingPixel) + awayFromCamera * 0.12f;
        _betsyWingLeft.GlobalPosition = center + screenRight * (-62f * BetsyWingPixel)
            + Vector3.Up * (17f * BetsyWingPixel) - awayFromCamera * 0.04f;
    }

    private static int BetsyBreathFrame(int tick, int attackStart, int recoverStart, int total)
    {
        if (tick < 5) return 5;
        if (tick < attackStart - 6) return 6;
        if (tick < attackStart - 3) return 7;
        if (tick < attackStart) return 8;
        if (tick >= total - recoverStart + 3)
        {
            if (tick >= total - recoverStart + 8) return 0;
            if (tick >= total - recoverStart + 5) return 7;
            return 8;
        }
        return 9 + (tick / 3) % 2;
    }

    /// <summary>
    /// Vanilla 1.4.6.2 RegisterBoss_Betsy + RegisterBossTrophies normal drops:
    /// 1/10 trophy all modes; Old One's Army Tier 3 victory awards 60 Defender Medals;
    /// Classic/Journey 1/7 mask, 1/4 Betsy's Wings, and one of Aerial Bane /
    /// Flying Dragon / Betsy's Wrath / Sky Dragon's Fury. Expert/Master use bag 3860
    /// in SpawnDifficultyBonusDrops.
    /// </summary>
    private void SpawnBetsyDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("BossTrophyBetsy", 1, "Betsy");
        SpawnItemDrop("DefenderMedal", 60, "Betsy");
        if (main.WorldDifficulty is "Expert" or "Master" or "Legendary") return;
        if (GD.Randi() % 7 == 0) SpawnItemDrop("BossMaskBetsy", 1, "Betsy");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("BetsyWings", 1, "Betsy");
        string[] pool = ["DD2BetsyBow", "DD2SquireBetsySword", "ApprenticeStaffT3", "MonkStaffT3"];
        SpawnItemDrop(pool[GD.RandRange(0, pool.Length - 1)], 1, "Betsy");
    }
}
