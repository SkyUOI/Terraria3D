using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla 1.4.6.2 NPCDamageTracker / BossDamageTracker for <c>/bossdamage</c>.
/// Tracks boss-group damage per player and world credit (traps &amp; debuffs), keeps
/// the last 3 finished attempts (oldest non-latest expires after 54000 ticks), and
/// renders the exact vanilla report format and percentage rounding.
/// </summary>
public static class BossDamageTracker
{
    public const int MaxRecentAttempts = 3;
    public const int ExtraRecentExpiryTicks = 54000;

    public sealed class CreditEntry
    {
        public string Name { get; init; } = string.Empty;
        public bool IsWorld { get; init; }
        public long Damage { get; set; }
        public int HitCount { get; set; }
    }

    public sealed class Attempt
    {
        public string GroupId { get; init; } = string.Empty;
        public int StartedTick { get; set; }
        public int LastHitTick { get; set; }
        public int FinishedTick { get; set; } = -1;
        public bool Killed { get; set; }
        public int MaxHealth { get; set; }
        public int CurrentHealth { get; set; }
        public bool Finished => FinishedTick >= 0;
        public int DurationTicks => Math.Max(0, LastHitTick - StartedTick);
        public int TimeSinceLastHit => Math.Max(0, _ticks - LastHitTick);
        public long TotalDamage => Credits.Sum(c => c.Damage);
        public List<CreditEntry> Credits { get; } = [];
        internal List<WeakReference<Entity>> Members { get; } = [];
    }

    private static readonly List<Attempt> Recent = [];
    private static readonly Dictionary<string, Attempt> Active = new(StringComparer.Ordinal);
    private static int _ticks;
    private static int _lastEngineFrame = -1;
    private static ulong _sceneInstanceId;

    public static int CurrentTick => _ticks;

    public static void Reset()
    {
        Recent.Clear();
        Active.Clear();
        _ticks = 0;
        _lastEngineFrame = -1;
        _sceneInstanceId = 0;
    }

    /// <summary>Clear stale tracker state when entering a different world / scene.</summary>
    public static void EnsureScene(Node? node)
    {
        if (node == null || !GodotObject.IsInstanceValid(node)) return;
        var scene = node.GetTree()?.CurrentScene;
        if (scene == null || !GodotObject.IsInstanceValid(scene)) return;
        ulong id = scene.GetInstanceId();
        if (id == 0 || id == _sceneInstanceId) return;
        Reset();
        _sceneInstanceId = id;
    }

    /// <summary>Called from Entity._PhysicsProcess; advances once per rendered physics frame.</summary>
    public static void Tick()
    {
        int frame = (int)Engine.GetPhysicsFrames();
        if (_lastEngineFrame < 0)
        {
            _lastEngineFrame = frame;
            return;
        }
        int delta = frame - _lastEngineFrame;
        if (delta <= 0) return;
        _lastEngineFrame = frame;
        AdvanceTicks(delta);
    }

    public static void AdvanceTicks(int count)
    {
        if (count <= 0) return;
        _ticks += count;
        CheckActive();
        TrimRecent();
    }

    /// <summary>
    /// Register a live boss member so composite boss attempts stay active until every
    /// member (for example both Twins) has been defeated/removed.
    /// </summary>
    public static void RegisterMember(Entity member, string? groupId = null)
    {
        if (member == null || !GodotObject.IsInstanceValid(member)) return;
        EnsureScene(member);
        string? group = groupId ?? BossGroupKeyFor(member);
        if (string.IsNullOrEmpty(group)) return;
        if (!Active.TryGetValue(group!, out var attempt))
            attempt = new Attempt { GroupId = group!, StartedTick = _ticks, LastHitTick = _ticks };
        AddMember(attempt, member);
    }

    public static void RecordSpawn(string bossType, int maxHealth)
    {
        string? group = BossGroupKeyForType(bossType);
        if (string.IsNullOrEmpty(group)) return;
        if (!Active.ContainsKey(group!))
            Active[group!] = new Attempt { GroupId = group!, MaxHealth = Math.Max(1, maxHealth), CurrentHealth = maxHealth };
    }

