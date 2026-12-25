using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// COM-21 Deerclops parity side equipment handled by the player's special equipment node:
/// - Vanity pets: Chester (Eye Bone / Projectile_960 20-frame sheet, open/close interaction)
///   and the Deerclops pet (Projectile_958 17-frame sheet, vanilla hover frames 13..16).
/// - Eyebrella (armor head 5101): 3-layer rain cloud (Projectile_238) plus local rain streaks
///   falling around the player while the tile above the head is open air.
/// - Radio Thing (Item 5113 / Tile 733 monolith): placed monolith visual discovery, right-click
///   active/inactive toggle, screen-metrics proximity check and the sepia DST screen shader.
/// </summary>
public partial class SpecialEquipmentController
{
    // ── Pets (Chester / Deerclops) ────────────────────────────────────
    private Hd2dSprite? _chesterPetSprite;
    private Hd2dSprite? _deerclopsPetSprite;
    private float _chesterAnimClock;
    private float _deerclopsPetAnimClock;
    private float _deerclopsPetRotation;
    private bool _chesterClosing;
    private float _chesterCloseTimer;
    private bool _chesterWasVisible;
    private bool _deerclopsPetWasVisible;
    private float _companionClock;

    public bool ChesterPetVisible => _chesterPetSprite != null && _chesterPetSprite.Visible;
    public string ChesterPetSpriteName => _chesterPetSprite?.SpriteName ?? string.Empty;
    public int ChesterPetFrameCount => _chesterPetSprite?.TotalFrames ?? 0;
    public int ChesterCurrentFrame { get; private set; }
    public bool IsChesterOpen { get; private set; }
    public int ChesterOpenCount { get; private set; }
    public int ChesterCloseCount { get; private set; }
    public bool DeerclopsPetVisible => _deerclopsPetSprite != null && _deerclopsPetSprite.Visible;
    public string DeerclopsPetSpriteName => _deerclopsPetSprite?.SpriteName ?? string.Empty;
    public int DeerclopsPetFrameCount => _deerclopsPetSprite?.TotalFrames ?? 17;
    public int DeerclopsPetFrame { get; private set; }
    public float DeerclopsPetRotation => _deerclopsPetRotation;

    // ── Eyebrella (Item 5101) ────────────────────────────────────────
    private Node3D? _eyebrellaCloud;
    private readonly List<Hd2dSprite> _eyebrellaCloudLayers = [];
    private Node3D? _eyebrellaRain;
    private readonly List<(MeshInstance3D Drop, bool Active, Vector3 Position, float Speed)> _eyebrellaDrops = [];
    private float _eyebrellaClock;
    private float _eyebrellaRainSpawnCarry;
    private float _eyebrellaSkyCheckTimer;
    private bool _eyebrellaSkyClear = true;
    public const string EyebrellaCloudSpriteAsset = "Projectile_238";
    public string EyebrellaCloudSpriteName => EyebrellaCloudSpriteAsset;
    public bool EyebrellaCloudVisible => _eyebrellaCloud != null && _eyebrellaCloud.Visible;
    public bool EyebrellaRainActive => _eyebrellaRain != null && _eyebrellaRain.Visible && EyebrellaRainDropCount > 0;
    public bool EyebrellaSkyClear => _eyebrellaSkyClear;
    public int EyebrellaRainDropCount { get; private set; }
    public int EyebrellaRainParticlesSpawned { get; private set; }
    public int EyebrellaCloudLayerCount => _eyebrellaCloudLayers.Count;
    public bool IsEyebrellaEquipped()
    {
        if (Player == null) return false;
        var eq = Player.Equipment;
        if (eq.HeadArmor != null && !eq.HeadArmor.IsEmpty && eq.HeadArmor.ItemId == "Eyebrella") return true;
        if (eq.VanityArmor != null && eq.VanityArmor.Length > 0)
        {
            var vanity = eq.VanityArmor[0];
            if (vanity != null && !vanity.IsEmpty && vanity.ItemId == "Eyebrella") return true;
        }
        return false;
    }

