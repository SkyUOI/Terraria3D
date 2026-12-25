using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla AWorldListItem/UIWorldListItem world-select icon:
/// - regular icons cycle every 45 update ticks (0.75s) via UICyclingImage;
/// - Zenith worlds display the 7x16 IconEverythingAnimated glitch animation
///   using vanilla AWorldListItem.UpdateGlitchAnimation timing;
/// - optional IconCompletion (Moon Lord) and IconMixedSeed overlays.
/// </summary>
public partial class WorldListIconView : Control
{
    private const float UpdateHz = 60f;
    private const int FramesPerCycle = 45;
    private const int AnimatedColumns = 7;
    private const int AnimatedRows = 16;
    private const int AnimatedFrameWidth = 62;
    private const int AnimatedFrameHeight = 60;
    private const float IconOffset = 1f;
    private const float RegularIconWidth = 60f;
    private const float RegularIconHeight = 58f;

    private readonly List<Texture2D> _frames = [];
    private readonly List<string> _frameResources = [];
    private readonly RandomNumberGenerator _rng = new();
    private TextureRect _icon = null!;
    private TextureRect? _mixed;
    private TextureRect? _completion;
    private AtlasTexture? _glitchAtlas;
    private bool _built;
    private bool _animated;
    private int _frameIndex;
    private float _cycleCounter;
    private int _glitchFrame;
    private int _glitchFrameCounter;
    private int _glitchVariation;

    public WorldListIconView()
    {
        Name = "WorldIcon";
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(AnimatedFrameWidth, AnimatedFrameHeight);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public override void _Ready()
    {
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        if (_built) return;
        _built = true;
        _rng.Randomize();

        _icon = new TextureRect
        {
            Name = "Icon",
            Position = Vector2.Zero,
            Size = new Vector2(AnimatedFrameWidth, AnimatedFrameHeight),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        AddChild(_icon);

        if (LocalAssets.Image("UI/IconCompletion") is { } completionTex)
        {
            // Vanilla: HAlign 0.5, VAlign 0.5, Left -3, Top -10 over the 60x58 tree icon.
            _completion = new TextureRect
            {
                Name = "Completion",
                Texture = completionTex,
                Position = new Vector2(IconOffset - 5f, IconOffset - 16f),
                Size = new Vector2(64, 70),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
                TextureFilter = TextureFilterEnum.Nearest,
            };
            AddChild(_completion);
        }

        if (LocalAssets.Image("UI/IconMixedSeed") is { } mixedTex)
        {
            // Vanilla: HAlign 0, VAlign 1 => bottom-left corner of the tree icon.
            _mixed = new TextureRect
            {
                Name = "MixedSeed",
                Texture = mixedTex,
                Position = new Vector2(IconOffset, IconOffset + RegularIconHeight - 18f),
                Size = new Vector2(22, 18),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
                TextureFilter = TextureFilterEnum.Nearest,
            };
            AddChild(_mixed);
        }
    }

    public void Configure(IReadOnlyList<string> iconResources, bool animated, bool showMixedSeed, bool showCompletion)
    {
        EnsureBuilt();
        _frames.Clear();
        _frameResources.Clear();
        _animated = animated;
        _frameIndex = 0;
        _cycleCounter = 0f;
        _glitchFrame = 0;
        _glitchFrameCounter = 0;
        _glitchVariation = 0;
        _glitchAtlas = null;

        if (animated)
        {
            foreach (string resource in iconResources)
                _frameResources.Add(resource);
            var sheet = LocalAssets.Image("UI/IconEverythingAnimated");
            if (sheet != null)
            {
                _glitchAtlas = new AtlasTexture
                {
                    Atlas = sheet,
                    Region = new Rect2(0, 0, AnimatedFrameWidth, AnimatedFrameHeight),
                };
                _icon.Texture = _glitchAtlas;
            }
            else
            {
                _animated = false;
                _icon.Texture = null;
            }
        }
        else
        {
            foreach (string resource in iconResources)
            {
                var texture = LocalAssets.Image(resource);
                if (texture == null) continue;
                _frames.Add(texture);
                _frameResources.Add(resource);
            }
            _icon.Texture = _frames.Count > 0 ? _frames[0] : null;
        }

        if (_mixed != null)
            _mixed.Visible = showMixedSeed && _frames.Count >= 2;
        if (_completion != null)
            _completion.Visible = showCompletion;

        SetProcess(_animated || _frames.Count > 1);
    }

    public override void _Process(double delta)
    {
        Tick((float)delta);
    }

    private void Tick(float delta)
    {
        if (!_built || delta <= 0f) return;
        if (_animated)
        {
            float updates = delta * UpdateHz;
            int count = Mathf.FloorToInt(updates);
            float remainder = updates - count;
            _glitchCounterRemainder += remainder;
            if (_glitchCounterRemainder >= 1f)
            {
                _glitchCounterRemainder -= 1f;
                count++;
            }
            for (int i = 0; i < count; i++) StepGlitchFrame();
            return;
        }
        if (_frames.Count <= 1) return;
        _cycleCounter += delta * UpdateHz;
        while (_cycleCounter >= FramesPerCycle)
        {
            _cycleCounter -= FramesPerCycle;
            _frameIndex = (_frameIndex + 1) % _frames.Count;
            _icon.Texture = _frames[_frameIndex];
        }
    }

    private float _glitchCounterRemainder;

    private void StepGlitchFrame()
    {
        int minValue = _glitchFrame == 0 ? 15 : 3;
        int maxValue = _glitchFrame == 0 ? 120 : 3;
        int threshold = (int)_rng.RandiRange(minValue, maxValue);
        if (++_glitchFrameCounter < threshold) return;
        _glitchFrameCounter = 0;
        _glitchFrame = (_glitchFrame + 1) % AnimatedRows;
        if ((_glitchFrame == 4 || _glitchFrame == 8 || _glitchFrame == 12) && _rng.RandiRange(0, 2) == 0)
            _glitchVariation = (int)_rng.RandiRange(0, AnimatedColumns - 1);
        ApplyGlitchFrame();
    }

    private void ApplyGlitchFrame()
    {
        if (_glitchAtlas == null) return;
        _glitchAtlas.Region = new Rect2(
            _glitchVariation * AnimatedFrameWidth,
            _glitchFrame * AnimatedFrameHeight,
            AnimatedFrameWidth,
            AnimatedFrameHeight);
    }

    public bool IsAnimatedForTest() => _animated;
    public bool IsCyclingForTest() => !_animated && _frames.Count > 1;
    public int CurrentFrameIndexForTest() => _frameIndex;
    public int GlitchFrameForTest() => _glitchFrame;
    public string FrameResourcesForTest() => string.Join(",", _frameResources);
    public bool MixedSeedVisibleForTest() => _mixed?.Visible == true;
    public bool CompletionVisibleForTest() => _completion?.Visible == true;
    public void AdvanceForTest(float seconds) => Tick(seconds);
}
