using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Eternia Crystal objective (vanilla NPC 548, AI_105) placed on an Eternia Crystal Stand.
/// Tier 3 Classic life 5,000 / defense 20 (Expert x2, Master x3). Uses the authentic
/// NPC_548 sprite with vanilla-style orbiting afterimage glow; its destruction cancels
/// the active Old One's Army event.
/// </summary>
public partial class EterniaCrystal : Node3D, entities.IDamageable
{
    public const float PixelWorldSize = 0.03125f;
    public const float SpriteWidthPx = 58f;
    public const float SpriteHeightPx = 44f;

    public PlacedEterniaCrystalStand? Stand { get; set; }
    public HealthComponent Health { get; private set; } = null!;
    public int MaxLife { get; private set; } = 5000;
    /// <summary>Client-side visual mirror driven by host <see cref="MultiplayerManager"/> snapshots.</summary>
    public bool IsNetworkProxy { get; set; }

    private readonly List<MeshInstance3D> _afterimages = [];
    private Node3D? _visual;
    private Node3D? _model3d;
    private OmniLight3D? _crystalLight;
    private StandardMaterial3D? _spriteMaterial;
    private float _clock;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("eternia_crystal");
        string difficulty = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        MaxLife = difficulty switch
        {
            "Expert" => 10000,
            "Master" or "Legendary" => 15000,
            _ => 5000,
        };
        Health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = MaxLife,
            Defense = 20,
        };
        AddChild(Health);
        Health.Died += OnCrystalDied;
        InitializeAi105Runtime();

        var texture = LocalAssets.Image("NPC_548");
        if (texture != null)
        {
            for (int i = 0; i < 4; i++)
            {
                var material = new StandardMaterial3D
                {
                    AlbedoTexture = texture,
                    AlbedoColor = new Color(0.78f, 0.55f, 1f, 0.28f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                };
                var ghost = new MeshInstance3D
                {
                    Name = $"CrystalAfterimage_{i}",
                    Mesh = new QuadMesh
                    {
                        Size = new Vector2(SpriteWidthPx, SpriteHeightPx) * PixelWorldSize,
                    },
                    MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(ghost);
                _afterimages.Add(ghost);
            }
        }

        var sprite = new Hd2dSprite
        {
            Name = "CrystalSprite",
            SpriteName = "NPC_548",
            TotalFrames = 1,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -SpriteHeightPx * PixelWorldSize * 0.5f,
        };
        AddChild(sprite);
        _visual = sprite;
        if (sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")?.MaterialOverride is StandardMaterial3D spriteMat)
            _spriteMaterial = spriteMat;
        _model3d = BossModel3D.AttachPartModel(this, "DD2EterniaCrystal", 0.74f);
        if (_model3d != null)
        {
            sprite.SuppressMesh = true;
            foreach (var ghost in _afterimages)
                ghost.Visible = false;
        }

        _crystalLight = new OmniLight3D
        {
            Name = "CrystalLight",
            LightColor = new Color(0.68f, 0.40f, 1f),
            LightEnergy = 1.8f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
        };
        AddChild(_crystalLight);
    }

    public bool IsDead => Health != null && Health.IsDead;

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (_ai105State.Ai1 != 0f || _ai105FinalDeath) return;
        Health?.TakeDamage(amount, type, knockbackDirection, knockbackForce);
    }

    public void TakeDamage(int amount, Vector3 direction = default)
    {
        if (_ai105State.Ai1 != 0f || _ai105FinalDeath) return;
        Health?.TakeDamage(amount, DamageType.Contact, direction, 0f);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        _clock += (float)delta;
        float bob = Mathf.Sin(_clock * 2.2f) * 0.06f;
        if (_visual != null)
            _visual.Position = new Vector3(0f, bob, 0f);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _model3d.Position = new Vector3(0f, bob, 0f);
            _model3d.Rotation = new Vector3(0f, _model3d.Rotation.Y + (float)delta * 0.85f, 0f);
        }
        for (int i = 0; i < _afterimages.Count; i++)
        {
            float angle = _clock * 0.9f + i * Mathf.Tau / Mathf.Max(1, _afterimages.Count);
            _afterimages[i].Position = new Vector3(
                Mathf.Cos(angle) * 0.22f,
                Mathf.Sin(_clock * 2.2f + angle) * 0.08f,
                Mathf.Sin(angle) * 0.22f);
        }
    }

    /// <summary>Apply authoritative host health/position to a client visual mirror.</summary>
    public void ApplyNetworkState(Vector3 worldPosition, int currentHealth, int maxHealth)
    {
        GlobalPosition = worldPosition;
        MaxLife = Mathf.Max(1, maxHealth);
        if (Health == null) return;
        Health.MaxHealth = Mathf.Max(1, maxHealth);
        Health.CurrentHealth = Mathf.Clamp(currentHealth <= 0 ? MaxLife : currentHealth, 1, Health.MaxHealth);
    }

    private void OnCrystalDied()
    {
        if (IsNetworkProxy)
        {
            if (!IsQueuedForDeletion())
                QueueFree();
            return;
        }
        if (_ai105FinalDeath)
        {
            if (!IsQueuedForDeletion())
                QueueFree();
            return;
        }
        var main = GetTree()?.CurrentScene as Main;
        bool activeEvent = main?.WorldEvents?.ActiveInvasion == "OldOnesArmy";
        if (activeEvent)
        {
            if (_ai105State.Ai1 == 0f)
            {
                // NPC.checkDead type 548 intercept: stay active and start AI_105 failure scene.
                _ai105State = BeginAi105Loss(_ai105State);
                Health?.Revive(MaxLife);
                _ai105VelocityApplied = _ai105State.VelocityYScreenPx;
                return;
            }
            if (_ai105State.Ai1 is 1f or 2f)
            {
                // Vanilla sets life = lifeMax and ignores hostile damage during both scenes.
                Health?.Revive(MaxLife);
                return;
            }
        }
        if (!IsQueuedForDeletion())
            QueueFree();
    }
}
