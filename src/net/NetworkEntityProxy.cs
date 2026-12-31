using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.net;

/// <summary>
/// Client-side mirror of a host-authoritative enemy or boss. Interpolates snapshots sent by the
/// host, animates a vanilla sprite, and routes damage requests back to the host.
/// </summary>
public partial class NetworkEntityProxy : CharacterBody3D, IDamageable
{
    public long NetId { get; set; }
    public string TypeId { get; set; } = "Enemy";
    public bool IsBoss { get; set; }
    public MultiplayerManager? Network { get; set; }

    public int Health { get; private set; } = 1;
    public int MaxHealth { get; private set; } = 1;
    public bool IsDead => Health <= 0;

    private Vector3 _targetPosition;
    private float _targetYaw;
    private float _clock;
    private bool _initialized;
    private Hd2dSprite? _proxySprite;
    private StandardMaterial3D? _phaseOverlayMaterial;

    /// <summary>Host-authoritative boss phase index (Boss.CurrentPhaseIndex).</summary>
    public int BossPhaseIndex { get; private set; }
    /// <summary>Packed type-specific AI/attack sub-state from MultiplayerManager boss sync.</summary>
    public int BossStateCode { get; private set; }
    public int BossPhaseChangeEvents { get; private set; }
    public bool BossPhaseVisualActive { get; private set; }
    public bool BossPhase2Flag => (BossStateCode & (1 << 16)) != 0;
    public bool BossEnragedFlag => (BossStateCode & (1 << 17)) != 0;
    public string BossPhaseLabel => BossPhaseIndex + (BossEnragedFlag ? ":enraged" : BossPhase2Flag ? ":phase2" : string.Empty);

    public override void _Ready()
    {
        AddToGroup("network_proxy");
        CollisionLayer = 1;
        CollisionMask = 0;

        float radius = IsBoss ? 1.1f : 0.5f;
        float height = IsBoss ? 3.0f : 1.8f;
        AddChild(new CollisionShape3D
        {
            Name = "ProxyCollider",
            Shape = new CapsuleShape3D { Radius = radius, Height = height },
            Position = new Vector3(0, height * 0.5f, 0),
        });

        var (sprite, frames, pixelSize, bottomOffset) = ResolveSprite(TypeId, IsBoss);
        var (columns, rows) = ResolveGrid(TypeId);
        bool columnMajor = TypeId == "Deerclops";
        var hd = new Hd2dSprite
        {
            Name = "ProxySprite",
            SpriteName = sprite,
            TotalFrames = frames,
            SheetColumns = columns,
            SheetRows = rows,
            ColumnMajorFrames = columnMajor,
            IdleFrame = 0,
            WalkStartFrame = frames > 1 ? 1 : 0,
            WalkFrameCount = frames > 1 ? frames - 1 : 1,
            AnimationFps = 10f,
            PixelWorldSize = pixelSize,
            BottomOffsetY = bottomOffset,
            AlwaysAnimate = IsBoss || TypeId.StartsWith("MoonLord", System.StringComparison.Ordinal),
        };
        AddChild(hd);
        _proxySprite = hd;
        if (TypeId == "MartianEnemy_384" &&
            hd.GetNodeOrNull<MeshInstance3D>("Hd2dQuad") is { MaterialOverride: StandardMaterial3D bubbleMat })
        {
            // Mirror MartianForceBubble's unshaded alpha-blended glass on clients.
            bubbleMat.AlbedoColor = new Color(0.78f, 0.98f, 1f, 0.92f);
            bubbleMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            bubbleMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            bubbleMat.NormalEnabled = false;
            bubbleMat.RenderPriority = 2;
        }
        UpdateBossPhaseVisual();
    }

    private static (int Columns, int Rows) ResolveGrid(string typeId) => typeId switch
    {
        "MoonLordHead" => (3, 3),
        "Deerclops" => (5, 5),
        _ => (1, 0),
    };

