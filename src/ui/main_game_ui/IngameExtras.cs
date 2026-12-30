using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Real 3D/UI mappings for the remaining IngameOptions preferences:
/// Show Item Text pickup popups, Placement Preview ghost, Gamepad Instructions,
/// Lock On Priority target selection, Frame Skip pacing and Ambient audio source.
/// </summary>
public partial class MainGameUi
{
    private const float LockOnRange = 40f;
    private bool _extrasInitialized;
    private bool _forceGamepadHintsForTest;
    private bool _prevJoyLockPressed;

    // ---- Frame skip ----
    private int _appliedFrameSkipMode = -1;
    public int FrameSkipMaxFpsForTest => Engine.MaxFps;
    public int FrameSkipAppliedModeForTest => _appliedFrameSkipMode;

    // ---- Pickup text ----
    private IngamePickupTextOverlay? _pickupOverlay;
    public int PickupTextCountForTest => _pickupOverlay?.ActiveCount ?? 0;
    public string PickupTextSummaryForTest => _pickupOverlay?.Summary ?? string.Empty;

    // ---- Placement preview ----
    private MeshInstance3D? _placementGhost;
    private Vector3I _placementGhostCell;
    private bool _placementGhostActive;
    public bool PlacementPreviewActiveForTest => _placementGhostActive;
    public Vector3I PlacementPreviewCellForTest => _placementGhostCell;
    public Node3D? PlacementPreviewGhostForTest => _placementGhost;

    // ---- Gamepad instructions ----
    private NinePatchRect? _gamepadHintBack;
    private Label? _gamepadHintLabel;
    public bool GamepadInstructionsVisibleForTest => _gamepadHintLabel?.Visible == true;
    public string GamepadInstructionsTextForTest => _gamepadHintLabel?.Text ?? string.Empty;
    public void SetGamepadConnectedForTest(bool forced) => _forceGamepadHintsForTest = forced;

    // ---- Lock on ----
    private Entity? _lockOnTarget;
    private MeshInstance3D? _lockOnMarker;
    private Material? _lockOnMaterial;
    public bool LockOnActiveForTest => _lockOnTarget != null && GodotObject.IsInstanceValid(_lockOnTarget);
    public string LockOnTargetTypeForTest => LockOnActiveForTest ? _lockOnTarget!.TypeId : string.Empty;
    public ulong LockOnTargetInstanceIdForTest => LockOnActiveForTest ? _lockOnTarget!.GetInstanceId() : 0UL;
    public int LockOnCandidateCountForTest => CollectLockOnCandidates().Count;

    // ---- Ambient audio (owned by SoundManager; resolved lazily for test/UI access) ----
    private VanillaAmbientAudio? _ambientAudio;

    private VanillaAmbientAudio? ResolveAmbientAudio()
    {
        if (_ambientAudio != null && GodotObject.IsInstanceValid(_ambientAudio))
            return _ambientAudio;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var managed = main?.SoundManagerNode?.AmbientAudio;
        if (managed != null && GodotObject.IsInstanceValid(managed))
            _ambientAudio = managed;
        return _ambientAudio;
    }

    public bool AmbientLayerAvailableForTest => ResolveAmbientAudio() is { VoicesConfigured: true };
    public string AmbientLayerBusForTest => ResolveAmbientAudio()?.BusName ?? string.Empty;
    public VanillaAmbientAudio? AmbientAudioForTest => ResolveAmbientAudio();

    private void InitializeIngameExtras()
    {
        if (_extrasInitialized) return;
        _extrasInitialized = true;
        EnsureLockOnAction();
        ApplyIngameFrameSkip();
        EnsureAmbientAudioLayer();
    }

    private void EnsureLockOnAction()
    {
        if (InputMap.HasAction("LockOn3D")) return;
        InputMap.AddAction("LockOn3D");
        InputMap.ActionAddEvent("LockOn3D", new InputEventKey
        {
            Keycode = Key.F,
            PhysicalKeycode = Key.F,
        });
        InputMap.ActionAddEvent("LockOn3D", new InputEventJoypadButton
        {
            ButtonIndex = JoyButton.Y,
        });
    }

