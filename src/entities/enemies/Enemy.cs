using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Concrete enemy class. Individual enemy types (Slime, Zombie, etc.) are
/// defined in <see cref="EntityRegistry"/> and share this single class.
/// The <c>TypeId</c> export determines which registry entry to use.
/// Different visuals come from different .tscn files, not different C# classes.
/// </summary>
public partial class Enemy : Entity
{
    private EnemyModel3D? _model3d;
    private StandardMaterial3D? _rainbowSlimeGelMat;
    private int _targetDummyHitDirection = 1;
    private float _targetDummyRecoilTicks;
    public int TargetDummyHitCount { get; private set; }
    public int TargetDummyLastDamage { get; private set; }
    public int TargetDummyAnimationFrame { get; private set; }
    public int TargetDummyHitDirection => _targetDummyHitDirection;
    public float TargetDummyRecoilTicks => _targetDummyRecoilTicks;
    public float TargetDummyTiltRadians { get; private set; }

    private WormChain? _wormChain;
    private WormFamilyDefinition? _wormFamily;
    private Vector3 _wormVelocity;
    private float _wormPhase;
    private bool _isWormSegment;
    private Enemy? _wormParent;

    private bool _palDistressed;
    private bool _palFoxparks;
    private int _palStage;
    private float _palRewardTimer;
    private float _palSoundTimer;
    private float _palAnimClock;
    private bool _palGuardsSpawned;
    private Enemy? _palGuardA;
    private Enemy? _palGuardB;
    private OmniLight3D? _palLight;
    private Enemy? _palGuardTarget;
    private bool _palGuardReleased;

    /// <summary>Set by SpawnManager before AddChild when spawning a trailing worm segment.</summary>
    public WormChain? PendingWormChain { get; set; }
    public Enemy? PendingWormParent { get; set; }

    /// <summary>Set before AddChild for a GoblinArcher guarding a distressed Palworld pal.</summary>
    public Enemy? PendingGuardTarget { get; set; }

    public bool IsPalworldDistressed => _palDistressed;
    public bool IsPalworldFoxparks => _palFoxparks;
    public int PalworldStage => _palStage;
    public bool PalworldRewarded { get; private set; }
    public bool PalworldFloorCheckFailed { get; private set; }
    public string PalworldRewardItemId => _palFoxparks ? "PalworldMinionFoxsparks" : "PalworldMinionCattiva";
    public int PalworldGuardCount => (IsPalGuardActive(_palGuardA) ? 1 : 0) + (IsPalGuardActive(_palGuardB) ? 1 : 0);
    public bool IsGuardingPal =>
        _palGuardTarget != null && !_palGuardReleased && IsPalGuardActive(_palGuardTarget);

    public bool IsWormHead => _wormChain != null && !_isWormSegment;
    public bool IsWormSegment => _isWormSegment;
    /// <summary>Owning boss for summoned minions (Queen Slime 658/659/660).</summary>
    public bosses.Boss? OwnerBoss { get; set; }
    public Enemy? WormParent => _wormParent;
    public int WormChainTotalSegments => _wormChain?.TotalSegmentCount ?? 0;
    public int WormChainTrailingSegments => _wormChain?.TrailingCount ?? 0;
    public float WormChainSpacing => _wormChain?.SpacingWorld ?? 0f;
    public float WormHeadSpeedPxPerTick { get; private set; }
    public float WormHeadAccelPxPerTickSq { get; private set; }
    protected override string DamageCreditTypeId =>
        _isWormSegment && _wormChain != null ? _wormChain.Head.TypeId : TypeId;