    private static (string Sprite, int Frames, float PixelSize, float BottomOffset) ResolveSprite(string typeId, bool isBoss)
    {
        // Authentic full-body proxies for COM-22/COM-17 bosses and Blood Moon fishing enemies.
        if (typeId == "Betsy")
            return ("NPC_551", 11, 0.022f, -170f * 0.022f * 0.5f);
        if (typeId == "BloodMoonEnemy_618")
            return ("NPC_618", 4, 0.03125f, -132f * 0.03125f * 0.5f);
        if (isBoss)
        {
            if (typeId == "PirateShip")
                return ("NPC_491", 1, 0.015f, -4.005f);
            // Deerclops NPC_668 is a 25-frame 5x5 column-major sheet (218x240 frames);
            // mirror the real boss body rather than a static head icon on clients.
            if (typeId == "Deerclops")
                return ("NPC_668", 25, 0.023f, -240f * 0.023f * 0.5f);
            string head = typeId switch
            {
                "EyeOfCthulhu" => "NPC_Head_Boss_0",
                "EaterOfWorlds" => "NPC_Head_Boss_2",
                "KingSlime" => "NPC_Head_Boss_7",
                "MoonLord" => "NPC_Head_Boss_8",
                "Skeletron" => "NPC_Head_Boss_19",
                "DungeonGuardian" => "NPC_Head_Boss_19",
                "WallOfFlesh" => "NPC_Head_Boss_22",
                "BrainOfCthulhu" => "NPC_Head_Boss_23",
                "QueenBee" => "NPC_Head_Boss_14",
                "Retinazer" => "NPC_Head_Boss_15",
                "Spazmatism" => "NPC_Head_Boss_20",
                "TheDestroyer" => "NPC_Head_Boss_25",
                "SkeletronPrime" => "NPC_Head_Boss_18",
                "Plantera" => "NPC_Head_Boss_11",
                "Golem" => "NPC_Head_Boss_5",
                "LunaticCultist" => "NPC_Head_Boss_24",
                "DukeFishron" => "NPC_Head_Boss_4",
                "EmpressOfLight" => "NPC_Head_Boss_37",
                "QueenSlime" => "NPC_Head_Boss_38",
                "Deerclops" => "NPC_Head_Boss_39",
                "Betsy" => "NPC_Head_Boss_34",
                "MourningWood" => "NPC_Head_Boss_10",
                "Pumpking" => "NPC_Head_Boss_13",
                "Everscream" => "NPC_Head_Boss_3",
                "IceQueen" => "NPC_Head_Boss_6",
                "SantaNK1" => "NPC_Head_Boss_17",
                "MartianSaucer" => "NPC_Head_Boss_9",
                "SolarPillar" => "NPC_Head_Boss_27",
                "VortexPillar" => "NPC_Head_Boss_28",
                "NebulaPillar" => "NPC_Head_Boss_29",
                "StardustPillar" => "NPC_Head_Boss_30",
                _ => "NPC_Head_Boss_2",
            };
            return (head, 1, 0.09f, -1.4f);
        }
        return typeId switch
        {
            "GreenSlime" or "BlueSlime" or "Pinky" or "PurpleSlime" or "RedSlime" or "YellowSlime" or "BlackSlime" => ("NPC_1", 2, 0.041f, -0.55f),
            "DemonEye" => ("NPC_2", 2, 0.041f, -0.55f),
            "EaterOfSouls" => ("NPC_6", 2, 0.041f, -0.60f),
            "Crimera" => ("NPC_173", 2, 0.041f, -0.60f),
            "Zombie" => ("NPC_3", 3, 0.041f, -0.95f),
            "GoblinThief" => ("NPC_27", 16, 0.041f, -0.95f),
            "GoblinWarrior" => ("NPC_28", 16, 0.041f, -0.95f),
            "GoblinArcher" => ("NPC_111", 21, 0.041f, -0.95f),
            "GoblinScout" => ("NPC_73", 16, 0.041f, -0.95f),
            _ when typeId.StartsWith("Goblin") => ("NPC_26", 16, 0.041f, -0.95f),
            "Probe" => ("NPC_139", 1, 0.030f, -0.35f),
            "PrimeCannon" => ("NPC_128", 1, 0.022f, -0.80f),
            "PrimeSaw" => ("NPC_129", 2, 0.022f, -0.85f),
            "PrimeVice" => ("NPC_130", 2, 0.022f, -0.78f),
            "PrimeLaser" => ("NPC_131", 1, 0.022f, -0.68f),
            "PlanteraHook" => ("NPC_263", 4, 0.030f, -0.90f),
            "PlanteraTentacle" => ("NPC_264", 4, 0.030f, -0.75f),
            "GolemHead" => ("NPC_246", 6, 0.026f, -1.50f),
            "GolemHeadFree" => ("NPC_249", 2, 0.026f, -1.65f),
            "GolemFistLeft" => ("NPC_247", 1, 0.026f, -0.50f),
            "GolemFistRight" => ("NPC_248", 1, 0.026f, -0.50f),
            "MoonLordHead" => ("NPC_396", 8, 0.033f, -4.422f),
            "MoonLordHandLeft" or "MoonLordHandRight" => ("NPC_397", 4, 0.0165f, -2.244f),
            "MoonLordTrueEye" => ("NPC_400", 4, 0.03f, -1.8f),
            "QueenSlimeMinionBlue" => ("NPC_658", 2, 0.040f, -0.64f),
            "QueenSlimeMinionPink" => ("NPC_659", 2, 0.040f, -0.64f),
            "QueenSlimeMinionPurple" => ("NPC_660", 4, 0.030f, -0.63f),
            "CultistClone" => ("NPC_440", 16, 0.034f, -1.10f),
            "CultistDragon" => ("NPC_454", 3, 0.030f, -1.55f),
            "SolarSolenian" => ("NPC_419", 17, 0.030f, -1.15f),
            "SolarCorite" => ("NPC_418", 8, 0.032f, -0.832f),
            "SolarDrakomire" => ("NPC_415", 10, 0.024f, -0.672f),
            "SolarDrakomireRider" => ("NPC_416", 10, 0.022f, -0.88f),
            "SolarSroller" => ("NPC_417", 15, 0.028f, -1.008f),
            "SolarDrakanian" => ("NPC_518", 10, 0.024f, -0.816f),
            "SolarCrawltipede" => ("NPC_412", 1, 0.035f, -1.05f),
            "VortexRifleman" => ("NPC_425", 13, 0.030f, -1.15f),
            "Vortexian" => ("NPC_429", 10, 0.030f, -0.99f),
            "VortexHornet" => ("NPC_427", 9, 0.032f, -0.704f),
            "VortexHornetQueen" => ("NPC_426", 15, 0.026f, -0.91f),
            "VortexLarva" => ("NPC_428", 5, 0.036f, -0.612f),
            "NebulaBrain" => ("NPC_420", 6, 0.030f, -1.15f),
            "NebulaPredictor" => ("NPC_424", 12, 0.030f, -0.99f),
            "NebulaBeast" => ("NPC_423", 12, 0.026f, -0.702f),
            "NebulaHeadcrab" => ("NPC_421", 6, 0.030f, -0.63f),
            "StardustCellBig" => ("NPC_405", 4, 0.030f, -1.15f),
            "StardustCellSmall" => ("NPC_406", 2, 0.034f, -0.51f),
            "StardustFlowInvader" => ("NPC_407", 5, 0.025f, -0.925f),
            "StardustTwinklePopper" => ("NPC_409", 11, 0.030f, -0.57f),
            "StardustTwinkle" => ("NPC_410", 5, 0.036f, -0.36f),
            "StardustStargazer" => ("NPC_411", 11, 0.030f, -0.99f),
            "StardustMilkywayWeaver" => ("NPC_402", 1, 0.035f, -0.315f),
            "Wraith" => ("NPC_82", 4, 0.030f, -0.80f),
            "MoonEnemy_305" => ("NPC_305", 6, 0.03125f, -0.62f),
            "MoonEnemy_315" => ("NPC_315", 11, 0.03125f, -1.10f),
            "MoonEnemy_326" => ("NPC_326", 14, 0.03125f, -0.62f),
            "MoonEnemy_329" => ("NPC_329", 10, 0.03125f, -0.48f),
            "MoonEnemy_330" => ("NPC_330", 8, 0.03125f, -0.68f),
            "MoonEnemy_338" => ("NPC_338", 15, 0.03125f, -0.62f),
            "MoonEnemy_341" => ("NPC_341", 6, 0.03125f, -0.37f),
            "MoonEnemy_342" => ("NPC_342", 3, 0.03125f, -0.62f),
            "MoonEnemy_343" => ("NPC_343", 10, 0.03125f, -1.20f),
            "MoonEnemy_347" => ("NPC_347", 8, 0.03125f, -0.78f),
            "MoonEnemy_348" => ("NPC_348", 9, 0.03125f, -1.18f),
            "MoonEnemy_350" => ("NPC_350", 20, 0.03125f, -0.62f),
            "MoonEnemy_351" => ("NPC_351", 10, 0.03125f, -1.40f),
            "MoonEnemy_352" => ("NPC_352", 6, 0.03125f, -0.84f),
            "MartianEnemy_381" => ("NPC_381", 9, 0.03125f, -0.75f),
            "MartianEnemy_382" => ("NPC_382", 9, 0.03125f, -0.71875f),
            "MartianEnemy_383" => ("NPC_383", 9, 0.03125f, -0.71875f),
            "MartianEnemy_384" => ("NPC_384", 1, 0.03125f, -52f * 0.03125f * 0.5f),
            "MartianEnemy_385" => ("NPC_385", 9, 0.03125f, -0.6875f),
            "MartianEnemy_386" => ("NPC_386", 11, 0.03125f, -0.71875f),
            "MartianEnemy_387" => ("NPC_387", 2, 0.03125f, -0.8125f),
            "MartianEnemy_388" => ("NPC_388", 2, 0.03125f, -0.5625f),
            "MartianEnemy_389" => ("NPC_389", 9, 0.03125f, -0.71875f),
            "MartianEnemy_390" => ("NPC_391", 6, 0.03125f, -0.84375f),
            "MartianEnemy_391" => ("NPC_391", 6, 0.03125f, -0.84375f),
            "MartianEnemy_520" => ("NPC_520", 8, 0.03125f, -1.78125f),
            "MartianEnemy_399" => ("NPC_399", 8, 0.03125f, -1.25f),
            "MartianSaucerTurret" => ("NPC_393", 18, 0.03125f, -0.5f),
            "MartianSaucerCannon" => ("NPC_394", 8, 0.03125f, -0.53125f),
            "BloodMoonEnemy_586" => ("NPC_586", 14, 0.03125f, -60f * 0.03125f * 0.5f),
            "BloodMoonEnemy_587" => ("NPC_587", 4, 0.03125f, -32f * 0.03125f * 0.5f),
            "BloodMoonEnemy_619" => ("NPC_619", 6, 0.03125f, -74f * 0.03125f * 0.5f),
            "BloodMoonEnemy_620" => ("NPC_620", 21, 0.03125f, -84f * 0.03125f * 0.5f),
            "BloodMoonEnemy_621" => ("NPC_621", 1, 0.03125f, -74f * 0.03125f * 0.5f),
            "PirateEnemy_212" => ("NPC_212", 16, 0.03125f, -0.875f),
            "PirateEnemy_213" => ("NPC_213", 16, 0.03125f, -0.875f),
            "PirateEnemy_214" => ("NPC_214", 20, 0.03125f, -0.9375f),
            "PirateEnemy_215" => ("NPC_215", 20, 0.03125f, -0.9375f),
            "PirateEnemy_216" => ("NPC_216", 20, 0.03125f, -0.9375f),
            "PirateEnemy_252" => ("NPC_252", 5, 0.03125f, -0.6875f),
            "PirateEnemy_662" => ("NPC_662", 4, 0.03125f, -0.90625f),
            "PirateShipCannon" => ("NPC_492", 9, 0.03125f, -0.75f),
            _ => world.StatueMechanisms.ProxySprite(typeId) ?? ("NPC_3", 3, 0.041f, -0.95f),
        };
    }

