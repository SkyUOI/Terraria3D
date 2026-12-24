using Godot;
using Terraria3D;
using Terraria3D.items;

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

    public Vector3 TargetPosition => _targetPosition;
    public bool UsesHd2d => _hasAppearance && _model?.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad") != null;
    public string AppliedDyeId => _dyeId;
    public string HairDyeId => _hairDyeId;
    public int Team => _team;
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
        _lastPosition = _targetPosition;
        if (_hasAppearance && _equipment != null && _model != null)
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

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        GlobalPosition = GlobalPosition.Lerp(_targetPosition, Mathf.Clamp(dt * 14f, 0f, 1f));
        Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, _targetYaw, Mathf.Clamp(dt * 12f, 0f, 1f)), 0f);

        if (_model != null)
        {
            Vector3 deltaPos = GlobalPosition - _lastPosition;
            bool moving = new Vector2(deltaPos.X, deltaPos.Z).LengthSquared() > 0.0004f;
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
        _lastPosition = GlobalPosition;
    }
}
