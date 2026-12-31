using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

public partial class Boss
{
    // ===== Queen Slime (NPC 657), vanilla 1.4.6.2 AI_121_QueenSlime =====
    private void CaptureQueenSlimeBaseStats()
    {
        if (_queenStatsCaptured) return;
        _queenStatsCaptured = true;
        _queenBaseDamage = ContactDamage;
        _queenBaseDefense = Health?.Defense ?? 0;
    }

    private float QueenSlimeGroundCenterY() =>
        (Player?.GlobalPosition.Y ?? GlobalPosition.Y) + 1.35f;

    private Vector3 FlatTowardPlayer()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return Vector3.Forward;
        Vector3 flat = Player.GlobalPosition - GlobalPosition;
        flat.Y = 0f;
        return flat.LengthSquared() > 0.0001f ? flat.Normalized() : Vector3.Forward;
    }

    private bool QueenSlimeExpertMode() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private int QueenSlimeHazardDamage(int classicBase)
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

    private static string QueenSlimeStateName(int state) => state switch
    {
        0 => "Idle",
        1 => "Reappear",
        2 => "Teleport",
        3 => "Bounce",
        4 => "Slam",
        5 => "GelRing",
        _ => "Idle",
    };

    private void EnterQueenState(int state, string attackName = "")
    {
        _queenState = state;
        _queenStateTimer = 0f;
        _queenSubState = 0;
        _queenHopChargeTicks = 0f;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastQueenSlimeAttack = attackName;
            QueenSlimeAttackCount++;
        }
        if (state is not (1 or 2) && MainSprite != null)
            MainSprite.Scale = Vector3.One;
    }

    private void EnterQueenPhase2()
    {
        _queenPhase2 = true;
        _queenMinionHealthMarker = Health?.CurrentHealth ?? _queenMinionHealthMarker;
        if (CurrentPhaseIndex < 1 && Phases.Length > 1)
        {
            CurrentPhaseIndex = 1;
            OnPhaseChanged(1);
            EmitSignal(SignalName.PhaseChanged, 1, Phases[1].Name);
        }
        EnterQueenState(0);
        _queenStateTimer = 0f;
        if (_queenWingsNode != null) _queenWingsNode.Visible = true;
        if (MainSprite != null) MainSprite.Scale = Vector3.One;
        SoundManager.PlayBossRoar();
    }

    private void SetupQueenSlimeAttachments()
    {
        if (_queenWingsNode != null) return;

        _queenWingsNode = new Node3D { Name = "QueenSlimeWings", Visible = false };
        AddChild(_queenWingsNode);
        var wingRaw = LocalAssets.RawImage("Extra_185");
        if (wingRaw != null && wingRaw.GetHeight() >= 1160)
        {
            for (int frame = 0; frame < 4; frame++)
            {
                var wingImage = wingRaw.GetRegion(new Rect2I(0, frame * 290, 176, 290));
                _queenWingFrames[frame] = ImageTexture.CreateFromImage(wingImage);
            }
            for (int i = 0; i < 2; i++)
            {
                var wingMaterial = new StandardMaterial3D
                {
                    AlbedoTexture = _queenWingFrames[0],
                    AlbedoColor = new Color(1f, 0.78f, 1f, 0.92f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    EmissionEnabled = true,
                    Emission = new Color(0.86f, 0.56f, 1f),
                    EmissionEnergyMultiplier = 0.55f,
                };
                _queenWingMaterials.Add(wingMaterial);
                _queenWingsNode.AddChild(new MeshInstance3D
                {
                    Name = i == 0 ? "WingLeft" : "WingRight",
                    Mesh = new QuadMesh { Size = new Vector2(2.4f, 3.9f) },
                    MaterialOverride = wingMaterial,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(i == 0 ? -2.05f : 2.05f, 0.55f, -0.12f),
                    Scale = new Vector3(i == 0 ? -1f : 1f, 1f, 1f),
                });
            }
        }

        // The 3D Queen Slime model already carries the painted gem; avoid a floating 2D overlay.
        var gemTexture = GetNodeOrNull<Node3D>("Model/Model3D") == null ? LocalAssets.Image("Extra_186") : null;
        if (gemTexture != null)
        {
            var gemMaterial = new StandardMaterial3D
            {
                AlbedoTexture = gemTexture,
                AlbedoColor = Colors.White,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
            };
            _queenGemMesh = new MeshInstance3D
            {
                Name = "QueenSlimeGem",
                Mesh = new QuadMesh { Size = new Vector2(0.85f, 1.1f) },
                MaterialOverride = gemMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 0.18f, -0.45f),
            };
            AddChild(_queenGemMesh);
        }
    }

    private void QueenFlyMovement(float dt)
    {
        if (Player == null) return;
        Vector3 target = Player.GlobalPosition + new Vector3(0f, 5.8f + Mathf.Sin(_queenAnimationClock * 2f) * 0.3f, 0f);
        Vector3 to = target - GlobalPosition;
        Vector3 desired = to.LengthSquared() > 0.0001f
            ? to.Normalized() * Mathf.Min(8.5f, to.Length() * 2.5f)
            : Vector3.Zero;
        _queenVelocity = _queenVelocity.Lerp(desired, 1f - Mathf.Exp(-4f * dt));
        GlobalPosition += _queenVelocity * dt;
    }

    private Vector3 ChooseQueenTeleportSpot()
    {
        Vector3 p = Player?.GlobalPosition ?? GlobalPosition;
        float side = GlobalPosition.X >= p.X ? -1f : 1f;
        float distance = 5.5f + (float)GD.RandRange(0.0, 2.5);
        float zOffset = (float)GD.RandRange(-2.5, 2.5);
        return new Vector3(p.X + side * distance, QueenSlimeGroundCenterY(), p.Z + zOffset);
    }

    /// <summary>Force a Queen Slime AI_121 state (tests/showcase).</summary>
    public void ForceQueenSlimeAttack(string kind)
    {
        if (TypeId != "QueenSlime" || IsDead) return;
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        switch (kind)
        {
            case "Teleport":
                _queenTeleportTarget = ChooseQueenTeleportSpot();
                EnterQueenState(2, "Teleport");
                break;
            case "Bounce":
                EnterQueenState(3, "Bounce");
                break;
            case "Slam":
                EnterQueenState(4, "Slam");
                break;
            case "GelRing":
                EnterQueenState(5, "GelRing");
                break;
            case "Phase2":
                ForceQueenSlimePhase2();
                break;
            case "Idle":
                EnterQueenState(0);
                break;
        }
    }

    /// <summary>Force Queen Slime into phase 2 (wings, flying behavior).</summary>
    public void ForceQueenSlimePhase2()
    {
        if (TypeId != "QueenSlime" || IsDead) return;
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        if (!_queenPhase2) EnterQueenPhase2();
    }

    /// <summary>Spawn a fixed number of royal slime minions and return how many were created.</summary>
    public int ForceQueenSlimeSummonMinions(int count)
    {
        if (TypeId != "QueenSlime" || IsDead) return 0;
        int before = QueenSlimeMinionsSpawned;
        SpawnQueenSlimeMinions(System.Math.Max(0, count));
        return QueenSlimeMinionsSpawned - before;
    }

    private void SpawnQueenSlimeMinions(int count)
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null || MainScene?.Network?.IsClient == true) return;
        for (int i = 0; i < count; i++)
        {
            string kind = GD.RandRange(0, 2) switch
            {
                0 => "Crystal",
                1 => "Bouncy",
                _ => "Heavenly",
            };
            Vector3 offset = new Vector3(
                (GD.Randf() - 0.5f) * 3.4f,
                0.6f + GD.Randf() * 1.4f,
                (GD.Randf() - 0.5f) * 3.4f);
            var minion = spawner.SpawnQueenSlimeMinion(this, kind, GlobalPosition + offset);
            if (minion != null) QueenSlimeMinionsSpawned++;
        }
    }

    private void SpawnQueenSlimeShockwave()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        Vector3 origin = new(GlobalPosition.X, QueenSlimeGroundCenterY() - 1.0f, GlobalPosition.Z);
        var projectile = main.SpawnManager.SpawnHostileProjectile(origin, Vector3.Zero,
            new Color(1f, 0.45f, 0.92f), QueenSlimeHazardDamage(40), 2.8f, 0.55f, Player,
            "Projectile_922", 1, 0.18f, 8f, true);
        if (projectile != null) QueenSlimeShockwavesSpawned++;
    }

    private void SpawnQueenSlimeGelRing()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        int count = _queenPhase2 ? 10 : 6;
        int damage = QueenSlimeHazardDamage(30);
        for (int i = 0; i < count; i++)
        {
            float angle = -i * Mathf.Tau / count;
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            main.SpawnManager.SpawnHostileProjectile(GlobalPosition + Vector3.Up * 0.15f,
                dir * 8.0f, new Color(1f, 0.46f, 0.9f), damage, 0.45f, 3.2f, Player,
                "Projectile_926", 1, 0.035f, 8f, true);
        }
        QueenSlimeGelVolleys++;
    }

    private void TickQueenSlime(float dt)
    {
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;

        int currentHp = Health?.CurrentHealth ?? 0;
        int maxHp = Health?.MaxHealth ?? 1;
        bool justEnteredPhase2 = false;
        if (!_queenPhase2 && currentHp > 0 && currentHp <= maxHp / 2)
        {
            EnterQueenPhase2();
            justEnteredPhase2 = true;
        }

        if (!_queenPhase2)
        {
            Vector3 delta = Player.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            float vertical = Mathf.Abs(GlobalPosition.Y - QueenSlimeGroundCenterY());
            if (horizontal > 14f || vertical > 6f)
                _queenTeleportCharge += 1.5f * dt * 60f;
            else
                _queenTeleportCharge = Mathf.Max(0f, _queenTeleportCharge - dt * 60f);
            if (_queenTeleportCharge >= 300f && _queenState == 0 &&
                Mathf.Abs(_queenVelocity.Y) < 0.01f &&
                GlobalPosition.Y <= QueenSlimeGroundCenterY() + 0.08f)
            {
                _queenTeleportTarget = ChooseQueenTeleportSpot();
                EnterQueenState(2, "Teleport");
                SoundManager.PlayMagic();
            }
        }

        bool immune = false;
        switch (_queenState)
        {
            case 0:
                {
                    if (_queenPhase2)
                    {
                        QueenFlyMovement(dt);
                        _queenStateTimer += dt;
                        if (_queenStateTimer >= 2.0f)
                        {
                            _queenStateTimer = 0f;
                            int next = GD.RandRange(0, 1) == 0 ? 4 : 5;
                            Vector3 playerPos = Player.GlobalPosition;
                            float dxz = new Vector2(playerPos.X - GlobalPosition.X, playerPos.Z - GlobalPosition.Z).Length();
                            if (next == 4 && (playerPos.Y > GlobalPosition.Y + 1.0f || dxz > 7.8f))
                                next = 5;
                            EnterQueenState(next, QueenSlimeStateName(next));
                        }
                    }
                    else
                    {
                        float groundY = QueenSlimeGroundCenterY();
                        if (GlobalPosition.Y > groundY + 0.015f)
                        {
                            _queenVelocity.Y -= 18f * dt;
                            GlobalPosition += _queenVelocity * dt;
                            if (GlobalPosition.Y < groundY)
                            {
                                GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                _queenVelocity.Y = 0f;
                            }
                        }
                        else
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity.Y = 0f;
                            float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            _queenVelocity.X *= decay;
                            _queenVelocity.Z *= decay;
                            GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                            _queenStateTimer += dt;
                            if (_queenStateTimer * 60f > 60f)
                            {
                                _queenStateTimer = 0f;
                                int next = GD.RandRange(0, 2) switch
                                {
                                    0 => 3,
                                    1 => 4,
                                    _ => 5,
                                };
                                EnterQueenState(next, QueenSlimeStateName(next));
                            }
                        }
                    }
                    break;
                }
            case 1:
                {
                    _queenStateTimer += dt;
                    float progress = Mathf.Clamp(_queenStateTimer * 60f / 30f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * (0.5f + progress * 0.5f);
                    if (_queenStateTimer * 60f >= 30f)
                    {
                        if (MainSprite != null) MainSprite.Scale = Vector3.One;
                        EnterQueenState(0);
                    }
                    break;
                }
            case 2:
                {
                    immune = true;
                    _queenStateTimer += dt;
                    float progress = Mathf.Clamp(_queenStateTimer * 60f / 60f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(0.5f, 0.04f, progress);
                    if (_queenStateTimer * 60f >= 60f)
                    {
                        GlobalPosition = _queenTeleportTarget;
                        _queenVelocity = Vector3.Zero;
                        _queenTeleportCharge = 0f;
                        QueenSlimeTeleports++;
                        EnterQueenState(1);
                        if (MainSprite != null) MainSprite.Scale = Vector3.One * 0.5f;
                    }
                    break;
                }
            case 3:
                {
                    float groundY = QueenSlimeGroundCenterY();
                    if (GlobalPosition.Y <= groundY + 0.02f && _queenVelocity.Y <= 0f)
                    {
                        GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                        _queenVelocity.Y = 0f;
                        float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                        _queenVelocity.X *= decay;
                        _queenVelocity.Z *= decay;
                        GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                        _queenHopChargeTicks += 4f * dt * 60f;
                        if (Health != null && Health.CurrentHealth < Health.MaxHealth * 0.66f)
                            _queenHopChargeTicks += 4f * dt * 60f;
                        if (Health != null && Health.CurrentHealth < Health.MaxHealth * 0.33f)
                            _queenHopChargeTicks += 4f * dt * 60f;
                        if (_queenHopChargeTicks >= 0f)
                        {
                            Vector3 flat = FlatTowardPlayer();
                            if (_queenSubState == 3)
                            {
                                _queenVelocity = flat * 8.5f + Vector3.Up * 15f;
                                EnterQueenState(0);
                            }
                            else if (_queenSubState == 2)
                            {
                                _queenVelocity = flat * 8.5f + Vector3.Up * 8.5f;
                                _queenHopChargeTicks = -40f;
                                _queenSubState++;
                            }
                            else
                            {
                                _queenVelocity = flat * 7.5f + Vector3.Up * 11f;
                                _queenHopChargeTicks = -40f;
                                _queenSubState++;
                            }
                        }
                    }
                    else
                    {
                        _queenVelocity.Y -= 20f * dt;
                        Vector3 flat = new(_queenVelocity.X, 0f, _queenVelocity.Z);
                        flat = flat.MoveToward(FlatTowardPlayer() * 6f, 14f * dt);
                        _queenVelocity.X = flat.X;
                        _queenVelocity.Z = flat.Z;
                        GlobalPosition += _queenVelocity * dt;
                        if (GlobalPosition.Y < groundY)
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity.Y = 0f;
                        }
                    }
                    break;
                }
            case 4:
                {
                    if (_queenSubState == 0)
                    {
                        _queenStateTimer += dt;
                        Vector3 target = Player.GlobalPosition + Vector3.Up * 8.6f;
                        Vector3 to = target - GlobalPosition;
                        float distance = to.Length();
                        if (distance > 0.1f)
                        {
                            Vector3 dir = to / distance;
                            GlobalPosition += dir * Mathf.Min(distance, 11f * dt);
                            _queenVelocity = dir * 11f;
                        }
                        else
                        {
                            _queenVelocity = new Vector3(0f, 2f, 0f);
                            GlobalPosition += _queenVelocity * dt;
                        }
                        if (_queenStateTimer * 60f >= 60f)
                        {
                            _queenSubState = 1;
                            _queenStateTimer = 0f;
                            _queenVelocity = new Vector3(0f, 2f, 0f);
                        }
                    }
                    else
                    {
                        _queenStateTimer += dt;
                        int slamTick = Mathf.FloorToInt(_queenStateTimer * 60f + 0.0001f);
                        int delayTicks = _queenPhase2 ? 10 : 30;
                        if (slamTick <= delayTicks)
                        {
                            _queenVelocity *= Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            GlobalPosition += _queenVelocity * dt;
                        }
                        else
                        {
                            float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            _queenVelocity.X *= decay;
                            _queenVelocity.Z *= decay;
                            _queenVelocity.Y = Mathf.Max(-24f, _queenVelocity.Y - 22f * dt);
                            GlobalPosition += _queenVelocity * dt;
                        }
                        float groundY = QueenSlimeGroundCenterY();
                        bool timedOut = _queenPhase2 && slamTick > delayTicks + 120;
                        if (GlobalPosition.Y <= groundY || timedOut)
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity = Vector3.Zero;
                            SpawnQueenSlimeShockwave();
                            SoundManager.PlaySwing();
                            EnterQueenState(0);
                        }
                    }
                    break;
                }
            case 5:
                {
                    if (_queenSubState == 0)
                    {
                        if (_queenPhase2)
                        {
                            QueenFlyMovement(dt);
                            _queenTeleportCharge = 0f;
                        }
                        else
                        {
                            float groundY = QueenSlimeGroundCenterY();
                            if (GlobalPosition.Y > groundY + 0.015f)
                            {
                                _queenVelocity.Y -= 18f * dt;
                                GlobalPosition += _queenVelocity * dt;
                                if (GlobalPosition.Y < groundY)
                                {
                                    GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                    _queenVelocity.Y = 0f;
                                }
                            }
                            else
                            {
                                GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                _queenVelocity.Y = 0f;
                                float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                                _queenVelocity.X *= decay;
                                _queenVelocity.Z *= decay;
                                GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                            }
                        }
                        _queenStateTimer += dt;
                        if (_queenStateTimer * 60f >= 50f)
                        {
                            _queenSubState = 1;
                            _queenStateTimer = 0f;
                        }
                    }
                    else
                    {
                        _queenStateTimer += dt;
                        if (_queenStateTimer * 60f >= 10f)
                        {
                            SpawnQueenSlimeGelRing();
                            EnterQueenState(0);
                        }
                    }
                    break;
                }
        }

        DamageImmune = immune;
        Velocity = Vector3.Zero;

        if (!justEnteredPhase2 && Health != null && Health.CurrentHealth > 0)
        {
            int step = (int)(Health.MaxHealth * (_queenPhase2 ? 0.015f : 0.02f));
            if (Health.CurrentHealth + step < _queenMinionHealthMarker)
            {
                _queenMinionHealthMarker = Health.CurrentHealth;
                SpawnQueenSlimeMinions(GD.RandRange(1, 2));
            }
        }

        UpdateQueenSlimePresentation(dt);
    }

    private void UpdateQueenSlimePresentation(float dt)
    {
        _queenAnimationClock += dt;
        if (_queenWingsNode != null)
        {
            _queenWingsNode.Visible = _queenPhase2;
            if (_queenPhase2)
            {
                _queenWingsClock += dt * 6f;
                int wingFrame = ((int)_queenWingsClock) % 4;
                if (wingFrame != _queenLastWingFrame && _queenWingFrames[wingFrame] != null)
                {
                    _queenLastWingFrame = wingFrame;
                    foreach (var wingMaterial in _queenWingMaterials)
                        wingMaterial.AlbedoTexture = _queenWingFrames[wingFrame];
                }
            }
        }
        if (_queenGemMesh != null)
            _queenGemMesh.Scale = Vector3.One * (1f + Mathf.Sin(_queenAnimationClock * 2.5f) * 0.06f);
        if (MainSprite == null) return;

        float vy = _queenVelocity.Y;
        int frame;
        if (_queenPhase2 && (_queenVelocity.LengthSquared() > 0.2f || _queenState is 0 or 4 or 5))
            frame = 20 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 4 && _queenSubState == 0)
            frame = 4 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 4 && _queenSubState == 1)
            frame = vy > 0f ? 5 : 8 + ((int)(_queenAnimationClock * 12f) % 3);
        else if (_queenState == 3 && vy > 0.5f)
            frame = 4 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 3 && vy < -0.5f)
            frame = 8 + ((int)(_queenAnimationClock * 12f) % 3);
        else if (_queenState == 5)
            frame = 13 + ((int)(_queenAnimationClock * 5f) % 3);
        else if (_queenState == 2)
            frame = 7;
        else if (_queenState == 1)
            frame = (int)(_queenAnimationClock * 8f) % 4;
        else if (_queenPhase2)
            frame = 20 + ((int)(_queenAnimationClock * 10f) % 4);
        else
            frame = (int)(_queenAnimationClock * 6f) % 4;
        if (frame != _queenLastFrame)
        {
            _queenLastFrame = frame;
            MainSprite.ShowFrame(frame);
        }
    }

    /// <summary>
    /// Vanilla 1.4.6.2 RegisterBoss_QueenSlime + RegisterBossTrophies normal drops:
    /// 1/10 trophy in all modes; Classic/Journey: Sparkle Slime Balloon 25-75, 1/7 mask,
    /// one Crystal Assassin armor piece, 1/4 Blade Staff, 1/4 Gelatinous Pillion, 1/3 Hook
    /// of Dissonance. Expert/Master move those into Treasure Bag 4957.
    /// </summary>
    /// <summary>
    /// Vanilla ItemDropDatabase.RegisterBoss_KingSlime: 1/10 trophy in every mode.
    /// NotExpert: SlimySaddle 1/4, KingSlimeMask 1/7, one Ninja piece, SlimeHook 1/3
    /// else SlimeGun, Solidifier, SlimeStaff 1/30. Expert+ uses KingSlimeBossBag 3318.
    /// </summary>
    private void SpawnKingSlimeDrops(Main main)
    {
        if (RollDropChance(10)) SpawnItemDrop("KingSlimeTrophy", 1, "KingSlime");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        if (RollDropChance(4)) SpawnItemDrop("SlimySaddle", 1, "KingSlime");
        if (RollDropChance(7)) SpawnItemDrop("KingSlimeMask", 1, "KingSlime");
        SpawnItemDrop(BossCatalog.KingSlimeNinjaPiece((int)(GD.Randi() % 3u)), 1, "KingSlime");
        if (RollDropChance(3)) SpawnItemDrop("SlimeHook", 1, "KingSlime");
        else SpawnItemDrop("SlimeGun", 1, "KingSlime");
        SpawnItemDrop("Solidifier", 1, "KingSlime");
        if (RollDropChance(30)) SpawnItemDrop("SlimeStaff", 1, "KingSlime");
    }

    private void SpawnQueenSlimeDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("QueenSlimeTrophy", 1, "QueenSlime");
        string difficulty = main.WorldDifficulty;
        if (difficulty is "Expert" or "Master" or "Legendary") return;
        SpawnItemDrop("GelBalloon", GD.RandRange(25, 75), "QueenSlime");
        if (GD.Randi() % 7 == 0) SpawnItemDrop("QueenSlimeMask", 1, "QueenSlime");
        string[] pieces = ["CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings"];
        SpawnItemDrop(pieces[GD.RandRange(0, 2)], 1, "QueenSlime");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("Smolstar", 1, "QueenSlime");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("QueenSlimeMountSaddle", 1, "QueenSlime");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("QueenSlimeHook", 1, "QueenSlime");
    }
}