    // ── Radio Thing monolith (Item 5113 / Tile 733) ──────────────────
    private ShaderMaterial? _radioFilterMaterial;
    private ColorRect? _radioFilterRect;
    private readonly Dictionary<Vector3I, RadioThingMonolithView> _radioMonolithViews = [];
    private Vector3 _lastRadioScanPosition = new(float.NaN, 0, 0);
    private int _lastRadioItemCount = -1;
    private bool _initialRadioScanPending = true;
    private float _radioScanCooldown;
    private float _radioPeriodicScanTimer = 4f;

    public const int RadioThingScanRadiusBlocks = 16;
    public const int RadioThingScanVerticalRadiusBlocks = 8;
    public const int RadioThingActivationRadiusBlocks = 32;
    public bool RadioThingMonolithNearby { get; private set; }
    public bool RadioThingShaderActive => _radioOverlay?.Visible == true;
    public int RadioThingMonolithCount
    {
        get
        {
            int count = 0;
            foreach (var view in _radioMonolithViews.Values)
                if (view != null && GodotObject.IsInstanceValid(view) && !view.IsQueuedForDeletion()) count++;
            return count;
        }
    }
    public int RadioThingActiveMonolithCount { get; private set; }
    public string RadioThingMonolithTextureName => RadioThingMonolithView.SheetName;
    public string RadioThingShaderResourceName => "RadioThingSepiaShader";
    public float RadioThingShaderProgress { get; private set; }
    public float RadioThingShaderIntensity { get; private set; } = 1.4f;
    public Color RadioThingShaderTint { get; private set; } = new(0f, 0f, 0f);
    public int RadioThingScanCount { get; private set; }

