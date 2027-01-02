using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Eater of Worlds (NPC 13 head / 14 body / 15 tail, aiStyle 6 / AI_006_Worms).
/// Vanilla spawns GetEaterOfWorldsSegmentsCount() (65 Classic, 70 Expert/Master) body
/// segments plus head and tail (67 / 72 total). Each segment has its own HP, defense
/// and contact damage; destroying a middle segment splits the worm into two independent
/// burrowing chains whose exposed ends transform into head/tail sprites. The boss health
/// bar sums all surviving segments.
/// </summary>
public partial class WormBoss : Boss
{
    public sealed class SegmentNode
    {
        public Node3D Visual = null!;
        public Hd2dSprite Sprite = null!;
        public WormSegmentHitbox Hitbox = null!;
        public Vector3 WorldPos;
        public int Hp;
        public int MaxHp;
        public bool Alive = true;
        public bool IsHead;
        public bool IsTail;
        public float Invulnerability;
    }

    private sealed class Chain
    {
        public List<SegmentNode> Segments = [];
        public Vector3 HeadVelocityPx;
        public float TurnClock;
    }

    private readonly List<SegmentNode> _segments = [];
    private readonly List<Chain> _chains = [];
    private int _totalSegments;
    private int _segmentMaxHp = 150;
    private bool _initialized;
    private bool _vileSpitRollEnabled = true;

    /// <summary>Total segments in the spawned worm (67 Classic / 72 Expert).</summary>
    public int SegmentCount => _totalSegments;
    public int SegmentMaxHp => _segmentMaxHp;
    public int AliveSegments
    {
        get
        {
            int c = 0;
            foreach (var s in _segments) if (s.Alive) c++;
            return c;
        }
    }
    public int WormChainCount => _chains.Count;
    public int SplitCount { get; private set; }
    public int VileSpitsSpawned { get; private set; }
    public int SegmentTotalMaxHp { get; private set; }
    public bool FirstSegmentIsHead => _segments.Count > 0 && _segments[0].Alive && _segments[0].IsHead;

    public bool IsSegmentAlive(int index) =>
        index >= 0 && index < _segments.Count && _segments[index].Alive;

    public override void _Ready()
    {
        TypeId = string.IsNullOrEmpty(TypeId) ? "EaterOfWorlds" : TypeId;
        IsFlying = true;
        MoveSpeed = 6.5f;
        ContactDamage = 22;
        AggroRange = 80f;
        Phases = [new BossPhase("Phase 1 - Burrowing Swarm", 1.0f, 1.0f, 1)];

        if (Health == null)
        {
            Health = new HealthComponent { Name = "Health", MaxHealth = 10050, Defense = 2 };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("boss");
        ApplyWormDifficulty();
        BuildWorm();
        // Segment hitboxes provide contact damage; drop the root area to avoid double hits.
        GetNodeOrNull<Area3D>("ContactArea")?.QueueFree();
        SoundManager.PlayBossRoar();
    }

    private void ApplyWormDifficulty()
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        bool expert = diff is "Expert" or "Master" or "Legendary";
        _totalSegments = expert ? 72 : 67; // head + (70 or 65 bodies) + tail
        float lifeMult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        float tweak = diff switch { "Expert" => 0.7f, "Master" or "Legendary" => 0.7f * 0.85f, _ => 1f };
        _segmentMaxHp = System.Math.Max(1, (int)System.Math.Round(150f * lifeMult * tweak, System.MidpointRounding.AwayFromZero));
        SegmentTotalMaxHp = _segmentMaxHp * _totalSegments;
        if (Health != null)
        {
            Health.MaxHealth = SegmentTotalMaxHp;
            Health.CurrentHealth = SegmentTotalMaxHp;
            // Head defense: 2 Classic / 4 Expert/Master (+2 from vanilla EoW tweak).
            Health.Defense = expert ? 4 : 2;
        }
        // Head contact damage: 22 Classic / 48 Expert (x2 * 1.1) / 73 Master (x3 * 1.1).
        float dmgMult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        float dmgTweak = expert ? 1.1f : 1f;
        ContactDamage = System.Math.Max(1, (int)System.Math.Round(22f * dmgMult * dmgTweak, System.MidpointRounding.AwayFromZero));
    }