    /// <summary>
    /// Record damage dealt to a boss or one of its mapped parts/minions.
    /// Non-player damage is credited to the vanilla "Traps &amp; Debuffs" world entry.
    /// </summary>
    public static void RecordDamage(Entity target, int damage, string? attackerName, bool playerAttack)
    {
        if (target == null || damage <= 0 || !GodotObject.IsInstanceValid(target)) return;
        EnsureScene(target);
        string? group = BossGroupKeyFor(target);
        if (string.IsNullOrEmpty(group)) return;
        if (target is CultistClone) return; // Vanilla illusions do not count toward the boss kill.
        if (target is MoonLordPart { IsTrueEye: true }) return;

        if (!Active.TryGetValue(group!, out var attempt))
        {
            attempt = new Attempt
            {
                GroupId = group!,
                StartedTick = _ticks,
                LastHitTick = _ticks,
                MaxHealth = target.Health?.MaxHealth ?? 1,
            };
            Active[group!] = attempt;
        }
        AddMember(attempt, target);
        if (attempt.Credits.Count == 0)
        {
            // Vanilla trackers start timing at the first damage, not the boss spawn.
            attempt.StartedTick = _ticks;
            attempt.LastHitTick = _ticks;
        }
        if (target.Health != null)
        {
            attempt.MaxHealth = Math.Max(1, target.Health.MaxHealth);
            attempt.CurrentHealth = Math.Max(0, target.Health.CurrentHealth);
        }

        string resolvedName = ResolveAttackerName(target, attackerName, playerAttack);
        bool world = !playerAttack || string.IsNullOrWhiteSpace(resolvedName);
        string key = world ? "world" : resolvedName;
        var entry = attempt.Credits.FirstOrDefault(c =>
            c.IsWorld == world && string.Equals(c.Name, key, StringComparison.Ordinal));
        if (entry == null)
        {
            entry = new CreditEntry
            {
                Name = world ? string.Empty : resolvedName,
                IsWorld = world,
            };
            attempt.Credits.Add(entry);
        }
        entry.Damage += damage;
        entry.HitCount++;
        attempt.LastHitTick = _ticks;
        attempt.CurrentHealth = Math.Max(0, attempt.CurrentHealth - damage);

        // Only the primary Boss/WormBoss death counts as a kill; parts dying do not.
        if (target is Boss && target.IsDead)
            attempt.Killed = true;

        CheckActive();
    }

    /// <summary>Vanilla NPCDamageTracker.BossKilled: mark the current boss attempt as a kill.</summary>
    public static void MarkKilled(Entity boss)
    {
        if (boss == null || !GodotObject.IsInstanceValid(boss)) return;
        string? group = BossGroupKeyFor(boss);
        if (string.IsNullOrEmpty(group) || !Active.TryGetValue(group!, out var attempt)) return;
        attempt.Killed = true;
    }

    /// <summary>Vanilla NPCDamageTracker.AddDamageToLastAttack (worm segments dying with the head, etc.).</summary>
    public static void RecordDamageToLastAttack(Entity target, int damage)
    {
        if (target == null || damage <= 0) return;
        EnsureScene(target);
        string? group = BossGroupKeyFor(target);
        if (string.IsNullOrEmpty(group) || !Active.TryGetValue(group!, out var attempt)) return;
        var last = attempt.Credits.Count > 0 ? attempt.Credits[^1] : null;
        if (last == null) return;
        last.Damage += damage;
        last.HitCount++;
        attempt.LastHitTick = _ticks;
        attempt.CurrentHealth = Math.Max(0, attempt.CurrentHealth - damage);
        if (target is Boss && target.IsDead) attempt.Killed = true;
        CheckActive();
    }

    /// <summary>Returns finished recent attempts, oldest first like vanilla RecentAttempts().</summary>
    public static IReadOnlyList<Attempt> RecentAttempts()
    {
        CheckActive();
        TrimRecent();
        return Recent.ToList();
    }

    public static IReadOnlyList<Attempt> ActiveAttempts() => Active.Values.ToList();