    private void SetupDeerclopsParity()
    {
        // Chester (Eye Bone, Projectile 960): 46x48 frames, 20-frame vertical sheet.
        _chesterPetSprite = new Hd2dSprite
        {
            Name = "ChesterPet",
            SpriteName = "Projectile_960",
            TotalFrames = 20,
            SheetColumns = 1,
            SheetRows = 20,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -48f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_chesterPetSprite);

        // Deerclops pet (DeerclopsPetItem 5090, Projectile 958): 62x72 frames, 17-frame sheet.
        _deerclopsPetSprite = new Hd2dSprite
        {
            Name = "DeerclopsPet",
            SpriteName = "Projectile_958",
            TotalFrames = 17,
            SheetColumns = 1,
            SheetRows = 17,
            IdleFrame = 13,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 15f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -72f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_deerclopsPetSprite);

        // Eyebrella cloud: vanilla draws Projectile_238 three times (main + two rotating ghosts).
        _eyebrellaCloud = new Node3D { Name = "EyebrellaCloud", Visible = false };
        AddChild(_eyebrellaCloud);
        for (int i = 0; i < 3; i++)
        {
            var cloud = new Hd2dSprite
            {
                Name = $"EyebrellaCloudLayer_{i}",
                SpriteName = EyebrellaCloudSpriteAsset,
                TotalFrames = 6,
                SheetColumns = 1,
                SheetRows = 6,
                IdleFrame = 0,
                WalkStartFrame = 1,
                WalkFrameCount = 3,
                AnimationFps = 10f,
                PixelWorldSize = 0.03125f,
                BottomOffsetY = -60f * 0.03125f * 0.5f,
                AlwaysAnimate = false,
                Visible = true,
            };
            _eyebrellaCloud.AddChild(cloud);
            _eyebrellaCloudLayers.Add(cloud);
            if (cloud.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")?.MaterialOverride is StandardMaterial3D mat)
            {
                mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                mat.AlphaScissorThreshold = 0.01f;
                mat.AlbedoColor = i == 2 ? new Color(1f, 1f, 1f, 0.72f) : new Color(1f, 1f, 1f, 0.46f);
                mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                mat.EmissionEnabled = true;
                mat.Emission = Colors.White;
                mat.EmissionEnergyMultiplier = 0.25f;
                mat.NormalEnabled = false;
            }
        }

        // Eyebrella local rain streaks (vanilla Rain.NewRainForced ~ 9 px/tick downward).
        _eyebrellaRain = new Node3D { Name = "EyebrellaRain", Visible = false };
        AddChild(_eyebrellaRain);
        var dropMesh = new BoxMesh { Size = new Vector3(0.035f, 0.42f, 0.035f) };
        var dropMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.68f, 0.84f, 1f, 0.58f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        for (int i = 0; i < 18; i++)
        {
            var drop = new MeshInstance3D
            {
                Name = $"EyebrellaDrop_{i}",
                Mesh = dropMesh,
                MaterialOverride = dropMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _eyebrellaRain.AddChild(drop);
            _eyebrellaDrops.Add((drop, false, Vector3.Zero, 0f));
        }

        // Optional deterministic initial seed for fallback noise texture.
        if (_radioFilterMaterial != null && LocalAssets.Image("DSTNoise") is { } noise)
            _radioFilterMaterial.SetShaderParameter("noise_tex", noise);
    }

    private void UpdateDeerclopsParity(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        _companionClock += dt;
        UpdatePets(dt);
        UpdateEyebrella(dt);
        UpdateRadioThingMonoliths(dt);
        UpdateRadioThingShader(dt);
    }

    // ── Pets ─────────────────────────────────────────────────────────
    private void UpdatePets(float dt)
    {
        bool hasChester = HasItemOrEquip(Player.Equipment.Pet, "ChesterPetItem") ||
            Player.Inventory.HasItem("ChesterPetItem", 1);
        bool hasDeerPet = HasItemOrEquip(Player.Equipment.Pet, "DeerclopsPetItem") ||
            Player.Inventory.HasItem("DeerclopsPetItem", 1);

        if (_chesterPetSprite != null)
        {
            bool justShown = hasChester && !_chesterWasVisible;
            _chesterWasVisible = hasChester;
            _chesterPetSprite.Visible = hasChester;
            if (hasChester)
            {
                Vector3 target = Player.GlobalPosition + new Vector3(
                    Mathf.Cos(_companionClock * 0.85f + 2.4f) * 1.55f,
                    0.92f + Mathf.Sin(_companionClock * 2.2f) * 0.08f,
                    Mathf.Sin(_companionClock * 0.85f + 2.4f) * 1.55f);
                if (justShown || _chesterPetSprite.GlobalPosition.DistanceSquaredTo(target) > 400f)
                    _chesterPetSprite.GlobalPosition = target;
                else
                    _chesterPetSprite.GlobalPosition = _chesterPetSprite.GlobalPosition.Lerp(target, dt * 4.5f);
                // Vanilla idle hover cycles frames 5..11; tracking opens 13 -> 14..18 loop -> 19 close.
                _chesterAnimClock += dt;
                if (IsChesterOpen)
                {
                    int openStep = (int)(_chesterAnimClock / (6f / 60f));
                    int frame = openStep == 0 ? 13 : 14 + (openStep - 1) % 5;
                    ChesterCurrentFrame = frame;
                }
                else if (_chesterClosing)
                {
                    ChesterCurrentFrame = 19;
                    _chesterCloseTimer -= dt;
                    if (_chesterCloseTimer <= 0f)
                    {
                        _chesterClosing = false;
                        IsChesterOpen = false;
                    }
                }
                else
                {
                    ChesterCurrentFrame = 5 + ((int)(_chesterAnimClock * 10f)) % 7;
                }
                _chesterPetSprite.ShowFrame(ChesterCurrentFrame);
            }
            else
            {
                IsChesterOpen = false;
                _chesterClosing = false;
                ChesterCurrentFrame = 0;
            }
        }

        if (_deerclopsPetSprite != null)
        {
            bool justShown = hasDeerPet && !_deerclopsPetWasVisible;
            _deerclopsPetWasVisible = hasDeerPet;
            _deerclopsPetSprite.Visible = hasDeerPet;
            if (hasDeerPet)
            {
                Vector3 previous = _deerclopsPetSprite.GlobalPosition;
                Vector3 target = Player.GlobalPosition + new Vector3(
                    Mathf.Cos(_companionClock * 1.05f + 0.3f) * 1.45f,
                    1.45f + Mathf.Sin(_companionClock * 2.4f) * 0.16f,
                    Mathf.Sin(_companionClock * 1.05f + 0.3f) * 1.45f);
                if (justShown || previous.DistanceSquaredTo(target) > 400f)
                    _deerclopsPetSprite.GlobalPosition = target;
                else
                    _deerclopsPetSprite.GlobalPosition = previous.Lerp(target, dt * 4.5f);
                Vector3 delta = _deerclopsPetSprite.GlobalPosition - previous;
                float targetRotation = Mathf.Clamp(delta.X * 2.2f, -0.4f, 0.4f);
                _deerclopsPetRotation = Mathf.Lerp(_deerclopsPetRotation, targetRotation, dt * 6f);
                _deerclopsPetSprite.Rotation = new Vector3(0f, 0f, _deerclopsPetRotation);
                // Vanilla Projectile 958 uses frames 13..16 while hovering.
                _deerclopsPetAnimClock += dt * 15f;
                int frame = 13 + ((int)_deerclopsPetAnimClock) % 4;
                DeerclopsPetFrame = frame;
                _deerclopsPetSprite.ShowFrame(frame);
            }
            else
            {
                DeerclopsPetFrame = 0;
                _deerclopsPetRotation = 0f;
                _deerclopsPetSprite.Rotation = Vector3.Zero;
            }
        }
    }

    public bool ToggleChesterOpen()
    {
        if (!ChesterPetVisible) return false;
        if (IsChesterOpen)
        {
            IsChesterOpen = false;
            _chesterClosing = true;
            _chesterCloseTimer = 0.16f;
            _chesterAnimClock = 0f;
            ChesterCloseCount++;
            SoundManager.Play(GD.Randf() < 0.5f ? "chester_close_0" : "chester_close_1", -3f, 0.04f);
            return false;
        }
        IsChesterOpen = true;
        _chesterClosing = false;
        _chesterAnimClock = 0f;
        ChesterOpenCount++;
        SoundManager.Play(GD.Randf() < 0.5f ? "chester_open_0" : "chester_open_1", -3f, 0.04f);
        return true;
    }

    public bool IsPlayerNearChester(float maxDistance = 5f)
    {
        if (!ChesterPetVisible || _chesterPetSprite == null || Player == null) return false;
        return _chesterPetSprite.GlobalPosition.DistanceTo(Player.GlobalPosition) <= maxDistance;
    }

    // ── Eyebrella ────────────────────────────────────────────────────
    private void UpdateEyebrella(float dt)
    {
        bool equipped = IsEyebrellaEquipped();
        if (_eyebrellaCloud != null)
            _eyebrellaCloud.Visible = equipped;
        if (!equipped)
        {
            if (_eyebrellaRain != null) _eyebrellaRain.Visible = false;
            foreach (var i in System.Linq.Enumerable.Range(0, _eyebrellaDrops.Count))
            {
                if (!_eyebrellaDrops[i].Active) continue;
                var inactive = _eyebrellaDrops[i];
                inactive.Drop.Visible = false;
                _eyebrellaDrops[i] = inactive;
            }
            EyebrellaRainDropCount = 0;
            return;
        }

        _eyebrellaClock += dt;
        Vector3 cloudCenter = Player.GlobalPosition + Vector3.Up * 2.75f;
        if (_eyebrellaCloud != null)
            _eyebrellaCloud.GlobalPosition = cloudCenter;
        int cloudFrame = ((int)(_eyebrellaClock * 10f)) % 3;
        foreach (var layer in _eyebrellaCloudLayers)
            layer.ShowFrame(cloudFrame);
        if (_eyebrellaCloudLayers.Count == 3)
        {
            float orbit = _eyebrellaClock * Mathf.Tau;
            Vector3 center = _eyebrellaCloud != null ? _eyebrellaCloud.GlobalPosition : cloudCenter;
            // Vanilla draws two ghost clouds orbiting 3 px around the main cloud.
            _eyebrellaCloudLayers[0].GlobalPosition = center + new Vector3(Mathf.Cos(orbit), 0f, Mathf.Sin(orbit)) * (3f * 0.03125f);
            _eyebrellaCloudLayers[1].GlobalPosition = center - new Vector3(Mathf.Cos(orbit), 0f, Mathf.Sin(orbit)) * (3f * 0.03125f);
            _eyebrellaCloudLayers[2].GlobalPosition = center;
        }

        _eyebrellaSkyCheckTimer -= dt;
        if (_eyebrellaSkyCheckTimer <= 0f)
        {
            _eyebrellaSkyCheckTimer = 15f / 60f;
            _eyebrellaSkyClear = CheckEyebrellaSkyClear();
        }
        if (_eyebrellaRain != null)
        {
            if (!_eyebrellaSkyClear)
            {
                _eyebrellaRain.Visible = false;
                foreach (var i in System.Linq.Enumerable.Range(0, _eyebrellaDrops.Count))
                {
                    if (!_eyebrellaDrops[i].Active) continue;
                    var inactive = _eyebrellaDrops[i];
                    inactive.Drop.Visible = false;
                    _eyebrellaDrops[i] = inactive;
                }
                EyebrellaRainDropCount = 0;
                return;
            }

            // Vanilla DoEyebrellaRainEffect forces rain in 1/4 of update ticks (~15/s)
            // at a random horizontal offset within player width +- 18 px.
            _eyebrellaRainSpawnCarry += dt * 60f * 0.25f;
            while (_eyebrellaRainSpawnCarry >= 1f && _eyebrellaSkyClear)
            {
                _eyebrellaRainSpawnCarry -= 1f;
                SpawnEyebrellaDrop();
            }
            float wind = 0.65f; // vanilla windSpeedCurrent * 3f small horizontal drift
            int activeCount = 0;
            for (int i = 0; i < _eyebrellaDrops.Count; i++)
            {
                var entry = _eyebrellaDrops[i];
                if (!entry.Active) continue;
                entry.Position += new Vector3(wind, -entry.Speed, 0.18f) * dt;
                entry.Drop.GlobalPosition = entry.Position;
                if (entry.Position.Y <= cloudCenter.Y - 2.6f)
                {
                    entry.Active = false;
                    entry.Drop.Visible = false;
                }
                else
                {
                    activeCount++;
                }
                _eyebrellaDrops[i] = entry;
            }
            EyebrellaRainDropCount = activeCount;
            _eyebrellaRain.Visible = activeCount > 0;
        }
    }

    private bool CheckEyebrellaSkyClear()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 localTop = main.Terrain.ToLocal(Player.GlobalPosition + Vector3.Up * 3.0f);
        var cell = (Vector3I)localTop.Floor();
        for (int dy = 0; dy <= 3; dy++)
        {
            int model = (int)tool.GetVoxel(cell + Vector3I.Up * dy);
            if (model != 0 && Blocks.IsSolidModel(model)) return false;
        }
        return true;
    }

    private void SpawnEyebrellaDrop()
    {
        int slot = -1;
        for (int i = 0; i < _eyebrellaDrops.Count; i++)
        {
            if (!_eyebrellaDrops[i].Active) { slot = i; break; }
        }
        if (slot < 0) return;
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float radius = (float)GD.RandRange(0.15, 1.15);
        Vector3 spawn = Player.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * radius,
            2.55f + (float)GD.RandRange(0f, 0.35f),
            Mathf.Sin(angle) * radius);
        var entry = _eyebrellaDrops[slot];
        entry.Active = true;
        entry.Position = spawn;
        entry.Speed = (9f + (float)GD.RandRange(-1.5f, 1.5f)) * 0.03125f * 60f;
        entry.Drop.Visible = true;
        entry.Drop.GlobalPosition = spawn;
        _eyebrellaDrops[slot] = entry;
        EyebrellaRainParticlesSpawned++;
    }

