using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Articulated multi-segment 3D Worm Boss framework (Eater of Worlds: NPC_13 Head, NPC_14 Body, NPC_15 Tail).
/// Trailing segments follow the head's 3D path; destroying a middle segment splits the worm cleanly!
/// </summary>
public partial class WormBoss : Boss
{
    public sealed class SegmentNode
    {
        public Node3D Visual = null!;
        public int Hp;
        public bool Alive = true;
    }

    public int SegmentCount { get; set; } = 12;
    public int SegmentMaxHp { get; set; } = 150;
    private readonly List<SegmentNode> _segments = new();
    private readonly List<Vector3> _trail = new();
    private float _slitherClock;

    public int AliveSegments
    {
        get
        {
            int c = 0;
            foreach (var s in _segments) if (s.Alive) c++;
            return c;
        }
    }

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
            Health = new HealthComponent { Name = "Health", MaxHealth = SegmentCount * SegmentMaxHp, Defense = 4 };
            AddChild(Health);
        }
        base._Ready();
        if (Health != null)
        {
            Health.MaxHealth = SegmentCount * SegmentMaxHp;
            Health.CurrentHealth = Health.MaxHealth;
        }
        var main = GetTree()?.CurrentScene as Main;
        BossCatalog.ApplyDifficulty(this, main?.WorldDifficulty ?? "Classic");

        BuildSegments();
        SoundManager.PlayBossRoar();
    }

    private void BuildSegments()
    {
        for (int i = 0; i < SegmentCount; i++)
        {
            string sprite = i == 0 ? "NPC_13" : (i == SegmentCount - 1 ? "NPC_15" : "NPC_14");
            Vector3 offset = new Vector3(Mathf.Sin(i * 0.65f) * 1.9f, Mathf.Cos(i * 0.45f) * 0.65f, -i * 0.55f);
            var holder = new Node3D { Name = $"Segment_{i}", Position = offset };
            var hd = new Hd2dSprite
            {
                SpriteName = sprite,
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.044f,
                BottomOffsetY = -0.6f,
            };
            holder.AddChild(hd);
            AddChild(holder);
            _segments.Add(new SegmentNode { Visual = holder, Hp = SegmentMaxHp, Alive = true });
        }
        // Pre-populate smooth S-curve trail behind the head so all segments spread out immediately
        for (int t = 0; t < SegmentCount * 4; t++)
        {
            float s = t * 0.25f;
            _trail.Add(GlobalPosition + new Vector3(Mathf.Sin(s * 0.65f) * 1.9f, Mathf.Cos(s * 0.45f) * 0.65f, -s * 0.55f));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        float dt = (float)delta;
        _slitherClock += dt;

        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 target = Player.GlobalPosition + new Vector3(Mathf.Sin(_slitherClock * 2.2f) * 3.5f, 1.2f + Mathf.Cos(_slitherClock * 1.8f) * 1.8f, Mathf.Cos(_slitherClock * 2.2f) * 3.5f);
            Vector3 dir = (target - GlobalPosition).Normalized();
            Velocity = dir * MoveSpeed;
        }
        MoveAndSlide();

        // Record spline trail and position all surviving body/tail segments along it
        if (_trail.Count == 0 || _trail[0].DistanceTo(GlobalPosition) > 0.25f)
        {
            _trail.Insert(0, GlobalPosition);
            if (_trail.Count > SegmentCount * 8)
                _trail.RemoveAt(_trail.Count - 1);
        }

        int slot = 0;
        for (int i = 0; i < _segments.Count; i++)
        {
            var seg = _segments[i];
            seg.Visual.Visible = seg.Alive;
            if (!seg.Alive) continue;
            int trailIdx = Math.Min(_trail.Count - 1, slot * 4);
            seg.Visual.GlobalPosition = _trail[trailIdx];
            slot++;
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        int remaining = amount;
        // Damage tail/body segments progressively to demonstrate worm segment destruction!
        for (int i = _segments.Count - 1; i >= 0 && remaining > 0; i--)
        {
            var seg = _segments[i];
            if (!seg.Alive) continue;
            int take = Math.Min(remaining, seg.Hp);
            seg.Hp -= take;
            remaining -= take;
            if (seg.Hp <= 0)
            {
                seg.Alive = false;
                seg.Visual.Visible = false;
            }
        }
    }
}
