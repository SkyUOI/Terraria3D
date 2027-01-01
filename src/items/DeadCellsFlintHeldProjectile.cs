using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Dead Cells Flint (Item 5462) held Projectile 1040 (aiStyle 198):
/// - Projectile defaults: width/height 2, aiStyle 198, tileCollide false, ignoreWater
///   true, penetrate -1, drawLayer 7, usesOwnerLight, alpha 255, manualDirectionChange.
/// - While ai0 == 0 (charging): player must keep the item channeled; ai1 increments,
///   ai1 == 30 plays SoundID.DeadCellsFlintCharge at the player, 1/10 chance per tick
///   spawns Dust 228 around the item with noGravity + upward velocity. Held item time
///   is extended to useAnimation + min(ai1, 3).
/// - On channel end (or item switch/stun) while ai0 == 0: ai0 = 1, ai1 = 0, spawns
///   Projectile 1043 with damage * 1.78, ai0 = direction, ai1 = 6, ai2 = 1 and, if
///   ai1 was >= 30, EmitSpikes along the ground. While ai0 == 1 ai1 increments each
///   tick, player dummy item time counts down via Remap(ai1, 0, 5, useAnimation, 0)
///   clamped >= 2, and the projectile dies at ai1 >= HeldItem.useAnimation.
/// 3D mapping: held charge sprite Projectile_1040 is a fixed-Y billboard at the
/// player's hand along the horizontal aim; 2D direction sign maps to the aim's
/// forward horizontal direction; charge/release timings are tick-exact at 60 Hz.
/// </summary>
public partial class DeadCellsFlintHeldProjectile : Node3D
{
    public const int VanillaProjectileId = 1040;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 2;
    public const int HeightPx = 2;
    public const int ChargeSoundTick = 30;
    public const int ChargeDustChanceDenominator = 10;
    public const int DummyTimeHoldBonusMax = 3;
    public const string SoundChargeName = "DeadCellsFlintCharge";

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "DeadCellsFlint";
    public int BaseDamage { get; set; } = 70;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 5f;
    public int ArmorPenetration { get; set; }
    public int UseAnimationTicks { get; set; } = 15;
    public Vector3 FlatDirection { get; set; } = Vector3.Forward;
    public int DirectionSign { get; set; } = 1;
    public int ProjectileId => VanillaProjectileId;
    public int Ai0 { get; private set; }
    public float Ai1 { get; private set; }
    public float Ai1FloatForTest => Ai1;
    public int ChargeTicks => Ai0 == 0 ? (int)Ai1 : 0;
    public int TicksProcessed { get; private set; }
    public int ChargeSoundCount { get; private set; }
    public bool ChargeSoundPlayed => ChargeSoundCount > 0;
    public int ChargeDustBursts { get; private set; }
    public int ReleaseTicksProcessed { get; private set; }
    public int CurrentDummyItemTime { get; private set; }
    public bool ReleasedWithFullCharge { get; private set; }
    public bool ChannelActive { get; private set; }
    public bool Finished { get; private set; }
    public int ChargeDustRollOverrideForTest { get; set; } = -1;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("deadcells_flint_held");
        AddToGroup("deadcells_flint_projectile");
        BuildVisual();
        ChannelActive = ResolveChannelActive();
        UpdateFlatDirectionFromOwner();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var sheet = Hd2dSprite.GetOrBuildSheet("Projectile_1040", 1);
        _material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.86f, 0.55f, 0.95f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.45f, 0.1f),
            EmissionEnergyMultiplier = 0.9f,
        };
        if (sheet.Length > 0) _material.AlbedoTexture = sheet[0].Albedo;
        _quad = new MeshInstance3D
        {
            Name = "DeadCellsFlintChargeQuad",
            Mesh = new QuadMesh { Size = new Vector2(36f * PxWorld, 36f * PxWorld) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "DeadCellsFlintChargeLight",
            LightColor = new Color(1f, 0.55f, 0.16f),
            LightEnergy = 0.7f,
            OmniRange = 3.4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private bool ResolveChannelActive()
    {
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            !OwnerPlayer.IsDead && !OwnerPlayer.HasBuff("Stoned") &&
            OwnerPlayer.UseInputHeld &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId;
    }

    private void UpdateFlatDirectionFromOwner()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 aim = OwnerPlayer.AimDirection;
        aim.Y = 0f;
        if (aim.LengthSquared() < 1e-5f) aim = Vector3.Forward;
        FlatDirection = aim.Normalized();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 6) ticks = 6;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    public void RefreshChannel()
    {
        ChannelActive = ResolveChannelActive();
        UpdateFlatDirectionFromOwner();
        UpdateVisual();
    }

    public void ForceFinish()
    {
        if (Finished) return;
        Finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        if (OwnerPlayer.IsDead)
        {
            // Vanilla AI_198: !player.active -> Kill without releasing the charge.
            Finish();
            return;
        }
        ChannelActive = ResolveChannelActive();
        UpdateFlatDirectionFromOwner();
        TicksProcessed++;

        if (Ai0 == 0 && !ChannelActive)
        {
            bool fullCharge = Ai1 >= ChargeSoundTick;
            Ai0 = 1;
            Ai1 = 0f;
            ReleasedWithFullCharge = fullCharge;
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            {
                int slashDamage = (int)((float)BaseDamage * Player.DeadCellsFlintSlashDamageMultiplier);
                OwnerPlayer.SpawnDeadCellsFlintSlashFromHeld(this, slashDamage);
                if (fullCharge)
                    OwnerPlayer.EmitDeadCellsFlintSpikes(this);
            }
        }

        if (Ai0 == 1)
        {
            Ai1 += 1f;
            ReleaseTicksProcessed++;
            if (Ai1 >= UseAnimationTicks)
            {
                Finish();
                return;
            }
            int remapped = UseAnimationTicks + (int)UtilsRemap(Ai1, 0f, 5f,
                UseAnimationTicks, 0f);
            int num3 = remapped;
            if (num3 < 2) num3 = 2;
            CurrentDummyItemTime = num3;
            return;
        }

        if (Ai0 == 0)
        {
            Ai1 += 1f;
            if (Ai1 == ChargeSoundTick)
            {
                SoundManager.PlaySoundIdStyle(SoundChargeName,
                    OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f);
                ChargeSoundCount++;
            }
            int num4 = DummyTimeHoldBonusMax;
            float num5 = Ai1;
            if (num5 > num4) num5 = num4;
            int num6 = UseAnimationTicks + (int)num5;
            if (num6 < 2) num6 = 2;
            CurrentDummyItemTime = num6;
            int roll = ChargeDustRollOverrideForTest >= 0
                ? ChargeDustRollOverrideForTest
                : (int)(GD.Randi() % ChargeDustChanceDenominator);
            if (roll == 0)
            {
                SpawnChargeDust();
                ChargeDustBursts++;
            }
        }
    }

    private static float UtilsRemap(float value, float fromMin, float fromMax,
        float toMin, float toMax)
    {
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    private void SpawnChargeDust()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        Vector3 hand = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f +
            FlatDirection * (DirectionSign * 41f * PxWorld) + Vector3.Up * (41f * PxWorld);
        Vector3 jitter = new((GD.Randf() - 0.5f) * 12f * PxWorld,
            (GD.Randf() - 0.5f) * 12f * PxWorld, (GD.Randf() - 0.5f) * 12f * PxWorld);
        VanillaDustBurst.Spawn(parent, hand + jitter, 228, 1, 1.6f, 0.25f, 0.5f,
            1.35f, "deadcells_flint_dust", noGravity: true);
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            _quad.Visible = false;
            if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
            return;
        }
        Vector3 center = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        GlobalPosition = center;
        Vector3 hand = center + FlatDirection * (DirectionSign * 0.56f) +
            Vector3.Up * (0.12f + Mathf.Sin(TicksProcessed * 0.5f) * 0.03f);
        _quad.GlobalPosition = hand;
        bool charging = Ai0 == 0;
        bool visible = charging || (Ai0 == 1 && Ai1 < 4f);
        _quad.Visible = visible;
        float chargeRatio = charging
            ? Mathf.Clamp(Ai1 / ChargeSoundTick, 0f, 1f)
            : 0f;
        float scale = charging ? 1f + chargeRatio * 0.35f : 0.85f;
        _quad.Scale = Vector3.One * scale;
        if (_material != null)
        {
            _material.AlbedoColor = charging
                ? new Color(1f, 0.86f + 0.1f * chargeRatio, 0.55f + 0.3f * chargeRatio, 0.95f)
                : new Color(1f, 0.92f, 0.75f, 0.85f);
            _material.EmissionEnergyMultiplier = 0.8f + chargeRatio * 1.7f;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = visible;
            _light.GlobalPosition = hand;
            _light.LightEnergy = charging ? 0.8f + chargeRatio * 1.4f : 1.2f;
            _light.OmniRange = 3.2f + chargeRatio * 1.6f;
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