    // ── Radio Thing monolith (TileID 733) ────────────────────────────
    public void RefreshRadioThingMonolithsNow()
    {
        _initialRadioScanPending = true;
        _radioScanCooldown = 0f;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        ScanRadioThingMonoliths();
    }

    private void UpdateRadioThingMonoliths(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        int itemCount = Player.CountInventoryItem("DontStarveShaderItem");
        bool countChanged = itemCount != _lastRadioItemCount;
        if (_lastRadioItemCount < 0) countChanged = false;
        _lastRadioItemCount = itemCount;

        _radioScanCooldown = Mathf.Max(0f, _radioScanCooldown - dt);
        _radioPeriodicScanTimer -= dt;
        bool moved = float.IsNaN(_lastRadioScanPosition.X) ||
            Player.GlobalPosition.DistanceTo(_lastRadioScanPosition) > 16f;
        if (_radioScanCooldown <= 0f &&
            (_initialRadioScanPending || countChanged || moved || _radioPeriodicScanTimer <= 0f))
        {
            ScanRadioThingMonoliths();
            _radioScanCooldown = 0.35f;
            _radioPeriodicScanTimer = 4f;
        }

        float activationRadius = RadioThingActivationRadiusBlocks * Constants.BlockSize;
        RadioThingMonolithNearby = false;
        RadioThingActiveMonolithCount = 0;
        List<Vector3I>? stale = null;
        foreach (var (cell, view) in _radioMonolithViews)
        {
            if (view == null || !GodotObject.IsInstanceValid(view) || view.IsQueuedForDeletion())
            {
                (stale ??= []).Add(cell);
                continue;
            }
            bool near = view.GlobalPosition.DistanceTo(Player.GlobalPosition) <= activationRadius;
            if (near)
            {
                RadioThingMonolithNearby = true;
                if (view.IsOn) RadioThingActiveMonolithCount++;
            }
        }
        if (stale != null)
            foreach (var cell in stale) _radioMonolithViews.Remove(cell);
    }