    /// <summary>
    /// Vanilla NPCDamageTracker.GetReport(forPlayer): the report is one message with the
    /// requesting player's own credit line wrapped in <c>[c/FFAF00:...]</c>. Chat rendering
    /// parses that markup (VanillaChatMarkup) so the own row renders in orange-yellow.
    /// </summary>
    public static string BuildReport(Attempt attempt, string? forPlayerName = null)
    {
        if (attempt == null) return string.Empty;
        var ordered = attempt.Credits
            .OrderByDescending(c => c.Damage)
            .ThenByDescending(c => c.HitCount)
            .ToList();
        int[] damages = ordered.Select(c => (int)Math.Min(int.MaxValue, c.Damage)).ToArray();
        int[] percentages = ordered.Count > 0 ? CalculatePercentages(damages) : [];
        int length = damages.Length > 0 ? damages.Max().ToString().Length : 1;

        var lines = new List<string>
        {
            VanillaChat.Format("Game.BossDamageCommand.Title", DisplayName(attempt)),
        };
        TimeSpan timeSpan = TimeSpan.FromSeconds(attempt.DurationTicks / 60.0);
        string time = $"{(int)timeSpan.TotalMinutes}:{timeSpan.Seconds:00}";
        lines.Add(VanillaChat.Format(
            attempt.Killed ? "Game.BossDamageCommand.KillTime" : "Game.BossDamageCommand.KillTimeEscaped",
            time));
        for (int i = 0; i < ordered.Count; i++)
        {
            var entry = ordered[i];
            string name = entry.IsWorld
                ? VanillaChat.Text("Game.BossDamageCommand.WorldCreditName")
                : entry.Name;
            var row = new System.Text.StringBuilder();
            row.Append(percentages[i]).Append('%');
            while (row.Length < 6) row.Append(' ');
            row.Append(damages[i]);
            while (row.Length < 8 + length) row.Append(' ');
            row.Append(name);
            string rowText = row.ToString();
            bool isOwnLine = !entry.IsWorld && !string.IsNullOrEmpty(forPlayerName) &&
                string.Equals(entry.Name, forPlayerName, StringComparison.Ordinal);
            lines.Add(isOwnLine ? $"[c/FFAF00:{rowText}]" : rowText);
        }
        return string.Join("\n", lines);
    }

    public static string DisplayName(Attempt attempt)
    {
        if (attempt.GroupId == "TheTwins")
            return VanillaChat.Text("Main.Enemies.TheTwins");
        if (attempt.GroupId == "MoonLord")
            return VanillaChat.Text("Main.Enemies.MoonLord");
        return VanillaChat.NpcTypeName(attempt.GroupId);
    }

    /// <summary>Exact vanilla NPCDamageTracker.CalculatePercentages (truncate + largest remainders to 100).</summary>
    public static int[] CalculatePercentages(int[] damages)
    {
        int sum = damages.Sum();
        int[] result = new int[damages.Length];
        double[] remainders = new double[damages.Length];
        if (sum <= 0) return result;
        int assigned = 0;
        for (int i = 0; i < damages.Length; i++)
        {
            double exact = (double)(damages[i] * 100) / sum;
            int whole = (int)exact;
            result[i] = whole;
            remainders[i] = exact - whole;
            assigned += whole;
        }
        for (; assigned < 100; assigned++)
        {
            int best = -1;
            double bestRemainder = 0.0;
            for (int i = 0; i < remainders.Length; i++)
            {
                if (remainders[i] > bestRemainder)
                {
                    bestRemainder = remainders[i];
                    best = i;
                }
            }
            if (best < 0) break;
            remainders[best] = 0.0;
            result[best]++;
        }
        return result;
    }

    private static void AddMember(Attempt attempt, Entity member)
    {
        foreach (var existing in attempt.Members)
        {
            if (existing.TryGetTarget(out var e) && ReferenceEquals(e, member))
                return;
        }
        attempt.Members.Add(new WeakReference<Entity>(member));
    }

    private static string ResolveAttackerName(Entity target, string? attackerName, bool playerAttack)
    {
        if (!playerAttack) return string.Empty;
        if (!string.IsNullOrWhiteSpace(attackerName)) return attackerName!.Trim();
        var main = target.GetTree()?.CurrentScene as Main;
        string? remote = main?.Network?.BannerAttacker;
        if (!string.IsNullOrWhiteSpace(remote)) return remote!.Trim();
        var player = target.Player;
        if (player == null || !GodotObject.IsInstanceValid(player))
            player = main?.Player;
        if (player != null && GodotObject.IsInstanceValid(player) && !string.IsNullOrWhiteSpace(player.PlayerName))
            return player.PlayerName.Trim();
        return string.Empty;
    }