    private void BuildWorm()
    {
        _segments.Clear();
        _chains.Clear();
        _vileSpitRollEnabled = true;
        SplitCount = 0;
        VileSpitsSpawned = 0;
        CollisionMask = 0;
        CollisionLayer = 1;
        const float spacing = 38f * 0.03125f; // 38 px center spacing = 1.1875 m
        Vector3 headPos = GlobalPosition;
        var chain = new Chain();
        for (int i = 0; i < _totalSegments; i++)
        {
            bool head = i == 0;
            bool tail = i == _totalSegments - 1;
            var seg = new SegmentNode
            {
                Hp = _segmentMaxHp,
                MaxHp = _segmentMaxHp,
                Alive = true,
                IsHead = head,
                IsTail = tail,
            };
            Vector3 pos = i == 0
                ? headPos
                : headPos + new Vector3(
                    Mathf.Sin(i * 0.42f) * spacing * 0.7f,
                    Mathf.Cos(i * 0.31f) * spacing * 0.35f,
                    -spacing * i);
            seg.WorldPos = pos;
            var holder = new Node3D { Name = $"WormSegment_{i}" };
            var sprite = new Hd2dSprite
            {
                Name = "Hd2dSprite",
                SpriteName = head ? "NPC_13" : tail ? "NPC_15" : "NPC_14",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.044f,
                BottomOffsetY = -0.6f,
            };
            holder.AddChild(sprite);
            string segModelPath = head
                ? "res://src/entities/bosses/models/EaterOfWorldsHead.scn"
                : tail
                    ? "res://src/entities/bosses/models/EaterOfWorldsTail.scn"
                    : "res://src/entities/bosses/models/EaterOfWorldsBody.scn";
            var segScene = LocalAssets.Scene(segModelPath);
            if (segScene != null)
            {
                var segModel = segScene.Instantiate<Node3D>();
                segModel.Name = "Model3D";
                // Worm segments are sculpted upright along +Y; tilt so +Y points along forward -Z.
                segModel.RotationDegrees = new Vector3(-90f, 0f, 0f);
                holder.AddChild(segModel);
                sprite.Visible = false;
            }
            var hitbox = new WormSegmentHitbox
            {
                Name = $"WormHit_{i}",
                OwnerWorm = this,
                SegmentIndex = _segments.Count,
                IsHead = head,
                IsTail = tail,
            };
            holder.AddChild(hitbox);
            AddChild(holder);
            holder.GlobalPosition = pos;
            seg.Visual = holder;
            seg.Sprite = sprite;
            seg.Hitbox = hitbox;
            _segments.Add(seg);
            chain.Segments.Add(seg);
        }
        chain.HeadVelocityPx = new Vector3(0f, 0f, 4f);
        _chains.Add(chain);
        _initialized = true;
    }

    public int SegmentClassicContactDamage(int index)
    {
        if (index < 0 || index >= _segments.Count) return 0;
        var seg = _segments[index];
        return seg.IsHead ? 22 : seg.IsTail ? 11 : 13;
    }

    public int SegmentContactDamage(int index)
    {
        if (index < 0 || index >= _segments.Count || !_segments[index].Alive)
            return SegmentContactDamage(0);
        var seg = _segments[index];
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        float mult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        if (diff is "Expert" or "Master" or "Legendary")
            mult *= seg.IsHead ? 1.1f : 0.8f;
        return System.Math.Max(1, (int)System.Math.Round(SegmentClassicContactDamage(index) * mult, System.MidpointRounding.AwayFromZero));
    }

    private int SegmentDefense(int index)
    {
        if (index < 0 || index >= _segments.Count) return 0;
        var seg = _segments[index];
        int def = seg.IsHead ? 2 : seg.IsTail ? 8 : 4;
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        if (diff is "Expert" or "Master" or "Legendary") def += 2;
        return def;
    }

    protected override void DespawnBecauseNoTargets()
    {
        if (DespawnedBecauseNoTargets || IsDead || IsQueuedForDeletion()) return;
        foreach (var seg in _segments)
        {
            seg.Alive = false;
            if (seg.Hitbox != null && GodotObject.IsInstanceValid(seg.Hitbox) && !seg.Hitbox.IsQueuedForDeletion())
            {
                seg.Hitbox.CollisionLayer = 0;
                seg.Hitbox.QueueFree();
            }
            if (seg.Visual != null && GodotObject.IsInstanceValid(seg.Visual) && !seg.Visual.IsQueuedForDeletion())
                seg.Visual.QueueFree();
        }
        _segments.Clear();
        _chains.Clear();
        base.DespawnBecauseNoTargets();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_initialized || DespawnedBecauseNoTargets) return;
        if (IsDead) return;
        float dt = (float)delta;
        float td = Mathf.Min(dt * 60f, 4f);
        for (int i = 0; i < _segments.Count; i++)
        {
            var seg = _segments[i];
            if (seg.Invulnerability > 0f)
                seg.Invulnerability = Mathf.Max(0f, seg.Invulnerability - dt);
        }
        if (Player == null || !GodotObject.IsInstanceValid(Player))
            return;
        if (Player.IsDead && !AggroSystem.AnyAlivePlayerExists(MainScene))
        {
            if (DespawnsWhenAllPlayersDead)
                DespawnBecauseNoTargets();
            return;
        }