    private void ScanRadioThingMonoliths()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        _initialRadioScanPending = false;
        _lastRadioScanPosition = Player.GlobalPosition;
        RadioThingScanCount++;
        Vector3I center = (Vector3I)main.Terrain.ToLocal(Player.GlobalPosition).Floor();
        var found = new HashSet<Vector3I>();
        for (int dx = -RadioThingScanRadiusBlocks; dx <= RadioThingScanRadiusBlocks; dx++)
        {
            for (int dz = -RadioThingScanRadiusBlocks; dz <= RadioThingScanRadiusBlocks; dz++)
            {
                for (int dy = -RadioThingScanVerticalRadiusBlocks; dy <= RadioThingScanVerticalRadiusBlocks; dy++)
                {
                    var cell = new Vector3I(center.X + dx, center.Y + dy, center.Z + dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model == 0 || Blocks.Id(model) != "RadioThingMonolith") continue;
                    found.Add(cell);
                    if (!_radioMonolithViews.ContainsKey(cell))
                    {
                        var view = new RadioThingMonolithView
                        {
                            Name = $"RadioThingMonolith_{cell.X}_{cell.Y}_{cell.Z}",
                            VoxelPos = cell,
                        };
                        main.AddChild(view);
                        view.Configure(main.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f)));
                        _radioMonolithViews[cell] = view;
                    }
                }
            }
        }
        // Remove views whose voxel was mined/replaced inside the scanned window.
        List<Vector3I>? toRemove = null;
        foreach (var (cell, view) in _radioMonolithViews)
        {
            int dx = cell.X - center.X, dy = cell.Y - center.Y, dz = cell.Z - center.Z;
            if (Math.Abs(dx) > RadioThingScanRadiusBlocks || Math.Abs(dz) > RadioThingScanRadiusBlocks ||
                Math.Abs(dy) > RadioThingScanVerticalRadiusBlocks)
                continue;
            if (found.Contains(cell)) continue;
            (toRemove ??= []).Add(cell);
        }
        if (toRemove != null)
        {
            foreach (var cell in toRemove)
            {
                if (_radioMonolithViews.TryGetValue(cell, out var view))
                {
                    if (view != null && GodotObject.IsInstanceValid(view)) view.QueueFree();
                    _radioMonolithViews.Remove(cell);
                }
            }
        }
    }

    private RadioThingMonolithView? NearestRadioThingMonolith(float maxDistance)
    {
        RadioThingMonolithView? best = null;
        float bestSq = maxDistance * maxDistance;
        foreach (var view in _radioMonolithViews.Values)
        {
            if (view == null || !GodotObject.IsInstanceValid(view) || view.IsQueuedForDeletion()) continue;
            float d = view.GlobalPosition.DistanceSquaredTo(Player.GlobalPosition);
            if (d < bestSq)
            {
                bestSq = d;
                best = view;
            }
        }
        return best;
    }

    public bool ToggleNearbyRadioThingMonolith()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        var view = NearestRadioThingMonolith(6.0f);
        if (view == null) return false;
        view.Toggle();
        SoundManager.Play("Menu_Tick", -3f, 0.04f);
        return true;
    }

    public void SetAllRadioThingMonolithsOn(bool on)
    {
        foreach (var view in _radioMonolithViews.Values)
            if (view != null && GodotObject.IsInstanceValid(view)) view.SetOn(on);
    }

    private static float Remap(float value, float fromA, float fromB, float toA, float toB) =>
        Mathf.Lerp(toA, toB, Mathf.Clamp((value - fromA) / (fromB - fromA), 0f, 1f));

    private void UpdateRadioThingShader(float dt)
    {
        if (_radioOverlay == null) return;
        var main = Player?.MainScene;
        bool legacyAccessory = Player != null && Player.Equipment.HasAccessory("DontStarveShaderItem");
        bool active = legacyAccessory || (RadioThingMonolithNearby && RadioThingActiveMonolithCount > 0);
        _radioOverlay.Visible = active;
        if (!active || _radioFilterMaterial == null) return;

        float minutes = (float)(main?.DayCycleNode?.Minutes ?? 540.0);
        float timeRadians = (minutes - 270f) / 1440f * Mathf.Tau;
        float dot0 = Mathf.Cos(timeRadians);
        float dot045 = Mathf.Cos(timeRadians - 4.5f / 24f * Mathf.Tau);
        float nightlightPower = Remap(dot0, -0.2f, 0.1f, 0f, 1f);
        float daylightPower = Remap(dot0, 0.1f, -1f, 0f, 1f);
        float dawnPower = Remap(dot045, 0.66f, 1f, 0f, 1f);
        float moonPower = 0f;
        bool isNight = main?.DayCycleNode?.IsNight == true;
        if (isNight)
        {
            float night01 = (float)((minutes < 270f ? minutes + 240f : minutes - 1170f) / 300f);
            float m = Mathf.Clamp(night01 * 2f, 0f, 1f);
            if (m > 1f) m = 2f - m;
            moonPower = Remap(m, 0f, 0.25f, 0f, 1f);
        }
        float cloudAlpha = main?.DayCycleNode?.RainActive == true ? 0.7f : 0f;
        int surface = 0;
        if (main?.Terrain != null)
        {
            Vector3 local = main.Terrain.ToLocal(Player.GlobalPosition);
            surface = BiomeDetector.GetPlayableSurfaceHeight(local.X, local.Z);
            float depth = local.Y - surface;
            nightlightPower *= 1f - Mathf.SmoothStep(0f, 30f, depth);
            daylightPower *= 1f - Mathf.SmoothStep(0f, 30f, depth);
            dawnPower *= 1f - Mathf.SmoothStep(0f, 30f, depth);
            moonPower *= 1f - Mathf.SmoothStep(0f, 30f, depth);
        }
        Vector3 baseColor = new(0.191f, -0.054f, -0.221f);
        Vector3 moonColor = new(-0.19f, 0.01f, 1.22f);
        Vector3 value = baseColor;
        float nightExtra = nightlightPower * 0.13f;
        if (!isNight)
        {
            // daytime uses the base color interpolated toward white-ish daylight below
        }
        else if (main?.WorldEvents?.IsBloodMoon == true)
        {
            value = new Vector3(0.2f, -0.1f, -0.221f);
            nightExtra = 0.2f;
        }
        Vector3 dawnColor = new Vector3(0f, -0.03f, 0.15f);
        Vector3 cloudColor = new Vector3(-0.11f, 0.01f, 0.16f);
        float progress = 0.3f - nightExtra;
        progress = Mathf.Lerp(progress, 0.1f, cloudAlpha);
        float intensity = 1.4f - daylightPower * 0.2f;
        Vector3 tint = baseColor;
        tint = tint.Lerp(value, moonPower);
        tint = tint.Lerp(dawnColor, dawnPower);
        tint = tint.Lerp(cloudColor, cloudAlpha);
        RadioThingShaderProgress = Mathf.Clamp(progress, 0.05f, 0.5f);
        RadioThingShaderIntensity = Mathf.Clamp(intensity, 0.8f, 1.6f);
        RadioThingShaderTint = new Color(Mathf.Clamp(Mathf.Abs(tint.X) * 0.8f + 0.3f, 0f, 1f), Mathf.Clamp(Mathf.Abs(tint.Y) * 0.8f + 0.25f, 0f, 1f), Mathf.Clamp(Mathf.Abs(tint.Z) * 0.8f + 0.2f, 0f, 1f));
        _radioFilterMaterial.SetShaderParameter("progress", RadioThingShaderProgress);
        _radioFilterMaterial.SetShaderParameter("intensity", RadioThingShaderIntensity);
        _radioFilterMaterial.SetShaderParameter("tint_color", new Vector3(tint.X, tint.Y, tint.Z));
        _radioFilterMaterial.SetShaderParameter("cloud_alpha", cloudAlpha);
        _radioFilterMaterial.SetShaderParameter("night_factor", isNight ? 1f : 0f);
    }

    private static ShaderMaterial CreateRadioThingShaderMaterial(Texture2D? noise)
    {
        const string code = """
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform sampler2D noise_tex : filter_linear, repeat_enable;
uniform float progress = 0.3;
uniform float intensity = 1.4;
uniform vec3 tint_color = vec3(0.191, -0.054, -0.221);
uniform float cloud_alpha = 0.0;
uniform float night_factor = 0.0;

void fragment() {
	vec2 uv = SCREEN_UV;
	vec3 col = texture(screen_tex, uv).rgb;
	// Don't Starve-inspired sepia grading derived from Terraria's SepiaScreenShaderData:
	// desaturate -> warm sepia tint, noise/vignette, daytime contrast, opacity by intensity.
	float lum = dot(col, vec3(0.299, 0.587, 0.114));
	vec2 noise_uv = uv * vec2(8.0, 4.5);
	float noise = texture(noise_tex, noise_uv).r;
	float drift = texture(noise_tex, noise_uv * 0.35 + vec2(TIME * 0.005, 0.0)).g;
	vec2 wobble = (vec2(drift, noise) - 0.5) * 0.0035 * progress;
	vec3 src = texture(screen_tex, uv + wobble).rgb;
	float src_lum = dot(src, vec3(0.299, 0.587, 0.114));
	vec3 sepia = vec3(1.11, 0.93, 0.72) * src_lum;
	sepia += vec3(0.10, 0.035, -0.02) * (tint_color + vec3(0.15));
	float grade = clamp(progress * 2.4, 0.0, 0.82);
	vec3 graded = mix(src, sepia, grade);
	// DST screen noise: coarse mottling + subtle vertical paper grain.
	float grain = (noise - 0.5) * (0.08 + 0.06 * progress);
	graded += vec3(grain, grain * 0.85, grain * 0.6);
	float contrast = mix(1.0, intensity, 0.55 + 0.25 * progress);
	graded = (graded - vec3(0.5)) * contrast + vec3(0.5);
	graded *= mix(1.0, 0.93, progress);
	// Cloudy/rainy weather warms the tint slightly.
	graded = mix(graded, graded * vec3(1.06, 0.97, 0.88), cloud_alpha * 0.5);
	vec2 centered = uv - vec2(0.5);
	float vignette = 1.0 - dot(centered, centered) * (0.45 + 0.2 * progress);
	graded *= vignette;
	COLOR = vec4(clamp(graded, 0.0, 1.0), clamp(0.55 + progress, 0.0, 1.0));
}
""";
        var shader = new Shader
        {
            ResourceName = "RadioThingSepiaShader",
            Code = code,
        };
        var material = new ShaderMaterial
        {
            ResourceName = "RadioThingSepiaMaterial",
            Shader = shader,
        };
        if (noise != null)
            material.SetShaderParameter("noise_tex", noise);
        return material;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) return;
        if (IsPlayerNearChester(5.0f) && ToggleChesterOpen())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (IsPlayerNearChester(5.0f) && IsChesterOpen)
        {
            ToggleChesterOpen();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (TryHandleSentryBackpackRightClick())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (ToggleNearbyRadioThingMonolith())
            GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        foreach (var view in _radioMonolithViews.Values)
            if (view != null && GodotObject.IsInstanceValid(view) && !view.IsQueuedForDeletion())
                view.QueueFree();
        _radioMonolithViews.Clear();
        base._ExitTree();
    }
}