    public override void _Ready()
    {
        base._Ready();

        // Add to "enemy" group for easy scene-wide queries
        AddToGroup("enemy");
        if (TypeId is "QueenSlimeMinionBlue" or "QueenSlimeMinionPink" or
            "QueenSlimeMinionPurple")
            AddToGroup("boss_minion");
        if (PendingWormChain != null)
        {
            // Trailing worm segment: position/AI are driven by the head's WormChain,
            // mirroring vanilla aiStyle 6 followers (noTileCollide, dontCountMe).
            _isWormSegment = true;
            _wormChain = PendingWormChain;
            _wormParent = PendingWormParent;
            IsFlying = true;
            CollisionMask = 0;
            if (Ai != null)
            {
                Ai.SetPhysicsProcess(false);
                Ai.SetProcess(false);
            }
            SetPhysicsProcess(false);
        }
        else if (TypeId != "TargetDummy" &&
                 WormChainCatalog.TryGetFamilyForHead(TypeId, out var wormFamily))
        {
            // Vanilla worm head: noTileCollide/behindTiles and AI_006 steering; the
            // trailing chain is spawned deferred to keep entity-container mutation safe.
            _wormFamily = wormFamily;
            IsFlying = true;
            CollisionMask = 0;
            if (Ai != null)
            {
                Ai.SetPhysicsProcess(false);
                Ai.SetProcess(false);
            }
            CallDeferred(nameof(InitializeWormHeadChain));
        }
        if (TypeId is "PalworldCattivaDistressed" or "PalworldFoxsparksDistressed")
            ConfigurePalworldDistressed();
        if (TypeId is "CultistTablet" or "CultistDevote")
            ConfigureAi083();
        if (TypeId == "ExplosiveBunny")
            InitializeAi007CritterRuntime();
        if (TypeId == "TruffleWormDigger")
            ConfigureAi006TruffleDigger();
        if (TypeId == "DD2AttackerTest")
            ConfigureAi104();
        if (PendingGuardTarget != null && GodotObject.IsInstanceValid(PendingGuardTarget))
        {
            _palGuardTarget = PendingGuardTarget;
            if (Ai != null)
            {
                Ai.SetPhysicsProcess(false);
                Ai.SetProcess(false);
            }
        }
        if (TypeId == "TargetDummy")
        {
            // Vanilla NPC 488: immortal target dummy (AI_092 static, no movement/contact,
            // NPC.cs SetDefaults immortal=true).
            Immortal = true;
            MoveSpeed = 0f;
            AggroRange = 0f;
            ContactDamage = 0;
            if (Ai != null)
            {
                Ai.SetPhysicsProcess(false);
                Ai.SetProcess(false);
            }
            Player?.MainScene?.WorldEvents?.RecordBestiarySight("TargetDummy");
        }
        if (TypeId == "GoblinSummoner")
            ConfigureGoblinSummoner();
        if (TypeId is "CursedSkull" or "GiantCursedSkull")
            ConfigureCursedSkull();
        if (TypeId is "ManEater" or "Snatcher" or "Clinger" or "AngryTrapper" or "FungiBulb" or "GiantFungiBulb")
            ConfigureJunglePlant();
        if (TypeId is "Vulture" or "Raven")
            ConfigureVulture();
        if (TypeId is "SkeletonArcher" or "GoblinArcher" or "BoneThrowingSkeleton" or
            "BoneThrowingSkeleton2" or "BoneThrowingSkeleton3" or "BoneThrowingSkeleton4" or
            "GreekSkeleton" or "Salamander" or "Salamander2" or "Salamander3" or "Salamander4" or
            "Salamander5" or "Salamander6" or "Salamander7" or "Salamander8" or "Salamander9" or
            "SkeletonSniper" or "TacticalSkeleton" or "SkeletonCommando" or "IcyMerman" or
            "CultistArcherBlue" or "CultistArcherWhite" or "DrManFly" or "Paladin")
            ConfigureFighterRanged();
        if (TypeId is "Mimic" or "IceMimic")
            ConfigureMimic();
        if (TypeId is "EaterOfSouls" or "Crimera" or "Moth" or "MeteorHead" or "ServantofCthulhu")
            ConfigureEaterOfSouls();
        if (TypeId is "Hornet" or "HornetFatty" or "HornetHoney" or "HornetLeafy" or
            "HornetSpikey" or "HornetStingy" or "MossHornet" or "Bee" or "BeeSmall" or
            "Corruptor")
            ConfigureAi005Bees();
        if (TypeId is "GiantTortoise" or "IceTortoise" or "GiantShelly" or "GiantShelly2")
            ConfigureTortoise();
        if (TypeId is "Herpling" or "Derpling" or "ChatteringTeethBomb")
            ConfigureAi041();
        if (TypeId is "DemonEye" or "WanderingEye" or "CataractEye" or
            "SleepyEye" or "DialatedEye" or "GreenEye" or "PurpleEye" or
            "DemonEyeOwl" or "DemonEyeSpaceship" or "PigronCorruption" or
            "PigronHallow" or "PigronCrimson" or "TheHungryII")
            ConfigureAi002();
        if (TypeId is "Pixie" or "FloatyGross" or "Ghost" or "Reaper" or
            "Gastropod" or "IceElemental" or "IchorSticker")
            ConfigureAi022();
        if (TypeId == "AngryNimbus")
            ConfigureAngryNimbus();
        if (TypeId is "Sharkron" or "Sharkron2")
            ConfigureSharkron();
        if (TypeId == "LostGirl")
            ConfigureLostGirl();
        if (TypeId is "Unicorn" or "Wolf" or "Tumbleweed")
            ConfigureAi026();
        if (TypeId is "DesertGhoul" or "DesertGhoulCorruption" or
            "DesertGhoulCrimson" or "DesertGhoulHallow")
            ConfigureAi003Ghoul();
        if (TypeId is "SpikeBall" or "BlazingWheel")
            ConfigureDungeonHazards();
        if (TypeId == "Dandelion")
            ConfigureAi119Dandelion();
        if (TypeId == "Antlion")
            ConfigureAntlion();
        if (TypeId == "WaterBoltMimic")
            ConfigureWaterBoltMimic();
        if (TypeId == "StatueMimic")
            ConfigureAi126StatueMimic();
        if (TypeId == "BoundTownSlimePurple")
            ConfigureAi125ClumsySlimeBalloon();
        if (TypeId is "Goldfish" or "GoldGoldfish" or "Pupfish" or "Dolphin" or
            "Pufferfish" or "Orca" or "Piranha" or "CorruptGoldfish" or
            "CrimsonGoldfish" or "BloodFeeder" or "Shark" or "AnglerFish" or
            "Arapaima")
            ConfigureFishAi016();
        if (TypeId == "GraniteFlyer")
            ConfigureGraniteFlyer();
        if (TypeId is "WallCreeperWall" or "JungleCreeperWall" or "BlackRecluseWall" or
            "BloodCrawlerWall" or "DesertScorpionWall")
            ConfigureWallCreeperAi040();
        if (TypeId is "ShadowFlameApparition" or "AncientCultistSquidhead")
            ConfigureAi086();
        if (TypeId is "SandShark" or "SandsharkCorrupt" or "SandsharkCrimson" or
            "SandsharkHallow")
            ConfigureAi103SandShark();
        if (TypeId == "SolarGoop")
            ConfigureAi099SolarGoop();
        if (TypeId == "SandElemental")
            ConfigureAi102SandElemental();
        if (TypeId is "BigMimicCorruption" or "BigMimicCrimson" or
            "BigMimicHallow" or "BigMimicJungle")
            ConfigureAi087BigMimic();
        if (TypeId == "WindyBalloon")
            ConfigureAi113WindyBalloon();
        if (TypeId is "CursedHammer" or "EnchantedSword" or "CrimsonAxe")
            ConfigureSwordProjectile();
        if (TypeId == "DungeonSpirit")
            ConfigureDungeonSpirit();
        if (TypeId is "FlyingFish" or "FlyingAntlion" or "GiantFlyingAntlion" or
            "EyeballFlyingFish")
            ConfigureFlyingProwler();
        if (TypeId is "BlueJellyfish" or "PinkJellyfish" or "GreenJellyfish" or "BloodJelly" or
            "Squid" or "FungoFish")
            ConfigureJellyfish();
        if (TypeId == "Drippler")
            ConfigureDrippler();
        if (TypeId is "DarkCaster" or "Tim" or "FireImp" or "GoblinSorcerer" or
            "RuneWizard" or "RaggedCaster" or "RaggedCasterOpenCoat" or
            "Necromancer" or "NecromancerArmored" or "DiabolistRed" or
            "DiabolistWhite" or "DesertDjinn" or "LibrarianSkeleton")
            ConfigureCaster();
        if (TypeId is "BurningSphere" or "WaterSphere" or "ChaosBall" or "ChaosBallTim")
            ConfigureHomingShot();
        if (TypeId is "VileSpit" or "VileSpitEaterOfWorlds")
            ConfigureAi009VileSpit();
        if (TypeId == "DeadlySphere")
            ConfigureAi085();
        if (TypeId is "FungiSpore" or "Spore")
            ConfigureFungalSpore();
        if (TypeId is "Demon" or "VoodooDemon" or "Harpy" or "RedDevil" or "CaveBat" or
            "JungleBat" or "Hellbat" or "GiantBat" or "Slimer" or "IlluminantBat" or
            "IceBat" or "Lavabat" or "GiantFlyingFox" or "SporeBat" or "VampireBat" or
            "FlyingSnake" or "QueenSlimeMinionPurple")
            ConfigureDemon();
        if (ResolveAi001SlimeKind(TypeId) != Ai001SlimeKind.None)
            ConfigureAi001Slime();
        if (ResolveAi003FighterProfile(TypeId).Valid)
            ConfigureAi003Fighter();
        ApplySlimeTint();
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_sharkronActive)
            ApplySharkronVisualAlpha();
        if (TypeId == "RainbowSlime")
            BindRainbowSlimeGelMaterial();
        SetProcess(TypeId == "TargetDummy" || _palDistressed || TypeId == "RainbowSlime");
    }

    private void InitializeWormHeadChain()
    {
        if (_isWormSegment || _wormFamily == null || _wormChain != null ||
            IsDead || !IsInsideTree() || IsQueuedForDeletion())
            return;
        var chain = new WormChain(this, _wormFamily);
        _wormChain = chain;
        chain.Initialize();
    }

    // ===== Vanilla NPC 695/696 Palworld distressed pals (AI_127_Pal) =====

    private void ConfigurePalworldDistressed()
    {
        _palDistressed = true;
        _palFoxparks = TypeId == "PalworldFoxsparksDistressed";
        // NPC.SetDefaults 695/696 (1.4.6.2): friendly, 250 HP, 0 DEF, 0 DMG, 0.5 KB resist.
        MoveSpeed = 0f;
        AggroRange = 0f;
        ContactDamage = 0;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
        if (HitCollider != null)
            HitCollider.Shape = new BoxShape3D { Size = new Vector3(0.56f, 0.56f, 0.56f) };
        _palSoundTimer = (float)GD.RandRange(10.0, 30.0);
        if (_palFoxparks)
        {
            _palLight = new OmniLight3D
            {
                Name = "PalworldFoxparksLight",
                LightColor = new Color(0.5f, 0.3f, 0.1f),
                LightEnergy = 1.2f,
                OmniRange = 5.0f,
                ShadowEnabled = false,
            };
            AddChild(_palLight);
        }
        CallDeferred(nameof(InitializePalworldDistressed));
    }

    private void InitializePalworldDistressed()
    {
        if (!_palDistressed || IsDead || !IsInsideTree() || IsQueuedForDeletion() || _palGuardsSpawned)
            return;
        _palGuardsSpawned = true;
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        var points = spawner.FindPalworldGuardSpawnPoints(GlobalPosition);
        if (points == null || points.Count != 2)
        {
            // Vanilla AI_127_Pal CheckFloor2 failure: life=0, HitEffect, active=false;
            // no guards spawn and no reward is granted.
            PalworldFloorCheckFailed = true;
            QueueFree();
            return;
        }
        _palGuardA = spawner.SpawnPalworldGuardAt(this, points[0]);
        _palGuardB = spawner.SpawnPalworldGuardAt(this, points[1]);
        if (_palGuardA == null || _palGuardB == null)
        {
            if (IsPalGuardActive(_palGuardA)) _palGuardA!.QueueFree();
            if (IsPalGuardActive(_palGuardB)) _palGuardB!.QueueFree();
            PalworldFloorCheckFailed = true;
            QueueFree();
        }
    }

    private static bool IsPalGuardActive(Enemy? guard) =>
        guard != null && GodotObject.IsInstanceValid(guard) && !guard.IsDead && !guard.IsQueuedForDeletion();

    private void PlayPalDistressedSound(string kind)
    {
        // Vanilla NPC.cs AI_127_Pal plays SoundID.PalCattivaPain/Joy or
        // PalFoxparksPain/Joy through SoundEngine.PlaySound(LegacySoundStyle):
        // style volume 0.35, no pitch variance.
        bool joy = kind == "joy";
        string field = _palFoxparks
            ? (joy ? "PalFoxparksJoy" : "PalFoxparksPain")
            : (joy ? "PalCattivaJoy" : "PalCattivaPain");
        SoundManager.PlaySoundIdStyle(field, GlobalPosition);
    }

    private void TickPalworldDistressed(float dt)
    {
        if (IsDead || dt <= 0f) return;
        // AI_127_Pal: velocity.X *= 0.93f each tick, then snap |X|<0.1px/tick to 0.
        float drag = Mathf.Pow(0.93f, dt * 60f);
        float vx = Velocity.X * drag;
        if (Mathf.Abs(vx) < 0.1f * 0.03125f * 60f) vx = 0f;
        Velocity = new Vector3(vx, Velocity.Y, Velocity.Z);
        if (_palStage == 0)
        {
            _palSoundTimer -= dt;
            if (_palSoundTimer <= 0f)
            {
                _palSoundTimer = (float)GD.RandRange(10.0, 30.0);
                PlayPalDistressedSound("pain");
            }
            if (_palGuardsSpawned && !IsPalGuardActive(_palGuardA) && !IsPalGuardActive(_palGuardB))
                _palStage = 1;
        }
        else if (_palStage == 1)
        {
            if (Player != null && GodotObject.IsInstanceValid(Player) &&
                GlobalPosition.DistanceTo(Player.GlobalPosition) < 100f * 0.03125f)
            {
                _palStage = 2;
                _palRewardTimer = 2f; // vanilla ai[1] >= 120 ticks
                PlayPalDistressedSound("joy");
            }
        }
        else if (_palStage == 2)
        {
            _palRewardTimer -= dt;
            if (_palRewardTimer <= 0f)
            {
                PalworldRewarded = true;
                if (Player?.MainScene?.Network?.IsClient != true)
                    Player?.MainScene?.SpawnManager?.SpawnDroppedItem(
                        PalworldRewardItemId, 1, GlobalPosition + Vector3.Up * 0.25f);
                QueueFree();
            }
        }
    }

    private void UpdatePalworldDistressedVisual(float dt)
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite == null) return;
        _palAnimClock += dt;
        if (_palFoxparks)
        {
            // NPC 696: 24-frame baked strip [idle 0..7 | waiting 8..15 | reward 16..23].
            int baseFrame = _palStage == 0 ? 0 : _palStage == 1 ? 8 : 16;
            float fps = _palStage == 0 ? 10f : 4f;
            sprite.ShowFrame(baseFrame + (int)(_palAnimClock * fps) % 8);
        }
        else
        {
            // NPC 695: 3-frame sheet, ai[0] 0 -> 0, 1 -> 2, 2 -> 1.
            sprite.ShowFrame(_palStage == 0 ? 0 : _palStage == 1 ? 2 : 1);
        }
        if (_palLight != null && GodotObject.IsInstanceValid(_palLight))
            _palLight.LightEnergy = 1.1f + Mathf.Sin(_palAnimClock * 4f) * 0.15f;
    }

    /// <summary>Release a guarding GoblinArcher into its normal chase AI (hit or player within 200 px).</summary>
    public void ReleasePalworldGuard()
    {
        if (_palGuardReleased) return;
        _palGuardReleased = true;
        _palGuardTarget = null;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(true);
            Ai.SetProcess(true);
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        if (_palGuardTarget != null)
            ReleasePalworldGuard();
        if (_casterActive)
            _casterHitResetPending = true;
        if (_fish016Active)
            _fish016JustHit = true;
        if (_palDistressed)
            PlayPalDistressedSound("pain");
        if (_ai083Active && _ai083Kind == Ai083ActorKind.Devotee)
            _ai083JustHit = true;
        if (TypeId is "CultistDevote" or "CultistArcherBlue" or "CultistArcherWhite")
            NotifyAi083LinkedMasterHit();
        if (_ai026Kind != Ai026Kind.None)
            _ai026JustHit = true;
        if (_ai003GhoulActive)
            _ai003GhoulJustHit = true;
        if (_waterBoltMimicActive)
            _waterBoltMimicJustHit = true;
        if (_giantCursedSkull)
        {
            // Vanilla NPC.cs AI_010 type 289: justHit clears ai[2] and ai[3].
            _cursedSkullState.ChargeTimer = 0f;
            _cursedSkullState.ChargeMode = 0f;
        }
        if (_junglePlantActive &&
            _junglePlantTypeId is "Clinger" or "GiantFungiBulb")
        {
            // Vanilla NPC.cs AI_013 type 101/260: justHit clears localAI[0].
            _junglePlantShotCounter = 0f;
        }
        if (_vultureActive)
            _vultureDamaged = true;
        if (_fighterRangedActive)
        {
            // Vanilla AI_003 archer justHit: ai[1] = 30, ai[2] = 0.
            _fighterAttackCooldown = FighterRangedHitCooldownTicks;
            _fighterAttackDirection = 0;
            float scale = FighterRangedPixel * 60f;
            _fighterVelocityPxPerTick = new Vector3(Velocity.X / scale, 0f, Velocity.Z / scale);
        }
        if (_dripplerActive)
        {
            // Vanilla AI_022 justHit clears ai[2]; Entity knockback is folded into AI velocity.
            _dripplerState.Cycle = 0f;
            float scale = DripplerPixel * 60f;
            _dripplerState.HorizontalVelocityPx += new Vector3(Velocity.X / scale, 0f, Velocity.Z / scale);
            _dripplerState.VerticalVelocityPx += -Velocity.Y / scale;
            Velocity = Vector3.Zero;
        }
        if (_mimicActive)
        {
            // Entity knockback is folded into AI_025 velocity (awake condition also sees it).
            float scale = MimicPixel * 60f;
            _mimicState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_eaterOfSoulsActive)
        {
            float scale = EaterOfSoulsPixel * 60f;
            _eaterOfSoulsState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai005BeesActive)
        {
            float scale = Ai005BeePixel * 60f;
            _ai005BeeState.VelocityPx += Velocity / scale;
            _ai005BeeJustHit = true;
            Velocity = Vector3.Zero;
        }
        if (_tortoiseActive)
        {
            // Entity knockback is folded into AI_039 velocity; justHit resets state/counter.
            float scale = TortoisePixel * 60f;
            _tortoiseState.VelocityPx += Velocity / scale;
            _tortoiseJustHit = true;
            Velocity = Vector3.Zero;
        }
        if (_ai041Active)
        {
            float scale = Ai041Pixel * 60f;
            _ai041State.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai002Active)
        {
            float scale = Ai002Pixel * 60f;
            _ai002State.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai022Active)
        {
            float scale = Ai022Pixel * 60f;
            _ai022State.VelocityPx += Velocity / scale;
            _ai022State.Cycle = 0f;
            _ai022JustHit = true;
            Velocity = Vector3.Zero;
        }
        if (_angryNimbusActive)
        {
            float scale = AngryNimbusPixel * 60f;
            _angryNimbusState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_swordProjectileActive)
        {
            _swordProjectileJustHit = true;
            float scale = SwordProjectilePixel * 60f;
            _swordProjectileState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_dungeonSpiritActive)
        {
            float scale = DungeonSpiritPixel * 60f;
            _dungeonSpiritState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_flyingProwlerActive)
        {
            float scale = FlyingProwlerPixel * 60f;
            _flyingProwlerState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_jellyfishActive)
        {
            float scale = JellyfishPixel * 60f;
            _jellyfishState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_graniteFlyerActive)
        {
            float scale = GraniteFlyerPixel * 60f;
            _graniteFlyerState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
            _graniteFlyerJustHit = true;
        }
        if (_wallCreeperAi040Active)
        {
            float scale = WallCreeperPixel * 60f;
            _wallCreeperState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
            _wallCreeperJustHit = true;
        }
        if (_ai103SandSharkActive)
        {
            float scale = Ai103Pixel * 60f;
            _ai103SandSharkState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai099SolarGoopActive)
        {
            float scale = Ai099Pixel * 60f;
            _ai099State.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai102SandElementalActive)
        {
            float scale = Ai102Pixel * 60f;
            _ai102State.VelocityPx += Velocity / scale;
            _ai102JustHit = true;
            Velocity = Vector3.Zero;
        }
        if (_ai087Active)
        {
            float scale = Ai087Pixel * 60f;
            _ai087State.VelocityPx += Velocity / scale;
            _ai087JustHit = true;
            Velocity = Vector3.Zero;
        }
        if (_ai113Active)
        {
            float scale = Ai113Pixel * 60f;
            _ai113State.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai001Active)
        {
            float scale = Ai001SlimePixel * 60f;
            _ai001State.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_ai003FighterActive)
        {
            float scale = Ai003FighterPixel * 60f;
            _ai003FighterState.VelocityPx += Velocity / scale;
            _ai003FighterJustHit = true;
            Velocity = Vector3.Zero;
        }
        if (TypeId == "TargetDummy")
        {
            TargetDummyHitCount++;
            TargetDummyLastDamage = amount;
            _targetDummyHitDirection = knockbackDir.X < 0f ? -1 : 1;
            _targetDummyRecoilTicks = Mathf.Clamp(amount, 20, 120);
            UpdateTargetDummyFrame();
            return;
        }
        base.OnDamage(amount, knockbackDir, knockbackForce);
    }

    public override void OnDeath()
    {
        if (TypeId == "ExplosiveBunny")
            SpawnExplosiveBunnyDeathExplosion();
        if (_ai125Active)
        {
            // Vanilla NPC 686 death: pop sound/gore and Transform(680)
            // TownSlimePurple without normal loot/kill credit.
            HandleAi125Pop();
            return;
        }
        if (_isWormSegment)
        {
            // Vanilla body/tail segments have realLife pointing at the head, so they
            // never roll loot or global kill credit; they only propagate the chain death.
            _wormChain?.OnMemberDied(this);
            QueueFree();
            return;
        }
        if (_sharkronActive && _sharkronCrashDeath)
        {
            // Vanilla AI_071 crash: HitEffect + active=false without normal loot/kill credit.
            (GetTree()?.CurrentScene as Main)?.Network?.NotifyEntityDied(this);
            QueueFree();
            return;
        }
        if (_palDistressed)
        {
            if (IsPalGuardActive(_palGuardA)) _palGuardA!.ReleasePalworldGuard();
            if (IsPalGuardActive(_palGuardB)) _palGuardB!.ReleasePalworldGuard();
        }
        if (_ai113Active)
            ReleaseAi113SlaveOnDeath();
        if (_ai001Active)
            AppendAi001BodyItemDrop();
        if (TypeId == "RockGolem" &&
            (WorldPlan.GetGoodWorld || RockGolemGoodWorldSpawnOverrideForTest))
            SpawnAi003RockGolemGoodWorldBoulder();
        _wormChain?.OnMemberDied(this);
        base.OnDeath();
    }

    public override void _ExitTree()
    {
        var chain = _wormChain;
        if (_ai113Active)
            ReleaseAi113SlaveOnExitTree();
        base._ExitTree();
        chain?.OnMemberExitTree(this);
    }

    private void UpdateTargetDummyFrame()
    {
        int frame = 0;
        if (_targetDummyRecoilTicks > 0f)
        {
            int frameDuration = _targetDummyHitDirection < 0 ? 4 : 6;
            frame = (int)Mathf.Ceil(_targetDummyRecoilTicks / frameDuration);
            if (frame > 0 && _targetDummyHitDirection > 0) frame += 5;
            frame = Mathf.Clamp(frame, 0, 10);
        }
        TargetDummyAnimationFrame = frame;
        GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?.ShowFrame(frame);
    }

    private void UpdateTargetDummyVisual(float dt)
    {
        if (_targetDummyRecoilTicks > 0f)
        {
            _targetDummyRecoilTicks = Mathf.Max(0f, _targetDummyRecoilTicks - dt * 60f);
            UpdateTargetDummyFrame();
        }
        TargetDummyTiltRadians = (_targetDummyHitDirection < 0 ? 1f : -1f) *
            (_targetDummyRecoilTicks / 120f) * 0.35f;
        _model3d?.SetTargetDummyRecoil(TargetDummyTiltRadians);
    }

    private void ApplyEnemySprite()
    {
        var hd = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (TypeId is "PalworldCattivaDistressed" or "PalworldFoxsparksDistressed")
        {
            if (hd == null)
            {
                hd = new Hd2dSprite { Name = "Hd2dSprite" };
                AddChild(hd);
            }
            bool fox = TypeId == "PalworldFoxsparksDistressed";
            float pixel = fox ? 0.028f : 0.030f;
            hd.SpriteName = fox ? "NPC_696_Distressed" : "NPC_695";
            hd.TotalFrames = fox ? 24 : 3;
            hd.SheetColumns = 1;
            hd.SheetRows = fox ? 24 : 3;
            hd.ColumnMajorFrames = false;
            hd.IdleFrame = 0;
            hd.WalkStartFrame = 0;
            hd.WalkFrameCount = 0;
            hd.AnimationFps = 0f;
            hd.AlwaysAnimate = false;
            hd.PixelWorldSize = pixel;
            hd.BottomOffsetY = -(fox ? 46f : 38f) * pixel * 0.5f;
            hd.Rebuild();
            return;
        }
        bool goblin = TypeId.StartsWith("Goblin", System.StringComparison.Ordinal);
        (string sprite, int frames, float pixelSize, float bottomOffset)? visual = TypeId switch
        {
            "GoblinThief" => ("NPC_27", 16, 0.041f, -0.95f),
            "GoblinWarrior" => ("NPC_28", 16, 0.041f, -0.95f),
            "GoblinArcher" => ("NPC_111", 21, 0.041f, -0.95f),
            "GoblinSorcerer" => ("NPC_29", 3, 0.041f, -0.95f),
            "GoblinSummoner" => ("NPC_471", 20, 0.041f, -0.95f),
            "GoblinScout" => ("NPC_73", 16, 0.041f, -0.95f),
            "GoblinPeon" => ("NPC_26", 16, 0.041f, -0.95f),
            "Vampire" => ("NPC_159", 15, 0.041f, -0.95f),
            "Frankenstein" => ("NPC_162", 15, 0.041f, -0.95f),
            "SwampThing" => ("NPC_166", 13, 0.041f, -0.95f),
            "Eyezor" => ("NPC_251", 3, 0.044f, -0.95f),
            "Reaper" => ("NPC_253", 3, 0.044f, -0.95f),
            "Butcher" => ("NPC_460", 16, 0.036f, -0.95f),
            "CreatureFromTheDeep" => ("NPC_461", 21, 0.037f, -0.95f),
            "Fritz" => ("NPC_462", 9, 0.041f, -0.95f),
            "Nailhead" => ("NPC_463", 16, 0.041f, -0.95f),
            "Psycho" => ("NPC_466", 18, 0.033f, -0.95f),
            "DeadlySphere" => ("NPC_467", 13, 0.037f, -0.95f),
            "DrManFly" => ("NPC_468", 20, 0.041f, -0.95f),
            "ThePossessed" => ("NPC_469", 12, 0.035f, -0.95f),
            "Mothron" => ("NPC_477", 6, 0.016f, -0.95f),
            "TheGroom" => ("NPC_53", 3, 0.041f, -0.95f),
            "TheBride" => ("NPC_536", 3, 0.041f, -0.95f),
            "Clown" => ("NPC_109", 12, 0.030f, -0.95f),
            "Antlion" => ("NPC_69", 5, 0.045f, -0.85f),
            "Vulture" => ("NPC_61", 6, 0.033f, -0.85f),
            "ManEater" => ("NPC_43", 3, 0.041f, -0.95f),
            "Snatcher" => ("NPC_56", 3, 0.041f, -0.95f),
            "JungleBat" => ("NPC_51", 5, 0.045f, -0.55f),
            "SpikedJungleSlime" => ("NPC_204", 2, 0.05f, -0.55f),
            "ToxicSludge" => ("NPC_141", 3, 0.041f, -0.65f),
            "IceSlime" => ("NPC_147", 2, 0.055f, -0.55f),
            "SpikedIceSlime" => ("NPC_184", 2, 0.05f, -0.55f),
            "IceBat" => ("NPC_150", 4, 0.038f, -0.65f),
            "SnowFlinx" => ("NPC_185", 12, 0.045f, -0.65f),
            "Wolf" => ("NPC_155", 13, 0.03f, -0.8f),
            "ArmoredViking" => ("NPC_197", 15, 0.041f, -0.95f),
            "IcyMerman" => ("NPC_206", 20, 0.036f, -0.95f),
            "Corruptor" => ("NPC_94", 3, 0.028f, -0.9f),
            "Clinger" => ("NPC_101", 5, 0.038f, -0.7f),
            "Herpling" => ("NPC_174", 5, 0.038f, -0.75f),
            "FaceMonster" => ("NPC_181", 16, 0.041f, -0.95f),
            "FloatyGross" => ("NPC_182", 5, 0.03f, -0.9f),
            "Crimslime" => ("NPC_183", 2, 0.06f, -0.55f),
            "BloodCrawler" => ("NPC_239", 5, 0.036f, -0.55f),
            "RainbowSlime" => ("NPC_244", 4, 0.038f, -0.55f),
            "MotherSlime" => ("NPC_16", 2, 0.06f, -0.55f),
            "AngryBones" => ("NPC_31", 15, 0.041f, -0.95f),
            "DarkCaster" => ("NPC_32", 6, 0.041f, -0.95f),
            "CursedSkull" => ("NPC_34", 3, 0.05f, -0.55f),
            "SkeletonArcher" => ("NPC_110", 20, 0.038f, -0.95f),
            "LavaSlime" => ("NPC_59", 2, 0.055f, -0.55f),
            "Hellbat" => ("NPC_60", 5, 0.045f, -0.65f),
            "Demon" => ("NPC_62", 5, 0.033f, -0.95f),
            "VoodooDemon" => ("NPC_66", 5, 0.028f, -0.95f),
            "Harpy" => ("NPC_48", 6, 0.040f, -0.95f),
            "FireImp" => ("NPC_24", 10, 0.041f, -0.95f),
            "CaveBat" => ("NPC_49", 5, 0.045f, -0.55f),
            "Mimic" => ("NPC_85", 18, 0.045f, -0.60f),
            "Medusa" => ("NPC_480", 25, 0.041f, -0.95f),
            "GreekSkeleton" => ("NPC_481", 19, 0.041f, -0.95f),
            "GraniteGolem" => ("NPC_482", 20, 0.041f, -0.95f),
            "Skeleton" => ("NPC_21", 15, 0.041f, -0.95f),
            "Hornet" => ("NPC_42", 3, 0.041f, -0.65f),
            "Piranha" => ("NPC_58", 6, 0.041f, -0.55f),
            "BlueJellyfish" => ("NPC_63", 7, 0.040f, -0.65f),
            "Shark" => ("NPC_65", 4, 0.036f, -0.65f),
            "Crab" => ("NPC_67", 8, 0.045f, -0.55f),
            "WallCreeper" => ("NPC_164", 5, 0.041f, -0.75f),
            "WallCreeperWall" => ("NPC_164", 5, 0.041f, -0.75f),
            "UndeadViking" => ("NPC_167", 15, 0.041f, -0.95f),
            "ArmedZombie" => ("NPC_430", 7, 0.041f, -0.95f),
            "BoneThrowingSkeleton" => ("NPC_449", 19, 0.041f, -0.95f),
            "BloodZombie" => ("NPC_489", 9, 0.041f, -0.95f),
            "Drippler" => ("NPC_490", 8, 0.040f, -0.65f),
            "GiantTortoise" => ("NPC_153", 8, 0.032f, -0.8f),
            "IceTortoise" => ("NPC_154", 8, 0.032f, -0.8f),
            "IceGolem" => ("NPC_243", 15, 0.028f, -0.95f),
            "IceElemental" => ("NPC_169", 4, 0.041f, -0.95f),
            "Pixie" => ("NPC_75", 4, 0.041f, -0.6f),
            "ChaosElemental" => ("NPC_120", 15, 0.041f, -0.95f),
            "EnchantedSword" => ("NPC_84", 6, 0.028f, -0.9f),
            "IlluminantBat" => ("NPC_137", 4, 0.045f, -0.65f),
            "IlluminantSlime" => ("NPC_138", 2, 0.055f, -0.55f),
            "Gastropod" => ("NPC_122", 11, 0.04f, -0.7f),
            "Moth" => ("NPC_205", 3, 0.028f, -0.85f),
            "MossHornet" => ("NPC_176", 2, 0.04f, -0.7f),
            "Bee" => ("NPC_210", 4, 0.05f, -0.5f),
            "Derpling" => ("NPC_177", 3, 0.03f, -0.95f),
            "JungleCreeper" => ("NPC_236", 5, 0.032f, -0.55f),
            "MushiLadybug" => ("NPC_258", 6, 0.041f, -0.75f),
            "AnomuraFungus" => ("NPC_257", 5, 0.04f, -0.75f),
            "FungiBulb" => ("NPC_259", 4, 0.045f, -0.65f),
            "FungoFish" => ("NPC_256", 4, 0.041f, -0.7f),
            "SporeBat" => ("NPC_634", 5, 0.045f, -0.65f),
            "SporeSkeleton" => ("NPC_635", 16, 0.041f, -0.95f),
            "IchorSticker" => ("NPC_268", 4, 0.028f, -0.85f),
            "CrimsonAxe" => ("NPC_179", 5, 0.03f, -0.9f),
            "CursedHammer" => ("NPC_83", 6, 0.026f, -0.9f),
            "ShadowFlameApparition" => ("NPC_472", 6, 0.04f, -0.75f),
            "ArmoredSkeleton" => ("NPC_77", 15, 0.041f, -0.95f),
            "RuneWizard" => ("NPC_172", 3, 0.038f, -0.95f),
            "Paladin" => ("NPC_290", 12, 0.033f, -0.95f),
            "SkeletonCommando" => ("NPC_293", 20, 0.038f, -0.95f),
            "TacticalSkeleton" => ("NPC_292", 21, 0.038f, -0.95f),
            "SkeletonSniper" => ("NPC_291", 21, 0.035f, -0.95f),
            "Necromancer" => ("NPC_283", 3, 0.041f, -0.95f),
            "RaggedCaster" => ("NPC_281", 3, 0.041f, -0.95f),
            "GiantCursedSkull" => ("NPC_289", 6, 0.04f, -0.8f),
            "IceMimic" => ("NPC_629", 6, 0.045f, -0.8f),
            "Lihzahrd" => ("NPC_198", 16, 0.041f, -0.95f),
            "FlyingSnake" => ("NPC_226", 4, 0.033f, -0.85f),
            "GiantFlyingFox" => ("NPC_152", 4, 0.036f, -0.75f),
            "Werewolf" => ("NPC_104", 16, 0.041f, -0.95f),
            "WanderingEye" => ("NPC_133", 4, 0.04f, -0.7f),
            "PigronCorruption" => ("NPC_170", 14, 0.032f, -0.9f),
            "PigronHallow" => ("NPC_171", 14, 0.032f, -0.9f),
            "PigronCrimson" => ("NPC_180", 14, 0.032f, -0.9f),
            "PinkJellyfish" => ("NPC_64", 7, 0.04f, -0.6f),
            "AnglerFish" => ("NPC_102", 6, 0.04f, -0.7f),
            "GreenJellyfish" => ("NPC_103", 7, 0.04f, -0.6f),
            "SeaSnail" => ("NPC_220", 2, 0.045f, -0.5f),
            "Squid" => ("NPC_221", 8, 0.04f, -0.6f),
            "FlyingFish" => ("NPC_224", 4, 0.045f, -0.6f),
            "DungeonSlime" => ("NPC_71", 2, 0.055f, -0.55f),
            "RustyArmoredBonesAxe" => ("NPC_269", 15, 0.041f, -0.95f),
            "RustyArmoredBonesFlail" => ("NPC_270", 15, 0.041f, -0.95f),
            "RustyArmoredBonesSword" => ("NPC_271", 15, 0.041f, -0.95f),
            "RustyArmoredBonesSwordNoArmor" => ("NPC_272", 15, 0.041f, -0.95f),
            "BlueArmoredBones" => ("NPC_273", 15, 0.041f, -0.95f),
            "BlueArmoredBonesMace" => ("NPC_274", 15, 0.041f, -0.95f),
            "HellArmoredBones" => ("NPC_277", 15, 0.041f, -0.95f),
            "HellArmoredBonesSpikeShield" => ("NPC_278", 15, 0.041f, -0.95f),
            "DiabolistRed" => ("NPC_285", 3, 0.041f, -0.95f),
            "DiabolistWhite" => ("NPC_286", 3, 0.041f, -0.95f),
            "BoneLee" => ("NPC_287", 16, 0.041f, -0.95f),
            "DungeonSpirit" => ("NPC_288", 3, 0.045f, -0.75f),
            "AngryBonesBig" => ("NPC_294", 16, 0.041f, -0.95f),
            "AngryBonesBigMuscle" => ("NPC_295", 15, 0.041f, -0.95f),
            "AngryBonesBigHelmet" => ("NPC_296", 15, 0.041f, -0.95f),
            "Mummy" => ("NPC_78", 16, 0.041f, -0.95f),
            "DarkMummy" => ("NPC_79", 16, 0.041f, -0.95f),
            "LightMummy" => ("NPC_80", 16, 0.041f, -0.95f),
            "UndeadMiner" => ("NPC_44", 15, 0.041f, -0.95f),
            "DoctorBones" => ("NPC_52", 3, 0.041f, -0.95f),
            "GiantBat" => ("NPC_93", 4, 0.045f, -0.65f),
            "Lavabat" => ("NPC_151", 4, 0.045f, -0.65f),
            "RedDevil" => ("NPC_156", 5, 0.034f, -0.95f),
            "VampireBat" => ("NPC_158", 4, 0.045f, -0.65f),
            "AngryTrapper" => ("NPC_175", 3, 0.041f, -0.95f),
            "BlackRecluse" => ("NPC_163", 8, 0.036f, -0.7f),
            "PossessedArmor" => ("NPC_140", 15, 0.041f, -0.95f),
            "ZombieRaincoat" => ("NPC_223", 3, 0.041f, -0.95f),
            "CorruptBunny" => ("NPC_47", 7, 0.045f, -0.65f),
            "CorruptGoldfish" => ("NPC_57", 6, 0.045f, -0.55f),
            "CorruptPenguin" => ("NPC_168", 12, 0.04f, -0.65f),
            "CrimsonBunny" => ("NPC_464", 7, 0.045f, -0.65f),
            "CrimsonGoldfish" => ("NPC_465", 6, 0.045f, -0.55f),
            "CrimsonPenguin" => ("NPC_470", 12, 0.04f, -0.65f),
            "ZombieMushroom" => ("NPC_254", 3, 0.041f, -0.95f),
            "ZombieMushroomHat" => ("NPC_255", 3, 0.041f, -0.95f),
            "GiantFungiBulb" => ("NPC_260", 2, 0.036f, -0.85f),
            "FungiSpore" => ("NPC_261", 1, 0.045f, -0.50f),
            "Spore" => ("NPC_265", 1, 0.045f, -0.50f),
            "WalkingAntlion" => ("NPC_580", 6, 0.038f, -0.70f),
            "FlyingAntlion" => ("NPC_581", 9, 0.032f, -0.75f),
            "LarvaeAntlion" => ("NPC_582", 6, 0.045f, -0.55f),
            "GiantWalkingAntlion" => ("NPC_508", 6, 0.032f, -0.85f),
            "GiantFlyingAntlion" => ("NPC_509", 9, 0.028f, -0.80f),
            "DesertGhoul" => ("NPC_524", 8, 0.039f, -0.95f),
            "DesertGhoulCorruption" => ("NPC_525", 8, 0.039f, -0.95f),
            "DesertGhoulCrimson" => ("NPC_526", 8, 0.039f, -0.95f),
            "DesertGhoulHallow" => ("NPC_527", 8, 0.039f, -0.95f),
            "DesertLamiaLight" => ("NPC_528", 9, 0.035f, -0.95f),
            "DesertLamiaDark" => ("NPC_529", 9, 0.035f, -0.95f),
            "DesertScorpionWalk" => ("NPC_530", 5, 0.040f, -0.65f),
            "DesertScorpionWall" => ("NPC_531", 4, 0.042f, -0.65f),
            "BigMimicCorruption" => ("NPC_473", 14, 0.036f, -0.80f),
            "BigMimicCrimson" => ("NPC_474", 14, 0.036f, -0.80f),
            "BigMimicHallow" => ("NPC_475", 14, 0.036f, -0.80f),
            "BigMimicJungle" => ("NPC_476", 14, 0.036f, -0.80f),
            "Crawdad" => ("NPC_494", 8, 0.038f, -0.50f),
            "Crawdad2" => ("NPC_495", 8, 0.040f, -0.50f),
            "GiantShelly" => ("NPC_496", 12, 0.036f, -0.55f),
            "GiantShelly2" => ("NPC_497", 12, 0.036f, -0.55f),
            "Salamander" => ("NPC_498", 11, 0.038f, -0.85f),
            "Salamander2" => ("NPC_499", 11, 0.038f, -0.85f),
            "Salamander3" => ("NPC_500", 11, 0.038f, -0.85f),
            "Salamander4" => ("NPC_501", 11, 0.038f, -0.85f),
            "Salamander5" => ("NPC_502", 11, 0.038f, -0.85f),
            "Salamander6" => ("NPC_503", 11, 0.038f, -0.85f),
            "Salamander7" => ("NPC_504", 11, 0.038f, -0.85f),
            "Salamander8" => ("NPC_505", 11, 0.038f, -0.85f),
            "Salamander9" => ("NPC_506", 11, 0.038f, -0.85f),
            "BlueArmoredBonesNoPants" => ("NPC_275", 16, 0.041f, -0.95f),
            "BlueArmoredBonesSword" => ("NPC_276", 15, 0.041f, -0.95f),
            "HellArmoredBonesMace" => ("NPC_279", 15, 0.041f, -0.95f),
            "HellArmoredBonesSword" => ("NPC_280", 15, 0.041f, -0.95f),
            "RaggedCasterOpenCoat" => ("NPC_282", 3, 0.041f, -0.95f),
            "NecromancerArmored" => ("NPC_284", 3, 0.041f, -0.95f),
            "CorruptSlime" => ("NPC_81", 2, 0.055f, -0.55f),
            "Arapaima" => ("NPC_157", 6, 0.038f, -0.55f),
            "Tim" => ("NPC_45", 3, 0.041f, -0.95f),
            "LostGirl" => ("NPC_195", 7, 0.038f, -0.95f),
            "Nymph" => ("NPC_196", 14, 0.038f, -0.95f),
            "AngryNimbus" => ("NPC_250", 4, 0.030f, -0.85f),
            "CochinealBeetle" => ("NPC_217", 2, 0.048f, -0.50f),
            "CyanBeetle" => ("NPC_218", 2, 0.048f, -0.50f),
            "LacBeetle" => ("NPC_219", 2, 0.048f, -0.50f),
            "HornetFatty" => ("NPC_231", 3, 0.040f, -0.70f),
            "HornetHoney" => ("NPC_232", 3, 0.040f, -0.70f),
            "HornetLeafy" => ("NPC_233", 3, 0.040f, -0.70f),
            "HornetSpikey" => ("NPC_234", 3, 0.040f, -0.70f),
            "HornetStingy" => ("NPC_235", 3, 0.040f, -0.70f),
            "JungleCreeperWall" => ("NPC_237", 4, 0.032f, -0.55f),
            "BlackRecluseWall" => ("NPC_238", 4, 0.036f, -0.70f),
            "BloodFeeder" => ("NPC_241", 6, 0.040f, -0.60f),
            "BloodJelly" => ("NPC_242", 7, 0.040f, -0.60f),
            "LihzahrdCrawler" => ("NPC_199", 8, 0.041f, -0.95f),
            "BeeSmall" => ("NPC_211", 4, 0.045f, -0.50f),
            "BaldZombie" => ("NPC_132", 3, 0.041f, -0.95f),
            "FemaleZombie" => ("NPC_200", 3, 0.041f, -0.95f),
            "PincushionZombie" => ("NPC_186", 3, 0.041f, -0.95f),
            "SlimedZombie" => ("NPC_187", 3, 0.041f, -0.95f),
            "SwampZombie" => ("NPC_188", 3, 0.041f, -0.95f),
            "TwiggyZombie" => ("NPC_189", 3, 0.041f, -0.95f),
            "ZombieDoctor" => ("NPC_319", 3, 0.041f, -0.95f),
            "ZombieSuperman" => ("NPC_320", 3, 0.041f, -0.95f),
            "ZombiePixie" => ("NPC_321", 3, 0.041f, -0.95f),
            "ZombieXmas" => ("NPC_331", 3, 0.041f, -0.95f),
            "ZombieSweater" => ("NPC_332", 3, 0.041f, -0.95f),
            "ZombieEskimo" => ("NPC_161", 3, 0.041f, -0.95f),
            "ArmedZombieEskimo" => ("NPC_431", 7, 0.041f, -0.95f),
            "HeadacheSkeleton" => ("NPC_201", 15, 0.041f, -0.95f),
            "MisassembledSkeleton" => ("NPC_202", 15, 0.041f, -0.95f),
            "PantlessSkeleton" => ("NPC_203", 16, 0.041f, -0.95f),
            "SkeletonTopHat" => ("NPC_322", 16, 0.041f, -0.95f),
            "SkeletonAstonaut" => ("NPC_323", 15, 0.041f, -0.95f),
            "SkeletonAlien" => ("NPC_324", 16, 0.041f, -0.95f),
            "BoneThrowingSkeleton2" => ("NPC_450", 19, 0.041f, -0.95f),
            "BoneThrowingSkeleton3" => ("NPC_451", 19, 0.041f, -0.95f),
            "BoneThrowingSkeleton4" => ("NPC_452", 20, 0.041f, -0.95f),
            "CataractEye" => ("NPC_190", 2, 0.040f, -0.70f),
            "SleepyEye" => ("NPC_191", 2, 0.040f, -0.70f),
            "DialatedEye" => ("NPC_192", 2, 0.040f, -0.70f),
            "GreenEye" => ("NPC_193", 2, 0.040f, -0.70f),
            "PurpleEye" => ("NPC_194", 2, 0.040f, -0.70f),
            "DemonEyeOwl" => ("NPC_317", 2, 0.036f, -0.70f),
            "DemonEyeSpaceship" => ("NPC_318", 2, 0.036f, -0.70f),
            "SnowmanGangsta" => ("NPC_143", 4, 0.038f, -0.80f),
            "MisterStabby" => ("NPC_144", 5, 0.038f, -0.80f),
            "SnowBalla" => ("NPC_145", 7, 0.038f, -0.80f),
            "UmbrellaSlime" => ("NPC_225", 2, 0.055f, -0.55f),
            "BloodCrawlerWall" => ("NPC_240", 4, 0.036f, -0.55f),
            "SlimeMasked" => ("NPC_302", 2, 0.055f, -0.55f),
            "SlimeRibbonWhite" => ("NPC_333", 2, 0.055f, -0.55f),
            "SlimeRibbonYellow" => ("NPC_334", 2, 0.055f, -0.55f),
            "SlimeRibbonGreen" => ("NPC_335", 2, 0.055f, -0.55f),
            "SlimeRibbonRed" => ("NPC_336", 2, 0.055f, -0.55f),
            "ArmedZombiePincussion" => ("NPC_432", 7, 0.041f, -0.95f),
            "ArmedZombieSlimed" => ("NPC_433", 7, 0.041f, -0.95f),
            "ArmedZombieSwamp" => ("NPC_434", 7, 0.041f, -0.95f),
            "ArmedZombieTwiggy" => ("NPC_435", 7, 0.041f, -0.95f),
            "ArmedZombieCenx" => ("NPC_436", 7, 0.041f, -0.95f),
            "DesertBeast" => ("NPC_532", 8, 0.032f, -0.80f),
            "DesertDjinn" => ("NPC_533", 16, 0.038f, -0.95f),
            "DemonTaxCollector" => ("NPC_534", 8, 0.038f, -0.95f),
            "SlimeSpiked" => ("NPC_535", 2, 0.050f, -0.55f),
            "SandSlime" => ("NPC_537", 3, 0.055f, -0.55f),
            "SandElemental" => ("NPC_541", 13, 0.032f, -0.90f),
            "SandShark" => ("NPC_542", 4, 0.036f, -0.60f),
            "SandsharkCorrupt" => ("NPC_543", 4, 0.036f, -0.60f),
            "SandsharkCrimson" => ("NPC_544", 4, 0.036f, -0.60f),
            "SandsharkHallow" => ("NPC_545", 4, 0.036f, -0.60f),
            "Tumbleweed" => ("NPC_546", 1, 0.042f, -0.55f),
            "TorchZombie" => ("NPC_590", 3, 0.041f, -0.95f),
            "ArmedTorchZombie" => ("NPC_591", 7, 0.041f, -0.95f),
            "Gnome" => ("NPC_624", 11, 0.050f, -0.50f),
            "Dandelion" => ("NPC_628", 17, 0.042f, -0.65f),
            "BloodMummy" => ("NPC_630", 16, 0.041f, -0.95f),
            "RockGolem" => ("NPC_631", 21, 0.036f, -0.95f),
            "MaggotZombie" => ("NPC_632", 16, 0.041f, -0.95f),
            "GoldenSlime" => ("NPC_667", 2, 0.055f, -0.55f),
            "ShimmerSlime" => ("NPC_676", 2, 0.055f, -0.55f),
            "MossZombie" => ("NPC_691", 3, 0.041f, -0.95f),
            "Orca" => ("NPC_692", 16, 0.038f, -0.55f),
            "LibrarianSkeleton" => ("NPC_693", 3, 0.041f, -0.95f),
            "GraniteFlyer" => ("NPC_483", 22, 0.045f, -0.60f),
            "Slimer" => ("NPC_121", 4, 0.045f, -0.60f),
            "HoppinJack" => ("NPC_304", 2, 0.040f, -0.80f),
            "Ghost" => ("NPC_316", 4, 0.045f, -0.65f),
            "Sharkron" => ("NPC_372", 4, 0.038f, -0.60f),
            "Sharkron2" => ("NPC_373", 4, 0.038f, -0.60f),
            "ChatteringTeethBomb" => ("NPC_378", 4, 0.042f, -0.60f),
            "CultistArcherBlue" => ("NPC_379", 12, 0.041f, -0.95f),
            "CultistArcherWhite" => ("NPC_380", 12, 0.041f, -0.95f),
            "CultistDevote" => ("NPC_438", 4, 0.041f, -0.95f),
            "MothronEgg" => ("NPC_478", 1, 0.045f, -0.55f),
            "MothronSpawn" => ("NPC_479", 3, 0.038f, -0.65f),
            "AncientCultistSquidhead" => ("NPC_521", 4, 0.036f, -0.85f),
            "BoundTownSlimeOld" => ("NPC_685", 1, 0.040f, -0.60f),
            "BoundTownSlimePurple" => ("NPC_686", 1, 0.045f, -0.60f),
            "StatueMimic" => ("NPC_690", 1, 0.036f, -0.80f),
            "WaterBoltMimic" => ("NPC_694", 30, 0.036f, -0.70f),
            "ServantofCthulhu" => ("NPC_5", 2, 0.042f, -0.50f),
            "MeteorHead" => ("NPC_23", 2, 0.045f, -0.60f),
            "BurningSphere" => ("NPC_25", 1, 0.042f, -0.50f),
            "ChaosBall" => ("NPC_30", 1, 0.042f, -0.50f),
            "WaterSphere" => ("NPC_33", 1, 0.042f, -0.50f),
            "SpikeBall" => ("NPC_70", 1, 0.040f, -0.50f),
            "BlazingWheel" => ("NPC_72", 4, 0.045f, -0.50f),
            "VileSpit" => ("NPC_112", 1, 0.042f, -0.50f),
            "TruffleWormDigger" => ("NPC_375", 4, 0.042f, -0.50f),
            "CultistTablet" => ("NPC_437", 4, 0.036f, -0.80f),
            "SolarFlare" => ("NPC_516", 4, 0.042f, -0.50f),
            "SolarGoop" => ("NPC_519", 1, 0.042f, -0.50f),
            "DD2AttackerTest" => ("NPC_547", 1, 0.042f, -0.50f),
            "DD2SkeletonT3" => ("NPC_567", 9, 0.041f, -0.95f),
            "WindyBalloon" => ("NPC_594", 1, 0.042f, -0.50f),
            "ExplosiveBunny" => ("NPC_614", 7, 0.045f, -0.50f),
            "ChaosBallTim" => ("NPC_665", 1, 0.042f, -0.50f),
            "VileSpitEaterOfWorlds" => ("NPC_666", 1, 0.042f, -0.50f),
            "DevourerHead" => ("NPC_7", 1, 0.042f, -0.50f),
            "DevourerBody" => ("NPC_8", 1, 0.042f, -0.50f),
            "DevourerTail" => ("NPC_9", 1, 0.042f, -0.50f),
            "GiantWormHead" => ("NPC_10", 1, 0.042f, -0.50f),
            "GiantWormBody" => ("NPC_11", 1, 0.042f, -0.50f),
            "GiantWormTail" => ("NPC_12", 1, 0.042f, -0.50f),
            "BoneSerpentHead" => ("NPC_39", 1, 0.036f, -0.65f),
            "BoneSerpentBody" => ("NPC_40", 1, 0.036f, -0.65f),
            "BoneSerpentTail" => ("NPC_41", 1, 0.036f, -0.65f),
            "WyvernHead" => ("NPC_87", 1, 0.030f, -0.95f),
            "WyvernLegs" => ("NPC_88", 1, 0.030f, -0.95f),
            "WyvernBody" => ("NPC_89", 1, 0.030f, -0.95f),
            "WyvernBody2" => ("NPC_90", 1, 0.030f, -0.95f),
            "WyvernBody3" => ("NPC_91", 1, 0.030f, -0.95f),
            "WyvernTail" => ("NPC_92", 1, 0.030f, -0.95f),
            "DiggerHead" => ("NPC_95", 1, 0.042f, -0.50f),
            "DiggerBody" => ("NPC_96", 1, 0.042f, -0.50f),
            "DiggerTail" => ("NPC_97", 1, 0.042f, -0.50f),
            "SeekerHead" => ("NPC_98", 1, 0.042f, -0.50f),
            "SeekerBody" => ("NPC_99", 1, 0.042f, -0.50f),
            "SeekerTail" => ("NPC_100", 1, 0.042f, -0.50f),
            "TheHungry" => ("NPC_115", 3, 0.042f, -0.65f),
            "TheHungryII" => ("NPC_116", 6, 0.036f, -0.75f),
            "LeechHead" => ("NPC_117", 1, 0.042f, -0.50f),
            "LeechBody" => ("NPC_118", 1, 0.042f, -0.50f),
            "LeechTail" => ("NPC_119", 1, 0.042f, -0.50f),
            "CultistDragonBody1" => ("NPC_455", 1, 0.035f, -0.75f),
            "CultistDragonBody2" => ("NPC_456", 1, 0.035f, -0.75f),
            "CultistDragonBody3" => ("NPC_457", 1, 0.035f, -0.75f),
            "CultistDragonBody4" => ("NPC_458", 1, 0.035f, -0.75f),
            "TargetDummy" => ("NPC_488", 11, 0.041f, -0.95f),
            "DuneSplicerHead" => ("NPC_510", 1, 0.036f, -0.55f),
            "DuneSplicerBody" => ("NPC_511", 1, 0.036f, -0.55f),
            "DuneSplicerTail" => ("NPC_512", 1, 0.036f, -0.55f),
            "TombCrawlerHead" => ("NPC_513", 1, 0.042f, -0.55f),
            "TombCrawlerBody" => ("NPC_514", 1, 0.042f, -0.55f),
            "TombCrawlerTail" => ("NPC_515", 1, 0.042f, -0.55f),
            "Raven" => ("NPC_301", 5, 0.036f, -0.95f),
            "Unicorn" => ("NPC_86", 16, 0.03125f, -1.28f),
            _ => goblin ? ("NPC_26", 16, 0.041f, -0.95f) : null,
        };
        if (visual is not { } v) return;
        if (hd == null)
        {
            // Enemies not listed in SpawnManager's goblin-template override fall back to
            // green_slime.tscn (no Hd2dSprite child). Only create the fallback billboard when
            // this enemy actually has a mapped NPC sprite (never on 3D SlimeModel variants).
            hd = new Hd2dSprite { Name = "Hd2dSprite" };
            AddChild(hd);
        }
        hd.SpriteName = v.sprite;
        if (TypeId == "WindyBalloon")
        {
            // Vanilla NPC 594 draws an 8-column horizontal sheet and selects balloon
            // color 1..7 through frame.Y (Main.DrawNPC / AI_113_WindyBalloon).
            hd.TotalFrames = 8;
            hd.SheetColumns = 8;
            hd.SheetRows = 1;
            hd.IdleFrame = (int)(GD.Randi() % 7) + 1;
            hd.WalkStartFrame = 0;
            hd.WalkFrameCount = 0;
            hd.AnimationFps = 12f;
            hd.PixelWorldSize = v.pixelSize;
            hd.BottomOffsetY = v.bottomOffset;
            hd.Rebuild();
            return;
        }
        hd.SheetColumns = 1;
        hd.SheetRows = 0;
        hd.TotalFrames = v.frames;
        hd.IdleFrame = 0;
        hd.WalkStartFrame = 1;
        hd.WalkFrameCount = v.frames - 1;
        hd.AnimationFps = 12f;
        hd.PixelWorldSize = v.pixelSize;
        hd.BottomOffsetY = v.bottomOffset;
        hd.Rebuild();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (TypeId == "TargetDummy")
        {
            UpdateTargetDummyVisual((float)delta);
            return;
        }
        if (_palDistressed)
        {
            UpdatePalworldDistressedVisual((float)delta);
            return;
        }
        // NPC 244 Rainbow Slime uses AI_001_SetRainbowSlimeColor / Main.DiscoRGB
        // instead of a pre-coloured sheet; tint the 3D gel (or fallback sprite) to match.
        if (TypeId == "RainbowSlime" && !IsDead)
        {
            float hue = (float)(Time.GetTicksMsec() / 1000.0 * 0.35 % 1.0);
            if (_rainbowSlimeGelMat != null)
            {
                Color disco = Color.FromHsv(hue, 0.72f, 1.0f);
                SetMaterialBaseAlbedo(_rainbowSlimeGelMat, new Color(disco.R, disco.G, disco.B, 0.82f));
            }
            else if (BodyMesh?.MaterialOverride is StandardMaterial3D mat)
            {
                SetMaterialBaseAlbedo(mat, Color.FromHsv(hue, 0.78f, 1f));
            }
        }
    }

    private float _hopTimer;

    /// <summary>
    public override void OnTargetPlayerDied(Player deadPlayer, bool anyAlivePlayerRemains)
    {
        base.OnTargetPlayerDied(deadPlayer, anyAlivePlayerRemains);
        if (!anyAlivePlayerRemains)
        {
            ResetAiAggroOnNoPlayers();
            return;
        }
        if (Player == deadPlayer)
        {
            AggroTarget next = ResolveAggroTarget(hasOldTarget: true);
            if (next.Found && next.LocalPlayer != null)
                Player = next.LocalPlayer;
        }
    }

    public override void OnRemotePlayerDied(long peerId, bool anyAlivePlayerRemains)
    {
        base.OnRemotePlayerDied(peerId, anyAlivePlayerRemains);
        if (!anyAlivePlayerRemains)
            ResetAiAggroOnNoPlayers();
    }

    private void ResetAiAggroOnNoPlayers()
    {
        if (_mimicActive)
        {
            _mimicState.Awake = 0f;
            _mimicState.VelocityPx = Vector3.Zero;
        }
        if (_ai087Active)
        {
            _ai087State.Ai0 = 0f;
            _ai087State.Ai1 = 0f;
            _ai087State.VelocityPx = Vector3.Zero;
        }
        if (_lostGirlActive && !_lostGirlTransformed)
        {
            _lostGirlState.Ai0 = 0f;
        }
        if (_vultureActive)
        {
            _vultureState.Airborne = false;
            _vultureState.VelocityPxPerTick = Vector3.Zero;
        }
        if (_tortoiseActive)
        {
            _tortoiseState.State = 0f;
            _tortoiseState.Timer = 0f;
            _tortoiseState.Spin = 0f;
            _tortoiseState.VelocityPx = Vector3.Zero;
            _tortoiseState.ChargeHorizontalPx = Vector3.Zero;
        }
        if (_casterActive)
        {
            _casterState.Ai0 = 0f;
            _casterState.Ai1 = 0f;
            _casterState.Ai2 = 0f;
            _casterState.Ai3 = 0f;
            _casterState.VelocityXPx = 0f;
            _casterTestDestinationPending = false;
        }
        if (_wormFamily != null)
        {
            _wormVelocity = Vector3.Down * Mathf.Max(MoveSpeed, 4f);
        }
        if (!SpawnedFromStatue)
            EncourageAiDespawn(10);
    }

    /// AI_006_Worms head pursuit adapted to 3D: steer a velocity vector toward the
    /// player's center with vanilla-derived acceleration and registry MoveSpeed,
    /// ignoring terrain collision so the worm burrows freely like noTileCollide.
    /// </summary>
    private void TickWormHead(float dt)
    {
        if (_wormFamily == null || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(hasOldTarget: true);
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        bool sandstormZone = main?.WorldEvents?.SandstormZoneVisible == true;
        float? wofLifeFraction = null;
        if (TypeId == "LeechHead")
        {
            foreach (Node node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is Terraria3D.entities.bosses.Boss { TypeId: "WallOfFlesh", IsDead: false } wof)
                {
                    wofLifeFraction = wof.WallOfFleshHealthFraction;
                    break;
                }
            }
        }
        WormChainCatalog.WormHeadSteering steering = WormChainCatalog.ResolveHeadSteering(
            TypeId, !aggroTarget.Found, sandstormZone, Terraria3D.WorldPlan.GetGoodWorld,
            wofLifeFraction);
        WormHeadSpeedPxPerTick = steering.SpeedPxPerTick;
        WormHeadAccelPxPerTickSq = steering.AccelPxPerTickSq;
        float speed = steering.SpeedPxPerTick * WormChainCatalog.PixelWorldSize * 60f;
        float accel = steering.AccelPxPerTickSq * WormChainCatalog.PixelWorldSize * 3600f;
        if (!aggroTarget.Found)
        {
            if (!SpawnedFromStatue)
                EncourageAiDespawn(10);
            _wormVelocity = _wormVelocity.MoveToward(Vector3.Down * speed, accel * dt);
            GlobalPosition += _wormVelocity * dt;
            return;
        }
        Vector3 target = aggroTarget.Position + Vector3.Up * 0.8f;
        Vector3 toTarget = target - GlobalPosition;
        float distance = toTarget.Length();
        Vector3 desired = distance > 0.05f ? toTarget / distance * speed : Vector3.Zero;
        _wormVelocity = _wormVelocity.MoveToward(desired, accel * dt);
        // Subtle serpentine drift around the pursuit line (vanilla worms curve while turning).
        if (_wormVelocity.LengthSquared() > 0.04f)
        {
            _wormPhase += dt * 3.6f;
            Vector3 side = _wormVelocity.Cross(Vector3.Up);
            if (side.LengthSquared() > 0.001f)
            {
                side = side.Normalized();
                float weave = Mathf.Sin(_wormPhase) * speed * 0.12f;
                GlobalPosition += side * (weave * dt);
            }
        }
        GlobalPosition += _wormVelocity * dt;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_isWormSegment) return;
        if (_ai104Active)
        {
            // Vanilla AI_104 (NPC.cs 34412-34414): active=false on first tick.
            _ai104Active = StepAi104State(_ai104Active);
            QueueFree();
            return;
        }
        if (_ai006DiggerActive && !IsDead)
        {
            TickAi006TruffleDigger((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_isAi007Critter && !IsDead)
        {
            // Vanilla AI_007_TownEntities Explosive Bunny 614 runtime.
            if (!TickEntityBaseStatus((float)delta)) return;
            AdvanceAi007CritterRuntime((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai083Active && !IsDead)
        {
            // Vanilla AI_083 cultist ritual actors (Tablet 437 / Devotee 438).
            TickAi083((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_ai113BalloonSlave)
        {
            // Tethered Windy Balloon slave (NPC ai[0] == -999): balloon owns motion.
            Velocity = Vector3.Zero;
            return;
        }
        if (_ai001Active && !IsDead)
        {
            // Vanilla AI_001_Slimes hop cycle, wet bounce and type timing.
            TickAi001Slime((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai003FighterActive && !IsDead)
        {
            // Vanilla AI_003_Fighters generic ground chase, step-up, door and jump core.
            TickAi003Fighter((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion())
            {
                Velocity = Vector3.Zero;
                return;
            }
            // Display only: EnemyModel3D reads Velocity for yaw/gait, then zero it
            // so OnDamage knockback never folds a stale locomotion velocity.
            Velocity = _ai003FighterDisplayVelocity;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            return;
        }
        if (_palGuardTarget != null && !_palGuardReleased)
        {
            bool targetGone = !GodotObject.IsInstanceValid(_palGuardTarget) || _palGuardTarget.IsDead;
            bool playerClose = Player != null && GodotObject.IsInstanceValid(Player) &&
                GlobalPosition.DistanceTo(Player.GlobalPosition) < 200f * 0.03125f;
            if (targetGone || playerClose)
            {
                ReleasePalworldGuard();
            }
            else
            {
                Velocity = new Vector3(0f, Velocity.Y, 0f);
                _model3d?.Update((float)delta);
                base._PhysicsProcess(delta);
                return;
            }
        }
        if (_palDistressed)
        {
            if (!IsDead)
            {
                TickPalworldDistressed((float)delta);
                if (!IsInsideTree() || IsQueuedForDeletion()) return;
            }
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_wormFamily != null && !IsDead)
        {
            float dt = (float)delta;
            TickWormHead(dt);
            Vector3 displayVelocity = _wormVelocity;
            // Head position is integrated directly above; keep base physics stationary
            // so Entity's flying Y-zero clamp does not interfere while debuffs/hit flash tick.
            Velocity = Vector3.Zero;
            base._PhysicsProcess(delta);
            if (IsDead) return;
            Velocity = displayVelocity;
            _wormChain?.UpdateFollow();
            _model3d?.Update(dt);
            return;
        }
        if (_goblinSummonerActive && !IsDead)
        {
            // Vanilla NPC 471 AI_003_Fighters custom state block (ground summon / air phases).
            TickGoblinSummoner((float)delta);
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_cursedSkullActive && !IsDead)
        {
            // Vanilla NPC 34/289 AI_010 floating acceleration flight (noGravity/noTileCollide).
            TickCursedSkull((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_junglePlantActive && !IsDead)
        {
            // Vanilla NPC 43/56/101/175 AI_013 anchored plant head pull (noGravity/noTileCollide).
            float plantDt = (float)delta;
            TickJunglePlant(plantDt);
            // IsFlying stays false for registry compatibility; cancel Entity's gravity so the
            // directly integrated vanilla per-tick position is not shifted by MoveAndSlide.
            Velocity = IsOnFloor()
                ? Vector3.Zero
                : new Vector3(0f, -GetGravity().Y * plantDt, 0f);
            _model3d?.Update(plantDt);
            base._PhysicsProcess(delta);
            return;
        }
        if (_vultureActive && !IsDead)
        {
            // Vanilla NPC 61 AI_017 grounded takeoff / airborne vulture flight.
            TickVulture((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_fungalSporeActive && !IsDead)
        {
            // Vanilla NPC 261/265 AI_050 fungal projectile enemy movement.
            TickFungalSpore((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_demonActive && !IsDead)
        {
            // Vanilla AI_014 standard bat flight (NPC 62/66 plus 51/60/93/121/137/150/151/152/634).
            TickDemon((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_casterActive && !IsDead)
        {
            // Vanilla AI_008 caster teleport/summon loop (Dark Caster, Tim, Fire Imp).
            TickCaster((float)delta);
            _model3d?.Update((float)delta);
            if (_casterSkipBasePhysicsThisTick)
            {
                TickEntityBaseStatus((float)delta);
                Velocity = Vector3.Zero;
                return;
            }
            base._PhysicsProcess(delta);
            return;
        }
        if (_fighterRangedActive && !IsDead)
        {
            // Vanilla AI_003 archer attack cycle (Skeleton Archer, Goblin Archer).
            TickFighterRanged((float)delta);
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_dripplerActive && !IsDead)
        {
            // Vanilla AI_022 Drippler hover/retreat flight cycle (NPC 490).
            TickDrippler((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_mimicActive && !IsDead)
        {
            // Vanilla AI_025 dormant chest mimic wake / alternating jump cycle (NPC 85/629).
            TickMimic((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_eaterOfSoulsActive && !IsDead)
        {
            // Vanilla AI_005 Eater of Souls / Crimera erratic flyer.
            TickEaterOfSouls((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_ai005BeesActive && !IsDead)
        {
            // Vanilla AI_005 Hornet / Moss Hornet / Bee erratic flight and stingers.
            TickAi005Bees((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_ai085Active && !IsDead)
        {
            // Vanilla AI_085 DeadlySphere waypoint flight and collision bounce.
            TickAi085((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_tortoiseActive && !IsDead)
        {
            // Vanilla AI_039 Giant Tortoise / Ice Tortoise / Giant Shelly ground charge.
            TickTortoise((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai041Active && !IsDead)
        {
            // Vanilla AI_041 Herpling / Derpling hop and Chattering Teeth Bomb detonation.
            TickAi041((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai002Active && !IsDead)
        {
            // Vanilla AI_002 floating eyes, Wandering Eye, The Hungry II and Pigron.
            TickAi002((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai022Active && !IsDead)
        {
            // Vanilla AI_022 Pixie / Floaty Gross / Ghost / Reaper hovering flyers.
            TickAi022((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_angryNimbusActive && !IsDead)
        {
            // Vanilla AI_049 Angry Nimbus cloud steering and Rain Nimbus projectile 264.
            TickAngryNimbus((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_sharkronActive && !IsDead)
        {
            // Vanilla AI_071 Sharkron / Sharkron2 emerge, launch and 16 px/tick charge.
            TickSharkron((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = _sharkronState.VelocityPx * SharkronPixel * 60f;
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_lostGirlActive && !IsDead)
        {
            // Vanilla AI_042 Lost Girl keeps normal gravity/tile physics while stationary,
            // then transforms into Nymph in place after 21 ticks.
            TickLostGirl((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            if (_lostGirlActive)
            {
                base._PhysicsProcess(delta);
                _model3d?.Update((float)delta);
                return;
            }
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai026Kind != Ai026Kind.None && !IsDead)
        {
            // Vanilla AI_026 Unicorn / Wolf / Tumbleweed ground chase, hop and wind.
            TickAi026((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            _ai026LastPos = GlobalPosition;
            _ai026HasLastPos = true;
            _ai026State.VelocityPx = Velocity / (Ai026Pixel * 60f);
            return;
        }
        if (_ai003GhoulActive && !IsDead)
        {
            // Vanilla AI_003 Desert Ghoul family ground chase, obstacle hop and lunge.
            TickAi003Ghoul((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            _ai003GhoulLastPos = GlobalPosition;
            _ai003GhoulHasLastPos = true;
            _ai003GhoulState.VelocityPx = Velocity / (Ai003GhoulPixel * 60f);
            return;
        }
        if (_spikeBallActive && !IsDead)
        {
            // Vanilla AI_020 Spike Ball looping noTileCollide hazard trajectory.
            TickSpikeBall((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_blazingWheelActive && !IsDead)
        {
            // Vanilla AI_021 Blazing Wheel diagonal bounce with constant 6 px/tick speed.
            TickBlazingWheel((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = _blazingWheelState.VelocityPx * (DungeonHazardPixel * 60f);
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_ai119Active && !IsDead)
        {
            // Vanilla AI_119 Angry Dandelion downwind detection and Projectile 836 volley.
            TickAi119Dandelion((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            base._PhysicsProcess(delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_antlionActive && !IsDead)
        {
            // Vanilla AI_019 Antlion upward sand-ball aim, 200 tick cooldown and sand hover.
            TickAi019Antlion((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            if (_antlionHovering)
            {
                Velocity = Vector3.Zero;
                TickEntityBaseStatus((float)delta);
            }
            else
            {
                Velocity = new Vector3(
                    _antlionState.VelocityXPx * (AntlionPixel * 60f), Velocity.Y, 0f);
                base._PhysicsProcess(delta);
            }
            return;
        }
        if (_waterBoltMimicActive && !IsDead)
        {
            // Vanilla AI_010 Water Bolt Mimic dormant wake, 3D chase and WaterSphere cycle.
            TickWaterBoltMimic((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_ai126Active && !IsDead)
        {
            // Vanilla AI_126 Statue Mimic disguise, statue-spot teleport and hopping.
            TickAi126StatueMimic((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_ai125Active && !IsDead)
        {
            // Vanilla AI_125 Clumsy Balloon Slime wind, column scan and pop.
            TickAi125ClumsySlimeBalloon((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_fish016Active && !IsDead)
        {
            // Vanilla AI_016 fish water chase/bounce and dry flop/gravity.
            TickFishAi016((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = _fish016State.VelocityPx * (FishAi016Pixel * 60f);
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            return;
        }
        if (_graniteFlyerActive && !IsDead)
        {
            // Vanilla AI_091 Granite Elemental line-of-sight chase and axis pathing.
            TickGraniteFlyer((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_wallCreeperAi040Active && !IsDead)
        {
            // Vanilla AI_040 wall-creeper wall forms grid-snap flight and expert spit.
            TickWallCreeperAi040((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai086Active && !IsDead)
        {
            // Vanilla AI_086 Shadowflame Apparition / Ancient Vision flight machine.
            TickAi086((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai103SandSharkActive && !IsDead)
        {
            // Vanilla AI_103 Sand Shark sand swimming, leap and land slide.
            TickAi103SandShark((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai102SandElementalActive && !IsDead)
        {
            // Vanilla AI_102 Sand Elemental cast cycle and Sandnado spawning.
            TickAi102SandElemental((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai087Active && !IsDead)
        {
            // Vanilla AI_087 Biome Mimic disguise wake, jumps, flight and block.
            TickAi087BigMimic((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai113Active && !IsDead)
        {
            // Vanilla AI_113 Windy Balloon drift, tethered slime and pop.
            TickAi113WindyBalloon((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_ai099SolarGoopActive && !IsDead)
        {
            // Vanilla AI_099 Solar Goop falling arc and 5-tick settle expiry.
            TickAi099SolarGoop((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            TickEntityBaseStatus((float)delta);
            _model3d?.Update((float)delta);
            return;
        }
        if (_swordProjectileActive && !IsDead)
        {
            // Vanilla AI_023 weapon projectile dash/spin cycle (NPC 83/84/179).
            TickSwordProjectile((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_dungeonSpiritActive && !IsDead)
        {
            // Vanilla AI_056 Dungeon Spirit smooth 12 px/tick homing flight (NPC 288).
            TickDungeonSpirit((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_flyingProwlerActive && !IsDead)
        {
            // Vanilla AI_044 Flying Fish / Flying Antlion hover-chase-retreat flight.
            TickFlyingProwler((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_jellyfishActive && !IsDead)
        {
            // Vanilla AI_018 jellyfish / Squid / Fungo Fish water swim and out-of-water flop.
            TickJellyfish((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_homingShotActive && !IsDead)
        {
            // Vanilla AI_009 straight-line sphere flight (Burning/Water/Chaos Ball).
            TickHomingShot((float)delta);
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (_vileSpitActive && !IsDead)
        {
            // Vanilla AI_009 Vile Spit straight-line launch and solid-tile death.
            TickAi009VileSpit((float)delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Vector3.Zero;
            _model3d?.Update((float)delta);
            base._PhysicsProcess(delta);
            return;
        }
        if (!IsDead && TypeId.Contains("Slime", System.StringComparison.OrdinalIgnoreCase) && IsOnFloor())
        {
            _hopTimer += (float)delta;
            if (_hopTimer >= 1.6f)
            {
                _hopTimer = (float)GD.RandRange(0.0, 0.5);
                Vector3 hopDir = Vector3.Zero;
                AggroTarget hopTarget = ResolveAggroTarget(hasOldTarget: true);
                if (hopTarget.Found && !hopTarget.NoAggroForNpc &&
                    hopTarget.RealDistanceMeters <= AggroSystem.ComputeEffectiveAggroRange(
                        AggroRange, hopTarget.TargetAggro, hopTarget.NoAggroForNpc))
                {
                    hopDir = hopTarget.Position - GlobalPosition;
                    hopDir.Y = 0;
                    if (hopDir.LengthSquared() > 0.01f) hopDir = hopDir.Normalized();
                }
                else
                {
                    float a = (float)GD.RandRange(0, Mathf.Tau);
                    hopDir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                }
                Velocity = hopDir * (MoveSpeed * 1.45f) + Vector3.Up * 5.8f;
            }
        }
        _model3d?.Update((float)delta);
        base._PhysicsProcess(delta);
    }

    private void BindRainbowSlimeGelMaterial()
    {
        var model3d = GetNodeOrNull<Node3D>("Enemy3dModel");
        if (model3d == null) return;
        foreach (var child in model3d.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D mi) continue;
            var mat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.94f, 0.48f, 0.98f, 0.82f),
                VertexColorUseAsAlbedo = true,
                Roughness = 0.22f,
                SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                CullMode = BaseMaterial3D.CullModeEnum.Back,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
            };
            mi.MaterialOverride = mat;
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _rainbowSlimeGelMat = mat;
            BodyMesh = mi;
            break;
        }
    }

    private void ApplySlimeTint()
    {
        Color? tint = _slimeTintOverride ?? TypeId switch
        {
            // Authentic vanilla NPC.SetDefaults_ForNetId colors mapped over unified NPC_1 voxel shading:
            "GreenSlime" => new Color(0.14f, 0.88f, 0.26f, 0.82f),
            "BlueSlime" => new Color(0.16f, 0.56f, 0.98f, 0.82f),
            // Vanilla NPC.SetDefaults(-4): color = new Color(250, 30, 90, 90), scale 0.6.
            "Pinky" => new Color(250f / 255f, 30f / 255f, 90f / 255f, 0.82f),
            "PurpleSlime" => new Color(0.74f, 0.24f, 0.96f, 0.82f),
            "RedSlime" => new Color(0.95f, 0.20f, 0.18f, 0.82f),
            "YellowSlime" => new Color(0.98f, 0.90f, 0.18f, 0.82f),
            "BlackSlime" => new Color(0.24f, 0.24f, 0.28f, 0.88f),
            "JungleSlime" => new Color(143f / 255f, 215f / 255f, 93f / 255f, 0.82f),
            "BabySlime" => new Color(0.26f, 0.26f, 0.30f, 0.84f),
            _ => null
        };
        if (tint == null) return;

        var model = GetNodeOrNull<Node3D>("SlimeModel");
        if (model == null) return;
        float? slimeScale = _slimeScaleOverride ?? TypeId switch
        {
            "GreenSlime" => 0.9f,
            "Pinky" => 0.6f,
            "BabySlime" => 0.9f,
            "BlackSlime" => 1.05f,
            "PurpleSlime" => 1.2f,
            "RedSlime" => 1.025f,
            "YellowSlime" => 1.2f,
            "JungleSlime" => 1.1f,
            _ => null,
        };
        if (slimeScale.HasValue)
        {
            float s = slimeScale.Value;
            model.Scale = new Vector3(s, s, s);
            if ((TypeId == "Pinky" || _slimeScaleOverride.HasValue) &&
                GetNodeOrNull<CollisionShape3D>("HitCollider") is { } collider)
                collider.Scale = new Vector3(s, s, s);
            else
                model.Position = new Vector3(0f, -0.4f * (1f - s), 0f);
        }
        foreach (var child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D meshInstance) continue;
            var mat = new StandardMaterial3D
            {
                AlbedoColor = tint.Value,
                VertexColorUseAsAlbedo = true,
                Roughness = 0.24f,
                SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                CullMode = BaseMaterial3D.CullModeEnum.Back,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
            };
            meshInstance.MaterialOverride = mat;
            meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            BodyMesh ??= meshInstance;
        }
    }
}