    public void ApplyNetworkState(Vector3 position, float yaw, int health, int maxHealth, bool snap = false) =>
        ApplyNetworkState(position, yaw, health, maxHealth, BossPhaseIndex, BossStateCode, snap);

    public void ApplyNetworkState(Vector3 position, float yaw, int health, int maxHealth,
        int bossPhase, int bossState, bool snap = false)
    {
        _targetPosition = position;
        _targetYaw = yaw;
        Health = Mathf.Max(0, health);
        MaxHealth = Mathf.Max(1, maxHealth);
        ApplyBossSyncState(bossPhase, bossState);
        if (snap || !_initialized)
        {
            _initialized = true;
            GlobalPosition = position;
            Rotation = new Vector3(0, yaw, 0);
        }
    }

    private void ApplyBossSyncState(int phase, int state)
    {
        phase = Mathf.Max(0, phase);
        bool changed = phase != BossPhaseIndex || state != BossStateCode;
        if (!changed) return;
        bool phaseEvent = phase != BossPhaseIndex ||
            ((state ^ BossStateCode) & ((1 << 16) | (1 << 17))) != 0;
        BossPhaseIndex = phase;
        BossStateCode = state;
        if (!phaseEvent) return;
        BossPhaseChangeEvents++;
        UpdateBossPhaseVisual();
    }

