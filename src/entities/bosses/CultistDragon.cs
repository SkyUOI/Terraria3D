using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Phantasm Dragon summoned by a completed Lunatic Cultist clone ritual
/// (vanilla NPC 454 head, 455-458 body, 459 tail). It shares one head health pool
/// and follows the player with a trailing 15-segment 3D body.
/// </summary>
public partial class CultistDragon : BossPart
{
    private readonly List<Node3D> _segments = [];
    private readonly List<Node3D?> _segmentModels = [];
    private readonly List<Vector3> _trail = [];

    public int SegmentCount => _segments.Count;

    public override void _Ready()
    {
        base._Ready();
        const int bodySegments = 13;
        for (int i = 0; i < bodySegments; i++)
        {
            string sprite = i == bodySegments - 1 ? "NPC_459" : $"NPC_{455 + (i % 4)}";
            var segment = new Hd2dSprite
            {
                Name = $"DragonSegment_{i}",
                SpriteName = sprite,
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.030f,
                BottomOffsetY = -1.55f,
            };
            AddChild(segment);
            _segments.Add(segment);
            string? segModelId = enemies.EnemyModel3D.ResolveNpcSpriteToModelId(sprite);
            _segmentModels.Add(enemies.EnemyModel3D.TryAttachCenteredModel(segment, segModelId));
        }
    }

    protected override void TickPart(float dt)
    {
        if (_trail.Count == 0)
        {
            for (int i = 0; i < _segments.Count * 4 + 10; i++)
                _trail.Add(GlobalPosition + new Vector3(Mathf.Sin(i * 0.22f) * 0.25f, Mathf.Sin(i * 0.28f) * 0.25f, -(i + 1) * 0.40f));
        }

        Vector3 playerCenter = PlayerCenter;
        Vector3 target = playerCenter + new Vector3(
            Mathf.Sin(_partClock * 1.2f) * 4.5f,
            2.4f + Mathf.Sin(_partClock * 1.8f) * 1.0f,
            Mathf.Cos(_partClock * 1.2f) * 4.5f);
        Vector3 dir = target - GlobalPosition;
        Velocity = dir.LengthSquared() > 0.01f
            ? dir.Normalized() * Mathf.Min(MoveSpeed, dir.Length() * 2.2f)
            : Vector3.Zero;

        if (_trail[0].DistanceTo(GlobalPosition) > 0.25f)
        {
            _trail.Insert(0, GlobalPosition);
            if (_trail.Count > _segments.Count * 6)
                _trail.RemoveAt(_trail.Count - 1);
        }
        for (int i = 0; i < _segments.Count; i++)
        {
            int idx = System.Math.Min(_trail.Count - 1, (i + 1) * 2);
            _segments[i].GlobalPosition = _trail[idx];
            if (i < _segmentModels.Count && _segmentModels[i] != null)
            {
                Vector3 lead = i == 0 ? GlobalPosition : _segments[i - 1].GlobalPosition;
                enemies.EnemyModel3D.OrientForwardZ(_segmentModels[i], lead - _segments[i].GlobalPosition);
            }
        }
        if (PartSprite != null)
            PartSprite.ShowFrame((int)(_partClock * 10f) % 3);
    }
}
