using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Phantasm Dragon summoned by a completed Lunatic Cultist clone ritual
/// (vanilla NPC 454 head, 455-458 body, 459 tail). Vanilla AI_006_Worms spawns
/// 30 trailing segments: 6 x 455, 21 x 456, then 457, 458, 459; each follower
/// keeps vanilla 36 px link spacing behind its predecessor.
/// </summary>
public partial class CultistDragon : BossPart
{
    private const int TrailingSegmentCount = 30;
    private const float LinkSpacing = 36f * 0.03125f; // Vanilla AI_006 wire range for NPC 454-459.

    private readonly List<Hd2dSprite> _segments = [];
    private readonly List<Node3D?> _segmentModels = [];
    private bool _segmentsInitialized;

    public int SegmentCount => _segments.Count;

    private static int VanillaTrailingNpcId(int index)
    {
        // Matches NPC.cs AI_006_Worms type 454 spawn loop.
        if (index < 26 && (index - 2) % 4 == 0) return 455;
        return index switch
        {
            27 => 457,
            28 => 458,
            29 => 459,
            _ => 456,
        };
    }

    public override void _Ready()
    {
        base._Ready();
        for (int i = 0; i < TrailingSegmentCount; i++)
        {
            string sprite = $"NPC_{VanillaTrailingNpcId(i)}";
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
        Vector3 playerCenter = PlayerCenter;
        Vector3 target = playerCenter + new Vector3(
            Mathf.Sin(_partClock * 1.2f) * 4.5f,
            2.4f + Mathf.Sin(_partClock * 1.8f) * 1.0f,
            Mathf.Cos(_partClock * 1.2f) * 4.5f);
        Vector3 dir = target - GlobalPosition;
        Velocity = dir.LengthSquared() > 0.01f
            ? dir.Normalized() * Mathf.Min(MoveSpeed, dir.Length() * 2.2f)
            : Vector3.Zero;

        UpdateSegments();
        if (PartSprite != null)
            PartSprite.ShowFrame((int)(_partClock * 10f) % 3);
    }

    private void UpdateSegments()
    {
        if (!_segmentsInitialized)
        {
            Vector3 trailDir = Velocity.LengthSquared() > 0.01f
                ? -Velocity.Normalized()
                : Vector3.Back;
            Vector3 pos = GlobalPosition;
            foreach (var segment in _segments)
            {
                pos += trailDir * LinkSpacing;
                segment.GlobalPosition = pos;
            }
            _segmentsInitialized = true;
        }
        else
        {
            // Vanilla AI_006 follower: each body/tail snaps to its predecessor at 36 px.
            Vector3 previousPos = GlobalPosition;
            foreach (var segment in _segments)
            {
                Vector3 toPrevious = previousPos - segment.GlobalPosition;
                float distance = toPrevious.Length();
                if (distance > 0.0001f)
                    segment.GlobalPosition += toPrevious * ((distance - LinkSpacing) / distance);
                previousPos = segment.GlobalPosition;
            }
        }

        for (int i = 0; i < _segmentModels.Count; i++)
        {
            if (_segmentModels[i] == null) continue;
            Vector3 lead = i == 0 ? GlobalPosition : _segments[i - 1].GlobalPosition;
            enemies.EnemyModel3D.OrientForwardZ(_segmentModels[i], lead - _segments[i].GlobalPosition);
        }
    }
}