    internal void ApplyIngameFrameSkip()
    {
        int mode = Mathf.Clamp(GameSettings.FrameSkipMode, 0, 2);
        if (mode == _appliedFrameSkipMode) return;
        _appliedFrameSkipMode = mode;
        // Off renders uncapped; On/Subtle pace the fixed 60 Hz update/draw cadence.
        Engine.MaxFps = mode == 0 ? 0 : 60;
    }

    private void EnsureAmbientAudioLayer()
    {
        // SoundManager owns VanillaAmbientAudio (created in its _Ready); resolve it
        // lazily because MainGameUI._Ready can run before Main adds SoundManager.
        ResolveAmbientAudio();
    }

    internal void ShowPickupText(string itemId, int amount, int prefixId)
    {
        if (!GameSettings.ShowItemText || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        EnsurePickupOverlay();
        if (_pickupOverlay == null) return;
        Vector2 anchor = new(GetViewportRect().Size.X * 0.5f, GetViewportRect().Size.Y * 0.55f);
        if (GetViewport().GetCamera3D() is { } camera && Player != null)
        {
            Vector3 head = Player.GlobalPosition + Vector3.Up * 2.2f;
            if (camera.IsPositionBehind(head))
                anchor = new Vector2(GetViewportRect().Size.X * 0.5f, GetViewportRect().Size.Y * 0.42f);
            else
                anchor = camera.UnprojectPosition(head);
        }
        float uiScale = Mathf.Max(0.5f, _hudRoot.Scale.X);
        _pickupOverlay.AddPickup(itemId, amount, prefixId, anchor, uiScale);
        if (_pickupOverlay.GetParent() == null) AddChild(_pickupOverlay);
    }

    private void EnsurePickupOverlay()
    {
        if (_pickupOverlay != null && GodotObject.IsInstanceValid(_pickupOverlay)) return;
        _pickupOverlay = new IngamePickupTextOverlay
        {
            Name = "IngamePickupTextOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 36,
            Visible = false,
        };
        AddChild(_pickupOverlay);
    }

    internal void ClearPickupTexts()
    {
        _pickupOverlay?.ClearAll();
    }

    private void EnsurePlacementGhost()
    {
        if (_placementGhost != null && GodotObject.IsInstanceValid(_placementGhost)) return;
        var scene = Player?.MainScene;
        if (scene == null) return;
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(0.72f, 1f, 0.75f, 0.42f),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableReceiveShadows = true,
        };
        _placementGhost = new MeshInstance3D
        {
            Name = "PlacementPreviewGhost",
            Mesh = new BoxMesh { Size = Vector3.One * (Constants.BlockSize * 0.96f) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        scene.AddChild(_placementGhost);
    }

    private void UpdatePlacementPreview()
    {
        bool show = GameSettings.PlacementPreview && Player != null && Player.Enable && !BlocksWorldInput &&
            Player.TryGetPlacementPreviewTarget(out _placementGhostCell);
        _placementGhostActive = show;
        if (!show)
        {
            if (_placementGhost != null && GodotObject.IsInstanceValid(_placementGhost))
                _placementGhost.Visible = false;
            return;
        }
        EnsurePlacementGhost();
        if (_placementGhost == null || Player?.MainScene?.Terrain == null) return;
        _placementGhost.Visible = true;
        _placementGhost.GlobalPosition = Player.MainScene.Terrain.ToGlobal(
            (Vector3)_placementGhostCell + Vector3.One * 0.5f);
    }

    private void EnsureGamepadHintOverlay()
    {
        if (_gamepadHintBack != null && GodotObject.IsInstanceValid(_gamepadHintBack)) return;
        _gamepadHintBack = new NinePatchRect
        {
            Name = "GamepadInstructionsBackdrop",
            Texture = LocalAssets.Image("Inventory_Back13"),
            SelfModulate = new Color(23f / 255f, 25f / 255f, 81f / 255f, 1f) * 0.82f,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 34,
            Visible = false,
        };
        AddChild(_gamepadHintBack);
        _gamepadHintLabel = new Label
        {
            Name = "GamepadInstructionsLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 35,
            Visible = false,
        };
        TerrariaUiKit.StyleLabel(_gamepadHintLabel, 16, Colors.White, 2);
        AddChild(_gamepadHintLabel);
    }

    private void UpdateGamepadInstructions()
    {
        bool connected = _forceGamepadHintsForTest || Input.GetConnectedJoypads().Count > 0;
        bool show = connected && !GameSettings.GamepadDisableInstructionsDisplay &&
            !_settingsModal.Visible && Player != null && Player.Enable;
        EnsureGamepadHintOverlay();
        if (_gamepadHintBack == null || _gamepadHintLabel == null) return;
        if (!show)
        {
            _gamepadHintBack.Visible = false;
            _gamepadHintLabel.Visible = false;
            return;
        }
        string key = PlayerInventoryOpen
            ? "Main.Terraria3D.GamepadHints.Inventory"
            : "Main.Terraria3D.GamepadHints.Gameplay";
        string text = TranslationServer.Translate(key).ToString();
        if (_gamepadHintLabel.Text != text)
        {
            _gamepadHintLabel.Text = text;
            _gamepadHintLabel.ResetSize();
        }
        Vector2 vp = GetViewportRect().Size;
        Vector2 textSize = _gamepadHintLabel.GetCombinedMinimumSize();
        float width = textSize.X + 28f;
        float height = Mathf.Max(32f, textSize.Y + 10f);
        _gamepadHintBack.Position = new Vector2(Mathf.Floor((vp.X - width) * 0.5f), vp.Y - height - 14f).Round();
        _gamepadHintBack.Size = new Vector2(width, height);
        _gamepadHintLabel.Position = _gamepadHintBack.Position;
        _gamepadHintLabel.Size = new Vector2(width, height);
        _gamepadHintBack.Visible = true;
        _gamepadHintLabel.Visible = true;
    }

    private List<Entity> CollectLockOnCandidates()
    {
        var result = new List<Entity>();
        if (Player == null || !IsInsideTree()) return result;
        foreach (string group in new[] { "enemy", "boss" })
        {
            foreach (Node node in GetTree().GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsQueuedForDeletion() || entity.IsDead || entity.Health == null ||
                    entity.Health.CurrentHealth <= 0)
                    continue;
                if (entity.GlobalPosition.DistanceTo(Player.GlobalPosition) > LockOnRange) continue;
                if (!result.Contains(entity)) result.Add(entity);
            }
        }
        return result;
    }

    private float LockOnScore(Entity entity, Camera3D? camera)
    {
        float dist = entity.GlobalPosition.DistanceTo(Player!.GlobalPosition);
        int mode = Mathf.Clamp(GameSettings.LockOnPriority, 0, 2);
        float angle = 0.5f;
        if (camera != null)
        {
            Vector3 to = entity.GlobalPosition + Vector3.Up * 0.5f - camera.GlobalPosition;
            if (to.LengthSquared() > 0.0001f)
            {
                float dot = to.Normalized().Dot(-camera.GlobalBasis.Z);
                angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));
            }
        }
        return mode switch
        {
            1 => dist, // Target Closest
            2 => dist * (0.25f + 2.5f * Mathf.Clamp(angle / 0.6f, 0f, 2f)), // ThreeDS / clearest line
            _ => angle * 20f + dist * 0.2f, // Focus Target
        };
    }

    /// <summary>Lock On key (F / remappable LockOn3D action): select or cycle by Lock On Priority.</summary>
    public void CycleLockOnTarget()
    {
        var candidates = CollectLockOnCandidates();
        if (candidates.Count == 0)
        {
            ClearLockOnTarget();
            return;
        }
        Camera3D? camera = GetViewport().GetCamera3D();
        candidates.Sort((a, b) => LockOnScore(a, camera).CompareTo(LockOnScore(b, camera)));
        int currentIndex = _lockOnTarget != null ? candidates.IndexOf(_lockOnTarget) : -1;
        if (currentIndex < 0)
            _lockOnTarget = candidates[0];
        else if (candidates.Count == 1)
            _lockOnTarget = null;
        else
            _lockOnTarget = candidates[(currentIndex + 1) % candidates.Count];
        UpdateLockOnMarker();
    }

    public void ClearLockOnTarget()
    {
        _lockOnTarget = null;
        if (_lockOnMarker != null && GodotObject.IsInstanceValid(_lockOnMarker))
            _lockOnMarker.Visible = false;
    }

    private void EnsureLockOnMarker()
    {
        if (_lockOnMarker != null && GodotObject.IsInstanceValid(_lockOnMarker)) return;
        var scene = Player?.MainScene;
        if (scene == null) return;
        _lockOnMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 0.35f, 0.22f, 0.88f),
            NoDepthTest = true,
            DisableReceiveShadows = true,
        };
        _lockOnMarker = new MeshInstance3D
        {
            Name = "IngameLockOnReticle",
            Mesh = new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.32f, Rings = 24, RingSegments = 8 },
            MaterialOverride = _lockOnMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        scene.AddChild(_lockOnMarker);
    }

    private void UpdateLockOnMarker()
    {
        if (_lockOnTarget == null || !GodotObject.IsInstanceValid(_lockOnTarget) || _lockOnTarget.IsDead ||
            Player == null || _lockOnTarget.GlobalPosition.DistanceTo(Player.GlobalPosition) > LockOnRange * 1.5f)
        {
            ClearLockOnTarget();
            return;
        }
        EnsureLockOnMarker();
        if (_lockOnMarker == null) return;
        _lockOnMarker.Visible = true;
        _lockOnMarker.GlobalPosition = _lockOnTarget.GlobalPosition + Vector3.Up * 0.6f;
        if (GetViewport().GetCamera3D() is { } camera)
        {
            Vector3 up = Mathf.Abs(camera.GlobalBasis.Z.Normalized().Dot(Vector3.Up)) > 0.98f
                ? Vector3.Forward : Vector3.Up;
            _lockOnMarker.LookAt(camera.GlobalPosition, up);
            float pulse = 1f + 0.12f * Mathf.Sin(Time.GetTicksMsec() * 0.008f);
            _lockOnMarker.Scale = Vector3.One * pulse;
        }
    }

    internal void SyncAmbientBus()
    {
        ResolveAmbientAudio()?.SyncBus();
    }

    private void TickIngameExtras(float delta)
    {
        if (!_extrasInitialized)
        {
            _extrasInitialized = true;
            EnsureLockOnAction();
            ApplyIngameFrameSkip();
            EnsureAmbientAudioLayer();
        }
        if (_appliedFrameSkipMode != GameSettings.FrameSkipMode)
            ApplyIngameFrameSkip();
        if (!GameSettings.ShowItemText && _pickupOverlay?.ActiveCount > 0)
            _pickupOverlay.ClearAll();
        if (_pickupOverlay != null && GodotObject.IsInstanceValid(_pickupOverlay))
        {
            _pickupOverlay.Size = GetViewportRect().Size;
            _pickupOverlay.Advance(delta);
        }
        UpdatePlacementPreview();
        UpdateGamepadInstructions();
        if (!BlocksWorldInput && Player != null)
        {
            bool joyLock = Input.IsJoyButtonPressed(0, JoyButton.Y);
            if (joyLock && !_prevJoyLockPressed) CycleLockOnTarget();
            _prevJoyLockPressed = joyLock;
        }
        else
        {
            _prevJoyLockPressed = false;
        }
        UpdateLockOnMarker();
    }

    private void ReleaseIngameExtras()
    {
        _lockOnTarget = null;
        if (_lockOnMarker != null && GodotObject.IsInstanceValid(_lockOnMarker))
            _lockOnMarker.QueueFree();
        if (_placementGhost != null && GodotObject.IsInstanceValid(_placementGhost))
            _placementGhost.QueueFree();
        // SoundManager frees its ambient child on scene teardown.
        _ambientAudio = null;
    }
}

