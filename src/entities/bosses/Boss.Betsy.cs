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
        _betsyBaseDamage = ContactDamage;
        _betsyBaseDefense = Health?.Defense ?? 0;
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

    private void EnterBetsyState(int state, string attackName = "")
    {
        _betsyState = state;
        _betsyStateTimer = 0f;
        if (state == 6)
        {
            _betsySubPhase = 0;
            _betsySubTimer = 0;
        }
        if (state is 2 or 3 or 4 or 5 or 6 && !string.IsNullOrEmpty(attackName))
        {
            LastBetsyAttack = attackName;
            BetsyAttackCount++;
        }
    }

    /// <summary>Force a Betsy AI_110 attack state (tests/showcase).</summary>
    public void ForceBetsyAttack(string kind)
    {
        if (TypeId != "Betsy" || IsDead) return;
        EnsureComInitialized();
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        switch (kind)
        {
            case "Idle": EnterBetsyState(0); break;
            case "Reposition": EnterBetsyState(1); break;
            case "Dash": InitializeBetsyAttack(2); break;
            case "FlameBreath": InitializeBetsyAttack(3); break;
            case "FireballVolley": InitializeBetsyAttack(4); break;
            case "Circle": InitializeBetsyAttack(5); break;
            case "Summon": InitializeBetsyAttack(6); break;
        }
    }

    private static Vector3 FlatDirection(Vector3 v)
    {
        v.Y = 0f;
        return v.LengthSquared() > 0.0001f ? v.Normalized() : Vector3.Right;
    }

    private void InitializeBetsyAttack(int attack)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        switch (attack)
        {
            case 2:
                {
                    EnterBetsyState(2, "WindDash");
                    Vector3 dashVec = playerCenter - GlobalPosition;
                    if (dashVec.LengthSquared() < 0.001f) dashVec = Vector3.Forward;
                    _betsyDashDirection = dashVec.Normalized();
                    _betsyFacing = FlatDirection(_betsyDashDirection);
                    _betsyVelocity = _betsyDashDirection * (23f * BetsyPxPerTickToMetersPerSecond);
                    PlayDd2BossSound("dd2_betsy_wind_attack", 3, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Dust(GlobalPosition, 5, new Color(1f, 0.42f, 0.22f), 1.6f);
                    break;
                }
            case 3:
                {
                    EnterBetsyState(3, "FlameBreath");
                    _betsyFlameSpawned = false;
                    int side3 = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                    _betsyFacing = FlatDirection(playerCenter + new Vector3(-side3 * 18.75f, 7.8125f, 0f) - GlobalPosition);
                    _betsyBreathDirection = _betsyFacing;
                    _betsyVelocity = new Vector3(_betsyFacing.X, 0f, _betsyFacing.Z) * -3.75f;
                    PlayDd2BossSound("dd2_betsy_scream", 1, -3f);
                    Dd2BossAttackSoundCount++;
                    break;
                }
            case 4:
                EnterBetsyState(4, "FireballVolley");
                _betsyFireballsThisVolley = 0;
                break;
            case 5:
                {
                    EnterBetsyState(5, "FlyingCircle");
                    BetsyCircleAttacks++;
                    Vector3 toPlayer = playerCenter - GlobalPosition;
                    Vector3 flatToPlayer = FlatDirection(toPlayer);
                    _betsyVelocity = flatToPlayer * (32f * BetsyPxPerTickToMetersPerSecond);
                    _betsyFacing = flatToPlayer;
                    PlayDd2BossSound("dd2_betsy_flying_circle_attack", 1, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Dust(GlobalPosition, 4, new Color(1f, 0.42f, 0.22f), 1.4f);
                    break;
                }
            case 6:
                EnterBetsyState(6, "SummonWyverns");
                PlayDd2BossSound("dd2_betsy_summon", 3, -3f);
                Dd2BossAttackSoundCount++;
                break;
        }
    }

    private void BetsySimpleFly(Vector3 desiredVelocity, float accelerationPerTick, float dt)
    {
        float maxDelta = accelerationPerTick * BetsyPxPerTickToMetersPerSecond * 60f * dt;
        Vector3 delta = desiredVelocity - _betsyVelocity;
        float len = delta.Length();
        if (len <= maxDelta || len < 0.0001f)
            _betsyVelocity = desiredVelocity;
        else
            _betsyVelocity += delta / len * maxDelta;
    }

    private void ChooseNextBetsyAttack()
    {
        int slot = _betsyAttackIndex;
        if (slot == 5 && GD.RandRange(0, 2) == 0)
            slot = 6;
        int attack = slot switch
        {
            0 or 1 or 3 => 2,
            2 or 6 => 3,
            4 => 4,
            5 => 5,
            7 => 6,
            _ => 2,
        };
        _betsyAttackIndex = (slot + 1) % 8;
        InitializeBetsyAttack(attack);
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
            FixedDirection = kind == "FlameBreath" ? _betsyBreathDirection : velocity,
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

    private void PlayDd2BossSound(string prefix, int variants, float volumeDb)
    {
        string sound = variants <= 1 ? prefix : $"{prefix}_{GD.RandRange(0, variants - 1)}";
        if (LocalAssets.Sound(sound) == null && variants > 1)
            sound = $"{prefix}_0";
        if (LocalAssets.Sound(prefix) != null && LocalAssets.Sound(sound) == null)
            sound = prefix;
        SoundManager.Play(sound, volumeDb, 0.04f);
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
            PlayDd2BossSound("dd2_dark_mage_hurt", 3, -8f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 3, new Color(0.65f, 0.36f, 1f), 1.1f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_hurt", 3, -8f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 4, new Color(1f, 0.56f, 0.28f), 1.2f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_hurt", 3, -7f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition, 3, new Color(1f, 0.42f, 0.22f), 1.3f);
        }
    }

    private void PlayDd2BossDeathSfx()
    {
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            PlayDd2BossSound("dd2_dark_mage_death", 3, -3f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 12, new Color(0.68f, 0.38f, 1f), 2.4f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_death", 3, -2f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 14, new Color(1f, 0.56f, 0.28f), 2.6f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_death", 3, -1f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 18, new Color(1f, 0.42f, 0.22f), 3.0f);
        }
    }

    /// <summary>
    /// 3D adaptation of DD2 Dark Mage (AI_109 / NPC 564-565) and Ogre (AI_107 cases
    /// 576-577): hover/chase, manual cast cycles with audible DD2 attack/heal/summon cues,
    /// Projectile 675 bolts / 674 falling rocks, Ogre ground-pound 683 shockwaves + 676 rock
    /// spits, dust bursts, and skeleton summons.
    /// </summary>
    private void TickOldOnesArmyBoss(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        _dd2BossClock += dt;
        _dd2BossDustTimer -= dt;
        if (_dd2BossDustTimer <= 0f)
        {
            _dd2BossDustTimer = 0.8f;
            Color trail = TypeId is "DarkMage" or "DarkMageT3"
                ? new Color(0.62f, 0.34f, 1f) : new Color(1f, 0.56f, 0.28f);
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.2f, 2, trail, 1.0f);
        }
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            Vector3 orbit = new(
                Mathf.Sin(_dd2BossClock * 1.1f) * 4.6f,
                3.2f + Mathf.Sin(_dd2BossClock * 1.7f) * 0.9f,
                Mathf.Cos(_dd2BossClock * 1.1f) * 4.6f);
            Vector3 target = Player.GlobalPosition + orbit;
            GlobalPosition = GlobalPosition.Lerp(target, 1f - Mathf.Exp(-dt * 2.4f));
            bool casting = _dd2BossCastTimer < 0.45f;
            int darkFrame = casting ? Mathf.Clamp(11 + (int)(_dd2BossClock * 9f) % 10, 11, 20) : (int)(_dd2BossClock * 6f) % 9;
            MainSprite?.ShowFrame(darkFrame);
        }
        else
        {
            Vector3 to = playerCenter - GlobalPosition;
            Vector3 flat = new(to.X, 0f, to.Z);
            float dist = flat.Length();
            Vector3 dir = dist > 0.01f ? flat / dist : Vector3.Zero;
            if (dist > 3.2f)
                GlobalPosition += dir * (MoveSpeed * dt);
            float targetY = Player.GlobalPosition.Y + 1.1f;
            GlobalPosition = new Vector3(GlobalPosition.X,
                Mathf.MoveToward(GlobalPosition.Y, targetY, 6f * dt), GlobalPosition.Z);
            bool casting = _dd2BossCastTimer < 0.45f;
            MainSprite?.ShowFrame(casting ? Mathf.Clamp(11 + (int)(_dd2BossClock * 9f) % 10, 11, 20)
                : (int)(_dd2BossClock * 5f) % 10);
        }

        _dd2BossCastTimer -= dt;
        if (_dd2BossCastTimer > 0f) return;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            _dd2BossCastTimer = 3.6f;
            Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
            Vector3 aim = playerCenter - origin;
            if (aim.LengthSquared() > 0.001f) aim = aim.Normalized();
            switch (_dd2BossAttackIndex++ % 3)
            {
                case 0:
                    LastDd2BossAttack = "DarkMageBolt";
                    PlayDd2BossSound("dd2_dark_mage_attack", 3, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Projectile("DarkMageBolt", "Projectile_675", origin,
                        aim * 11f, BetsyHazardDamage(40), 4.5f, 0.4f);
                    SpawnDd2Dust(origin, 4, new Color(0.72f, 0.42f, 1f), 1.4f);
                    break;
                case 1:
                    {
                        LastDd2BossAttack = "DarkMageHeal";
                        PlayDd2BossSound("dd2_dark_mage_cast_heal", 3, -4f);
                        Dd2BossAttackSoundCount++;
                        if (Health != null && !Health.IsDead)
                        {
                            int heal = Mathf.Max(1, Health.MaxHealth / 20);
                            Health.CurrentHealth = Mathf.Min(Health.MaxHealth, Health.CurrentHealth + heal);
                        }
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 rockPos = Player.GlobalPosition + new Vector3(i * 2.4f, 5.2f, 0f);
                            SpawnDd2Projectile("DarkMageFallingRock", "Projectile_674", rockPos,
                                Vector3.Down * 16f, BetsyHazardDamage(30), 3.0f, 0.55f);
                        }
                        SpawnDd2Dust(GlobalPosition, 7, new Color(0.78f, 0.42f, 1f), 2.0f);
                        break;
                    }
                default:
                    {
                        LastDd2BossAttack = "DarkMageSummon";
                        PlayDd2BossSound("dd2_dark_mage_summon_skeleton", 3, -4f);
                        Dd2BossAttackSoundCount++;
                        var main = MainScene;
                        if (main != null)
                        {
                            for (int i = 0; i < 2; i++)
                            {
                                Vector3 spawn = GlobalPosition + new Vector3(i == 0 ? -2.2f : 2.2f, -0.4f, 0f);
                                if (OldOnesArmyEnemy.Spawn(main, 566, spawn) != null)
                                    Dd2BossSummons++;
                            }
                        }
                        SpawnDd2Dust(GlobalPosition + Vector3.Down * 0.4f, 6, new Color(0.64f, 0.34f, 1f), 1.8f);
                        break;
                    }
            }
            Dd2BossAttacks++;
        }
        else
        {
            _dd2BossCastTimer = 3.8f;
            Vector3 origin = GlobalPosition + Vector3.Up * 0.2f;
            Vector3 aim = playerCenter - origin;
            Vector3 flatAim = new(aim.X, 0f, aim.Z);
            if (flatAim.LengthSquared() > 0.001f) flatAim = flatAim.Normalized();
            switch (_dd2BossAttackIndex++ % 2)
            {
                case 0:
                    {
                        LastDd2BossAttack = "OgreGroundPound";
                        PlayDd2BossSound("dd2_ogre_ground_pound", 1, -3f);
                        Dd2BossAttackSoundCount++;
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 dir = flatAim.Rotated(Vector3.Up, i * 0.35f);
                            var shock = SpawnDd2Projectile("OgreQuake", "Projectile_683",
                                new Vector3(GlobalPosition.X, Player.GlobalPosition.Y + 0.4f, GlobalPosition.Z),
                                dir * 10f, BetsyHazardDamage(60), 2.0f, 0.55f);
                            if (shock != null) shock.Scale = new Vector3(2.0f, 1.2f, 2.0f);
                        }
                        SpawnDd2Dust(GlobalPosition + Vector3.Down * 0.6f, 10, new Color(1f, 0.56f, 0.28f), 2.4f);
                        break;
                    }
                default:
                    LastDd2BossAttack = "OgreRockSpit";
                    PlayDd2BossSound("dd2_ogre_spit", 1, -3f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Projectile("OgreRock", "Projectile_676", origin, aim.Normalized() * 11f,
                        BetsyHazardDamage(40), 4.5f, 0.6f);
                    SpawnDd2Dust(origin, 5, new Color(1f, 0.56f, 0.28f), 1.7f);
                    break;
            }
            Dd2BossAttacks++;
        }
        Velocity = Vector3.Zero;
    }

    private void SpawnBetsyFireball()
    {
        Vector3 origin = GlobalPosition + _betsyFacing * (140f * BetsyPixelMeters) - Vector3.Up * (20f * BetsyPixelMeters);
        var projectile = SpawnBetsyProjectile("Fireball", origin, _betsyFireballDirection * (12f * BetsyPxPerTickToMetersPerSecond),
            BetsyHazardDamage(35), 5.0f, "Projectile_686");
        if (projectile != null)
        {
            BetsyFireballsSpawned++;
            PlayDd2BossSound("dd2_betsy_fireball_shot", 3, -6f);
            Dd2BossAttackSoundCount++;
            SpawnDd2Dust(origin, 3, new Color(1f, 0.5f, 0.22f), 1.2f);
        }
    }

    private void SpawnBetsyFlameBreath()
    {
        if (MainScene?.Network?.IsClient == true) return;
        Vector3 origin = BetsyBreathOrigin;
        var projectile = SpawnBetsyProjectile("FlameBreath", origin, Vector3.Zero,
            BetsyHazardDamage(35), 78f / 60f, "Projectile_687");
        if (projectile != null)
        {
            BetsyFlameBreathsSpawned++;
            PlayDd2BossSound("dd2_betsy_flame_breath", 1, -3f);
            Dd2BossAttackSoundCount++;
            SpawnDd2Dust(origin, 6, new Color(1f, 0.5f, 0.22f), 1.8f);
        }
    }

    private int CountAliveBetsyWyverns()
    {
        _betsyWyverns.RemoveAll(w => w == null || !GodotObject.IsInstanceValid(w) || w.IsDead || w.IsQueuedForDeletion());
        return _betsyWyverns.Count;
    }

    private void SpawnBetsyWyvernNearby()
    {
        if (MainScene?.SpawnManager == null || MainScene.Network?.IsClient == true) return;
        if (CountAliveBetsyWyverns() >= 4 || Player == null) return;
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float radius = 10f + (float)GD.RandRange(0.0, 4.0);
        Vector3 basePos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle) * radius, 2.5f + (float)GD.RandRange(0.0, 1.5), Mathf.Sin(angle) * radius);
        var wyvern = MainScene.SpawnManager.SpawnBetsyWyvern(this, basePos);
        if (wyvern == null) return;
        _betsyWyverns.Add(wyvern);
        BetsyWyvernsSpawned++;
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
        // Vanilla localAI[0] advances ~1/tick and wing frame = (int)localAI[0] / 4 % 9.
        int wingFrame = Mathf.Clamp((int)(_betsyAnimClock * 15f) % 9, 0, 8);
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

    private void TickBetsy(float dt)
    {
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float ticks = dt * 60f;
        _betsyStateTimer += dt;
        int tick = Mathf.FloorToInt(_betsyStateTimer * 60f + 0.0001f);
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;

        switch (_betsyState)
        {
            case 0:
                {
                    if (tick >= 10)
                        EnterBetsyState(1);
                    break;
                }
            case 1:
                {
                    Vector3 away = FlatDirection(GlobalPosition - Player.GlobalPosition);
                    Vector3 destination = playerCenter + away * (300f * BetsyPixelMeters) + Vector3.Up * (200f * BetsyPixelMeters);
                    Vector3 desired = destination - GlobalPosition;
                    desired = desired.LengthSquared() > 0.0001f
                        ? desired.Normalized() * (7.5f * BetsyPxPerTickToMetersPerSecond)
                        : Vector3.Zero;
                    BetsySimpleFly(desired, 0.45f, dt);
                    GlobalPosition += _betsyVelocity * dt;
                    _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                    _betsyBreathDirection = _betsyFacing;
                    if (tick >= 30)
                        ChooseNextBetsyAttack();
                    break;
                }
            case 2:
                {
                    GlobalPosition += _betsyVelocity * dt;
                    if (tick >= 30)
                        EnterBetsyState(1);
                    break;
                }
            case 3:
                {
                    if (tick < 40)
                    {
                        int side = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                        Vector3 destination = playerCenter + new Vector3(-side * (600f * BetsyPixelMeters), 250f * BetsyPixelMeters, 0f);
                        Vector3 to = destination - GlobalPosition;
                        float dist = to.Length();
                        if (dist > 0.001f)
                        {
                            float step = 12f * BetsyPxPerTickToMetersPerSecond * dt;
                            GlobalPosition += to / dist * Mathf.Min(dist, step);
                        }
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        if (dist < 16f * BetsyPixelMeters)
                            _betsyStateTimer = 39f / 60f;
                    }
                    if (tick >= 40)
                    {
                        if (!_betsyFlameSpawned)
                        {
                            _betsyFlameSpawned = true;
                            _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                            Vector3 aim = playerCenter - BetsyBreathOrigin;
                            if (aim.LengthSquared() < 0.001f) aim = new Vector3(_betsyFacing.X, 0f, _betsyFacing.Z);
                            _betsyBreathDirection = aim.Normalized();
                            _betsyVelocity = _betsyBreathDirection * (10f * BetsyPxPerTickToMetersPerSecond);
                            SpawnBetsyFlameBreath();
                        }
                        Vector3 toPlayer = playerCenter - GlobalPosition;
                        float hdist = new Vector2(toPlayer.X, toPlayer.Z).Length();
                        float speed = _betsyVelocity.Length();
                        if (hdist > 550f * BetsyPixelMeters && speed < 20f * BetsyPxPerTickToMetersPerSecond)
                            _betsyVelocity += _betsyBreathDirection * (0.5f * BetsyPxPerTickToMetersPerSecond * 60f * dt);
                        GlobalPosition += _betsyVelocity * dt;
                    }
                    if (tick >= 120)
                        EnterBetsyState(1);
                    break;
                }
            case 4:
                {
                    if (tick < 60)
                    {
                        int side = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                        Vector3 destination = playerCenter + new Vector3(-side * (1500f * BetsyPixelMeters), 350f * BetsyPixelMeters, 0f);
                        Vector3 desired = destination - GlobalPosition;
                        desired = desired.LengthSquared() > 0.0001f
                            ? desired.Normalized() * (13f * BetsyPxPerTickToMetersPerSecond)
                            : Vector3.Zero;
                        float alpha = 1f - Mathf.Pow(1f - 1f / 30f, Mathf.Max(1f, ticks));
                        _betsyVelocity = _betsyVelocity.Lerp(desired, alpha);
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        if (destination.DistanceTo(GlobalPosition) < 16f * BetsyPixelMeters)
                            _betsyStateTimer = 59f / 60f;
                    }
                    if (tick == 60)
                    {
                        Vector3 aim = playerCenter - GlobalPosition;
                        aim.Y *= 0.25f;
                        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
                        _betsyFireballDirection = aim.Normalized();
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsyVelocity = _betsyFireballDirection * (12f * BetsyPxPerTickToMetersPerSecond);
                    }
                    if (tick > 60)
                    {
                        if (_betsyFireballsThisVolley < 6 && (tick - 61) % 10 == 0)
                        {
                            _betsyFireballsThisVolley++;
                            SpawnBetsyFireball();
                        }
                        Vector3 toFlat = new(Player.GlobalPosition.X - GlobalPosition.X, 0f, Player.GlobalPosition.Z - GlobalPosition.Z);
                        if (toFlat.LengthSquared() > 0.0001f)
                            GlobalPosition += toFlat.Normalized() * (7f * BetsyPxPerTickToMetersPerSecond) * dt;
                        float targetY = playerCenter.Y + 400f * BetsyPixelMeters;
                        GlobalPosition = new Vector3(GlobalPosition.X,
                            Mathf.MoveToward(GlobalPosition.Y, targetY, 6f * BetsyPxPerTickToMetersPerSecond * dt),
                            GlobalPosition.Z);
                        if (tick > 120)
                            GlobalPosition += Vector3.Up * (0.1f * BetsyPxPerTickToMetersPerSecond) * dt;
                    }
                    if (tick >= 180)
                        EnterBetsyState(1);
                    break;
                }
            case 5:
                {
                    // 3D adaptation: rotate the 32 px/tick orbit horizontally around the vertical
                    // axis while pulling toward the player, avoiding an off-screen vertical loop.
                    float sign = Player.GlobalPosition.X >= GlobalPosition.X ? 1f : -1f;
                    _betsyVelocity = _betsyVelocity.Rotated(Vector3.Up, -Mathf.Tau / 60f * sign * ticks);
                    Vector3 toTarget = playerCenter - GlobalPosition;
                    if (toTarget.LengthSquared() > 0.0001f)
                        GlobalPosition += toTarget.Normalized() * (10f * BetsyPxPerTickToMetersPerSecond) * dt;
                    GlobalPosition += _betsyVelocity * dt;
                    GlobalPosition += Vector3.Up * (0.1f * BetsyPxPerTickToMetersPerSecond) * dt;
                    if (tick >= 60)
                    {
                        _betsyVelocity *= 0.5f;
                        EnterBetsyState(1);
                    }
                    break;
                }
            case 6:
                {
                    if (_betsySubPhase == 0)
                    {
                        Vector3 destination = playerCenter + Vector3.Up * (200f * BetsyPixelMeters);
                        Vector3 desired = destination - GlobalPosition;
                        desired = desired.LengthSquared() > 0.0001f
                            ? desired.Normalized() * (15f * BetsyPxPerTickToMetersPerSecond)
                            : Vector3.Zero;
                        BetsySimpleFly(desired, 0.9f, dt);
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsySubTimer++;
                        if (GlobalPosition.DistanceTo(playerCenter) < 350f * BetsyPixelMeters || _betsySubTimer >= 180)
                        {
                            _betsySubPhase = 1;
                            _betsySubTimer = 1;
                        }
                    }
                    else
                    {
                        int subTick = _betsySubTimer;
                        if (subTick < 20)
                            _betsyVelocity *= Mathf.Pow(0.95f, Mathf.Clamp(ticks, 0f, 4f));
                        else
                            _betsyVelocity *= Mathf.Pow(0.98f, Mathf.Clamp(ticks, 0f, 4f));
                        if (subTick == 20)
                        {
                            if (_betsyVelocity.Y > 0f) _betsyVelocity.Y /= 3f;
                            _betsyVelocity.Y -= 3f * BetsyPxPerTickToMetersPerSecond;
                        }
                        if (subTick is 20 or 45 or 70)
                            SpawnBetsyWyvernNearby();
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsySubTimer++;
                        if (_betsySubTimer >= 90)
                            EnterBetsyState(1);
                    }
                    break;
                }
        }

        Velocity = Vector3.Zero;
        UpdateBetsyPresentation(dt);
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

    private void UpdateBetsyPresentation(float dt)
    {
        _betsyAnimClock += dt;
        UpdateBetsyWings();
        if (MainSprite == null) return;
        int tick = Mathf.FloorToInt(_betsyStateTimer * 60f + 0.0001f);
        int frame;
        switch (_betsyState)
        {
            case 3:
                frame = BetsyBreathFrame(tick, 40, 25, 120);
                break;
            case 4:
                if (tick < 5) frame = 5;
                else if (tick < 54) frame = 6;
                else if (tick < 57) frame = 7;
                else if (tick < 60) frame = 8;
                else if (tick < 123) frame = 9 + (tick / 3) % 2;
                else if (tick < 128) frame = 8;
                else if (tick < 133) frame = 7;
                else frame = 0;
                break;
            case 5:
                frame = 3;
                break;
            case 6:
                {
                    if (_betsySubPhase == 0)
                    {
                        int cycle = (int)(_betsyAnimClock * 8f) % 4;
                        frame = 1 + cycle;
                    }
                    else
                    {
                        int phaseTick = Mathf.Max(0, _betsySubTimer / 8);
                        int[] seq = [1, 2, 3, 4, 3, 4, 3, 2, 1, 2, 3, 4];
                        frame = seq[Mathf.Clamp(phaseTick, 0, seq.Length - 1)];
                    }
                    break;
                }
            default:
                frame = (int)(_betsyAnimClock * 9f) % 5;
                break;
        }
        if (frame != _betsyLastFrame)
        {
            _betsyLastFrame = frame;
            MainSprite.ShowFrame(frame);
        }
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
