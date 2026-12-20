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
    private bool _hasAppearance;

    public Vector3 TargetPosition => _targetPosition;
    public bool UsesHd2d => _hasAppearance && _model?.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad") != null;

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
    /// Apply the host-relayed equipment/vanity/character-style payload so the remote avatar
    /// renders the same vanilla HD-2D paper-doll layers as the local third-person player.
    /// Payload layout: 6 equipment ids (armor 3 + vanity 3), hair style, then 7 color hexes.
    /// </summary>
    public void ApplyAppearancePayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return;
        string[] parts = payload.Split('|');
        if (parts.Length < 14) return;

        static ItemStack MakeStack(string id) =>
            string.IsNullOrWhiteSpace(id) ? ItemStack.Empty : new ItemStack(id, 1);

        var eq = new Equipment
        {
            HeadArmor = MakeStack(parts[0]),
            BodyArmor = MakeStack(parts[1]),
            LegsArmor = MakeStack(parts[2]),
        };
        eq.VanityArmor[0] = MakeStack(parts[3]);
        eq.VanityArmor[1] = MakeStack(parts[4]);
        eq.VanityArmor[2] = MakeStack(parts[5]);

        int hairStyle = int.TryParse(parts[6], out int parsedHairStyle) ? parsedHairStyle : 1;
        static Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            try { return Color.FromHtml(hex); }
            catch { return fallback; }
        }
        _style = new CharacterStyle(
            HairStyle: Mathf.Clamp(hairStyle, 1, 228),
            HairColor: ParseColor(parts[7], PlayerAppearance.DefaultHair),
            EyeColor: ParseColor(parts[8], PlayerAppearance.DefaultEyePupil),
            SkinColor: ParseColor(parts[9], PlayerAppearance.DefaultSkin),
            ShirtColor: ParseColor(parts[10], PlayerAppearance.DefaultShirt),
            UndershirtColor: ParseColor(parts[11], PlayerAppearance.DefaultUndershirt),
            PantsColor: ParseColor(parts[12], PlayerAppearance.DefaultPants),
            ShoesColor: ParseColor(parts[13], PlayerAppearance.DefaultShoes));
        _equipment = eq;
        _hasAppearance = true;
        _lastFrame = -1;
        if (_model != null)
            PlayerAppearance.ApplyEquipment(_model, _equipment, 0, _style);
        _lastFrame = 0;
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
                    PlayerAppearance.ApplyEquipment(_model, _equipment, frame, _style);
                }
            }
        }
        _lastPosition = GlobalPosition;
    }
}
