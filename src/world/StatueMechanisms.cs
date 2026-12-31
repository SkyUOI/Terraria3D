using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.enemies;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>Wiring.HitWireSingle tile 105, first 51 styles. Each world owns its own CheckMech clocks.</summary>
internal sealed class StatueMechanisms
{
    private const float Pixel = Constants.BlockSize / 16f;
    private readonly Dictionary<Vector3I, double> _readyAt = [];
    private double _ticks;

    public void Advance(double delta)
    {
        _ticks += delta * 60;
        foreach (var entry in _readyAt)
            if (_ticks + 1e-6 >= entry.Value) _readyAt.Remove(entry.Key);
    }

    // NPC.SetDefaults (normal), Main.npcFrameCount and Wiring.NewNPC offsets in source pixels.
    private sealed record Creature(string Id, int Sheet, int Frames, int Width, int Height,
        int Damage, int Defense, int Life, float Knockback = 1, bool Flies = false, int Up = 12, int Left = 0);

    private static readonly Dictionary<string, Creature[]> Creatures = new()
    {
        ["SlimeStatue"] = [new("BlueSlime", 1, 2, 24, 18, 7, 2, 25)],
        ["GoblinStatue"] = [new("GoblinScout", 73, 16, 18, 40, 20, 6, 80, .7f, Up: 0)],
        ["BatStatue"] = [new("CaveBat", 49, 5, 22, 18, 13, 2, 16, .8f, true, 6, 4)],
        ["FishStatue"] = [new("Goldfish", 55, 6, 20, 18, 0, 0, 5, .5f)],
        ["BunnyStatue"] = [new("Bunny", 46, 7, 18, 20, 0, 0, 5)],
        ["SkeletonStatue"] = [new("Skeleton", 21, 15, 18, 40, 20, 8, 60, .5f, Up: 0)],
        ["ImpStatue"] = [new("FireImp", 24, 10, 18, 40, 30, 16, 70, .5f, Up: 0)],
        ["HornetStatue"] = [new("Hornet", 42, 3, 34, 32, 26, 12, 48, .5f, true)],
        ["CrabStatue"] = [new("Crab", 67, 8, 28, 20, 20, 10, 40)],
        ["JellyfishStatue"] = [new("BlueJellyfish", 63, 7, 26, 26, 25, 4, 34)],
        ["ChestStatue"] = [new("Mimic", 85, 18, 24, 24, 30, 12, 300, .3f, Up: 0, Left: 9)],
        ["BirdStatue"] = [new("Bird", 74, 5, 14, 14, 0, 0, 5, .8f, true)],
        ["CorruptStatue"] = [new("EaterOfSouls", 6, 2, 30, 30, 22, 8, 40, .5f, true, 0)],
        ["EyeballStatue"] = [new("DemonEye", 2, 2, 30, 32, 18, 2, 60, .8f, true, 0)],
        ["PiranhaStatue"] = [new("Piranha", 58, 6, 18, 20, 25, 2, 30)],
        ["SharkStatue"] = [new("Shark", 65, 4, 100, 24, 40, 2, 300, .7f)],
        ["SquirrelStatue"] =
        [
            new("SquirrelRed", 538, 6, 18, 20, 0, 0, 5, Up: 0),
            new("Squirrel", 299, 6, 18, 20, 0, 0, 5, Up: 0)
        ],
        ["ButterflyStatue"] = [new("Butterfly", 356, 24, 10, 10, 0, 0, 5, Flies: true, Up: 0)],
        ["WormStatue"] = [new("Worm", 357, 2, 10, 4, 0, 0, 5, Up: 0)],
        ["FireflyStatue"] =
        [
            new("Firefly", 355, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("LightningBug", 358, 4, 12, 12, 0, 0, 5, Flies: true, Up: 0)
        ],
        ["ScorpionStatue"] =
        [
            new("ScorpionBlack", 366, 4, 26, 18, 0, 0, 5, Up: 0),
            new("Scorpion", 367, 4, 26, 18, 0, 0, 5, Up: 0)
        ],
        ["SnailStatue"] =
        [
            new("Snail", 359, 6, 12, 12, 0, 0, 5, Flies: true, Up: 0),
            new("GlowingSnail", 360, 6, 14, 14, 0, 0, 5, Flies: true, Up: 0)
        ],
        ["GrasshopperStatue"] = [new("Grasshopper", 377, 2, 14, 10, 0, 0, 5, Up: 0)],
        ["MouseStatue"] = [new("Mouse", 300, 6, 14, 12, 0, 0, 5, Up: 0)],
        ["DuckStatue"] =
        [
            new("Duck", 362, 15, 22, 26, 0, 0, 5, Up: 0),
            new("DuckWhite", 364, 15, 22, 26, 0, 0, 5, Up: 0)
        ],
        ["PenguinStatue"] = [new("Penguin", 148, 12, 16, 34, 0, 0, 5, Up: 0)],
        ["FrogStatue"] = [new("Frog", 361, 13, 12, 10, 0, 0, 5, Up: 0)],
        ["BuggyStatue"] =
        [
            new("Grubby", 485, 4, 10, 4, 0, 0, 5, Up: 0),
            new("Sluggy", 486, 4, 10, 4, 0, 0, 5, Up: 0),
            new("Buggy", 487, 4, 10, 4, 0, 0, 5, Up: 0)
        ],
        ["WallCreeperStatue"] = [new("WallCreeper", 164, 5, 50, 20, 30, 10, 80, 0.25f, Up: 0)],
        ["UnicornStatue"] = [new("Unicorn", 86, 16, 46, 42, 65, 30, 400, 0.3f, Up: 0)],
        ["DripplerStatue"] = [new("Drippler", 490, 8, 28, 30, 28, 14, 50, 0.6f, Flies: true, Up: 0)],
        ["WraithStatue"] = [new("Wraith", 82, 4, 24, 44, 65, 16, 160, 0.7f, Flies: true, Up: 0)],
        ["BoneSkeletonStatue"] = [new("BoneThrowingSkeleton", 449, 19, 18, 40, 20, 8, 60, 0.5f, Up: 0)],
        ["UndeadVikingStatue"] = [new("UndeadViking", 167, 15, 18, 40, 24, 10, 70, 0.5f, Up: 0)],
        ["MedusaStatue"] = [new("Medusa", 480, 25, 18, 40, 30, 20, 400, 0.15f, Up: 0)],
        ["HarpyStatue"] = [new("Harpy", 48, 6, 24, 34, 25, 8, 100, 0.6f, Flies: true, Up: 0)],
        ["PigronStatue"] =
        [
            new("PigronCorruption", 170, 14, 44, 36, 70, 16, 210, 0.5f, Flies: true, Up: 0),
            new("PigronHallow", 171, 14, 44, 36, 70, 16, 210, 0.5f, Flies: true, Up: 0),
            new("PigronCrimson", 180, 14, 44, 36, 70, 16, 210, 0.5f, Flies: true, Up: 0)
        ],
        ["HopliteStatue"] = [new("GreekSkeleton", 481, 19, 18, 40, 22, 10, 70, 0.4f, Up: 0)],
        ["GraniteGolemStatue"] = [new("GraniteGolem", 482, 20, 28, 48, 30, 18, 110, 0.35f, Up: 0)],
        ["ZombieArmStatue"] = [new("ArmedZombie", 430, 7, 18, 40, 14, 6, 45, 0.5f, Up: 0)],
        ["BloodZombieStatue"] = [new("BloodZombie", 489, 9, 18, 40, 20, 8, 75, 0.4f, Up: 0)],
        ["OwlStatue"] = [new("Owl", 611, 13, 18, 34, 0, 0, 5, 0.8f, Up: 0)],
        ["SeagullStatue"] = [new("Seagull", 602, 15, 22, 26, 0, 0, 5, Up: 0)],
        ["DragonflyStatue"] =
        [
            new("BlackDragonfly", 595, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("BlueDragonfly", 596, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("GreenDragonfly", 597, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("OrangeDragonfly", 598, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("RedDragonfly", 599, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0),
            new("YellowDragonfly", 600, 4, 10, 10, 0, 0, 5, Flies: true, Up: 0)
        ],
        ["TurtleStatue"] =
        [
            new("Turtle", 616, 14, 22, 20, 0, 0, 5, 0.5f, Up: 0),
            new("TurtleJungle", 617, 14, 22, 20, 0, 0, 5, 0.5f, Up: 0)
        ],
        ["MacawStatue"] =
        [
            new("BlueMacaw", 672, 6, 14, 14, 0, 0, 5, 0.8f, Flies: true, Up: 0),
            new("ScarletMacaw", 671, 6, 14, 14, 0, 0, 5, 0.8f, Flies: true, Up: 0)
        ],
        ["ToucanStatue"] = [new("Toucan", 673, 6, 14, 14, 0, 0, 5, 0.8f, Flies: true, Up: 0)],
        ["CockatielStatue"] =
        [
            new("YellowCockatiel", 674, 6, 14, 14, 0, 0, 5, 0.8f, Flies: true, Up: 0),
            new("GrayCockatiel", 675, 6, 14, 14, 0, 0, 5, 0.8f, Flies: true, Up: 0)
        ],
    };

    private static readonly string[] Birds = ["Bird", "BirdBlue", "BirdRed"];
    private static readonly Dictionary<string, string[]> Pickups = new()
    {
        ["HeartStatue"] = ["Heart", "CandyApple", "CandyCane"],
        ["StarStatue"] = ["Star", "SoulCake", "SugarPlum"],
        ["BombStatue"] = ["Bomb"]
    };

    internal static bool IsWired(string id) => Creatures.ContainsKey(id) || Pickups.ContainsKey(id) ||
        id is "KingStatue" or "QueenStatue";

    public bool Trigger(Main world, PlacedHouseItem statue)
    {
        string id = statue.FurnitureId;
        var key = statue.VoxelPos;
        if (_readyAt.ContainsKey(key)) return false;
        // Vanilla checks the timer before checking population or clearance.
        bool royal = id is "KingStatue" or "QueenStatue";
        bool item = Pickups.TryGetValue(id, out var drops);
        _readyAt[key] = _ticks + (royal ? 300 : item ? 600 : 30);
        var origin = statue.GlobalPosition;
        // In 2D the spawn is drawn over the statue. In 3D a solid mesh hides it.
        // Use the front cell when unobstructed, retaining the anchor for limits.
        var front = origin + statue.GlobalBasis.Z * Constants.BlockSize;
        var cell = (Vector3I)world.Terrain.ToLocal(front + Vector3.Up * Pixel).Floor();
        if (Blocks.IsSolidModel(world.GetVoxelModel(cell)) ||
            Blocks.IsSolidModel(world.GetVoxelModel(cell + Vector3I.Up)) ||
            Blocks.IsSolidModel(world.GetVoxelModel(cell + Vector3I.Up * 2))) front = origin;
        if (royal) return Teleport(world, front, id == "KingStatue");
        if (drops != null)
        {
            foreach (var drop in drops)
                if (!CanSpawn(world, origin, drop, true)) return false;
            return world.SpawnManager.SpawnDroppedItem(drops[0], 1,
                front + Vector3.Up * ((drops[0] == "Bomb" ? 20 : 16) * Pixel)) != null;
        }

        var options = Creatures[id];
        // Wiring uses a weighted list (notably four regular snails to one glowing).
        int choice = options.Length == 1 ? 0 : id == "SnailStatue"
            ? (GD.RandRange(0, 4) == 4 ? 1 : 0)
            : GD.RandRange(0, options.Length - 1);
        var spec = options[choice];
        if (spec.Sheet == 164 && !CanSpawn(world, origin, "WallCreeperWall", false)) return false;
        if (!CanSpawn(world, origin, spec.Id, false)) return false;
        if (spec.Sheet is 42 or 65 or 86 or 170 or 171 or 180 && Obstructed(world, statue, spec.Sheet != 42))
        {
            VanillaDustBurst.Spawn(world, origin, 16, 10);
            return false;
        }
        if (spec.Id == "Bird")
            spec = GD.RandRange(0, 2) switch
            {
                1 => spec with { Id = Birds[1], Sheet = 297 },
                2 => spec with { Id = Birds[2], Sheet = 298 },
                _ => spec
            };
        Spawn(world, spec, front - statue.GlobalBasis.X * (spec.Left * Pixel));
        return true;
    }

    private static bool Obstructed(Main world, PlacedHouseItem statue, bool wide)
    {
        for (int x = wide ? -2 : -1; x <= (wide ? 3 : 1); x++)
            for (int y = wide ? 0 : 1; y <= 2; y++)
            {
                var pos = statue.VoxelPos + (Vector3I)(statue.GlobalBasis.X * x).Round() + Vector3I.Up * y;
                if (Blocks.IsSolidModel(world.GetVoxelModel(pos))) return true;
            }
        return false;
    }

    // Item.MechSpawn and NPC.MechSpawn use separate concentric limits, mapped to spheres in 3D.
    private static bool CanSpawn(Main world, Vector3 origin, string id, bool item)
    {
        int near = 0, middle = 0, total = 0;
        foreach (var child in world.Entities.GetChildren())
        {
            if (child is not Node3D node || node.IsQueuedForDeletion()) continue;
            if (item)
            {
                if (node is not DroppedItem drop || drop.ItemId != id) continue;
            }
            else
            {
                if (node is not Entity entity || entity.IsDead) continue;
                if (Population(entity.TypeId) != Population(id)) continue;
            }
            float distance = origin.DistanceTo(node.GlobalPosition) / Pixel;
            if (++total >= 10 || (distance < (item ? 300 : 200) && ++near >= 3) ||
                (distance < (item ? 800 : 600) && ++middle >= 6)) return false;
        }
        return true;
    }

    private static string Population(string id) => id switch
    {
        "BirdBlue" or "BirdRed" => "Bird",
        "PartyBunny" or "BunnySlimed" or "BunnyXmas" => "Bunny",
        "GoldfishWalker" => "Goldfish",
        "DuckWhite" or "DuckWhite2" or "Duck2" => "Duck",
        "Seagull2" => "Seagull",
        "TurtleJungle" => "Turtle",
        "BlueDragonfly" or "GreenDragonfly" or "OrangeDragonfly" or "RedDragonfly" or
            "YellowDragonfly" or "GoldDragonfly" => "BlackDragonfly",
        _ => id
    };

    private static bool Teleport(Main world, Vector3 origin, bool king)
    {
        List<Npc> choices = [];
        foreach (var node in world.GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || npc.IsDead || npc.IsQueuedForDeletion() || !world.IsAncestorOf(npc)) continue;
            bool eligible = king
                ? npc.TypeId is "Merchant" or "ArmsDealer" or "Guide" or "Demolitionist" or "Clothier" or
                    "GoblinTinkerer" or "Wizard" or "SantaClaus" or "Truffle" or "DyeTrader" or "Cyborg" or
                    "Painter" or "WitchDoctor" or "Pirate" or "TravellingMerchant" or "TravelingMerchant" or
                    "Angler" or "Tavernkeep" or "TaxCollector" or "Golfer"
                : npc.TypeId is "Nurse" or "Dryad" or "Mechanic" or "Steampunker" or "PartyGirl" or
                    "Stylist" or "BestiaryGirl" or "Zoologist" or "Princess";
            if (eligible) choices.Add(npc);
            if (choices.Count == 50) break;
        }
        if (choices.Count == 0) return false;
        var target = choices[GD.RandRange(0, choices.Count - 1)];
        float half = target.HitCollider?.Shape switch
        {
            CapsuleShape3D capsule => capsule.Height / 2,
            BoxShape3D box => box.Size.Y / 2,
            SphereShape3D sphere => sphere.Radius,
            _ => 0
        };
        target.GlobalPosition = origin + Vector3.Up * (half + Pixel);
        target.Velocity = Vector3.Zero;
        return true;
    }

    private static void Spawn(Main world, Creature spec, Vector3 origin)
    {
        Entity mob = spec.Damage == 0 ? new StatueCritter() : new Enemy();
        mob.TypeId = spec.Id;
        mob.SpawnedFromStatue = true;
        mob.Player = world.Player;
        mob.IsFlying = spec.Flies;
        int maxLife = spec.Life;
        int defense = spec.Defense;
        int contactDamage = spec.Damage;
        float knockbackResistance = 1f - spec.Knockback;
        if (spec.Damage > 0 && VanillaNpcIdMap.TryGet(spec.Id, out int npcId))
        {
            var stats = NpcDifficultyScaling.ApplyForMain(
                world, npcId, spec.Life, spec.Defense, spec.Damage, knockbackResistance);
            maxLife = stats.LifeMax;
            defense = stats.Defense;
            contactDamage = stats.Damage;
            knockbackResistance = stats.KnockbackResistance;
        }
        mob.ContactDamage = contactDamage;
        if (spec.Damage == 0) mob.AggroRange = 0;
        mob.Health = new HealthComponent { MaxHealth = maxLife, Defense = defense, KnockbackResistance = knockbackResistance };
        mob.AddChild(mob.Health);
        mob.Ai = new AiController();
        mob.AddChild(mob.Ai);
        var size = new Vector3(spec.Width, spec.Height, Mathf.Min(spec.Width, spec.Height)) * Pixel;
        mob.HitCollider = new CollisionShape3D { Shape = new BoxShape3D { Size = size } };
        mob.AddChild(mob.HitCollider);
        mob.AddChild(new Hd2dSprite
        {
            SpriteName = $"NPC_{spec.Sheet}",
            TotalFrames = spec.Frames,
            WalkFrameCount = spec.Frames,
            PixelWorldSize = Pixel,
            BottomOffsetY = -size.Y / 2,
            AlwaysAnimate = spec.Flies
        });
        mob.Position = world.Entities.ToLocal(origin + Vector3.Up * (spec.Up * Pixel + size.Y / 2));
        world.Entities.AddChild(mob);
        mob.AddToGroup("statue_spawn");
        world.Network?.TrackHostEntity(mob);
    }

    internal static (string, int, float, float)? ProxySprite(string id)
    {
        foreach (var variants in Creatures.Values)
            foreach (var c in variants)
                if (c.Id == id) return ($"NPC_{c.Sheet}", c.Frames, Pixel, -c.Height * Pixel / 2);
        return id is "BirdBlue" or "BirdRed" ? (id == "BirdBlue" ? "NPC_297" : "NPC_298", 5, Pixel, -7 * Pixel) : null;
    }
}

internal partial class StatueCritter : Entity
{
    public override void _Ready()
    {
        base._Ready();
        AmbientCritter.AttachCritterModel(this, out _);
    }
}
