using System.Collections.Generic;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.entities;

namespace Terraria3D.net;

/// <summary>
/// Interpolated remote player avatar rendered in the local world from multiplayer transform
/// snapshots. Uses the same modular Terraria player model as the local third-person body.
/// </summary>
public partial class RemotePlayerAvatar : Node3D
{
    public long PeerId { get; set; }
    public string DisplayName { get; set; } = TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString();

    private Vector3 _targetPosition;
    private Vector3 _lastPosition;
    private float _targetYaw;
    private float _walkClock;
    private int _lastFrame = -1;
    private Node3D? _model;
    private Label3D? _nameplate;
    private Equipment? _equipment;
    private CharacterStyle? _style;
    private string _dyeId = string.Empty;
    private string _hairDyeId = string.Empty;
    private int _team;
    private bool _hasAppearance;
    private Sprite3D? _heldSprite;
    private MeshInstance3D? _hookMesh;
    private ImmediateMesh? _hookImmediate;
    private readonly List<Hd2dSprite> _mountVisuals = new();
    private readonly List<MeshInstance3D> _minionVisuals = new();
    public string SyncedHeldItemId { get; private set; } = string.Empty;
    public bool SyncedSwingActive { get; private set; }
    public float SyncedSwingPhase { get; private set; }
    public string SyncedMountKind { get; private set; } = string.Empty;
    public bool SyncedHookActive { get; private set; }
    public Vector3 SyncedHookAnchor { get; private set; }
    public int SyncedAggro { get; private set; }
    public bool SyncedIsDead { get; private set; }
    public bool SyncedIsUsingItem { get; private set; }
    public bool SyncedHasRoyalGel { get; private set; }
    public int SyncedMinionCount => _minionVisuals.Count;
    public bool HeldVisualVisible => _heldSprite != null && _heldSprite.Visible;
    public bool MountVisualVisible => _mountVisuals.Count > 0 && _mountVisuals[0].Visible;

    public Vector3 TargetPosition => _targetPosition;
    public bool UsesVoxelModel => _model != null && PlayerVoxelAppearance.HasVoxelModel(_model);
    public bool UsesHd2d => !UsesVoxelModel && _hasAppearance && _model?.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad") != null;
    public Color GetVoxelMaterialColorForTest(string materialName) =>
        PlayerVoxelAppearance.TryGetMaterialColor(_model, materialName, out var color) ? color : Colors.Transparent;
    public string AppliedDyeId => _dyeId;
    public string HairDyeId => _hairDyeId;
    public int Team => _team;
    public bool PvpEnabled { get; set; }
    public void SetTeamColor(int team)
    {
        _team = Mathf.Clamp(team, 0, 5);
        if (_nameplate != null) _nameplate.Modulate = PlayerAppearance.TeamColor(_team);
    }
    public Color NameplateColor => _nameplate?.Modulate ?? Colors.White;
    public int GetTeamForTest() => _team;
    public string GetHairDyeIdForTest() => _hairDyeId;
    public Color GetNameplateColorForTest() => NameplateColor;
    public int VisibleWingSlot => _equipment != null ? PlayerAppearance.VisibleWingSlot(_equipment) : -1;

    public override void _Ready()
    {
        AddToGroup("remote_player");

        var scene = GD.Load<PackedScene>("res://resources/model/terraria_player.glb");
        if (scene != null)
        {
            _model = scene.Instantiate<Node3D>();
            _model.Name = "RemoteModel";
            AddChild(_model);
        }

        _nameplate = new Label3D
        {
            Name = "Nameplate",
            Text = DisplayName,
            Position = new Vector3(0f, 2.15f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Font = ui.TerrariaUiKit.GetFont(),
            FontSize = 48,
            PixelSize = 0.0045f,
            OutlineSize = 12,
            Modulate = new Color(1f, 1f, 1f),
            OutlineModulate = Colors.Black,
            NoDepthTest = false,
        };
        AddChild(_nameplate);
        _heldSprite = new Sprite3D
        {
            Name = "HeldItemSprite",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            PixelSize = 0.012f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Shaded = false,
            Visible = false,
            Position = new Vector3(0.34f, 1.05f, 0.22f),
        };
        AddChild(_heldSprite);
        _hookImmediate = new ImmediateMesh();
        _hookMesh = new MeshInstance3D
        {
            Name = "RemoteHookChain",
            Mesh = _hookImmediate,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.72f, 0.74f, 0.8f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
            },
            Visible = false,
        };
        AddChild(_hookMesh);
        _lastPosition = _targetPosition;
        if (_model != null)
        {
            PlayerAppearance.ApplyEquipment(_model, _equipment, 0, _style, null, _dyeId);
            _lastFrame = 0;
        }
    }

