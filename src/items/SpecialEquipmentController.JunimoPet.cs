using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.8.5 Junimo pet (Item 5276 Stardrop, Buff 345, Projectile 994):
/// 16-frame Projectile_994 vertical sheet (40x42 per frame, Main.projFrames[994] = 16).
/// Frame groups follow Projectile AI: frames 0..3 idle loop (6 ticks/frame), frame 4
/// while airborne, frames 5..12 walking cycle. Like existing project pets (Chester,
/// Deerclops, Betsy, moon pets), carrying the Stardrop or placing it in the Pet slot
/// activates the follower and its permanent Buff 345 bar entry (no timer); dye tint remains unimplemented.
/// </summary>
public partial class SpecialEquipmentController
{
    private Hd2dSprite? _junimoPetSprite;
    private Vector3 _junimoPetVelocity;
    private float _junimoPetFrameCounter;

    public const string JunimoPetItemId = "JunimoPetItem";
    public const string JunimoPetProjectileSprite = "Projectile_994";
    public const int JunimoPetTotalFrames = 16;
    public const int JunimoPetIdleFrameStart = 0;
    public const int JunimoPetIdleFrameCount = 4;
    public const int JunimoPetFallFrame = 4;
    public const int JunimoPetWalkFrameStart = 5;
    public const int JunimoPetWalkFrameCount = 8;

    public bool JunimoPetVisible => _junimoPetSprite != null && _junimoPetSprite.Visible;
    public string JunimoPetSpriteName => _junimoPetSprite?.SpriteName ?? string.Empty;
    public int JunimoPetFrameCount => _junimoPetSprite?.TotalFrames ?? JunimoPetTotalFrames;
    public int JunimoPetFrame { get; private set; }
    public int JunimoPetFacing { get; private set; } = 1;
    public bool JunimoPetGrounded { get; private set; } = true;
    public Vector3 JunimoPetVelocity => _junimoPetVelocity;
    public Vector3 JunimoPetPosition => _junimoPetSprite?.GlobalPosition ?? Vector3.Zero;

    private void SetupJunimoPet()
    {
        _junimoPetSprite = new Hd2dSprite
        {
            Name = "JunimoPet",
            SpriteName = JunimoPetProjectileSprite,
            TotalFrames = JunimoPetTotalFrames,
            SheetColumns = 1,
            SheetRows = JunimoPetTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = JunimoPetWalkFrameStart,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -42f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_junimoPetSprite);
        // Keep the pet in world space so moving the Player parent does not drag it along;
        // UpdateJunimoPet chases the player target with real walk lag/animation.
        _junimoPetSprite.TopLevel = true;
        // Frames are driven explicitly from UpdateJunimoPet via ShowFrame; stop the generic
        // Hd2dSprite _Process fallback from resetting the quad to IdleFrame every render frame.
        _junimoPetSprite.SetProcess(false);
    }