/// <summary>Vanilla PopupText-style world pickup text layer (stacks matching items, floats up, fades).</summary>
public partial class IngamePickupTextOverlay : Control
{
    private sealed class Popup
    {
        public string ItemId = string.Empty;
        public string PrefixName = string.Empty;
        public int PrefixId;
        public int Stack;
        public float Life = 60f;
        public float Age;
        public float Scale;
        public Vector2 Position;
        public Vector2 Velocity;
        public float UiScale = 1f;
    }

    private readonly List<Popup> _popups = [];
    private float _time;

    public int ActiveCount
    {
        get
        {
            int count = 0;
            foreach (var p in _popups) if (p.Life > 0f) count++;
            return count;
        }
    }

    public string Summary
    {
        get
        {
            var parts = new List<string>();
            foreach (var p in _popups)
            {
                if (p.Life <= 0f) continue;
                string name = string.IsNullOrEmpty(p.PrefixName) ? p.ItemId : $"{p.PrefixName} {p.ItemId}";
                parts.Add(p.Stack > 1 ? $"{name} ({p.Stack})" : name);
            }
            return string.Join(" | ", parts);
        }
    }

    public void ClearAll()
    {
        if (_popups.Count == 0 && !Visible) return;
        _popups.Clear();
        Visible = false;
        QueueRedraw();
    }