    public void SetTarget(Vector3 position, float yaw, bool snap = false)
    {
        _targetPosition = position;
        _targetYaw = yaw;
        if (snap || !IsInsideTree())
        {
            GlobalPosition = position;
            Rotation = new Vector3(0f, yaw, 0f);
            _lastPosition = position;
        }
    }

    public void SetDisplayName(string displayName)
    {
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), PeerId) : displayName;
        if (_nameplate != null) _nameplate.Text = DisplayName;
    }

    /// <summary>
    /// Apply the host-relayed equipment/vanity/wings/accessory/dye/character-style payload so the
    /// remote avatar renders the same vanilla HD-2D paper-doll layers as the local third-person player.
    /// Supports both legacy 14-field payloads and extended 26-field VIP wear payloads.
    /// </summary>
    public void ApplyAppearancePayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return;
        if (!PlayerAppearance.TryDecodeAppearance(payload, out var equipment, out var style,
                out string dyeId, out string hairDyeId, out int team))
            return;
        _equipment = equipment;
        _style = style;
        _dyeId = dyeId;
        _hairDyeId = hairDyeId;
        _team = team;
        _hasAppearance = true;
        _lastFrame = -1;
        if (_nameplate != null)
            _nameplate.Modulate = PlayerAppearance.TeamColor(_team);
        if (_model != null)
        {
            PlayerAppearance.ApplyEquipment(_model, _equipment, 0, _style, null, _dyeId);
            _lastFrame = 0;
        }
    }

    public void ApplyActionStatePayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;
            string held = root.TryGetProperty("held", out var h) ? h.GetString() ?? string.Empty : string.Empty;
            bool swinging = root.TryGetProperty("swing", out var sw) && sw.GetBoolean();
            float phase = root.TryGetProperty("phase", out var ph) ? ph.GetSingle() : 0f;
            string mount = root.TryGetProperty("mount", out var m) ? m.GetString() ?? string.Empty : string.Empty;
            bool hookActive = root.TryGetProperty("hook", out var hk) && hk.GetBoolean();
            var anchor = hookActive && root.TryGetProperty("ax", out var ax)
                ? new Vector3(ax.GetSingle(),
                    root.TryGetProperty("ay", out var ay) ? ay.GetSingle() : 0f,
                    root.TryGetProperty("az", out var az) ? az.GetSingle() : 0f)
                : Vector3.Zero;
            var minions = new List<string>();
            if (root.TryGetProperty("minions", out var mins) && mins.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var item in mins.EnumerateArray())
                    if (item.GetString() is { Length: > 0 } kind) minions.Add(kind);
            }
            SyncedAggro = root.TryGetProperty("aggro", out var ag) ? ag.GetInt32() : 0;
            SyncedIsDead = root.TryGetProperty("dead", out var dd) && dd.GetBoolean();
            SyncedIsUsingItem = root.TryGetProperty("usingItem", out var ui) && ui.GetBoolean();
            SyncedHasRoyalGel = root.TryGetProperty("royalGel", out var rg) && rg.GetBoolean();
            ApplyActionState(held, swinging, phase, mount, hookActive, anchor, minions);
        }
        catch
        {
            // Ignore malformed remote action payloads.
        }
    }

    public void ApplyActionState(string heldItemId, bool swinging, float swingPhase, string mountKind,
        bool hookActive, Vector3 hookAnchor, IReadOnlyList<string> minionKinds)
    {
        if (SyncedHeldItemId != heldItemId)
        {
            SyncedHeldItemId = heldItemId ?? string.Empty;
            if (_heldSprite != null)
            {
                var tex = string.IsNullOrEmpty(SyncedHeldItemId) ? null : Terraria3D.items.ItemArt.Icon(SyncedHeldItemId);
                _heldSprite.Texture = tex;
                _heldSprite.Visible = tex != null;
            }
        }
        SyncedSwingActive = swinging;
        SyncedSwingPhase = Mathf.Clamp(swingPhase, 0f, 1f);
        if (SyncedMountKind != (mountKind ?? string.Empty))
        {
            SyncedMountKind = mountKind ?? string.Empty;
            RebuildMountVisual();
        }
        SyncedHookActive = hookActive;
        SyncedHookAnchor = hookAnchor;
        if (_hookMesh != null) _hookMesh.Visible = hookActive;
        RebuildMinionVisuals(minionKinds);
    }

    private void RebuildMountVisual()
    {
        foreach (var visual in _mountVisuals)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        _mountVisuals.Clear();
        if (string.IsNullOrEmpty(SyncedMountKind)) return;
        var (sprite, frames, pixel) = SyncedMountKind switch
        {
            "Slime" or "Pillion" => ("Mount_Slime", 4, 0.030f),
            "Bee" => ("Mount_Bee", 12, 0.028f),
            "UFO" => ("Mount_UFO", 8, 0.030f),
            "Scutlix" => ("Mount_Scutlix", 12, 0.028f),
            "Unicorn" => ("Mount_Unicorn", 16, 0.028f),
            "Minecart" => ("Mount_Minecart", 3, 0.036f),
            "PirateShip" => ("Extra_166", 10, 0.030f),
            "Chillet" or "TrustyChillet" => ("Extra_301", 13, 0.028f),
            "ChilletIgnis" or "TrustyChilletIgnis" => ("Extra_302", 13, 0.028f),
            _ => ("Mount_Slime", 4, 0.030f),
        };
        var mount = new Hd2dSprite
        {
            Name = "RemoteMount",
            SpriteName = sprite,
            TotalFrames = frames,
            SheetColumns = 1,
            SheetRows = frames,
            IdleFrame = 0,
            WalkFrameCount = frames > 1 ? frames : 0,
            AnimationFps = 10f,
            PixelWorldSize = pixel,
            BottomOffsetY = -0.35f,
        };
        mount.Position = new Vector3(0, -0.45f, 0);
        AddChild(mount);
        _mountVisuals.Add(mount);
    }

    private void RebuildMinionVisuals(IReadOnlyList<string> kinds)
    {
        int count = kinds?.Count ?? 0;
        if (count == _minionVisuals.Count)
        {
            bool same = true;
            for (int i = 0; i < count; i++)
                if (_minionVisuals[i].GetMeta("minion_kind", "").AsString() != kinds![i]) { same = false; break; }
            if (same) return;
        }
        foreach (var visual in _minionVisuals)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        _minionVisuals.Clear();
        if (kinds == null) return;
        for (int i = 0; i < kinds.Count; i++)
        {
            var color = kinds[i] switch
            {
                "Imp" => new Color(1f, 0.38f, 0.14f),
                "MiniTwin" => new Color(0.86f, 0.92f, 1f),
                "Pygmy" => new Color(0.88f, 0.72f, 0.28f),
                _ => new Color(0.32f, 0.85f, 0.98f),
            };
            var mesh = new MeshInstance3D
            {
                Name = $"RemoteMinion_{i}",
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.3f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = color,
                    EmissionEnabled = true,
                    Emission = color,
                    EmissionEnergyMultiplier = 1.2f,
                },
            };
            mesh.SetMeta("minion_kind", kinds[i]);
            AddChild(mesh);
            _minionVisuals.Add(mesh);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        GlobalPosition = GlobalPosition.Lerp(_targetPosition, Mathf.Clamp(dt * 14f, 0f, 1f));
        Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, _targetYaw, Mathf.Clamp(dt * 12f, 0f, 1f)), 0f);

        if (_model != null)
        {
            Vector3 deltaPos = GlobalPosition - _lastPosition;
            bool moving = new Vector2(deltaPos.X, deltaPos.Z).LengthSquared() > 0.0004f;
            if (UsesVoxelModel)
            {
                _model.Position = _model.Position.Lerp(Vector3.Zero, Mathf.Clamp(dt * 10f, 0f, 1f));
                if (moving)
                    _walkClock += dt * 10f;
                else
                    _walkClock = 0f;
                PlayerVoxelAppearance.ApplyPose(_model, _walkClock, moving, sitting: false);
                if (_hasAppearance && _equipment != null && PlayerVoxelAppearance.IsAnimatedDyeActive(_model))
                {
                    int animFrame = moving ? PlayerAppearance.GetWalkFrame(_walkClock) : (int)((Time.GetTicksMsec() / 50UL) % 20UL);
                    if (animFrame != _lastFrame)
                    {
                        _lastFrame = animFrame;
                        PlayerAppearance.ApplyEquipment(_model, _equipment, animFrame, _style, null, _dyeId);
                    }
                }
            }
            else
            {
                if (moving)
                {
                    _walkClock += dt * 10f;
                    _model.Position = new Vector3(0f, Mathf.Abs(Mathf.Sin(_walkClock)) * 0.06f, 0f);
                }
                else
                {
                    _model.Position = _model.Position.Lerp(Vector3.Zero, Mathf.Clamp(dt * 10f, 0f, 1f));
                }

                if (_hasAppearance && _equipment != null)
                {
                    int frame = 0;
                    if (moving)
                    {
                        _walkClock += dt * 4f;
                        frame = PlayerAppearance.GetWalkFrame(_walkClock);
                    }
                    else
                    {
                        _walkClock = 0f;
                    }
                    if (frame != _lastFrame)
                    {
                        _lastFrame = frame;
                        PlayerAppearance.ApplyEquipment(_model, _equipment, frame, _style, null, _dyeId);
                    }
                }
            }
        }
        float dtAnim = (float)delta;
        _visualClock += dtAnim;
        if (_heldSprite != null && _heldSprite.Visible)
        {
            float t = SyncedSwingActive ? SyncedSwingPhase * Mathf.Pi : 0f;
            _heldSprite.Position = new Vector3(0.32f - Mathf.Sin(t) * 0.22f, 1.02f + Mathf.Cos(t) * 0.14f, 0.22f);
            _heldSprite.RotationDegrees = new Vector3(0f, 0f, SyncedSwingActive ? -70f * Mathf.Sin(t) : 18f);
        }
        foreach (var mount in _mountVisuals)
        {
            if (!GodotObject.IsInstanceValid(mount)) continue;
            mount.Position = new Vector3(0f, -0.45f + Mathf.Sin(_visualClock * 4f) * 0.04f, 0f);
        }
        for (int i = 0; i < _minionVisuals.Count; i++)
        {
            var minion = _minionVisuals[i];
            if (!GodotObject.IsInstanceValid(minion)) continue;
            float angle = _visualClock * 2.2f + i * (Mathf.Tau / Mathf.Max(1, _minionVisuals.Count));
            minion.Position = new Vector3(Mathf.Cos(angle) * 1.25f, 1.45f + Mathf.Sin(_visualClock * 3f + i) * 0.18f,
                Mathf.Sin(angle) * 1.25f);
        }
        if (_hookMesh != null && SyncedHookActive && _hookImmediate != null)
        {
            Vector3 handLocal = new(0.25f, 1.1f, 0.1f);
            Vector3 anchorLocal = ToLocal(SyncedHookAnchor);
            _hookImmediate.ClearSurfaces();
            _hookImmediate.SurfaceBegin(Mesh.PrimitiveType.Lines);
            _hookImmediate.SurfaceSetColor(new Color(0.8f, 0.82f, 0.9f));
            _hookImmediate.SurfaceAddVertex(handLocal);
            _hookImmediate.SurfaceSetColor(new Color(0.8f, 0.82f, 0.9f));
            _hookImmediate.SurfaceAddVertex(anchorLocal);
            _hookImmediate.SurfaceEnd();
        }
        _lastPosition = GlobalPosition;
    }

    private float _visualClock;
}
