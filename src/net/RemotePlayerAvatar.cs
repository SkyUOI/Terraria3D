using Godot;
using Terraria3D;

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
    private Node3D? _model;
    private Label3D? _nameplate;

    public Vector3 TargetPosition => _targetPosition;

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
        }
        _lastPosition = GlobalPosition;
    }
}