        bool expert = (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;
        const float spacing = 38f * 0.03125f; // body link distance (vanilla width 38 px)
        float maxSpeed = expert ? 12f : 10f;
        float accel = expert ? 0.15f : 0.07f;

        foreach (var chain in _chains)
        {
            if (chain.Segments.Count == 0) continue;
            var head = chain.Segments[0];
            Vector3 toPlayer = playerCenter - head.WorldPos;
            if (toPlayer.LengthSquared() < 0.0001f) toPlayer = Vector3.Forward;
            Vector3 desired = toPlayer.Normalized() * maxSpeed;
            Vector3 diff = desired - chain.HeadVelocityPx;
            float maxStep = accel * td;
            if (diff.LengthSquared() <= maxStep * maxStep)
                chain.HeadVelocityPx = desired;
            else
                chain.HeadVelocityPx += diff.Normalized() * maxStep;
            head.WorldPos += chain.HeadVelocityPx * (0.03125f * 60f) * dt;

            // If the head overlaps the player, slide around instead of jittering.
            Vector3 after = playerCenter - head.WorldPos;
            if (after.LengthSquared() < 0.6f * 0.6f)
                head.WorldPos -= after.Normalized() * (0.6f - after.Length());

            // Trailing segments maintain exact 38 px spacing like vanilla aiStyle 6 body follow.
            for (int k = 1; k < chain.Segments.Count; k++)
            {
                var prev = chain.Segments[k - 1];
                var seg = chain.Segments[k];
                Vector3 deltaPos = prev.WorldPos - seg.WorldPos;
                float dist = deltaPos.Length();
                if (dist > 0.0001f)
                {
                    float factor = (dist - spacing) / dist;
                    seg.WorldPos += deltaPos * factor;
                }
            }

            // Expert Vile Spit: head periodically spits NPC 666 within line of sight.
            if (expert && _vileSpitRollEnabled && chain == _chains[0] && head.Alive)
            {
                float hpFrac = head.MaxHp > 0 ? head.Hp / (float)head.MaxHp : 1f;
                int denom = 90 + (int)(hpFrac * 60f * 5f);
                if (denom < 1) denom = 1;
                if (GD.RandRange(0, denom - 1) == 0)
                    SpawnVileSpit(head);
            }
        }

        // Keep the boss root on the primary head so UI markers/map/boss bar track it.
        if (_chains.Count > 0 && _chains[0].Segments.Count > 0)
            GlobalPosition = _chains[0].Segments[0].WorldPos;
        foreach (var seg in _segments)
        {
            if (!seg.Alive) continue;
            seg.Visual.GlobalPosition = seg.WorldPos;
            seg.Visual.Visible = true;
        }

        RecomputeHealth();
        Velocity = Vector3.Zero;
    }