    private void UpdateJunimoPet(float dt)
    {
        if (_junimoPetSprite == null || Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool hasPet = HasItemOrEquip(Player.Equipment.Pet, JunimoPetItemId) ||
            Player.Inventory.HasItem(JunimoPetItemId, 1);
        if (hasPet)
        {
            if (!Player.HasBuff("JunimoPet")) Player.ApplyBuff("JunimoPet", 0f);
        }
        else if (Player.HasBuff("JunimoPet"))
        {
            Player.RemoveBuff("JunimoPet");
        }
        bool justShown = hasPet && !_junimoPetSprite.Visible;
        _junimoPetSprite.Visible = hasPet;
        if (!hasPet)
        {
            _junimoPetVelocity = Vector3.Zero;
            _junimoPetFrameCounter = 0f;
            JunimoPetFrame = 0;
            JunimoPetFacing = 1;
            JunimoPetGrounded = true;
            _junimoPetSprite.ShowFrame(0);
            return;
        }

        // Vanilla Projectile 994 follows the owner with horizontal acceleration 0.2 px/tick
        // and max run speed 6 px/tick; keep a compact fixed side offset target near the player.
        Vector3 target = Player.GlobalPosition + new Vector3(1.85f, 0.58f, 0.85f);
        if (justShown || _junimoPetSprite.GlobalPosition.DistanceSquaredTo(target) > 400f)
        {
            _junimoPetSprite.GlobalPosition = target;
            _junimoPetVelocity = Vector3.Zero;
            JunimoPetGrounded = true;
            JunimoPetFrame = 0;
            _junimoPetFrameCounter = 0f;
        }
        else
        {
            Vector3 oldPos = _junimoPetSprite.GlobalPosition;
            Vector3 toTarget = target - oldPos;
            float horizontalDist = Mathf.Sqrt(toTarget.X * toTarget.X + toTarget.Z * toTarget.Z);
            if (horizontalDist > 0.12f)
                JunimoPetFacing = toTarget.X >= 0f ? 1 : -1;
            else if (Player.GlobalPosition.X < oldPos.X)
                JunimoPetFacing = -1;
            else
                JunimoPetFacing = 1;

            const float maxSpeed = 10f;
            const float acceleration = 14f;
            Vector3 desiredVelocity = Vector3.Zero;
            if (horizontalDist > 0.05f)
            {
                float desiredSpeed = Mathf.Min(maxSpeed, horizontalDist * 7f);
                desiredVelocity = new Vector3(
                    toTarget.X / horizontalDist * desiredSpeed,
                    0f,
                    toTarget.Z / horizontalDist * desiredSpeed);
            }
            _junimoPetVelocity.X = Mathf.MoveToward(_junimoPetVelocity.X, desiredVelocity.X, acceleration * dt);
            _junimoPetVelocity.Z = Mathf.MoveToward(_junimoPetVelocity.Z, desiredVelocity.Z, acceleration * dt);

            float newY = Mathf.MoveToward(oldPos.Y, target.Y, 3.5f * dt);
            float horizontalSpeed = Mathf.Sqrt(_junimoPetVelocity.X * _junimoPetVelocity.X +
                _junimoPetVelocity.Z * _junimoPetVelocity.Z);
            if (horizontalSpeed < 0.02f && Mathf.Abs(toTarget.X) + Mathf.Abs(toTarget.Z) < 0.02f)
            {
                _junimoPetVelocity.X = 0f;
                _junimoPetVelocity.Z = 0f;
            }
            _junimoPetSprite.GlobalPosition = new Vector3(
                oldPos.X + _junimoPetVelocity.X * dt,
                newY,
                oldPos.Z + _junimoPetVelocity.Z * dt);
            _junimoPetVelocity.Y = dt > 0f ? (newY - oldPos.Y) / dt : 0f;
            JunimoPetGrounded = Mathf.Abs(target.Y - newY) < 0.02f && Mathf.Abs(_junimoPetVelocity.Y) < 0.05f;
        }

        float speed = Mathf.Sqrt(_junimoPetVelocity.X * _junimoPetVelocity.X +
            _junimoPetVelocity.Z * _junimoPetVelocity.Z);
        if (!JunimoPetGrounded && Mathf.Abs(_junimoPetVelocity.Y) > 0.25f)
        {
            // Vanilla UpdateFrame: velocity.Y != 0 -> frame 4 while airborne.
            JunimoPetFrame = JunimoPetFallFrame;
            _junimoPetFrameCounter = 0f;
        }
        else
        {
            UpdateJunimoPetGroundedFrames(dt, speed);
        }
        _junimoPetSprite.ShowFrame(JunimoPetFrame);
    }

    private void UpdateJunimoPetGroundedFrames(float dt, float speed)
    {
        if (speed < 0.08f)
        {
            // Idle: frames 0..3, frameCounter++ each tick, advance when > 5 (6 ticks = 10 fps).
            _junimoPetFrameCounter += dt * 60f;
            if (_junimoPetFrameCounter > 5f)
            {
                _junimoPetFrameCounter = 0f;
                JunimoPetFrame = JunimoPetFrame >= JunimoPetIdleFrameStart &&
                    JunimoPetFrame < JunimoPetIdleFrameStart + JunimoPetIdleFrameCount - 1
                    ? JunimoPetFrame + 1
                    : JunimoPetIdleFrameStart;
            }
            else if (JunimoPetFrame < JunimoPetIdleFrameStart ||
                JunimoPetFrame >= JunimoPetIdleFrameStart + JunimoPetIdleFrameCount)
                JunimoPetFrame = JunimoPetIdleFrameStart;
        }
        else
        {
            // Walking: frames 5..12, counter += floor(|velocity|), advance when > 6.
            int step = Mathf.Clamp(Mathf.FloorToInt(speed * 1.875f), 1, 6);
            _junimoPetFrameCounter += dt * 60f * step;
            if (_junimoPetFrameCounter > 6f)
            {
                _junimoPetFrameCounter = 0f;
                JunimoPetFrame = JunimoPetFrame >= JunimoPetWalkFrameStart &&
                    JunimoPetFrame < JunimoPetWalkFrameStart + JunimoPetWalkFrameCount - 1
                    ? JunimoPetFrame + 1
                    : JunimoPetWalkFrameStart;
            }
            else if (JunimoPetFrame < JunimoPetWalkFrameStart ||
                JunimoPetFrame >= JunimoPetWalkFrameStart + JunimoPetWalkFrameCount)
                JunimoPetFrame = JunimoPetWalkFrameStart;
        }
    }
}
