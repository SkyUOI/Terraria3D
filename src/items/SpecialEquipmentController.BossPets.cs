using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 boss pet items handled by the player's special equipment node:
/// - Bone Rattle (Item 3060, Buff 154 BabyFaceMonster, Projectile 499): 12-frame
///   50x50 vertical sheet. Projectile 499 is aiStyle 26, friendly, 34x34, tileCollide,
///   0.4 px/update gravity with 10 px/update cap, 0.08 px/update acceleration up to
///   6.5 px/update pace. Ground frames: idle 0, walk 2..7 (frameCounter += int(|vx|)+1,
///   advance above 6); airborne frame 1. Buff 154 keeps the pet alive while owned.
/// - Eater's Bone (Item 994, Buff 45 BabyEater, Projectile 175): 2-frame 34x56 sheet.
///   Projectile 175 is aiStyle 26, friendly, 34x34, tileCollide=false, 7 px/update
///   steering with 0.1/0.2 px/update acceleration (0.01 inside 150 px, 0.99 damping
///   above 2 px/update, 300 px range) and 2-frame animation every 7 updates.
/// 3D mapping: both pets are driven at fixed 60 Hz ticks using vanilla 2D pixel
/// velocities converted with 16 px = 0.5 world units. Vanilla 2D X maps to the 3D
/// horizontal plane; 2D Y maps to world Y. Eater's Bone keeps a small 3D hover offset
/// above the player instead of sitting at the player's center. Projectile 499 walks on
/// voxel ground via downward voxel raycasts. Both sheets are authentic fixed-Y HD2D
/// billboards; vanilla 2D rotation/flip is tracked only for 175 facing and not applied
/// to the billboard material.
/// </summary>
public partial class SpecialEquipmentController
{
    public const string BoneRattleItemId = "BoneRattle";
    public const string EatersBoneItemId = "EatersBone";
    public const string BabyFaceMonsterBuffId = "BabyFaceMonster";
    public const string BabyEaterBuffId = "BabyEater";
    public const string BabyFaceMonsterPetSprite = "Projectile_499";
    public const string BabyEaterPetSprite = "Projectile_175";
    public const int BabyFaceMonsterTotalFrames = 12;
    public const int BabyEaterTotalFrames = 2;
    public const float BossPetPxWorld = 0.5f / 16f;
    public const float BabyEaterMaxSpeedPx = 7f;
    public const float BabyEaterAccelPx = 0.1f;
    public const float BabyEaterFastAccelPx = 0.2f;
    public const float BabyEaterCloseAccelPx = 0.01f;
    public const float BabyFaceMonsterGravityPx = 0.4f;
    public const float BabyFaceMonsterMaxFallPx = 10f;
    public const float BabyFaceMonsterMaxSpeedPx = 6.5f;
    public const float BabyFaceMonsterAccelPx = 0.08f;
    public const float BabyFaceMonsterHalfHeightPx = 17f;

    private Hd2dSprite? _babyEaterPetSprite;
    private Hd2dSprite? _babyFaceMonsterPetSprite;
    private double _bossPetTickAccumulator;
    private Vector3 _babyEaterVelocityPx;
    private Vector3 _babyFaceMonsterVelocityPx;
    private int _babyEaterFrameCounter;
    private int _babyFaceMonsterFrameCounter;
    private float _babyEaterRotation;
    private int _babyEaterFacing = 1;
    private int _babyFaceMonsterFacing = 1;

    public bool BabyEaterPetVisible => _babyEaterPetSprite != null && _babyEaterPetSprite.Visible;
    public string BabyEaterPetSpriteName => _babyEaterPetSprite?.SpriteName ?? string.Empty;
    public int BabyEaterPetFrameCount => _babyEaterPetSprite?.TotalFrames ?? BabyEaterTotalFrames;
    public int BabyEaterPetFrame { get; private set; }
    public Vector3 BabyEaterPetPosition =>
        _babyEaterPetSprite?.GlobalPosition ?? Vector3.Zero;
    public Vector3 BabyEaterPetVelocityPx => _babyEaterVelocityPx;
    public float BabyEaterPetRotation => _babyEaterRotation;
    public int BabyEaterPetFacing => _babyEaterFacing;