    private void SpawnVileSpit(SegmentNode head)
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null || MainScene?.Network?.IsClient == true) return;
        Vector3 pos = head.WorldPos + (chainHeadVelocity() * 0.03125f);
        spawner.SpawnMinion("VileSpitEaterOfWorlds", pos);
        VileSpitsSpawned++;
    }

    private Vector3 chainHeadVelocity()
    {
        return _chains.Count > 0 ? _chains[0].HeadVelocityPx : Vector3.Forward;
    }

    private void RecomputeHealth()
    {
        if (Health == null) return;
        int aliveHp = 0;
        int aliveCount = 0;
        foreach (var seg in _segments)
        {
            if (!seg.Alive) continue;
            aliveCount++;
            aliveHp += System.Math.Max(1, seg.Hp);
        }
        if (aliveCount == 0)
        {
            Health.CurrentHealth = 0;
            if (!IsDead) Health.Kill();
            return;
        }
        Health.MaxHealth = SegmentTotalMaxHp;
        Health.CurrentHealth = System.Math.Clamp(aliveHp, 1, SegmentTotalMaxHp);
    }

    /// <summary>Apply damage to one segment, splitting the worm if a middle segment dies.</summary>
    public void ApplySegmentDamage(int index, int amount, Vector3 knockbackDir, float knockbackForce,
        DamageType type, bool crit = false, int armorPenetration = 0)
    {
        if (IsDead || index < 0 || index >= _segments.Count) return;
        var seg = _segments[index];
        if (!seg.Alive) return;
        if (seg.Invulnerability > 0f) return;
        int defense = SegmentDefense(index);
        int effective = DamageCalculator.CalculateNpcHit(amount, defense, crit, armorPenetration);
        int dealt = System.Math.Min(effective, System.Math.Max(0, seg.Hp));
        seg.Hp -= effective;
        BossDamageTracker.RecordDamage(this, dealt, null, playerAttack: true);
        seg.Invulnerability = HealthComponent.InvincibilityDuration;
        SoundManager.PlayNpcHit(1, GlobalPosition);
        if (seg.Hp <= 0)
        {
            seg.Hp = 0;
            KillSegment(seg);
        }
        RecomputeHealth();
    }

    private void KillSegment(SegmentNode dead)
    {
        if (!dead.Alive) return;
        dead.Alive = false;
        dead.Visual.Visible = false;
        if (dead.Hitbox != null && GodotObject.IsInstanceValid(dead.Hitbox))
        {
            dead.Hitbox.CollisionLayer = 0;
            dead.Hitbox.QueueFree();
        }

        Chain? chain = null;
        int pos = -1;
        foreach (var c in _chains)
        {
            int idx = c.Segments.IndexOf(dead);
            if (idx >= 0) { chain = c; pos = idx; break; }
        }
        if (chain == null) return;
        chain.Segments.RemoveAt(pos);
        var left = chain.Segments.GetRange(0, pos);
        var right = chain.Segments.GetRange(pos, chain.Segments.Count - pos);
        _chains.Remove(chain);

        if (left.Count > 0)
        {
            // Preserve the original chain's head velocity if the head survived, else inherit direction.
            var kept = new Chain { Segments = left, HeadVelocityPx = chain.HeadVelocityPx, TurnClock = chain.TurnClock };
            if (!kept.Segments[0].IsHead)
            {
                kept.Segments[0].IsHead = true;
                SetSegmentRoleVisual(kept.Segments[0]);
            }
            var oldTail = kept.Segments[^1];
            oldTail.IsTail = true;
            SetSegmentRoleVisual(oldTail);
            _chains.Add(kept);
        }
        if (right.Count > 0)
        {
            // Tail half becomes an independent worm: its first body transforms into a head.
            var spawned = new Chain { Segments = right, HeadVelocityPx = chain.HeadVelocityPx };
            spawned.Segments[0].IsHead = true;
            spawned.Segments[0].IsTail = right.Count == 1;
            SetSegmentRoleVisual(spawned.Segments[0]);
            if (right.Count > 1)
            {
                var tail = spawned.Segments[^1];
                tail.IsTail = true;
                SetSegmentRoleVisual(tail);
            }
            _chains.Add(spawned);
            if (left.Count > 0) SplitCount++;
        }
        if (_chains.Count == 0) return;
    }

    private void SetSegmentRoleVisual(SegmentNode seg)
    {
        // If a segment was both head and tail (single-segment chain) prefer the head sprite.
        bool head = seg.IsHead;
        bool tail = seg.IsTail && !seg.IsHead;
        string spriteName = head ? "NPC_13" : tail ? "NPC_15" : "NPC_14";
        if (seg.Sprite == null || !GodotObject.IsInstanceValid(seg.Sprite)) return;
        if (seg.Sprite.SpriteName == spriteName) return;
        seg.Sprite.SpriteName = spriteName;
        seg.Sprite.TotalFrames = 1;
        seg.Sprite.Rebuild();
        seg.Sprite.ShowFrame(0);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
    }

    /// <summary>Test/showcase hook: damage a specific segment (bypasses i-frames).</summary>
    public bool ForceWormSegmentDamageForTest(int index, int amount)
    {
        if (index < 0 || index >= _segments.Count) return false;
        var seg = _segments[index];
        if (!seg.Alive) return false;
        seg.Invulnerability = 0f;
        ApplySegmentDamage(index, amount, Vector3.Zero, 0f, DamageType.Melee);
        return true;
    }

    /// <summary>Test/showcase hook: force-spawn one Expert Vile Spit from the current head.</summary>
    public bool ForceWormVileSpit()
    {
        if (_chains.Count == 0 || _chains[0].Segments.Count == 0) return false;
        SpawnVileSpit(_chains[0].Segments[0]);
        return true;
    }
}