    public void AddPickup(string itemId, int amount, int prefixId, Vector2 anchor, float uiScale)
    {
        string name = ItemDisplayName(itemId, prefixId);
        foreach (var existing in _popups)
        {
            if (existing.Life <= 0f || existing.ItemId != itemId || existing.PrefixId != prefixId) continue;
            existing.Stack += amount;
            existing.Life = Mathf.Max(existing.Life, 60f);
            existing.Age = 0f;
            existing.Scale = 0f;
            existing.Position = anchor - new Vector2(0f, 18f * uiScale);
            existing.Velocity = new Vector2(existing.Velocity.X, -7f * uiScale);
            Visible = true;
            QueueRedraw();
            return;
        }
        if (_popups.Count >= 20)
        {
            int oldest = 0;
            for (int i = 1; i < _popups.Count; i++)
                if (_popups[i].Life < _popups[oldest].Life) oldest = i;
            _popups.RemoveAt(oldest);
        }
        int slot = _popups.Count;
        _popups.Add(new Popup
        {
            ItemId = itemId,
            PrefixName = name,
            PrefixId = prefixId,
            Stack = amount,
            Life = 60f,
            Age = 0f,
            Scale = 0f,
            Position = anchor - new Vector2(0f, 18f * uiScale) + new Vector2((slot % 3 - 1) * 4f * uiScale, -slot * 2f),
            Velocity = new Vector2((slot % 2 == 0 ? 1f : -1f) * 1.1f * uiScale, -7f * uiScale),
            UiScale = uiScale,
        });
        Visible = true;
        QueueRedraw();
    }

