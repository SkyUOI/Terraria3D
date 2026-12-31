using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding.hooks;

namespace Terraria3D.entities.spawning;

public partial class SpawnManager
{
    private Boss CreateProgrammaticBoss(string typeId, BossDefinition def)
    {
        var boss = new Boss { Name = typeId, TypeId = typeId };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = def.ColliderRadius },
        };
        boss.AddChild(collider);
        boss.HitCollider = collider;

        var model = new Node3D { Name = "Model" };
        boss.AddChild(model);
        var sprite = CreateBossSprite(def.SpriteName, def.SpriteFrames, def.PixelWorldSize);
        if (typeId == "Betsy")
        {
            // NPC_551 is an 11-frame vertical sheet (302x170 per frame).
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
        }
        if (typeId == "Deerclops")
        {
            // NPC_668 is a 5x5 sheet read column-major (25 frames of 218x240).
            sprite.TotalFrames = 25;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 5;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            float deerFrameHeight = 240f;
            var rawDeer = LocalAssets.RawImage(def.SpriteName);
            if (rawDeer != null) deerFrameHeight = rawDeer.GetHeight() / 5f;
            sprite.BottomOffsetY = -deerFrameHeight * def.PixelWorldSize * 0.5f;
        }
        if (typeId == "QueenSlime")
        {
            // NPC_657 is a 2-column x 16-row sheet read column-major (frames 0..23).
            sprite.TotalFrames = 24;
            sprite.SheetColumns = 2;
            sprite.SheetRows = 16;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            float queenFrameHeight = 122f;
            var rawQueen = LocalAssets.RawImage(def.SpriteName);
            if (rawQueen != null) queenFrameHeight = rawQueen.GetHeight() / 16f;
            sprite.BottomOffsetY = -queenFrameHeight * def.PixelWorldSize * 0.5f;
        }
        model.AddChild(sprite);
        boss.MainSprite = sprite;
        BossModel3D.TryAttach(boss, model, sprite, typeId);

        if (typeId is "DarkMage" or "DarkMageT3")
        {
            // NPC_564/565: 5 columns x 9 rows, column-major 45-frame sheet.
            sprite.TotalFrames = 45;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 9;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
            float frameHeight = 108f;
            var raw = LocalAssets.RawImage(def.SpriteName);
            if (raw != null) frameHeight = raw.GetHeight() / 9f;
            sprite.BottomOffsetY = -frameHeight * def.PixelWorldSize * 0.5f;
        }
        if (typeId is "Ogre" or "OgreT3")
        {
            // NPC_576/577: 5 columns x 10 rows, column-major 50-frame sheet.
            sprite.TotalFrames = 50;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 10;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
            float frameHeight = 174f;
            var raw = LocalAssets.RawImage(def.SpriteName);
            if (raw != null) frameHeight = raw.GetHeight() / 10f;
            sprite.BottomOffsetY = -frameHeight * def.PixelWorldSize * 0.5f;
        }

        if (typeId == "TheDestroyer")
        {
            // Vanilla GetDestroyerSegmentsCount(): 100 in getGoodWorld, else 80, + tail.
            int destroyerSegmentsCount = WorldPlan.GetGoodWorld ? 100 : 80;
            float segmentPixel = 0.020f;
            for (int i = 0; i <= destroyerSegmentsCount; i++)
            {
                bool tail = i == destroyerSegmentsCount;
                var segment = new Node3D { Name = $"DestroyerSegment_{i}" };
                var segmentSprite = CreateBossSprite(tail ? "NPC_136" : "NPC_135", tail ? 1 : 2, segmentPixel, animate: !tail);
                segmentSprite.Name = "Hd2dSprite";
                segment.AddChild(segmentSprite);
                if (BossModel3D.AttachPartModel(segment, tail ? "TheDestroyerTail" : "TheDestroyerBody", 0.68f) != null)
                    segmentSprite.Visible = false;
                var hitbox = new DestroyerSegmentHitbox
                {
                    Name = $"DestroyerHit_{i}",
                    OwnerBoss = boss,
                    IsTail = tail,
                    PartKind = tail ? "Tail" : "Body",
                    Defense = tail ? 35 : 30,
                    BaseContactDamage = tail ? 40 : 55,
                    ContactDamage = tail ? 40 : 55,
                };
                segment.AddChild(hitbox);
                boss.AddChild(segment);
                boss.RegisterDestroyerVisual(segment);
                boss.RegisterDestroyerHitbox(hitbox);
            }
        }

        var health = new HealthComponent { Name = "Health" };
        boss.AddChild(health);
        boss.Health = health;
        var loot = new LootComponent { Name = "Loot" };
        boss.AddChild(loot);
        boss.Loot = loot;
        return boss;
    }

    /// <summary>Spawn a Brain of Cthulhu Creeper minion linked to its owner boss.</summary>
    public ComBossMinion? SpawnComCreeper(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        var creeper = new ComBossMinion { Name = "Creeper", TypeId = "Creeper", OwnerBoss = owner };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.55f },
        };
        creeper.AddChild(collider);
        creeper.HitCollider = collider;
        var sprite = CreateBossSprite("NPC_267", 1, 0.026f);
        sprite.Name = "Hd2dSprite";
        creeper.AddChild(sprite);
        creeper.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (BossModel3D.AttachPartModel(creeper, "Creeper", 0.68f) != null)
            sprite.SuppressMesh = true;
        var health = new HealthComponent { Name = "Health" };
        creeper.AddChild(health);
        creeper.Health = health;
        creeper.Player = Player;
        creeper.DroppedItemScene = DroppedItemScene;
        creeper.DropParent = (Node3D)EntitiesContainer;
        EntitiesContainer.AddChild(creeper);
        creeper.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(creeper);
        return creeper;
    }

    /// <summary>Spawn an Etherian Wyvern (NPC 560) summoned by Betsy.</summary>
    public entities.bosses.BetsyWyvern? SpawnBetsyWyvern(entities.bosses.Boss? owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        var wyvern = new entities.bosses.BetsyWyvern
        {
            Name = "EtherianWyvern",
            TypeId = "EtherianWyvern",
            OwnerBoss = owner,
            Player = Player,
            DroppedItemScene = DroppedItemScene,
            DropParent = (Node3D)EntitiesContainer,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.65f },
        };
        wyvern.AddChild(collider);
        wyvern.HitCollider = collider;
        var sprite = CreateBossSprite("NPC_560", 4, 0.028f, animate: true);
        sprite.Name = "Hd2dSprite";
        wyvern.AddChild(sprite);
        wyvern.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        wyvern.AddChild(health);
        wyvern.Health = health;
        EntitiesContainer.AddChild(wyvern);
        wyvern.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(wyvern);
        return wyvern;
    }

    /// <summary>Spawn a Queen Slime royal slime minion (NPC 658/659/660).</summary>
    public entities.bosses.QueenSlimeMinion? SpawnQueenSlimeMinion(entities.bosses.Boss? owner, string kind, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string typeId = kind switch
        {
            "Bouncy" => "QueenSlimeMinionPink",
            "Heavenly" => "QueenSlimeMinionPurple",
            _ => "QueenSlimeMinionBlue",
        };
        string normalizedKind = kind is "Bouncy" or "Heavenly" ? kind : "Crystal";
        var minion = new entities.bosses.QueenSlimeMinion
        {
            Name = typeId,
            TypeId = typeId,
            MinionKind = normalizedKind,
            OwnerBoss = owner,
            ContactDamage = normalizedKind == "Heavenly" ? 50 : 40,
            MoveSpeed = normalizedKind switch { "Heavenly" => 6f, "Bouncy" => 5.5f, _ => 4.5f },
            IsFlying = true,
            Player = Player,
            DroppedItemScene = DroppedItemScene,
            DropParent = (Node3D)EntitiesContainer,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = normalizedKind == "Heavenly" ? 0.55f : 0.45f },
        };
        minion.AddChild(collider);
        minion.HitCollider = collider;
        string spriteName = normalizedKind switch
        {
            "Bouncy" => "NPC_659",
            "Heavenly" => "NPC_660",
            _ => "NPC_658",
        };
        int frames = normalizedKind == "Heavenly" ? 4 : 2;
        float pixel = normalizedKind == "Heavenly" ? 0.030f : 0.040f;
        var sprite = CreateBossSprite(spriteName, frames, pixel, animate: true);
        sprite.Name = "Hd2dSprite";
        minion.AddChild(sprite);
        minion.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        minion.AddChild(health);
        minion.Health = health;
        EntitiesContainer.AddChild(minion);
        minion.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(minion);
        return minion;
    }

    private int ScalePartDamage(int baseDamage, float expertDamageTweak = 1f)
    {
        string difficulty = Main?.WorldDifficulty ?? "Classic";
        float multiplier = difficulty switch
        {
            "Expert" => 2f * expertDamageTweak,
            "Master" or "Legendary" => 3f * expertDamageTweak,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(baseDamage * multiplier));
    }

    private T CreateBossPart<T>(Boss owner, string typeId, string name, string partKind,
        string spriteName, int frames, float pixelSize, Vector3 position,
        int maxHealth, int defense, int contactDamage, float moveSpeed, float colliderRadius,
        bool disableContact = false, bool addHitCollider = true,
        int sheetColumns = 1, int sheetRows = 0) where T : BossPart, new()
    {
        var part = new T
        {
            Name = name,
            TypeId = typeId,
            OwnerBoss = owner,
            PartKind = partKind,
            Player = Player,
            ContactDamage = contactDamage,
            MoveSpeed = moveSpeed,
            IsFlying = true,
            DisableContactDamage = disableContact,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = Mathf.Max(1, maxHealth),
            Defense = defense,
            KnockbackResistance = 0.5f,
        };
        part.AddChild(health);
        part.Health = health;
        if (addHitCollider)
        {
            var collider = new CollisionShape3D
            {
                Name = "HitCollider",
                Shape = new SphereShape3D { Radius = colliderRadius },
            };
            part.AddChild(collider);
            part.HitCollider = collider;
        }
        var sprite = CreateBossSprite(spriteName, frames, pixelSize, animate: frames > 1,
            sheetColumns, sheetRows);
        sprite.Name = "Hd2dSprite";
        part.AddChild(sprite);
        part.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        EntitiesContainer!.AddChild(part);
        part.GlobalPosition = position;
        owner.RegisterBossPart(part);
        Main?.Network?.TrackHostEntity(part);
        return part;
    }

    public DestroyerProbe? SpawnDestroyerProbe(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(200, diff, 0.75f, 0.85f);
        int dmg = ScalePartDamage(50, 0.8f);
        return CreateBossPart<DestroyerProbe>(owner, "Probe", "DestroyerProbe", "Probe",
            "NPC_139", 1, 0.030f, position, hp, 20, dmg, 5.5f, 0.5f);
    }

    public PrimeArm? SpawnPrimeArm(Boss owner, string kind, int index, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        (string sprite, int frames, int hp, int def, int dmg, float speed, float radius) = kind switch
        {
            "Saw" => ("NPC_129", 2, 9000, 38, 56, 7.4f, 0.95f),
            "Vice" => ("NPC_130", 2, 9000, 34, 52, 7.0f, 0.95f),
            "Laser" => ("NPC_131", 1, 6000, 20, 29, 6.2f, 0.85f),
            _ => ("NPC_128", 1, 7000, 23, 30, 6.2f, 0.95f),
        };
        int scaledHp = BossPart.ScaleMaxHealth(hp, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(dmg, 0.85f);
        string partKind = "Prime" + kind;
        var arm = CreateBossPart<PrimeArm>(owner, partKind, partKind, partKind,
            sprite, frames, 0.022f, position, scaledHp, def, contact, speed, radius);
        arm.ArmKind = kind;
        arm.ArmIndex = index;
        if (BossModel3D.AttachPartModel(arm, partKind, 0.82f) != null &&
            arm.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } armSprite)
            armSprite.SuppressMesh = true;
        return arm;
    }

    public PlanteraAppendage? SpawnPlanteraHook(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(4000, diff, 1f, 0.85f);
        int contact = ScalePartDamage(60, 1f);
        var hook = CreateBossPart<PlanteraAppendage>(owner, "PlanteraHook", "PlanteraHook", "PlanteraHook",
            "NPC_263", 4, 0.030f, position, hp, 24, contact, 7.5f, 0.8f, addHitCollider: false);
        hook.IsHook = true;
        hook.SlotIndex = slot;
        hook.SlotCount = 3;
        hook.DamageImmune = true;
        return hook;
    }

    public PlanteraAppendage? SpawnPlanteraTentacle(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(1000, diff, 1f, 0.85f);
        int contact = ScalePartDamage(60, 1.15f);
        var tentacle = CreateBossPart<PlanteraAppendage>(owner, "PlanteraTentacle", "PlanteraTentacle", "PlanteraTentacle",
            "NPC_264", 4, 0.030f, position, hp, 20, contact, 8.0f, 0.75f);
        tentacle.IsHook = false;
        tentacle.SlotIndex = slot;
        tentacle.SlotCount = 8;
        return tentacle;
    }

    public GolemPart? SpawnGolemHead(Boss owner, bool freeHead, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int baseHp = freeHead ? 16000 : 25000;
        int baseDmg = freeHead ? 80 : 64;
        int def = freeHead ? 32 : 20;
        int hp = BossPart.ScaleMaxHealth(baseHp, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(baseDmg, 0.8f);
        string kind = freeHead ? "FreeHead" : "Head";
        string id = freeHead ? "GolemHeadFree" : "GolemHead";
        var head = CreateBossPart<GolemPart>(owner, id, id, id,
            freeHead ? "NPC_249" : "NPC_246", freeHead ? 2 : 6, 0.026f, position,
            hp, def, contact, 10f, freeHead ? 1.15f : 1.2f);
        head.GolemPartKind = kind;
        if (BossModel3D.AttachPartModel(head, "GolemHead", freeHead ? 0.72f : 0.8f) != null)
            head.GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?.Visible = false;
        if (freeHead) head.DamageImmune = true;
        return head;
    }

    public GolemPart? SpawnGolemFist(Boss owner, bool left, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(59, 0.8f);
        string kind = left ? "FistLeft" : "FistRight";
        string id = left ? "GolemFistLeft" : "GolemFistRight";
        var fist = CreateBossPart<GolemPart>(owner, id, id, id,
            left ? "NPC_247" : "NPC_248", 1, 0.026f, position, hp, 28, contact, 9f, 0.8f);
        fist.GolemPartKind = kind;
        if (BossModel3D.AttachPartModel(fist, id, 0.78f) != null &&
            fist.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fistSprite)
            fistSprite.SuppressMesh = true;
        return fist;
    }

    public MoonLordPart? SpawnMoonLordHead(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(45000, diff, 0.75f, 0.85f);
        var head = CreateBossPart<MoonLordPart>(owner, "MoonLordHead", "MoonLordHead", "MoonLordHead",
            "NPC_396", 8, 0.033f, position, hp, 50, 0, 13f, 2.1f,
            disableContact: true, sheetColumns: 3, sheetRows: 3);
        if (BossModel3D.AttachPartModel(head, "MoonLordHead", 1.0f) is { } headModel)
        {
            headModel.Position = new Vector3(0f, -3.7f, 0f);
            if (head.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } headSprite)
                headSprite.SuppressMesh = true;
        }
        return head;
    }

    public MoonLordPart? SpawnMoonLordHand(Boss owner, bool right, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(25000, diff, 0.75f, 0.85f);
        string id = right ? "MoonLordHandRight" : "MoonLordHandLeft";
        var hand = CreateBossPart<MoonLordPart>(owner, id, id, id,
            "NPC_397", 4, 0.0165f, position, hp, 40, 0, 10f, 1.45f,
            disableContact: true);
        hand.HandSide = right ? 1 : -1;
        if (BossModel3D.AttachPartModel(hand, right ? "MoonLordHand" : "MoonLordHandLeft", 1.0f) is { } handModel)
        {
            handModel.Position = new Vector3(0f, -2.1f, 0f);
            if (hand.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } handSprite)
                handSprite.SuppressMesh = true;
        }
        return hand;
    }

    public MoonLordPart? SpawnMoonLordTrueEye(Boss owner, Vector3 position, int startCycleTicks = 0)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(100, diff, 1f, 1f);
        int contact = ScalePartDamage(60, 1f);
        var eye = CreateBossPart<MoonLordPart>(owner, "MoonLordTrueEye", "MoonLordTrueEye", "MoonLordTrueEye",
            "NPC_400", 4, 0.03f, position, hp, 0, contact, 5.5f, 0.8f);
        eye.DamageImmune = true;
        eye.EyeSlot = Mathf.Max(0, owner.CountBossParts("MoonLordTrueEye") - 1);
        eye.StartTrueEyeCycle(startCycleTicks);
        return eye;
    }

    /// <summary>
    /// Martian Saucer turret (NPC 393: 5000 HP) or cannon (NPC 394: 3500 HP). Both have
    /// 20 defense / 60 contact damage, life tweak 0.85 (Master tweak 1.0), no knockback.
    /// </summary>
    public MartianSaucerPart? SpawnMartianSaucerPart(Boss owner, bool turret, bool right, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(turret ? 5000 : 3500, diff, 0.85f, 1.0f);
        int contact = ScalePartDamage(60, 1f);
        string typeId = turret ? "MartianSaucerTurret" : "MartianSaucerCannon";
        string name = $"{typeId}{(right ? "Right" : "Left")}";
        var part = CreateBossPart<MartianSaucerPart>(owner, typeId, name, typeId,
            turret ? "NPC_393" : "NPC_394", turret ? 18 : 8, 0.03125f, position,
            hp, 20, contact, 12f, turret ? 0.55f : 0.7f);
        part.IsTurret = turret;
        part.IsRightSide = right;
        if (BossModel3D.AttachPartModel(part, typeId, turret ? 0.85f : 0.78f) != null &&
            part.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } saucerSprite)
            saucerSprite.SuppressMesh = true;
        return part;
    }

    /// <summary>
    /// Flying Dutchman cannon port (NPC 492): 2000 HP / 20 defense / 30 contact damage,
    /// Expert life tweak 0.85, Master tweak 1.0, 9-frame NPC_492 sprite.
    /// </summary>
    public PirateShipCannon? SpawnPirateShipCannon(Boss owner, int index, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(2000, diff, 0.85f, 1.0f);
        int contact = ScalePartDamage(30, 1f);
        var cannon = CreateBossPart<PirateShipCannon>(owner, "PirateShipCannon",
            $"PirateShipCannon_{index}", "PirateShipCannon",
            "NPC_492", 9, 0.03125f, position, hp, 20, contact, 12f, 0.55f);
        cannon.CannonIndex = index;
        if (BossModel3D.AttachPartModel(cannon, "PirateShipCannon", 0.82f) != null &&
            cannon.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } cannonSprite)
            cannonSprite.SuppressMesh = true;
        return cannon;
    }

    public CultistClone? SpawnCultistClone(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        var clone = CreateBossPart<CultistClone>(owner, "CultistClone", "CultistClone", "CultistClone",
            "NPC_440", 16, 0.034f, position, hp, 35, 0, 4f, 0.85f,
            disableContact: true);
        clone.SlotIndex = slot;
        if (BossModel3D.AttachPartModel(clone, "LunaticCultist", 0.85f) != null &&
            clone.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } cloneSprite)
            cloneSprite.SuppressMesh = true;
        return clone;
    }

    public CultistDragon? SpawnCultistDragon(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(100, 0.75f);
        return CreateBossPart<CultistDragon>(owner, "CultistDragon", "CultistDragon", "CultistDragon",
            "NPC_454", 3, 0.030f, position, hp, 15, contact, 8.5f, 1.1f);
    }

    public int CountActiveLunarEnemies(string pillarTypeId)
    {
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && !entity.IsDead &&
                entity is enemies.LunarEnemy lunar && lunar.PillarTypeId == pillarTypeId)
                count++;
        }
        return count;
    }

    public int CountActiveLunarEnemies(string pillarTypeId, string typeId)
    {
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && !entity.IsDead &&
                entity is enemies.LunarEnemy lunar &&
                lunar.PillarTypeId == pillarTypeId && lunar.TypeId == typeId)
                count++;
        }
        return count;
    }

    /// <summary>Deterministic vanilla weighted selection helper for the pillar roster.</summary>
    public string SelectLunarEnemyTypeForPillar(string pillarType, int roll, int conversionRoll) =>
        enemies.LunarEnemyCatalog.PickForPillar(pillarType, roll, conversionRoll);

    public enemies.LunarEnemy? SpawnLunarEnemyForPillar(Boss pillar)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null ||
            pillar == null || !GodotObject.IsInstanceValid(pillar))
            return null;
        if (CountActiveLunarEnemies(pillar.TypeId) >= 6)
            return null;

        string typeId = string.Empty;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            string candidate = enemies.LunarEnemyCatalog.PickForPillar(
                pillar.TypeId, GD.RandRange(0, int.MaxValue - 1), GD.RandRange(0, int.MaxValue - 1));
            if (string.IsNullOrEmpty(candidate) || !enemies.LunarEnemyCatalog.TryGet(candidate, out var candidateDef))
                continue;
            if (CountActiveLunarEnemies(pillar.TypeId, candidate) >= candidateDef.MaxCount)
                continue;
            typeId = candidate;
            break;
        }
        if (string.IsNullOrEmpty(typeId)) return null;

        float angle = (float)GD.RandRange(0, Mathf.Tau);
        float dist = (float)GD.RandRange(3.5, 7.0);
        Vector3 pos = pillar.GlobalPosition +
            new Vector3(Mathf.Cos(angle) * dist, (float)GD.RandRange(-1.5, 2.0), Mathf.Sin(angle) * dist);
        return SpawnLunarEnemy(typeId, pos, pillar.TypeId);
    }

    public enemies.LunarEnemy? SpawnLunarEnemy(string typeId, Vector3 position, string pillarTypeId = "")
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!EntityRegistry.Exists(typeId)) return null;
        if (!enemies.LunarEnemyCatalog.TryGet(typeId, out var definition)) return null;
        string pillar = string.IsNullOrEmpty(pillarTypeId) ? definition.PillarTypeId : pillarTypeId;

        var enemy = new enemies.LunarEnemy
        {
            Name = typeId,
            TypeId = typeId,
            PillarTypeId = pillar,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = definition.ColliderRadius },
        };
        enemy.AddChild(collider);
        enemy.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = definition.SpriteName,
            TotalFrames = definition.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = definition.Frames,
            AnimationFps = 10f,
            PixelWorldSize = definition.PixelWorldSize,
            BottomOffsetY = -LunarSpriteHeightWorld(definition) * 0.5f,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        enemy.AddChild(health);
        enemy.Health = health;
        var loot = new LootComponent { Name = "Loot", LootTable = [] };
        enemy.AddChild(loot);
        enemy.Loot = loot;
        enemy.DroppedItemScene = DroppedItemScene;
        enemy.DropParent = (Node3D)EntitiesContainer;
        enemy.Player = Player;
        enemy.Position = Main.Entities.ToLocal(position);
        EntitiesContainer!.AddChild(enemy);
        _activeEntities.Add(enemy);
        Main?.Network?.TrackHostEntity(enemy);
        HookManager.Fire("OnSpawn", enemy);
        return enemy;
    }

    private static float LunarSpriteHeightWorld(enemies.LunarEnemyDefinition definition)
    {
        var raw = LocalAssets.RawImage(definition.SpriteName);
        int rows = definition.Frames > 0 ? definition.Frames : 1;
        int frameHeight = raw != null ? Mathf.Max(1, raw.GetHeight() / rows) : 1;
        return frameHeight * definition.PixelWorldSize;
    }

    public enemies.WraithEnemy? SpawnWraith(Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!EntityRegistry.Exists("Wraith")) return null;
        var wraith = new enemies.WraithEnemy
        {
            Name = "Wraith",
            TypeId = "Wraith",
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.6f },
        };
        wraith.AddChild(collider);
        wraith.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_82",
            TotalFrames = 4,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 4,
            AnimationFps = 10f,
            PixelWorldSize = 0.030f,
            BottomOffsetY = -0.80f,
            AlwaysAnimate = true,
        };
        wraith.AddChild(sprite);
        wraith.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        wraith.AddChild(health);
        wraith.Health = health;
        var loot = new LootComponent { Name = "Loot", LootTable = [] };
        wraith.AddChild(loot);
        wraith.Loot = loot;
        wraith.DroppedItemScene = DroppedItemScene;
        wraith.DropParent = (Node3D)EntitiesContainer;
        wraith.Player = Player;
        wraith.Position = Main.Entities.ToLocal(position);
        EntitiesContainer!.AddChild(wraith);
        _activeEntities.Add(wraith);
        Main?.Network?.TrackHostEntity(wraith);
        HookManager.Fire("OnSpawn", wraith);
        GD.Print($"[SpawnManager] Spawned Wraith at {position}");
        return wraith;
    }

    private void OnSpawnTimerTimeout()
    {
        if (Main?.Network?.IsClient == true) return;
        CleanupFarEntities();
        CleanupDeadEntities();
        CleanupAmbientCritters();

        // Compute player voxel/depth/biome once per timer tick and share across critter + enemy spawn attempts.
        (Vector3I Voxel, DepthLayer Depth, string Biome)? tickContext = null;
        if (Target != null && Terrain != null && Player != null && Player.Enable && !Player.IsDead)
        {
            var voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
            using var tool = Terrain.GetVoxelTool();
            if (tool != null)
            {
                tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
                var depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
                string biome = ResolveSpawnBiome(voxel, tool, depth);
                tickContext = (voxel, depth, biome);
            }
        }

        _critterSpawnCarry += 0.35f;
        if (_critterSpawnCarry >= 1f && AmbientCritterCount < 6)
        {
            _critterSpawnCarry -= 1f;
            AttemptAmbientCritterSpawn(tickContext);
        }

        bool bloodMoon = Main?.WorldEvents?.IsBloodMoon == true;
        int limit = EffectiveMaxSpawns;
        // NPC.cs Blood Moon: spawnRate *= 0.3 (~3.3x more frequent). Approximate
        // with up to 3 spawn attempts per timer tick. Battle halves spawnRate
        // (2 attempts/tick) and Calm multiplies it by 1.65 (carried accumulator).
        double attempts = (bloodMoon ? 3.0 : 1.0) / EffectiveSpawnIntervalMultiplier;
        _spawnAttemptCarry += (float)attempts;
        if (_spawnAttemptCarry > 10f) _spawnAttemptCarry = 10f;
        while (_spawnAttemptCarry >= 1f && ActiveAmbientEnemyCount() < limit)
        {
            _spawnAttemptCarry -= 1f;
            AttemptSpawn(tickContext);
        }
    }

    private void CleanupFarEntities()
    {
        if (Target == null) return;

        for (int i = _activeEntities.Count - 1; i >= 0; i--)
        {
            var entity = _activeEntities[i];
            if (!IsInstanceValid(entity)) continue;
            // Town NPCs (Guide, Old Man, housed merchants, etc.) are permanent world
            // residents and must never be distance-despawned when the player explores.
            if (entity is npcs.Npc) continue;

            float dist = entity.GlobalPosition.DistanceTo(Target.GlobalPosition);
            if (dist > DespawnRange)
            {
                GD.Print($"[SpawnManager] Despawning {entity.TypeId} (distance: {dist:F1})");
                _activeEntities.RemoveAt(i);
                entity.QueueFree();
            }
        }
    }

    private void CleanupDeadEntities()
    {
        _activeEntities.RemoveAll(e => !IsInstanceValid(e) || e.IsDead);
    }

    private void CleanupAmbientCritters()
    {
        for (int i = _ambientCritters.Count - 1; i >= 0; i--)
        {
            var critter = _ambientCritters[i];
            if (!IsInstanceValid(critter) || critter.IsQueuedForDeletion() || critter.IsDead)
            {
                _ambientCritters.RemoveAt(i);
                continue;
            }
            if (Target != null && critter.GlobalPosition.DistanceTo(Target.GlobalPosition) > DespawnRange * 1.5f)
            {
                _ambientCritters.RemoveAt(i);
                critter.QueueFree();
            }
        }
    }

    /// <summary>Test/showcase hook: list all registered vanilla critter types.</summary>
    public string[] CritterCatalogTypesForTest()
    {
        var types = new string[CritterCatalog.All.Length];
        for (int i = 0; i < types.Length; i++) types[i] = CritterCatalog.All[i].TypeId;
        return types;
    }

    private static bool IsLegacySceneBoss(string typeId) =>
        typeId is "EyeOfCthulhu" or "KingSlime" or "Skeletron" or "WallOfFlesh" or "MoonLord";

    private static string? SelectedSummonItemForBoss(string typeId) => typeId switch
    {
        "EyeOfCthulhu" => "SuspiciousLookingEye",
        "KingSlime" => "SlimeCrown",
        "EaterOfWorlds" => "WormFood",
        "BrainOfCthulhu" => "BloodySpine",
        "QueenBee" => "Abeemination",
        "TheTwins" => "MechanicalEye",
        "TheDestroyer" => "MechanicalWorm",
        "SkeletronPrime" => "MechanicalSkull",
        "Skeletron" => "ClothierVoodooDoll",
        "WallOfFlesh" => "GuideVoodooDoll",
        "Golem" => "LihzahrdPowerCell",
        "MoonLord" => "CelestialSigil",
        "DukeFishron" => "TruffleWorm",
        "EmpressOfLight" => "EmpressButterfly",
        _ => null,
    };

    private bool AnyLiveBossOfType(params string[] typeIds)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is not entities.bosses.Boss boss || !GodotObject.IsInstanceValid(boss) ||
                boss.IsDead || boss.IsQueuedForDeletion())
                continue;
            foreach (string id in typeIds)
                if (boss.TypeId == id) return true;
        }
        return false;
    }

    private bool IsPlayerInUnderworld()
    {
        if (Player == null || Terrain == null) return false;
        var voxel = (Vector3I)Terrain.ToLocal(Player.GlobalPosition).Floor();
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld;
    }

    private bool IsNearLihzahrdAltar(float maxDistance = 6f)
    {
        var tree = GetTree();
        if (tree == null || Player == null) return false;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.StationId != "LihzahrdAltar")
                continue;
            if (station.GlobalPosition.DistanceTo(Player.GlobalPosition) <= maxDistance)
                return true;
        }
        return false;
    }

    private bool HasLiveCultistTabletNearPlayer(float maxDistance = 78f)
    {
        var tree = GetTree();
        if (tree == null || Player == null) return false;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not entities.Entity enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.IsDead || enemy.IsQueuedForDeletion() || enemy.TypeId != "CultistTablet")
                continue;
            if (enemy.GlobalPosition.DistanceTo(Player.GlobalPosition) <= maxDistance) return true;
        }
        return false;
    }

    private bool AnyDangerPreventsCelestialSigil()
    {
        var main = Main;
        if (main == null) return true;
        if (HasPendingBossSpawn && PendingBossType == "MoonLord") return true;
        if (!string.IsNullOrEmpty(main.WorldEvents?.ActiveInvasion)) return true;
        if (main.WorldEvents?.MoonEventActive == true) return true;
        return AnyLiveBossOfType("EyeOfCthulhu", "KingSlime", "EaterOfWorlds", "BrainOfCthulhu",
            "QueenBee", "Skeletron", "WallOfFlesh", "Retinazer", "Spazmatism", "TheDestroyer",
            "SkeletronPrime", "Plantera", "Golem", "LunaticCultist", "DukeFishron",
            "EmpressOfLight", "QueenSlime", "Deerclops", "Betsy", "MartianSaucer",
            "PirateShip", "DarkMage", "DarkMageT3", "Ogre", "OgreT3");
    }

    /// <summary>
    /// Enforce vanilla boss-summon use conditions when the call originates from the
    /// selected summon item (Player.ItemCheck_UseBossSpawners / ItemCheck_CheckCanUse).
    /// The item is reimbursed because Player.cs removes it after this call returns.
    /// </summary>
    private bool AllowBossSummonContext(string typeId)
    {
        if (Player == null) return true;
        string? itemId = Player.Inventory?.SelectedItem?.ItemId;
        if (string.IsNullOrEmpty(itemId)) return true;
        if (SelectedSummonItemForBoss(typeId) != itemId) return true;
        bool allowed = typeId switch
        {
            "EyeOfCthulhu" => Main?.IsNight == true && !AnyLiveBossOfType("EyeOfCthulhu"),
            "TheTwins" => Main?.IsNight == true &&
                !AnyLiveBossOfType("Retinazer", "Spazmatism", "TheTwins"),
            "TheDestroyer" => Main?.IsNight == true && !AnyLiveBossOfType("TheDestroyer"),
            "SkeletronPrime" => Main?.IsNight == true && !AnyLiveBossOfType("SkeletronPrime"),
            "WallOfFlesh" => IsPlayerInUnderworld(),
            "Golem" => Main?.IsHardmode == true && Main?.IsBossDefeated("Plantera") == true &&
                IsNearLihzahrdAltar() && !AnyLiveBossOfType("Golem"),
            "MoonLord" => Main?.IsHardmode == true && Main?.IsBossDefeated("Golem") == true &&
                !AnyDangerPreventsCelestialSigil() && !HasLiveCultistTabletNearPlayer(),
            _ => true,
        };
        if (allowed) return true;
        // Player.cs consumes one matching item unconditionally after this call; restore it.
        Player.Inventory?.AddItem(itemId, 1);
        return false;
    }

    /// <summary>Summon a boss (e.g. EyeOfCthulhu, KingSlime, EaterOfWorlds, Skeletron) above and in front of the player.</summary>
    public entities.bosses.Boss? SpawnBossNearPlayer(string typeId)
    {
        if (EntitiesContainer == null || Player == null)
            return null;
        if (!AllowBossSummonContext(typeId))
            return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn(typeId);
            return null;
        }
        if (typeId == "Mechdusa")
            return SpawnMechdusaNearPlayer();
        if (typeId == "TheTwins")
        {
            var lead = SpawnBossNearPlayer("Retinazer");
            SpawnBossNearPlayer("Spazmatism");
            return lead;
        }
        Vector3 spawnPos = Player.GlobalPosition + typeId switch
        {
            "KingSlime" => new Vector3(0f, 3f, -8f),
            "EaterOfWorlds" => new Vector3(-1.2f, 2.0f, -6.5f),
            "MoonLord" => new Vector3(0f, 3.6f, -13f),
            "WallOfFlesh" => new Vector3(0f, 4.2f, -12f),
            "BrainOfCthulhu" => new Vector3(0f, 5f, -12f),
            "DungeonGuardian" => new Vector3(0f, 5f, -12f),
            "QueenBee" => new Vector3(0f, 5f, -12f),
            "Retinazer" => new Vector3(4.5f, 5f, -11f),
            "Spazmatism" => new Vector3(-4.5f, 4.2f, -11f),
            "TheDestroyer" => new Vector3(0f, 6f, -16f),
            "SkeletronPrime" => new Vector3(0f, 6f, -12f),
            "Plantera" => new Vector3(0f, 4f, -11f),
            "Golem" => new Vector3(0f, 4f, -10f),
            "LunaticCultist" => new Vector3(0f, 4f, -11f),
            "DukeFishron" => new Vector3(0f, 5.5f, -14f),
            "EmpressOfLight" => new Vector3(0f, 5.5f, -14f),
            "QueenSlime" => new Vector3(0f, 4.5f, -12f),
            "Deerclops" => new Vector3(0f, 4.5f, -12f),
            "Betsy" => new Vector3(0f, 6.0f, -14f),
            _ => new Vector3(0f, 6f, -12f),
        };
        var boss = SpawnBossInternal(typeId, spawnPos);
        // Vanilla Player.UpdateEquips: holding ClothierVoodooDoll sets killClothier, and
        // NPC.SpawnSkeletron(redHatMode: true) marks Skeletron ai[3] = 1 for taunts.
        if (boss != null && typeId == "Skeletron" &&
            Player?.Inventory.SelectedItem?.ItemId == "ClothierVoodooDoll")
            boss.EnableRedHatSkeletronMode();
        return boss;
    }

    public bool AnySkeletronAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && GodotObject.IsInstanceValid(boss) &&
                !boss.IsDead && !boss.IsQueuedForDeletion() && boss.TypeId == "Skeletron")
                return true;
        }
        return false;
    }

    /// <summary>Vanilla NPC.SpawnSkeletron(..., redHatMode: true).</summary>
    public entities.bosses.Boss? SpawnRedHatSkeletron(Vector3 worldPos)
    {
        if (EntitiesContainer == null || Main?.Network?.IsClient == true || AnySkeletronAlive())
            return null;
        var boss = SpawnBossInternal("Skeletron", worldPos);
        boss?.EnableRedHatSkeletronMode();
        return boss;
    }

    public bool AnyMechdusaTargetAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && !boss.IsDead && IsMechdusaTarget(boss.TypeId)) return true;
        }
        return false;
    }

    private static bool IsMechdusaTarget(string? typeId) =>
        typeId is "SkeletronPrime" or "TheDestroyer" or "Retinazer" or "Spazmatism";

    /// <summary>
    /// Vanilla NPC.SpawnMechQueen in SpecialSeedFeatures.Mechdusa (Get Fixed Boi):
    /// spawns Skeletron Prime, Retinazer, Spazmatism, The Destroyer and two Probes at
    /// the same point, linked into the shared mechQueen formation. Vanilla has no
    /// four-boss combined health bar: BigProgressBarSystem tracks the nearest boss
    /// (Twins still share their two-NPC bar).
    /// </summary>
    public entities.bosses.Boss? SpawnMechdusaNearPlayer()
    {
        if (EntitiesContainer == null || Player == null || !WorldPlan.Mechdusa) return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn("Mechdusa");
            return null;
        }
        if (AnyMechdusaTargetAlive()) return null;
        Vector3 spawnPos = Player.GlobalPosition + new Vector3(0f, 6f, -12f);
        var prime = SpawnBossInternal("SkeletronPrime", spawnPos, announce: false);
        if (prime == null) return null;
        prime.MarkMechdusaQueen();
        var retinazer = SpawnBossInternal("Retinazer", spawnPos, announce: false);
        if (retinazer != null) retinazer.JoinMechdusaFormation(prime);
        var spazmatism = SpawnBossInternal("Spazmatism", spawnPos, announce: false);
        if (spazmatism != null) spazmatism.JoinMechdusaFormation(prime);
        var destroyer = SpawnBossInternal("TheDestroyer", spawnPos, announce: false);
        if (destroyer != null)
        {
            destroyer.JoinMechdusaFormation(prime);
            // Vanilla NewNPC(139, ai3 = -1 / +1, ai2 = Destroyer index): linked Probes.
            var probeLeft = SpawnDestroyerProbe(destroyer, spawnPos);
            if (probeLeft != null) probeLeft.LinkMechdusaFormation(destroyer, -1);
            var probeRight = SpawnDestroyerProbe(destroyer, spawnPos);
            if (probeRight != null) probeRight.LinkMechdusaFormation(destroyer, 1);
        }
        // Vanilla NPC.SpawnMechQueen / SpawnBoss: one Mechdusa line instead of four boss lines.
        VanillaChat.SayBossOrEvent(Main, "Legacy.LegacyMisc.107");
        return prime;
    }

    public int MechdusaTargetCountForTest()
    {
        if (GetTree() == null) return 0;
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && !boss.IsDead && IsMechdusaTarget(boss.TypeId)) count++;
        }
        return count;
    }

    public entities.bosses.Boss? SpawnBossAt(string typeId, Vector3 worldPos)
    {
        if (EntitiesContainer == null) return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn(typeId);
            return null;
        }
        return SpawnBossInternal(typeId, worldPos);
    }

    private entities.bosses.Boss? SpawnBossInternal(string typeId, Vector3 spawnPos, bool announce = true)
    {
        entities.bosses.Boss boss;
        if (typeId == "EaterOfWorlds")
        {
            boss = new entities.bosses.WormBoss { Name = "EaterOfWorlds", TypeId = typeId };
        }
        else if (IsLegacySceneBoss(typeId))
        {
            string snake = typeId.ToSnakeCase();
            string path = $"res://src/entities/bosses/{snake}.tscn";
            var scene = LocalAssets.Scene(path);
            if (scene == null)
                return null;

            boss = scene.Instantiate<entities.bosses.Boss>();
            boss.TypeId = typeId;
        }
        else if (BossCatalog.TryGet(typeId, out var definition))
        {
            boss = CreateProgrammaticBoss(typeId, definition);
            boss.Phases = definition.Phases;
        }
        else
        {
            string snake = typeId.ToSnakeCase();
            string path = $"res://src/entities/bosses/{snake}.tscn";
            var scene = LocalAssets.Scene(path);
            if (scene == null)
                return null;

            boss = scene.Instantiate<entities.bosses.Boss>();
            boss.TypeId = typeId;
        }
        if ((boss.Phases == null || boss.Phases.Length == 0) && BossCatalog.TryGet(typeId, out var catalogDef))
            boss.Phases = catalogDef.Phases;

        boss.Position = Main.Entities.ToLocal(spawnPos);
        boss.DroppedItemScene = DroppedItemScene;
        boss.DropParent = (Node3D)EntitiesContainer;
        boss.Player = Player;
        if (boss.Loot != null)
            boss.Loot.LootTable = LootComponent.GetDefaultTable(typeId);

        EntitiesContainer.AddChild(boss);
        _activeEntities.Add(boss);
        Main?.Network?.TrackHostEntity(boss);
        HookManager.Fire("OnSpawn", boss);
        if (typeId == "MoonLord")
        {
            // WorldGen.StartImpendingDoom (pillars or Celestial Sigil) prints LegacyMisc.52
            // in ChatColors.World before NPC.SpawnOnPlayer(398) prints the awoken line.
            bool alreadyAnnounced = _moonLordDoomMessagePending;
            _moonLordDoomMessagePending = false;
            if (!alreadyAnnounced)
                VanillaChat.SayWorld(Main, "Legacy.LegacyMisc.52");
        }
        if (announce)
            VanillaChat.AnnounceBossAwoken(Main, typeId);
        GD.Print($"[SpawnManager] Summoned Boss {typeId} at {spawnPos}");
        return boss;
    }
}