    private static string? BossGroupKeyFor(Entity entity)
    {
        if (entity is BossPart part)
            return OwnerAliveGroup(part.OwnerBoss);
        if (entity is ComBossMinion minion)
            return OwnerAliveGroup(minion.OwnerBoss);
        if (entity is DestroyerProbe probe)
            return probe.DetachedFromOwner ? null : OwnerAliveGroup(probe.OwnerBoss);
        if (entity is BetsyWyvern wyvern)
            return OwnerAliveGroup(wyvern.OwnerBoss);
        if (entity is enemies.Enemy { OwnerBoss: not null } ownerMinion)
            return OwnerAliveGroup(ownerMinion.OwnerBoss);
        if (entity is Boss)
            return BossGroupKeyForType(entity.TypeId);
        return BossGroupKeyForType(entity.TypeId);
    }

    private static string? OwnerAliveGroup(Boss? owner)
    {
        if (owner == null || !GodotObject.IsInstanceValid(owner) || owner.IsDead) return null;
        return BossGroupKeyForType(owner.TypeId);
    }

    private static string? BossGroupKeyForType(string? typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return null;
        if (typeId is "Retinazer" or "Spazmatism") return "TheTwins";
        if (typeId is "Creeper" or "BrainOfCthulhuCreeper" or "CreeperMinion") return "BrainOfCthulhu";
        if (typeId is "WallOfFleshEye" or "TheHungry" or "TheHungryII") return "WallOfFlesh";
        if (typeId == "DestroyerProbe") return "TheDestroyer";
        if (BossCatalog.TryGet(typeId, out _)) return typeId;
        return typeId switch
        {
            "EaterOfWorlds" or "EyeOfCthulhu" or "KingSlime" or "Skeletron" or "WallOfFlesh" or
            "BrainOfCthulhu" or "QueenBee" or "TheDestroyer" or "SkeletronPrime" or "Plantera" or
            "Golem" or "LunaticCultist" or "DukeFishron" or "MoonLord" or "EmpressOfLight" or
            "QueenSlime" or "Deerclops" or "Betsy" or "MartianSaucer" or "PirateShip" or
            "DungeonGuardian" or "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3" or
            "MourningWood" or "Pumpking" or "Everscream" or "IceQueen" or "SantaNK1" or
            "SolarPillar" or "VortexPillar" or "NebulaPillar" or "StardustPillar" => typeId,
            _ => null,
        };
    }

    private static bool AnyMemberAlive(Attempt attempt)
    {
        // Like vanilla BossDamageTracker.CheckActive, only primary boss NPCs keep an
        // attempt alive; additive mobs/parts (Destroyer probes, Wall of Flesh eyes,
        // Hungry, creepers, etc.) contribute damage but must not hold the report open.
        foreach (var weak in attempt.Members)
        {
            if (!weak.TryGetTarget(out var entity)) continue;
            if (!GodotObject.IsInstanceValid(entity)) continue;
            if (entity.IsQueuedForDeletion()) continue;
            if (entity is not Boss) continue;
            if (!entity.IsDead) return true;
        }
        return false;
    }

    private static void CheckActive()
    {
        if (Active.Count == 0) return;
        foreach (var pair in Active.ToList())
        {
            var attempt = pair.Value;
            bool anyAlive = AnyMemberAlive(attempt);
            if (anyAlive) continue;
            // A tracker with no live members ends: killed if the primary boss died, else escaped.
            Finish(pair.Key, attempt);
        }
    }

    private static void Finish(string group, Attempt attempt)
    {
        Active.Remove(group);
        attempt.FinishedTick = _ticks;
        if (attempt.Credits.Count == 0) return;
        Recent.Add(attempt);
        if (Recent.Count > MaxRecentAttempts)
            Recent.RemoveAt(0);
    }

    private static void TrimRecent()
    {
        while (Recent.Count > 1 && _ticks - Recent[0].LastHitTick > ExtraRecentExpiryTicks)
            Recent.RemoveAt(0);
    }
}