    public bool BabyFaceMonsterPetVisible =>
        _babyFaceMonsterPetSprite != null && _babyFaceMonsterPetSprite.Visible;
    public string BabyFaceMonsterPetSpriteName =>
        _babyFaceMonsterPetSprite?.SpriteName ?? string.Empty;
    public int BabyFaceMonsterPetFrameCount =>
        _babyFaceMonsterPetSprite?.TotalFrames ?? BabyFaceMonsterTotalFrames;
    public int BabyFaceMonsterPetFrame { get; private set; }
    public Vector3 BabyFaceMonsterPetPosition =>
        _babyFaceMonsterPetSprite?.GlobalPosition ?? Vector3.Zero;
    public Vector3 BabyFaceMonsterPetVelocityPx => _babyFaceMonsterVelocityPx;
    public int BabyFaceMonsterPetFacing => _babyFaceMonsterFacing;
    public bool BabyFaceMonsterPetGrounded { get; private set; } = true;
    public int BabyFaceMonsterPetGroundedTicks { get; private set; }

    // Item-name aliases matching the existing Junimo/Chester/Deerclops pet conventions.
    public bool EatersBonePetVisible => BabyEaterPetVisible;
    public string EatersBonePetSpriteName => BabyEaterPetSpriteName;
    public int EatersBonePetFrameCount => BabyEaterPetFrameCount;
    public int EatersBonePetFrame => BabyEaterPetFrame;
    public bool BoneRattlePetVisible => BabyFaceMonsterPetVisible;
    public string BoneRattlePetSpriteName => BabyFaceMonsterPetSpriteName;
    public int BoneRattlePetFrameCount => BabyFaceMonsterPetFrameCount;
    public int BoneRattlePetFrame => BabyFaceMonsterPetFrame;

    private void SetupBossPets()
    {
        _babyEaterPetSprite = new Hd2dSprite
        {
            Name = "BabyEaterPet",
            SpriteName = BabyEaterPetSprite,
            TotalFrames = BabyEaterTotalFrames,
            SheetColumns = 1,
            SheetRows = BabyEaterTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = BossPetPxWorld,
            BottomOffsetY = -56f * BossPetPxWorld * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_babyEaterPetSprite);
        _babyEaterPetSprite.TopLevel = true;
        _babyEaterPetSprite.SetProcess(false);

        _babyFaceMonsterPetSprite = new Hd2dSprite
        {
            Name = "BabyFaceMonsterPet",
            SpriteName = BabyFaceMonsterPetSprite,
            TotalFrames = BabyFaceMonsterTotalFrames,
            SheetColumns = 1,
            SheetRows = BabyFaceMonsterTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = BossPetPxWorld,
            BottomOffsetY = -50f * BossPetPxWorld * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_babyFaceMonsterPetSprite);
        _babyFaceMonsterPetSprite.TopLevel = true;
        _babyFaceMonsterPetSprite.SetProcess(false);
    }

    private void UpdateBossPets(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        SyncBossPetsPresence();
        if (dt <= 0f) return;
        _bossPetTickAccumulator = Mathf.Min(_bossPetTickAccumulator + dt * 60.0, 6.0);
        int ticks = (int)_bossPetTickAccumulator;
        _bossPetTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
            StepBossPetsTick();
    }