    private static string ItemDisplayName(string itemId, int prefixId)
    {
        string formatted = ItemPrefix.FormatItemName(itemId, prefixId);
        if (!string.IsNullOrEmpty(formatted) && formatted != itemId) return formatted;
        string key = $"Items.ItemName.{itemId}";
        string translated = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(translated) || translated == key ? itemId : translated;
    }

    public void Advance(float delta)
    {
        if (_popups.Count == 0)
        {
            if (Visible)
            {
                Visible = false;
                QueueRedraw();
            }
            return;
        }
        float ticks = delta * 60f;
        _time += delta;
        bool anyAlive = false;
        foreach (var p in _popups)
        {
            if (p.Life <= 0f) continue;
            p.Life -= ticks;
            p.Age += ticks;
            p.Scale = Mathf.Min(1f, p.Scale + delta * 9f);
            p.Position += p.Velocity * ticks;
            if (p.Life > 0f) anyAlive = true;
        }
        Visible = anyAlive;
        if (anyAlive) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_popups.Count == 0) return;
        Font font = TerrariaUiKit.GetFont();
        foreach (var p in _popups)
        {
            if (p.Life <= 0f) continue;
            string text = p.PrefixName + (p.Stack > 1 ? $" ({p.Stack})" : "");
            int fontSize = Mathf.Max(12, Mathf.RoundToInt(18f * p.UiScale));
            Color color = ItemRarity.GetNameColor(ItemRarity.GetTooltipRarity(p.ItemId), _time);
            color.A = Mathf.Clamp(p.Life / 12f, 0f, 1f);
            Vector2 size = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize) * p.Scale;
            Vector2 topLeft = (p.Position - size * 0.5f).Round();
            float ascent = font.GetAscent(fontSize);
            Color shadow = new(0f, 0f, 0f, color.A);
            DrawSetTransform(topLeft, 0f, Vector2.One * p.Scale);
            foreach (Vector2 off in new[] { new Vector2(-1.5f, 0f), new Vector2(1.5f, 0f), new Vector2(0f, -1.5f), new Vector2(0f, 1.5f) })
                DrawString(font, new Vector2(off.X, ascent + off.Y), text, HorizontalAlignment.Left, -1, fontSize, shadow);
            DrawString(font, new Vector2(0f, ascent), text, HorizontalAlignment.Left, -1, fontSize, color);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
