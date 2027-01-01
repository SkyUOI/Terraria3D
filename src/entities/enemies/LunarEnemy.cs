using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Celestial Pillar faction enemy. All vanilla Solar/Vortex/Nebula/Stardust
/// variants use authentic sprites, Classic NPC stats, vanilla weighted roster
/// selection, optional trail segments (Crawltipede / Milkyway Weaver), death
/// minions (Star Cell / Twinkle Popper / Alien Queen) and larva transformation.
/// </summary>
public partial class LunarEnemy : Entity
{
    public string PillarTypeId { get; set; } = string.Empty;
    public int DeathSpawnCount { get; private set; }

    private LunarEnemyDefinition? _definition;
    private float _clock;
    private readonly List<Node3D> _trailNodes = [];
    private readonly List<Node3D?> _trailModels = [];
    private readonly List<Vector3> _trail = [];
    private float _dashCooldown = 1.2f;
    private float _dashRemaining;
    private Vector3 _dashVelocity;
    private bool _deathHandled;
    private EnemyModel3D? _model3d;

    protected override bool ShouldPlayDefaultNpcHitSound =>
        TypeId is not "SolarFlare";

    protected override bool ShouldPlayDefaultNpcKillSound =>
        TypeId is not "SolarFlare";

    protected override string DamageCreditTypeId =>
        _lunarAi006CrawltipedeSegmentActive &&
            _lunarAi006CrawltipedeHead != null &&
            GodotObject.IsInstanceValid(_lunarAi006CrawltipedeHead)
            ? _lunarAi006CrawltipedeHead.TypeId
            : TypeId;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new components.HealthComponent { Name = "Health" };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("lunar_enemy");
        _definition = LunarEnemyCatalog.Find(TypeId);
        if (_definition != null)
            BuildTrail(_definition);
        _model3d = EnemyModel3D.TryAttach(this);
        ConfigureLunarAi095();
        ConfigureLunarAi096();
        ConfigureLunarAi097();
        ConfigureLunarAi006MilkywayWeaver();
        ConfigureLunarAi026();
        ConfigureLunarAi085();
        ConfigureLunarAi039();
        ConfigureLunarAi074();
        ConfigureLunarAi003Larva();
        ConfigureLunarAi003Hornet();
        ConfigureLunarAi003Rifleman();
        ConfigureLunarAi003Predictor();
        ConfigureLunarAi003TwinklePopper();
        ConfigureLunarAi003Stargazer();
        ConfigureLunarAi003Drakanian();
        ConfigureLunarAi003HornetQueen();
        ConfigureLunarAi003Solenian();
        ConfigureLunarAi003VortexSoldier();
        ConfigureLunarAi003Drakomire();
        ConfigureLunarAi075DrakomireRider();
        ConfigureLunarAi009SolarFlare();
        ConfigureLunarAi006Crawltipede();
        ConfigureLunarAi006CrawltipedeSegment();
    }

    private void BuildTrail(LunarEnemyDefinition definition)
    {
        if (definition.TrailSprites == null) return;
        for (int i = 0; i < definition.TrailSprites.Length; i++)
        {
            string spriteName = definition.TrailSprites[i];
            var raw = LocalAssets.RawImage(spriteName);
            int frameHeight = raw?.GetHeight() ?? 16;
            float pixelSize = definition.PixelWorldSize;
            var sprite = new Hd2dSprite
            {
                Name = $"Trail_{i}",
                SpriteName = spriteName,
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixelSize,
                BottomOffsetY = -frameHeight * pixelSize * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(sprite);
            _trailNodes.Add(sprite);
            string? segModelId = EnemyModel3D.ResolveNpcSpriteToModelId(spriteName);
            _trailModels.Add(EnemyModel3D.TryAttachCenteredModel(sprite, segModelId));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _clock += dt;
        _definition ??= LunarEnemyCatalog.Find(TypeId);

        if (TryTickLunarAi006Crawltipede(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi006CrawltipedeSegment(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        // VortexLarva 428 owns its vanilla 300-tick/localAI0 + 3x2 clear-space
        // Transform(427) path; run it before the generic TransformsInto fallback.
        if (TryTickLunarAi003Larva(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Hornet(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Rifleman(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Predictor(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003TwinklePopper(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Stargazer(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Drakomire(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi075DrakomireRider(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi009SolarFlare(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Drakanian(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003HornetQueen(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003Solenian(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi003VortexSoldier(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (_definition != null && !string.IsNullOrEmpty(_definition.TransformsInto) &&
            _clock >= _definition.TransformSeconds)
        {
            var main = GetTree()?.CurrentScene as Main;
            if (main?.SpawnManager != null && main.Network?.IsClient != true)
                main.SpawnManager.SpawnLunarEnemy(_definition.TransformsInto, GlobalPosition, PillarTypeId);
            QueueFree();
            return;
        }

        if (TryTickLunarAi074(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi039(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi095(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi096(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi097(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi006MilkywayWeaver(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi026(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (TryTickLunarAi085(dt))
        {
            _model3d?.Update(dt);
            return;
        }

        if (Player == null || !GodotObject.IsInstanceValid(Player))
            return;

        if (_dashRemaining > 0f)
        {
            _dashRemaining -= dt;
            GlobalPosition += _dashVelocity * dt;
        }
        else
        {
            if (_definition?.Charges == true)
            {
                _dashCooldown -= dt;
                if (_dashCooldown <= 0f && GlobalPosition.DistanceTo(Player.GlobalPosition) < 14f)
                {
                    _dashCooldown = 3.2f;
                    Vector3 to = Player.GlobalPosition + Vector3.Up * 0.8f - GlobalPosition;
                    if (to.LengthSquared() > 0.01f)
                    {
                        _dashVelocity = to.Normalized() * MoveSpeed * 2.2f;
                        _dashRemaining = 0.35f;
                    }
                }
            }

            Vector3 orbit = new(
                Mathf.Sin(_clock * 1.7f) * 1.6f,
                Mathf.Sin(_clock * 2.1f) * 0.45f,
                Mathf.Cos(_clock * 1.3f) * 1.6f);
            Vector3 target = Player.GlobalPosition + Vector3.Up * 1.0f + orbit;
            Vector3 dir = target - GlobalPosition;
            if (dir.LengthSquared() > 0.01f)
                GlobalPosition += dir.Normalized() * MoveSpeed * dt;
        }

        UpdateTrail(_definition);
        _model3d?.Update(dt);
    }

    private void UpdateTrail(LunarEnemyDefinition? definition)
    {
        if (_trailNodes.Count == 0 || definition == null) return;
        float spacing = Mathf.Max(0.15f, definition.TrailSpacing);
        if (_trail.Count == 0)
        {
            for (int i = 0; i < _trailNodes.Count * 4 + 4; i++)
                _trail.Add(GlobalPosition + new Vector3(0f, Mathf.Sin(i * 0.5f) * 0.12f, -(i + 1) * spacing));
        }
        if (_trail[0].DistanceTo(GlobalPosition) > spacing)
        {
            _trail.Insert(0, GlobalPosition);
            if (_trail.Count > _trailNodes.Count * 6 + 8)
                _trail.RemoveAt(_trail.Count - 1);
        }
        for (int i = 0; i < _trailNodes.Count; i++)
        {
            int idx = Mathf.Min(_trail.Count - 1, i + 1);
            _trailNodes[i].GlobalPosition = _trail[idx];
            if (i < _trailModels.Count && _trailModels[i] != null)
            {
                Vector3 lead = i == 0 ? GlobalPosition : _trailNodes[i - 1].GlobalPosition;
                EnemyModel3D.OrientForwardZ(_trailModels[i], lead - _trailNodes[i].GlobalPosition);
            }
        }
    }

    public override void OnDeath()
    {
        if (_deathHandled) return;
        _deathHandled = true;
        if (_lunarAi006CrawltipedeSegmentActive)
        {
            // Vanilla body/tail realLife=head; segments never roll loot,
            // kill credit or pillar depletion themselves.
            QueueFree();
            return;
        }
        var main = GetTree()?.CurrentScene as Main;
        string pillarType = string.IsNullOrEmpty(PillarTypeId)
            ? LunarEnemyCatalog.PillarFor(TypeId) ?? string.Empty
            : PillarTypeId;
        main?.NotifyLunarEnemyKilled(pillarType);

        if (_definition == null) _definition = LunarEnemyCatalog.Find(TypeId);
        if (_definition?.DeathSpawns != null && main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            int index = 0;
            foreach (string childType in _definition.DeathSpawns)
            {
                float angle = index * Mathf.Tau / _definition.DeathSpawns.Length;
                Vector3 offset = new(Mathf.Cos(angle) * 0.65f, 0.25f, Mathf.Sin(angle) * 0.65f);
                if (main.SpawnManager.SpawnLunarEnemy(childType, GlobalPosition + offset, pillarType) != null)
                    DeathSpawnCount++;
                index++;
            }
        }
        base.OnDeath();
    }
}
