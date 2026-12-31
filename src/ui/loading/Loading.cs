using System;
using Godot;
using Terraria3D.net;

namespace Terraria3D.ui.loading;

public partial class Loading : Control
{
    [Export]
    public Godot.Collections.Array<Texture2D> BgTextures { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> TitleTextures { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> TreeTextures { get; set; }
    [Export]
    public PackedScene NextScene;

    private const int ResMinNumber = 1;
    private const int ResMaxNumber = 10;
    private const int TitleMinNumber = 0;
    private const int TitleMaxNumber = 67;
    private const string GameTitleTemplate = "Main.GameTitle.{0}";

    [Export]
    public TextureRect BG { get; set; }
    [Export]
    public ColorRect Mask { get; set; }
    [Export]
    public TextureRect Title { get; set; }
    [Export]
    public TextureRect Tree { get; set; }

    public override void _Ready()
    {
        var launch = ServerRuntime.InitializeOnce();
        if (launch.ServerMode || !string.IsNullOrEmpty(launch.JoinAddress) || launch.Host)
        {
            // Headless server / command-line join never waits on the title splash.
            Mask.Color = new Color(0, 0, 0, 1);
            CallDeferred(nameof(SwitchToNextSceneImmediate));
            return;
        }
        // Vanilla Main.DrawSplash draws Back -> Tree -> Front (the Re-Logic logo).
        // Keep the biome tree behind the logo so tall trees (e.g. the ocean palm)
        // never cover the lettering; Mask stays on top for the black fade.
        MoveChild(Tree, Title.GetIndex());

        // Vanilla DrawSplash draws the splash back cover-scaled across the whole
        // viewport; KeepAspectCovered avoids exposing the engine clear color on
        // widescreen/high-resolution windows.
        BG.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BG.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        BG.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        BG.MouseFilter = MouseFilterEnum.Ignore;

        Mask.Show();
        Tree.PivotOffset = Tree.Size;
        RandomTitle();

        var selected = (int)(GD.Randi() % (ResMaxNumber - ResMinNumber + 1)) + ResMinNumber;
        BG.Texture = BgTextures[selected - 1];
        // Vanilla DrawSplash scales both Tree and Front with the same fit factor:
        // min(screenWidth / 1920, screenHeight / 1080).
        Vector2 viewportSize = GetViewportRect().Size;
        float scaleRatio = Mathf.Min(viewportSize.X / 1920f, viewportSize.Y / 1080f);
        Title.Texture = TitleTextures[selected - 1];
        Title.Scale = new Vector2(scaleRatio, scaleRatio);
        Tree.Texture = TreeTextures[selected - 1];
        Tree.Scale = new Vector2(scaleRatio, scaleRatio);

        GetTree().CreateTween().TweenProperty(Mask, "color", new Color(0, 0, 0, 0), 2);

        ToSignal(GetTree().CreateTimer(3), "timeout").OnCompleted(() =>
        {
            if (!IsInsideTree()) return;
            var tween = GetTree().CreateTween();
            tween.TweenProperty(Mask, "color", new Color(0, 0, 0, 1), 2);
            tween.Finished += Next;
        });
    }

    private void SwitchToNextSceneImmediate()
    {
        if (!IsInsideTree() || NextScene == null) return;
        var tree = GetTree();
        var oldScene = tree.CurrentScene;
        var nextScene = NextScene.Instantiate();
        if (oldScene != null) oldScene.ProcessMode = ProcessModeEnum.Disabled;
        tree.Root.AddChild(nextScene);
        tree.CurrentScene = nextScene;
        if (oldScene != null && oldScene != nextScene) oldScene.QueueFree();
    }

    private async void Next()
    {
        try
        {
            // Keep this loading screen (whose mask is already fully black) alive while
            // the title scene runs its heavy _EnterTree/ModLoader initialization. A raw
            // ChangeSceneToPacked removes the loading scene first, exposing the gray
            // engine clear color for the whole initialization freeze.
            Mask.Color = new Color(0, 0, 0, 1);
            // Make sure the opaque black loading frame reaches the screen before the
            // blocking title-scene initialization stalls the main thread.
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!IsInsideTree()) return;
            var tree = GetTree();
            var oldScene = tree.CurrentScene;
            var nextScene = NextScene.Instantiate();
            if (oldScene != null)
                oldScene.ProcessMode = ProcessModeEnum.Disabled;
            tree.Root.AddChild(nextScene);
            tree.CurrentScene = nextScene;
            if (oldScene != null && oldScene != nextScene)
                oldScene.QueueFree();
        }
        catch (Exception ex)
        {
            GD.PushError($"[Loading] Scene transition failed: {ex}");
        }
    }

    private void RandomTitle()
    {
        var window = GetTree().Root;
        var titleNumber = (int)(GD.Randi() % (TitleMaxNumber - TitleMinNumber + 1)) + TitleMinNumber;
        var keyStr = string.Format(GameTitleTemplate, titleNumber);
        string translated = Tr(keyStr);
        window.Title = translated == keyStr ? "Terraria 3D" : translated;
    }
}