    private void UpdateBossPhaseVisual()
    {
        var quad = _proxySprite?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        bool active = BossPhaseIndex > 0 || BossPhase2Flag || BossEnragedFlag;
        BossPhaseVisualActive = active;
        if (quad == null) return;
        if (!active)
        {
            quad.MaterialOverlay = null;
            return;
        }
        _phaseOverlayMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _phaseOverlayMaterial.AlbedoColor = BossEnragedFlag
            ? new Color(1f, 0.28f, 0.18f, 0.24f)
            : new Color(1f, 0.72f, 0.32f, 0.2f);
        quad.MaterialOverlay = _phaseOverlayMaterial;
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (IsDead) return;
        Network?.RequestEntityDamage(NetId, amount, (int)type, false);
    }

    /// <summary>
    /// Client weapon hit: roll vanilla Main.DamageVar locally (using the local player's luck),
    /// then send pre-defense damage plus the crit flag so the host applies defense before
    /// doubling critical damage in NPC.StrikeNPC order.
    /// </summary>
    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type,
        bool crit, bool rollDamageVariance = false, int armorPenetration = 0)
    {
        if (IsDead) return;
        if (rollDamageVariance && amount > 0)
            amount = DamageVariance.Roll(amount, Network?.Player?.Luck ?? 0f);
        Network?.RequestEntityDamage(NetId, amount, (int)type, crit);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _clock += dt;
        GlobalPosition = GlobalPosition.Lerp(_targetPosition, Mathf.Clamp(dt * 12f, 0f, 1f));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _targetYaw, Mathf.Clamp(dt * 10f, 0f, 1f)), 0);
    }
}