    /// <summary>Deterministic fixed-tick helper for regression tests.</summary>
    public void AdvanceBossPetsForTest(int ticks)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        SyncBossPetsPresence();
        for (int i = 0; i < ticks; i++)
            StepBossPetsTick();
    }

    private void StepBossPetsTick()
    {
        if (_babyEaterPetSprite?.Visible == true)
            StepBabyEaterTick();
        if (_babyFaceMonsterPetSprite?.Visible == true)
            StepBabyFaceMonsterTick();
    }

    private void SyncBossPetsPresence()
    {
        bool alive = Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead;
        bool hasEater = alive && (HasItemOrEquip(Player.Equipment.Pet, EatersBoneItemId) ||
            Player.Inventory.HasItem(EatersBoneItemId, 1));
        bool hasRattle = alive && (HasItemOrEquip(Player.Equipment.Pet, BoneRattleItemId) ||
            Player.Inventory.HasItem(BoneRattleItemId, 1));

        if (hasEater)
        {
            if (!Player.HasBuff(BabyEaterBuffId))
                Player.ApplyBuff(BabyEaterBuffId, 0f);
        }
        else if (Player.HasBuff(BabyEaterBuffId))
        {
            Player.RemoveBuff(BabyEaterBuffId);
        }

        if (hasRattle)
        {
            if (!Player.HasBuff(BabyFaceMonsterBuffId))
                Player.ApplyBuff(BabyFaceMonsterBuffId, 0f);
        }
        else if (Player.HasBuff(BabyFaceMonsterBuffId))
        {
            Player.RemoveBuff(BabyFaceMonsterBuffId);
        }

        if (_babyEaterPetSprite != null)
        {
            bool wasVisible = _babyEaterPetSprite.Visible;
            _babyEaterPetSprite.Visible = hasEater;
            if (hasEater && !wasVisible)
                ResetBabyEaterPetNearPlayer();
            else if (!hasEater && wasVisible)
                ResetBabyEaterPetState();
        }

        if (_babyFaceMonsterPetSprite != null)
        {
            bool wasVisible = _babyFaceMonsterPetSprite.Visible;
            _babyFaceMonsterPetSprite.Visible = hasRattle;
            if (hasRattle && !wasVisible)
                ResetBabyFaceMonsterPetNearPlayer();
            else if (!hasRattle && wasVisible)
                ResetBabyFaceMonsterPetState();
        }
    }

    private void ResetBabyEaterPetState()
    {
        _babyEaterVelocityPx = Vector3.Zero;
        _babyEaterFrameCounter = 0;
        _babyEaterRotation = 0f;
        _babyEaterFacing = 1;
        BabyEaterPetFrame = 0;
        _babyEaterPetSprite?.ShowFrame(0);
    }

    private void ResetBabyEaterPetNearPlayer()
    {
        ResetBabyEaterPetState();
        if (_babyEaterPetSprite == null || Player == null) return;
        _babyEaterPetSprite.GlobalPosition = Player.GlobalPosition + new Vector3(0.55f, 1.95f, 0.35f);
        _babyEaterFrameCounter = 0;
        _babyEaterPetSprite.ShowFrame(0);
    }

    private void ResetBabyFaceMonsterPetState()
    {
        _babyFaceMonsterVelocityPx = Vector3.Zero;
        _babyFaceMonsterFrameCounter = 0;
        _babyFaceMonsterFacing = 1;
        BabyFaceMonsterPetFrame = 0;
        BabyFaceMonsterPetGrounded = true;
        BabyFaceMonsterPetGroundedTicks = 0;
        _babyFaceMonsterPetSprite?.ShowFrame(0);
    }

    private void ResetBabyFaceMonsterPetNearPlayer()
    {
        ResetBabyFaceMonsterPetState();
        if (_babyFaceMonsterPetSprite == null || Player == null) return;
        Vector3 pos = Player.GlobalPosition + new Vector3(1.15f, 0.55f, 0.55f);
        if (TryGetBossPetGroundCenter(pos.X, pos.Z, Player.GlobalPosition.Y + 2.5f, out float centerY))
        {
            pos.Y = centerY;
            BabyFaceMonsterPetGrounded = true;
        }
        else
        {
            pos.Y = Player.GlobalPosition.Y + 0.55f;
            BabyFaceMonsterPetGrounded = false;
        }
        _babyFaceMonsterPetSprite.GlobalPosition = pos;
        _babyFaceMonsterPetSprite.ShowFrame(0);
    }

    private bool TryGetBossPetGroundCenter(float x, float z, float probeTopY,
        out float centerY)
    {
        centerY = 0f;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(new Vector3(x, probeTopY, z));
        int cx = Mathf.FloorToInt(local.X);
        int cz = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int cy = startY; cy >= startY - 60; cy--)
        {
            int model = (int)tool.GetVoxel(new Vector3I(cx, cy, cz));
            if (!Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model) ||
                Blocks.IsPlatformModel(model))
                continue;
            Vector3 topWorld = main.Terrain.ToGlobal(
                new Vector3(local.X, cy + 1f, local.Z));
            centerY = topWorld.Y + BabyFaceMonsterHalfHeightPx * BossPetPxWorld;
            return true;
        }
        return false;
    }

    private void StepBabyEaterTick()
    {
        if (_babyEaterPetSprite == null || Player == null) return;

        // Projectile 175 AI_026 branch: tileCollide=false, target = player center in
        // vanilla 2D; 3D uses a small hover offset above the player's head.
        Vector3 target = Player.GlobalPosition + new Vector3(0f, 1.45f, 0f);
        Vector3 current = _babyEaterPetSprite.GlobalPosition;
        Vector3 deltaPx = (target - current) / BossPetPxWorld;
        float distPx = deltaPx.Length();
        const float px = BossPetPxWorld;

        if (distPx > 2000f)
        {
            _babyEaterPetSprite.GlobalPosition = target;
            _babyEaterVelocityPx = Vector3.Zero;
            deltaPx = Vector3.Zero;
            distPx = 0f;
        }

        float accel = BabyEaterAccelPx;
        if (distPx < 150f)
        {
            if (Mathf.Abs(_babyEaterVelocityPx.X) > 2f ||
                Mathf.Abs(_babyEaterVelocityPx.Y) > 2f ||
                Mathf.Abs(_babyEaterVelocityPx.Z) > 2f)
                _babyEaterVelocityPx *= 0.99f;
            accel = BabyEaterCloseAccelPx;
            deltaPx = new Vector3(
                Mathf.Clamp(deltaPx.X, -2f, 2f),
                Mathf.Clamp(deltaPx.Y, -2f, 2f),
                Mathf.Clamp(deltaPx.Z, -2f, 2f));
        }
        else
        {
            if (distPx > 300f) accel = BabyEaterFastAccelPx;
            if (distPx > 0.0001f)
                deltaPx = deltaPx / distPx * BabyEaterMaxSpeedPx;
        }

        // Generalize the vanilla 2D dominant-axis steering to all three 3D axes.
        _babyEaterVelocityPx = MoveVelocityTowardPx(_babyEaterVelocityPx, deltaPx, accel);

        Vector3 next = current + _babyEaterVelocityPx * px;
        if (next.Y < -100f) next.Y = -100f;
        _babyEaterPetSprite.GlobalPosition = next;

        if (_babyEaterVelocityPx.LengthSquared() > 0.000001f)
            _babyEaterRotation = Mathf.Atan2(_babyEaterVelocityPx.Y,
                _babyEaterVelocityPx.X) - Mathf.Pi / 2f;
        if (Mathf.Abs(_babyEaterVelocityPx.X) > 0.01f)
            _babyEaterFacing = _babyEaterVelocityPx.X >= 0f ? 1 : -1;

        _babyEaterFrameCounter++;
        if (_babyEaterFrameCounter > 6)
        {
            _babyEaterFrameCounter = 0;
            BabyEaterPetFrame++;
            if (BabyEaterPetFrame > 1) BabyEaterPetFrame = 0;
        }
        _babyEaterPetSprite.ShowFrame(BabyEaterPetFrame);
    }

    private static Vector3 MoveVelocityTowardPx(Vector3 velocity, Vector3 desired,
        float accel)
    {
        float[] v = [velocity.X, velocity.Y, velocity.Z];
        float[] d = [desired.X, desired.Y, desired.Z];
        for (int i = 0; i < 3; i++)
        {
            if (v[i] < d[i])
            {
                v[i] += accel;
                if (accel > 0.05f && v[i] < 0f) v[i] += accel;
            }
            if (v[i] > d[i])
            {
                v[i] -= accel;
                if (accel > 0.05f && v[i] > 0f) v[i] -= accel;
            }
        }
        return new Vector3(v[0], v[1], v[2]);
    }

    private void StepBabyFaceMonsterTick()
    {
        if (_babyFaceMonsterPetSprite == null || Player == null) return;
        const float px = BossPetPxWorld;

        Vector3 pos = _babyFaceMonsterPetSprite.GlobalPosition;
        Vector3 toPlayer = Player.GlobalPosition - pos;
        Vector3 horizontal = new(toPlayer.X, 0f, toPlayer.Z);
        float horizontalPx = horizontal.Length() / px;

        Vector3 hVel = new(_babyFaceMonsterVelocityPx.X, 0f, _babyFaceMonsterVelocityPx.Z);
        if (horizontalPx > 60f)
        {
            Vector3 dir = horizontal.LengthSquared() > 0.000001f
                ? horizontal.Normalized() : Vector3.Zero;
            // Generic AI_026 walking acceleration: 0.08 px/update^2 up to 6.5 px/update,
            // with the vanilla sign-crossing double-step.
            Vector3 desired = dir * BabyFaceMonsterMaxSpeedPx;
            float[] v = [hVel.X, hVel.Y, hVel.Z];
            float[] d = [desired.X, desired.Y, desired.Z];
            for (int i = 0; i < 3; i++)
            {
                if (v[i] < d[i])
                {
                    v[i] += BabyFaceMonsterAccelPx;
                    if (v[i] < 0f) v[i] += BabyFaceMonsterAccelPx;
                }
                if (v[i] > d[i])
                {
                    v[i] -= BabyFaceMonsterAccelPx;
                    if (v[i] > 0f) v[i] -= BabyFaceMonsterAccelPx;
                }
            }
            hVel = new Vector3(v[0], 0f, v[2]);
        }
        else
        {
            hVel *= 0.9f;
            if (hVel.Length() <= BabyFaceMonsterAccelPx) hVel = Vector3.Zero;
        }

        // Gravity 0.4 px/update^2 capped at 10 px/update downward (Projectile AI_026).
        float vy = _babyFaceMonsterVelocityPx.Y - BabyFaceMonsterGravityPx;
        if (vy < -BabyFaceMonsterMaxFallPx) vy = -BabyFaceMonsterMaxFallPx;

        Vector3 next = pos + new Vector3(hVel.X, vy, hVel.Z) * px;
        bool grounded = false;
        if (TryGetBossPetGroundCenter(next.X, next.Z, next.Y + 1.0f, out float centerY))
        {
            if (next.Y <= centerY + 0.02f && centerY - next.Y <= 0.8f)
            {
                if (vy <= 0f)
                {
                    next.Y = centerY;
                    vy = 0f;
                    grounded = true;
                }
            }
        }
        _babyFaceMonsterVelocityPx = new Vector3(hVel.X, vy, hVel.Z);
        _babyFaceMonsterPetSprite.GlobalPosition = next;
        BabyFaceMonsterPetGrounded = grounded;
        if (grounded) BabyFaceMonsterPetGroundedTicks++;

        float speedPx = hVel.Length();
        if (Mathf.Abs(hVel.X) > 0.05f)
            _babyFaceMonsterFacing = hVel.X >= 0f ? 1 : -1;
        else if (Mathf.Abs(horizontal.X) > 0.05f)
            _babyFaceMonsterFacing = horizontal.X >= 0f ? 1 : -1;

        if (!grounded || Mathf.Abs(_babyFaceMonsterVelocityPx.Y) > 0.0001f)
        {
            BabyFaceMonsterPetFrame = 1;
            _babyFaceMonsterFrameCounter = 0;
        }
        else if (speedPx <= 0.8f)
        {
            BabyFaceMonsterPetFrame = 0;
            _babyFaceMonsterFrameCounter = 0;
        }
        else
        {
            if (BabyFaceMonsterPetFrame < 2) BabyFaceMonsterPetFrame = 2;
            _babyFaceMonsterFrameCounter += (int)Mathf.Abs(hVel.Length()) + 1;
            if (_babyFaceMonsterFrameCounter > 6)
            {
                _babyFaceMonsterFrameCounter = 0;
                BabyFaceMonsterPetFrame++;
                if (BabyFaceMonsterPetFrame >= 8) BabyFaceMonsterPetFrame = 2;
            }
        }
        _babyFaceMonsterPetSprite.ShowFrame(BabyFaceMonsterPetFrame);
    }
}
