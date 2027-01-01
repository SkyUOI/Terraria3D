using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Phantasm Dragon summoned by a completed Lunatic Cultist clone ritual
/// (vanilla NPC 454 head, 455-458 body, 459 tail). AI_006_Worms spawns
/// 30 trailing segments (6 x 455, 21 x 456, 457, 458, 459); each follower
/// keeps the vanilla 36 px link spacing. Head steering, alpha immunity/fade
/// and follower snap/fade are driven by the pure CultistDragon.Ai006.cs state.
/// </summary>
public partial class CultistDragon : BossPart
{
    private const int TrailingSegmentCount = Ai006TrailingSegments;
    private const float LinkSpacing = Ai006LinkPx * Ai006Pixel;

    private readonly List<Hd2dSprite> _segments = [];
    private readonly List<Node3D?> _segmentModels = [];
    private readonly List<Ai006FollowerState> _followerStates = [];
    private Ai006HeadState _ai006HeadState = new()
    {
        Alpha = 255f,
        DirectionSign = 1,
        SpriteDirection = 1,
    };
    private bool _ai006Initialized;

    public int SegmentCount => _segments.Count;
    public float CultistDragonHeadAlpha => _ai006HeadState.Alpha;
    public bool CultistDragonHeadImmune => _ai006HeadState.ImmuneThisTick;
    public float CultistDragonHeadRotation => _ai006HeadState.Rotation;
    public Vector3 CultistDragonVelocityPx => new(
        _ai006HeadState.VelocityXPx, _ai006HeadState.VelocityYScreenPx, 0f);
    public float CultistDragonFrameCounter => _ai006HeadState.FrameCounter;
    public float CultistDragonSegmentAlpha(int index) =>
        index >= 0 && index < _followerStates.Count ? _followerStates[index].Alpha : 0f;
    public static int CultistDragonTrailingNpcId(int index) => Ai006TrailingNpcId(index);

    private static int VanillaTrailingNpcId(int index) => Ai006TrailingNpcId(index);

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

    private void EnsureAi006Chain(Vector3 headPosition, Vector3 headVelocity)
    {
        if (_ai006Initialized) return;
        _ai006Initialized = true;
        _followerStates.Clear();
        Vector3 trailDirection = headVelocity.LengthSquared() > 0.01f
            ? -headVelocity.Normalized()
            : Vector3.Back;
        const float px = Ai006Pixel;
        for (int i = 0; i < _segments.Count; i++)
        {
            Vector3 pos = headPosition + trailDirection * (LinkSpacing * (i + 1));
            _segments[i].Position = pos - headPosition;
            _followerStates.Add(new Ai006FollowerState
            {
                Alpha = 255f,
                PositionXPx = pos.X / px,
                PositionYScreenPx = -pos.Y / px,
                SpriteDirection = 1,
            });
        }
    }

    private void UpdateAi006Followers(float dt, Vector3 predictedHead)
    {
        if (_followerStates.Count != _segments.Count) return;
        const float px = Ai006Pixel;
        float parentXPx = predictedHead.X / px;
        float parentYScreenPx = -predictedHead.Y / px;
        float parentAlpha = _ai006HeadState.Alpha;
        float parentZ = predictedHead.Z;
        Vector3 previousWorld = predictedHead;
        for (int i = 0; i < _segments.Count; i++)
        {
            var state = _followerStates[i];
            state = StepAi006Follower(state, parentAlpha, parentXPx,
                parentYScreenPx, parentActive: true);
            _followerStates[i] = state;
            Vector3 pos = new(state.PositionXPx * px,
                -state.PositionYScreenPx * px, parentZ);
            // Segments are children of the moving head; store the local offset
            // relative to the head's post-move position so the 36px chain stays exact.
            _segments[i].Position = pos - predictedHead;
            parentXPx = state.PositionXPx;
            parentYScreenPx = state.PositionYScreenPx;
            parentAlpha = state.Alpha;
            parentZ = pos.Z;
            if (_segmentModels[i] is { } model)
            {
                Vector3 lead = i == 0 ? predictedHead : previousWorld;
                enemies.EnemyModel3D.OrientForwardZ(model, lead - pos);
            }
            previousWorld = pos;
        }
    }

    protected override void TickPart(float dt)
    {
        const float px = Ai006Pixel;
        bool targetAvailable = Player != null && GodotObject.IsInstanceValid(Player);
        bool targetAlive = targetAvailable && Player != null && !Player.IsDead;
        Vector3 playerCenter = PlayerCenter;
        float selfXPx = GlobalPosition.X / px;
        float selfYScreenPx = -GlobalPosition.Y / px;
        float playerXPx = playerCenter.X / px;
        float playerYScreenPx = -playerCenter.Y / px;
        var ctx = new Ai006HeadContext
        {
            TargetAvailable = targetAvailable,
            TargetAlive = targetAlive,
            SelfCenterXPx = selfXPx,
            SelfCenterYScreenPx = selfYScreenPx,
            PlayerCenterXPx = playerXPx,
            PlayerCenterYScreenPx = playerYScreenPx,
            SelfTopYScreenPx = selfYScreenPx - 16f,
            PlayerTopYScreenPx = playerYScreenPx - 21f,
        };
        _ai006HeadState = StepAi006Head(_ai006HeadState, ctx);
        DamageImmune = _ai006HeadState.ImmuneThisTick;

        float planarX = _ai006HeadState.VelocityXPx * px * 60f;
        float planarY = -_ai006HeadState.VelocityYScreenPx * px * 60f;
        float zVelocity = 0f;
        if (targetAvailable)
        {
            float dz = playerCenter.Z - GlobalPosition.Z;
            float maxZ = Ai006HeadMaxSpeedPx * px * 60f;
            if (Mathf.Abs(dz) > 0.05f)
                zVelocity = Mathf.Sign(dz) * Mathf.Min(maxZ, Mathf.Abs(dz) * 8f);
        }
        Velocity = new Vector3(planarX, planarY, zVelocity);
        Vector3 predictedHead = GlobalPosition + Velocity * dt;
        EnsureAi006Chain(predictedHead, Velocity);
        UpdateAi006Followers(dt, predictedHead);
        if (PartSprite != null)
            PartSprite.ShowFrame((int)_ai006HeadState.FrameCounter % 3);
    }
}
