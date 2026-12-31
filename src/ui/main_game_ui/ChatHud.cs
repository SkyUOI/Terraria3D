using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.commands;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla 1.4.6.2 player chat input bar (<c>Main.DrawPlayerChat</c>,
/// <c>DoUpdate_Enter_ToggleChat</c>, <c>DoUpdate_HandleChat</c>) and
/// <c>RemadeChatMonitor</c> (<c>ChatMessageContainer</c>) unified with
/// the bottom-left world status feed.
/// </summary>
public partial class MainGameUi
{
    private const int ChatMaxMessages = 500;
    private const int ChatVisibleLineCountMax = 10;
    private const int ChatMaxLinesPerMessage = 10;
    private const float ChatMessageVisibleSeconds = 10f; // Vanilla 600 ticks @ 60 Hz
    private const float ChatLineStepY = 24f; // Matches Mouse_Text.fnt effective height (29 + 3 - 8)
    private const float ChatBottomLineOffsetY = 64f; // Leaves clean vanilla gap above H-36 input bar
    private const float ChatInputHeight = 32f;
    private const int ChatFontSize = 18;
    private const int ChatMaxSentHistory = 100;
    private const float ChatCaretBlinkPeriod = 20f / 60f; // Vanilla 20 ticks @ 60 Hz
    private const int MaxChatColorRuns = 8;

    private sealed class ChatWrappedLine
    {
        public string PlainText = string.Empty;
        public List<VanillaChatColorRun> Runs = [];
    }

    private sealed class ChatMessageEntry
    {
        public string OriginalText = string.Empty;
        public Color Color = Colors.White;
        public float TimeLeft;
        public float WrappedWidth;
        public List<VanillaChatColorRun> Runs = [];
        public readonly List<ChatWrappedLine> WrappedLines = [];
    }

    private readonly struct VisibleChatLine
    {
        public readonly string Text;
        public readonly Color Color;
        public readonly IReadOnlyList<VanillaChatColorRun> Runs;
        public readonly float Alpha;

        public VisibleChatLine(string text, Color color, IReadOnlyList<VanillaChatColorRun> runs, float alpha)
        {
            Text = text;
            Color = color;
            Runs = runs;
            Alpha = alpha;
        }
    }

    private Control _chatInputBar = null!;
    private NinePatchRect _chatInputBack = null!;
    private LineEdit _chatLineEdit = null!;
    private Label _chatInputDisplay = null!;
    private Control _multilinePromptBar = null!;
    private NinePatchRect _multilinePromptBack = null!;
    private TextEdit _multilinePromptEdit = null!;
    private Label _multilinePromptLabel = null!;
    private Button _multilinePromptSubmitButton = null!;
    private Button _multilinePromptCancelButton = null!;
    private Action<string>? _multilinePromptSubmit;
    private bool _multilinePromptOpen;
    private bool _suppressMultilinePromptSound;
    private readonly List<ChatMessageEntry> _chatMessages = [];
    private readonly List<VisibleChatLine> _visibleChatLines = [];
    private readonly List<string> _sentChatHistory = [];
    private int _chatScrollOffset;
    private int _sentHistoryIndex = -1;
    private float _lastChatWrapWidth = -1f;
    private float _chatCaretTimer;
    private bool _chatCaretVisible = true;
    private bool _suppressChatTickSound;
    private TShockCommandService? _commandService;
    private Action<string>? _chatPromptSubmit;
    private Label[,]? _statusRunLabels;

    public bool ChatOpen { get; private set; }
    public bool MultilinePromptOpen => _multilinePromptOpen;
    public int ChatHistoryCount => _chatMessages.Count;
    public int ChatScrollOffset => _chatScrollOffset;
    public int VisibleChatLineCount => _visibleChatLines.Count;

    public TShockCommandService CommandService
    {
        get
        {
            if (_commandService == null)
            {
                _commandService = new TShockCommandService();
                _commandService.BindScene(Player?.MainScene, Player, this);
                if (Player?.MainScene?.Network != null)
                    Player.MainScene.Network.HostChatHandler = _commandService.TryHandleHostPeerChat;
            }
            return _commandService;
        }
    }

    public bool ExecuteCommand(string rawCommand) => CommandService.TryHandleLocalChatInput(rawCommand);

    public string CompleteCommandInput(string partial) => CommandService.CompleteInput(partial) ?? string.Empty;

    public string GetAuthCodeForTest() => CommandService.Store.AuthCode;

    public void SetCommandPersistenceForTest(bool enabled) => CommandService.Store.PersistenceEnabled = enabled;

    /// <summary>Optional hook for slash/bang command execution. Return true if consumed.</summary>
    public Func<string, bool>? ChatCommandHandler { get; set; }

    /// <summary>Optional hook for Tab completion while the chat input is open.</summary>
    public Func<string, string?>? ChatTabCompleter { get; set; }

    public string ChatInputText
    {
        get => _chatLineEdit?.Text ?? string.Empty;
        set
        {
            if (_chatLineEdit == null) return;
            _suppressChatTickSound = true;
            _chatLineEdit.Text = value ?? string.Empty;
            _chatLineEdit.CaretColumn = _chatLineEdit.Text.Length;
            _suppressChatTickSound = false;
            UpdateChatInputDisplay();
        }
    }

    public string ChatHistoryText(int index) =>
        index >= 0 && index < _chatMessages.Count ? _chatMessages[index].OriginalText : string.Empty;

    public string ChatVisibleLineText(int index) =>
        index >= 0 && index < _visibleChatLines.Count ? _visibleChatLines[index].Text : string.Empty;

    public Color ChatVisibleLineColor(int index) =>
        index >= 0 && index < _visibleChatLines.Count ? _visibleChatLines[index].Color : Colors.Transparent;

    public Rect2 ChatInputBarRectForTest => _chatInputBar == null
        ? new Rect2()
        : new Rect2(_chatInputBar.Position, _chatInputBar.Size);

    public Rect2 ChatLineRectForTest(int index) =>
        index >= 0 && index < _statusLabels.Length && _statusLabels[index] != null
            ? new Rect2(_statusFeed.Position + _statusLabels[index].Position, _statusLabels[index].Size)
            : new Rect2();

    private void BuildChatHud()
    {
        _chatInputBar = Layer(_hudRoot, "VanillaChatInputBar");
        _chatInputBar.Visible = false;
        _chatInputBar.ZIndex = 24;
        _chatInputBar.MouseFilter = MouseFilterEnum.Stop;

        // Vanilla Main.DrawPlayerChat draws TextureAssets.TextBack (500x32, RGB 63,65,151
        // with 2px RGB 18,18,38 border) using XNA premultiplied Color(100,100,100,100).
        // In Godot straight-alpha Mix blending, premultiplied (a,a,a,a) is (1,1,1,a).
        _chatInputBack = new NinePatchRect
        {
            Name = "TextBack",
            Texture = LocalAssets.Image("Text_Back"),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            PatchMarginLeft = 100,
            PatchMarginRight = 100,
            PatchMarginTop = 6,
            PatchMarginBottom = 6,
            AxisStretchHorizontal = NinePatchRect.AxisStretchMode.Tile,
            SelfModulate = new Color(1f, 1f, 1f, 100f / 255f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _chatInputBar.AddChild(_chatInputBack);
        _chatInputBack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var transparent = new StyleBoxEmpty();
        // Invisible native LineEdit handles keyboard, CJK IME, caret motion, selection,
        // and clipboard; _chatInputDisplay renders authentic vanilla MouseText + outlined '|'.
        _chatLineEdit = new LineEdit
        {
            Name = "ChatInputEdit",
            Position = new Vector2(10f, 0f),
            Size = new Vector2(380f, ChatInputHeight),
            Flat = true,
            CaretBlink = false,
            SelectAllOnFocus = false,
            MaxLength = 256,
            ContextMenuEnabled = true,
            ShortcutKeysEnabled = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _chatLineEdit.AddThemeStyleboxOverride("normal", transparent);
        _chatLineEdit.AddThemeStyleboxOverride("focus", transparent);
        _chatLineEdit.AddThemeStyleboxOverride("read_only", transparent);
        _chatLineEdit.AddThemeFontSizeOverride("font_size", ChatFontSize);
        _chatLineEdit.AddThemeColorOverride("font_color", Colors.Transparent);
        _chatLineEdit.AddThemeColorOverride("font_selected_color", Colors.White);
        _chatLineEdit.AddThemeColorOverride("font_outline_color", Colors.Transparent);
        _chatLineEdit.AddThemeColorOverride("caret_color", Colors.Transparent);
        _chatLineEdit.AddThemeColorOverride("selection_color", new Color(0.28f, 0.42f, 0.85f, 0.55f));
        _chatLineEdit.AddThemeConstantOverride("outline_size", 0);
        _chatLineEdit.TextSubmitted += OnChatLineSubmitted;
        _chatLineEdit.TextChanged += OnChatLineChanged;
        _chatLineEdit.GuiInput += OnChatLineGuiInput;
        _chatInputBar.AddChild(_chatLineEdit);

        _chatInputDisplay = Caption(_chatInputBar, "ChatInputDisplay", "", 10f, 0f, ChatFontSize, 2, Colors.White);
        _chatInputDisplay.Size = new Vector2(380f, ChatInputHeight);
        _chatInputDisplay.VerticalAlignment = VerticalAlignment.Center;
        _chatInputDisplay.ClipText = true;
        _chatInputDisplay.MouseFilter = MouseFilterEnum.Ignore;

        BuildMultilineSignPrompt();

        ChatCommandHandler = raw => CommandService.TryHandleLocalChatInput(raw);
        ChatTabCompleter = partial => CommandService.CompleteInput(partial);
    }

    private void BuildMultilineSignPrompt()
    {
        _multilinePromptBar = Layer(_hudRoot, "MultilinePromptBar");
        _multilinePromptBar.Visible = false;
        _multilinePromptBar.ZIndex = 25;
        _multilinePromptBar.MouseFilter = MouseFilterEnum.Stop;

        _multilinePromptBack = new NinePatchRect
        {
            Name = "MultilinePromptBack",
            Texture = LocalAssets.Image("Text_Back"),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            PatchMarginLeft = 100,
            PatchMarginRight = 100,
            PatchMarginTop = 6,
            PatchMarginBottom = 6,
            AxisStretchHorizontal = NinePatchRect.AxisStretchMode.Tile,
            SelfModulate = new Color(1f, 1f, 1f, 100f / 255f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _multilinePromptBar.AddChild(_multilinePromptBack);
        _multilinePromptBack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _multilinePromptLabel = Caption(_multilinePromptBar, "MultilinePromptLabel",
            Tr("Main.UI.EnterMessage"), 14f, 8f, ChatFontSize, 2, Colors.White);
        _multilinePromptLabel.Size = new Vector2(532f, 24f);
        _multilinePromptLabel.ClipText = true;
        _multilinePromptLabel.MouseFilter = MouseFilterEnum.Ignore;

        _multilinePromptEdit = new TextEdit
        {
            Name = "MultilinePromptEdit",
            Position = new Vector2(14f, 36f),
            Size = new Vector2(532f, 150f),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            CaretBlink = true,
            ContextMenuEnabled = true,
            ShortcutKeysEnabled = true,
            ScrollFitContentHeight = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        var transparent = new StyleBoxEmpty();
        _multilinePromptEdit.AddThemeStyleboxOverride("normal", transparent);
        _multilinePromptEdit.AddThemeStyleboxOverride("focus", transparent);
        _multilinePromptEdit.AddThemeStyleboxOverride("read_only", transparent);
        _multilinePromptEdit.AddThemeFontSizeOverride("font_size", ChatFontSize);
        _multilinePromptEdit.AddThemeColorOverride("font_color", Colors.White);
        _multilinePromptEdit.AddThemeColorOverride("font_selected_color", Colors.White);
        _multilinePromptEdit.AddThemeColorOverride("font_outline_color", Colors.Black);
        _multilinePromptEdit.AddThemeColorOverride("caret_color", Colors.White);
        _multilinePromptEdit.AddThemeColorOverride("selection_color", new Color(0.28f, 0.42f, 0.85f, 0.55f));
        _multilinePromptEdit.AddThemeConstantOverride("outline_size", 2);
        _multilinePromptEdit.GuiInput += OnMultilinePromptGuiInput;
        _multilinePromptEdit.TextChanged += OnMultilinePromptTextChanged;
        _multilinePromptBar.AddChild(_multilinePromptEdit);

        _multilinePromptSubmitButton = TerrariaUiKit.CreateBigPanelButton(
            "MultilinePromptSubmit", Tr("Main.UI.Save"), 17);
        _multilinePromptSubmitButton.Position = new Vector2(14f, 194f);
        _multilinePromptSubmitButton.Size = new Vector2(258f, 48f);
        _multilinePromptSubmitButton.Pressed += SubmitMultilinePrompt;
        _multilinePromptBar.AddChild(_multilinePromptSubmitButton);

        _multilinePromptCancelButton = TerrariaUiKit.CreateBigPanelButton(
            "MultilinePromptCancel", Tr("Main.UI.Cancel"), 17);
        _multilinePromptCancelButton.Position = new Vector2(288f, 194f);
        _multilinePromptCancelButton.Size = new Vector2(258f, 48f);
        _multilinePromptCancelButton.Pressed += CancelMultilinePrompt;
        _multilinePromptBar.AddChild(_multilinePromptCancelButton);
    }

    /// <summary>
    /// Vanilla Sign / Announcement Box text entry (Sign.ReadSign, max 1200 chars, multi-line).
    /// Enter inserts a newline; Save (or Ctrl+Enter) submits, Cancel/Esc discards.
    /// </summary>
    public void OpenMultilinePrompt(string initialText, Action<string> onSubmit)
    {
        if (_multilinePromptBar == null || _multilinePromptEdit == null) return;
        if (ChatOpen) CloseChatInternal(playSound: false);
        _multilinePromptSubmit = onSubmit;
        _multilinePromptOpen = true;
        _multilinePromptBar.Visible = true;
        _suppressMultilinePromptSound = true;
        _multilinePromptEdit.Text = initialText ?? string.Empty;
        _suppressMultilinePromptSound = false;
        int lastLine = Math.Max(0, _multilinePromptEdit.GetLineCount() - 1);
        _multilinePromptEdit.SetCaretLine(lastLine);
        _multilinePromptEdit.SetCaretColumn(_multilinePromptEdit.GetLine(lastLine).Length);
        _multilinePromptEdit.GrabFocus();
        Sound("Menu_Open");
        SyncMouseMode();
    }

    public void SubmitMultilinePrompt()
    {
        if (!_multilinePromptOpen || _multilinePromptEdit == null) return;
        string text = _multilinePromptEdit.Text ?? string.Empty;
        var submit = _multilinePromptSubmit;
        CloseMultilinePromptInternal(playSound: true);
        submit?.Invoke(text);
    }

    public void CancelMultilinePrompt()
    {
        if (!_multilinePromptOpen) return;
        CloseMultilinePromptInternal(playSound: true);
    }

    private void CloseMultilinePromptInternal(bool playSound)
    {
        if (!_multilinePromptOpen) return;
        _multilinePromptOpen = false;
        if (_multilinePromptEdit != null)
        {
            _suppressMultilinePromptSound = true;
            _multilinePromptEdit.Text = string.Empty;
            _suppressMultilinePromptSound = false;
            if (_multilinePromptEdit.HasFocus())
                _multilinePromptEdit.ReleaseFocus();
        }
        if (_multilinePromptBar != null)
            _multilinePromptBar.Visible = false;
        _multilinePromptSubmit = null;
        if (playSound)
            Sound("Menu_Close");
        SyncMouseMode();
    }

    private void OnMultilinePromptGuiInput(InputEvent ev)
    {
        if (!_multilinePromptOpen) return;
        if (ev is not InputEventKey { Pressed: true } key) return;
        if (key.Keycode == Key.Escape)
        {
            CancelMultilinePrompt();
            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && key.Keycode is Key.Enter or Key.KpEnter)
        {
            SubmitMultilinePrompt();
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnMultilinePromptTextChanged()
    {
        if (!_multilinePromptOpen || _suppressMultilinePromptSound || _multilinePromptEdit == null) return;
        // Vanilla UIVirtualKeyboard sign context maxLength = 1200.
        if (_multilinePromptEdit.Text.Length > 1200)
        {
            int line = _multilinePromptEdit.GetCaretLine();
            int column = _multilinePromptEdit.GetCaretColumn();
            _suppressMultilinePromptSound = true;
            _multilinePromptEdit.Text = _multilinePromptEdit.Text[..1200];
            _multilinePromptEdit.SetCaretLine(Math.Min(line, _multilinePromptEdit.GetLineCount() - 1));
            _multilinePromptEdit.SetCaretColumn(column);
            _suppressMultilinePromptSound = false;
        }
        Sound("Menu_Tick");
    }

    private float ChatLineWidthLimitPixels()
    {
        float width = _hudRoot != null && _hudRoot.Size.X > 0f ? _hudRoot.Size.X : 1280f;
        return Mathf.Max(200f, width - 320f);
    }

    private void LayoutChatHud()
    {
        if (_hudRoot == null) return;
        float width = _hudRoot.Size.X;
        float height = _hudRoot.Size.Y;

        if (_chatInputBar != null)
        {
            // Vanilla Main.DrawPlayerChat: (78, screenHeight - 36), width screenWidth - 300 if > 800 else 500.
            float barWidth = width > 800f
                ? Mathf.Max(300f, width - 300f)
                : Mathf.Min(500f, Mathf.Max(200f, width - 96f));
            _chatInputBar.Position = new Vector2(78f, Mathf.Max(0f, height - 36f)).Round();
            _chatInputBar.Size = new Vector2(barWidth, ChatInputHeight);

            float textLimit = Mathf.Min(barWidth - 20f, Mathf.Max(160f, ChatLineWidthLimitPixels() - 10f));
            _chatLineEdit.Position = new Vector2(10f, 0f);
            _chatLineEdit.Size = new Vector2(textLimit, ChatInputHeight);
            if (_chatInputDisplay != null)
            {
                // Vanilla Main.DrawPlayerChat draws MouseText at (88, screenHeight - 30)
                // inside the 32px bar at (78, screenHeight - 36).
                _chatInputDisplay.Position = new Vector2(10f, 0f);
                _chatInputDisplay.Size = new Vector2(textLimit, ChatInputHeight);
            }
        }

        if (_multilinePromptBar != null)
        {
            float panelW = Mathf.Min(560f, Mathf.Max(320f, width - 64f));
            const float panelH = 250f;
            _multilinePromptBar.Position = new Vector2(
                Mathf.Max(0f, (width - panelW) * 0.5f),
                Mathf.Max(0f, (height - panelH) * 0.5f + 30f)).Round();
            _multilinePromptBar.Size = new Vector2(panelW, panelH);
            if (_multilinePromptLabel != null)
            {
                _multilinePromptLabel.Position = new Vector2(14f, 8f);
                _multilinePromptLabel.Size = new Vector2(panelW - 28f, 24f);
            }
            if (_multilinePromptEdit != null)
            {
                _multilinePromptEdit.Position = new Vector2(14f, 36f);
                _multilinePromptEdit.Size = new Vector2(panelW - 28f, 150f);
            }
            float buttonW = Mathf.Max(80f, (panelW - 40f) * 0.5f);
            if (_multilinePromptSubmitButton != null)
            {
                _multilinePromptSubmitButton.Position = new Vector2(14f, 194f);
                _multilinePromptSubmitButton.Size = new Vector2(buttonW, 48f);
            }
            if (_multilinePromptCancelButton != null)
            {
                _multilinePromptCancelButton.Position = new Vector2(14f + buttonW + 12f, 194f);
                _multilinePromptCancelButton.Size = new Vector2(buttonW, 48f);
            }
        }

        if (_statusFeed != null)
        {
            float wrapWidth = ChatLineWidthLimitPixels();
            float feedHeight = ChatVisibleLineCountMax * ChatLineStepY;
            // Vanilla RemadeChatMonitor.DrawChat: x = 88, stacked upward above the input bar.
            float topY = Mathf.Max(0f, height - ChatBottomLineOffsetY - (ChatVisibleLineCountMax - 1) * ChatLineStepY);
            _statusFeed.Position = new Vector2(88f, topY).Round();
            _statusFeed.Size = new Vector2(wrapWidth, feedHeight);
            foreach (var line in _statusLabels)
                line.Size = new Vector2(wrapWidth, ChatLineStepY);

            if (!Mathf.IsEqualApprox(_lastChatWrapWidth, wrapWidth))
            {
                _lastChatWrapWidth = wrapWidth;
                foreach (var entry in _chatMessages)
                    RewrapChatEntry(entry, wrapWidth);
                ClampChatScrollOffset();
                RefreshChatMonitorDisplay();
            }
        }
    }

    public bool CanOpenChat()
    {
        if (ChatOpen || MultilinePromptOpen || _settingsModal?.Visible == true || DresserOpen || IsTalking ||
            HairWindowOpen || _journeyMenu?.Visible == true)
            return false;
        var focused = GetViewport()?.GuiGetFocusOwner();
        if (focused is LineEdit or TextEdit)
            return false;
        return true;
    }

    public void OpenChat() => OpenChatWithText(string.Empty);

    /// <summary>
    /// Vanilla Sign/Sign.ReadSign text entry reuses the chat input bar: Enter submits the
    /// trimmed text to <paramref name="onSubmit"/>, Esc cancels without invoking it.
    /// </summary>
    public void OpenChatPrompt(string initialText, Action<string> onSubmit)
    {
        _chatPromptSubmit = onSubmit;
        OpenChatWithText(initialText ?? string.Empty);
    }

    public void OpenChatWithText(string initialText)
    {
        if (_chatInputBar == null || _chatLineEdit == null) return;
        bool wasOpen = ChatOpen;
        ChatOpen = true;
        _chatScrollOffset = 0;
        _sentHistoryIndex = -1;
        _chatInputBar.Visible = true;
        _chatCaretTimer = 0f;
        _chatCaretVisible = true;
        _suppressChatTickSound = true;
        _chatLineEdit.Text = initialText ?? string.Empty;
        _chatLineEdit.CaretColumn = _chatLineEdit.Text.Length;
        _suppressChatTickSound = false;
        _chatLineEdit.GrabFocus();
        UpdateChatInputDisplay();
        if (!wasOpen)
            Sound("Menu_Open");
        SyncMouseMode();
        RefreshChatMonitorDisplay();
    }

    public void CloseChat() => CloseChatInternal(true);

    public void CloseChatSilent() => CloseChatInternal(false);

    private void CloseChatInternal(bool playSound)
    {
        _chatPromptSubmit = null;
        if (!ChatOpen) return;
        ChatOpen = false;
        _chatScrollOffset = 0;
        _sentHistoryIndex = -1;
        if (_chatLineEdit != null)
        {
            _suppressChatTickSound = true;
            _chatLineEdit.Text = string.Empty;
            _suppressChatTickSound = false;
            if (_chatLineEdit.HasFocus())
                _chatLineEdit.ReleaseFocus();
        }
        if (_chatInputBar != null)
            _chatInputBar.Visible = false;
        if (playSound)
            Sound("Menu_Close");
        SyncMouseMode();
        RefreshChatMonitorDisplay();
    }

    public void SubmitChatInput() => SubmitChatText(_chatLineEdit?.Text ?? string.Empty);

    public void SubmitChatText(string overrideText)
    {
        string raw = overrideText ?? string.Empty;
        var prompt = _chatPromptSubmit;
        if (prompt != null)
        {
            // Clear before CloseChatInternal so the prompt is consumed exactly once.
            _chatPromptSubmit = null;
            if (ChatOpen)
                CloseChatInternal(playSound: true);
            prompt(raw.Trim());
            return;
        }
        if (ChatOpen)
            CloseChatInternal(playSound: true);

        string text = raw.Trim();
        if (string.IsNullOrEmpty(text)) return;

        if (_sentChatHistory.Count == 0 || _sentChatHistory[^1] != text)
        {
            _sentChatHistory.Add(text);
            if (_sentChatHistory.Count > ChatMaxSentHistory)
                _sentChatHistory.RemoveAt(0);
        }

        ProcessSubmittedChat(text);
    }

    private void ProcessSubmittedChat(string text)
    {
        if (ChatCommandHandler != null && ChatCommandHandler(text))
            return;

        var net = Player?.MainScene?.Network;
        if (net != null && net.SessionActive)
        {
            net.SendPlayerChat(text);
            return;
        }

        string sender = Player?.PlayerName;
        if (string.IsNullOrWhiteSpace(sender))
            sender = Tr("Main.Terraria3D.MP.DefaultPlayer");
        AddChatMessage($"<{sender}> {text}", Colors.White);
    }

    public void AddChatMessage(string text, Color color)
    {
        if (string.IsNullOrWhiteSpace(text) || _statusFeed == null) return;
        Color tint = color;
        float wrapWidth = _lastChatWrapWidth > 0f ? _lastChatWrapWidth : ChatLineWidthLimitPixels();

        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        foreach (string rawLine in normalized.Split('\n'))
        {
            string lineText = rawLine.TrimEnd();
            if (lineText.Length == 0) continue;
            var runs = VanillaChatMarkup.ParseColorTags(lineText, tint).ToList();
            if (runs.Count == 0) continue;
            string plainText = string.Concat(runs.Select(run => run.Text));
            if (string.IsNullOrWhiteSpace(plainText)) continue;
            var entry = new ChatMessageEntry
            {
                OriginalText = plainText,
                Color = runs[0].Color,
                Runs = runs,
                TimeLeft = ChatMessageVisibleSeconds,
            };
            RewrapChatEntry(entry, wrapWidth);
            _chatMessages.Add(entry);
            while (_chatMessages.Count > ChatMaxMessages)
                _chatMessages.RemoveAt(0);
        }

        ClampChatScrollOffset();
        RefreshChatMonitorDisplay();
    }

    public void ClearChatMonitor()
    {
        _chatMessages.Clear();
        _visibleChatLines.Clear();
        _chatScrollOffset = 0;
        RefreshChatMonitorDisplay();
    }

    public void OffsetChatScroll(int linesOffset)
    {
        if (linesOffset == 0) return;
        _chatScrollOffset += linesOffset;
        ClampChatScrollOffset();
        RefreshChatMonitorDisplay();
    }

    public void AdvanceChatTimersForTest(float seconds)
    {
        UpdateChatMonitor(Mathf.Max(0f, seconds));
        AdvanceWorldChatTimersForTest(Mathf.Max(0f, seconds));
    }

    private void UpdateChatMonitor(float dt)
    {
        if (ChatOpen)
        {
            _chatCaretTimer += dt;
            if (_chatCaretTimer >= ChatCaretBlinkPeriod)
            {
                _chatCaretTimer %= ChatCaretBlinkPeriod;
                _chatCaretVisible = !_chatCaretVisible;
            }
            UpdateChatInputDisplay();
        }

        bool dirty = false;
        for (int i = 0; i < _chatMessages.Count; i++)
        {
            var entry = _chatMessages[i];
            if (entry.TimeLeft <= 0f) continue;
            bool wasVisible = entry.TimeLeft > 0f;
            entry.TimeLeft = Mathf.Max(0f, entry.TimeLeft - dt);
            if (wasVisible && (entry.TimeLeft <= 0f || entry.TimeLeft < StatusFeedFade))
                dirty = true;
        }
        if (dirty || _visibleChatLines.Count > 0 || ChatOpen)
            RefreshChatMonitorDisplay();
    }

    private void UpdateChatInputDisplay()
    {
        if (_chatInputDisplay == null || _chatLineEdit == null) return;
        bool hasSelection = _chatLineEdit.HasSelection();
        _chatInputDisplay.Visible = !hasSelection;
        if (hasSelection)
        {
            _chatLineEdit.AddThemeColorOverride("font_color", Colors.White);
            _chatLineEdit.AddThemeColorOverride("font_outline_color", Colors.Black);
            _chatLineEdit.AddThemeConstantOverride("outline_size", 2);
            return;
        }

        _chatLineEdit.AddThemeColorOverride("font_color", Colors.Transparent);
        _chatLineEdit.AddThemeColorOverride("font_outline_color", Colors.Transparent);
        _chatLineEdit.AddThemeConstantOverride("outline_size", 0);

        string text = _chatLineEdit.Text ?? string.Empty;
        int caret = Math.Clamp(_chatLineEdit.CaretColumn, 0, text.Length);
        string displayed = _chatCaretVisible
            ? string.Concat(text.AsSpan(0, caret), "|", text.AsSpan(caret))
            : text;
        if (_chatInputDisplay.Text != displayed)
            _chatInputDisplay.Text = displayed;
    }

    private void ClampChatScrollOffset()
    {
        int totalLines = CountScrollableLines();
        int maxOffset = Math.Max(0, totalLines - ChatVisibleLineCountMax);
        _chatScrollOffset = Math.Clamp(_chatScrollOffset, 0, maxOffset);
    }

    private int CountScrollableLines()
    {
        int total = 0;
        for (int i = _chatMessages.Count - 1; i >= 0; i--)
        {
            var entry = _chatMessages[i];
            if (!ChatOpen && entry.TimeLeft <= 0f)
                break;
            total += Math.Max(1, entry.WrappedLines.Count);
        }
        return total;
    }

    private void RefreshChatMonitorDisplay()
    {
        if (_statusFeed == null) return;
        _visibleChatLines.Clear();

        int skip = ChatOpen ? _chatScrollOffset : 0;
        var collectedFromBottom = new List<VisibleChatLine>(ChatVisibleLineCountMax);

        // Scan newest-to-oldest like RemadeChatMonitor.DrawChat.
        for (int msgIdx = _chatMessages.Count - 1;
            msgIdx >= 0 && collectedFromBottom.Count < ChatVisibleLineCountMax;
            msgIdx--)
        {
            var entry = _chatMessages[msgIdx];
            if (!ChatOpen && entry.TimeLeft <= 0f)
                break;

            float alpha = ChatOpen
                ? 1f
                : Mathf.Clamp(entry.TimeLeft / StatusFeedFade, 0f, 1f);

            int lineCount = entry.WrappedLines.Count;
            if (lineCount == 0) continue;

            // Within a wrapped message, bottom-most visual line is the last wrapped line.
            for (int lineIdx = lineCount - 1;
                lineIdx >= 0 && collectedFromBottom.Count < ChatVisibleLineCountMax;
                lineIdx--)
            {
                if (skip > 0)
                {
                    skip--;
                    continue;
                }
                var wrapped = entry.WrappedLines[lineIdx];
                collectedFromBottom.Add(new VisibleChatLine(
                    wrapped.PlainText,
                    wrapped.Runs.Count > 0 ? wrapped.Runs[0].Color : entry.Color,
                    wrapped.Runs,
                    alpha));
            }
        }

        // Store oldest-to-newest so StatusLine_{StatusFeedCount - 1} is always the newest visible line
        // sitting at the bottom row (y = screenHeight - 58), preserving existing smoke/regression contracts.
        for (int i = collectedFromBottom.Count - 1; i >= 0; i--)
            _visibleChatLines.Add(collectedFromBottom[i]);

        EnsureStatusRunLabels();
        int visibleCount = _visibleChatLines.Count;
        for (int i = 0; i < _statusLabels.Length; i++)
        {
            var label = _statusLabels[i];
            if (label == null) continue;
            HideStatusRunLabels(i);
            if (i >= visibleCount)
            {
                label.Visible = false;
                continue;
            }
            var line = _visibleChatLines[i];
            int rowFromBottom = visibleCount - 1 - i;
            int slotRow = ChatVisibleLineCountMax - 1 - rowFromBottom;
            if (line.Runs.Count > 1 && line.Runs.Count <= MaxChatColorRuns)
            {
                label.Visible = false;
                ShowStatusRunLabels(i, line, slotRow);
                continue;
            }
            label.Visible = true;
            if (label.Text != line.Text)
                label.Text = line.Text;
            label.SelfModulate = new Color(line.Color.R, line.Color.G, line.Color.B, line.Alpha);
            label.Position = new Vector2(0f, slotRow * ChatLineStepY);
        }
    }

    private void EnsureStatusRunLabels()
    {
        if (_statusRunLabels != null || _statusFeed == null) return;
        _statusRunLabels = new Label[_statusLabels.Length, MaxChatColorRuns];
        for (int i = 0; i < _statusLabels.Length; i++)
        {
            for (int j = 0; j < MaxChatColorRuns; j++)
            {
                var runLabel = Caption(_statusFeed, $"StatusLine_{i}_Run_{j}", "", 0, 0, ChatFontSize, 2);
                runLabel.Size = new Vector2(1f, ChatLineStepY);
                runLabel.Visible = false;
                _statusRunLabels[i, j] = runLabel;
            }
        }
    }

    private void HideStatusRunLabels(int row)
    {
        if (_statusRunLabels == null) return;
        for (int j = 0; j < MaxChatColorRuns; j++)
            _statusRunLabels[row, j].Visible = false;
    }

    private void ShowStatusRunLabels(int row, VisibleChatLine line, int slotRow)
    {
        if (_statusRunLabels == null) return;
        Font? font = _statusLabels[row]?.GetThemeFont("font") ?? TerrariaUiKit.GetFont();
        float x = 0f;
        for (int j = 0; j < line.Runs.Count; j++)
        {
            var run = line.Runs[j];
            var runLabel = _statusRunLabels[row, j];
            runLabel.Visible = true;
            if (runLabel.Text != run.Text)
                runLabel.Text = run.Text;
            runLabel.Position = new Vector2(x, slotRow * ChatLineStepY);
            float runWidth = font != null
                ? font.GetStringSize(run.Text, HorizontalAlignment.Left, -1, ChatFontSize).X
                : run.Text.Length * ChatFontSize * 0.55f;
            runLabel.Size = new Vector2(Mathf.Max(1f, runWidth + 4f), ChatLineStepY);
            runLabel.SelfModulate = new Color(run.Color.R, run.Color.G, run.Color.B, line.Alpha);
            x += runWidth;
        }
    }

    private void RewrapChatEntry(ChatMessageEntry entry, float maxWidth)
    {
        entry.WrappedLines.Clear();
        entry.WrappedWidth = maxWidth;
        if (entry.Runs.Count == 0)
            return;

        Font? font = _statusLabels.Length > 0 && _statusLabels[0] != null
            ? _statusLabels[0].GetThemeFont("font")
            : TerrariaUiKit.GetFont();
        float Measure(string s) => font != null
            ? font.GetStringSize(s, HorizontalAlignment.Left, -1, ChatFontSize).X
            : s.Length * ChatFontSize * 0.55f;

        string fullText = string.Concat(entry.Runs.Select(run => run.Text));
        if (fullText.Length == 0)
            return;
        var colors = new Color[fullText.Length];
        int colorOffset = 0;
        foreach (var run in entry.Runs)
        {
            for (int i = 0; i < run.Text.Length; i++)
                colors[colorOffset + i] = run.Color;
            colorOffset += run.Text.Length;
        }

        ChatWrappedLine BuildLine(int start, int end)
        {
            var runs = new List<VanillaChatColorRun>();
            int i = start;
            while (i < end)
            {
                Color runColor = colors[i];
                int j = i + 1;
                while (j < end && colors[j].IsEqualApprox(runColor)) j++;
                runs.Add(new VanillaChatColorRun(fullText[i..j], runColor));
                i = j;
            }
            return new ChatWrappedLine { PlainText = fullText[start..end], Runs = runs };
        }

        if (Measure(fullText) <= maxWidth)
        {
            entry.WrappedLines.Add(BuildLine(0, fullText.Length));
            return;
        }

        int start = 0;
        while (start < fullText.Length && entry.WrappedLines.Count < ChatMaxLinesPerMessage)
        {
            string remaining = fullText[start..];
            if (Measure(remaining) <= maxWidth || entry.WrappedLines.Count == ChatMaxLinesPerMessage - 1)
            {
                int end = fullText.Length;
                while (end > start && char.IsWhiteSpace(fullText[end - 1])) end--;
                if (end > start) entry.WrappedLines.Add(BuildLine(start, end));
                break;
            }

            int fit = FindFittingCharCount(remaining, maxWidth, Measure);
            int consumed = fit;
            if (start + fit < fullText.Length)
            {
                int lastSpace = remaining.LastIndexOf(' ', Math.Max(0, fit - 1));
                if (lastSpace > 0) consumed = lastSpace;
            }
            consumed = Math.Max(1, consumed);
            int lineEnd = start + consumed;
            while (lineEnd > start && char.IsWhiteSpace(fullText[lineEnd - 1])) lineEnd--;
            if (lineEnd > start) entry.WrappedLines.Add(BuildLine(start, lineEnd));
            start += consumed;
            while (start < fullText.Length && char.IsWhiteSpace(fullText[start])) start++;
        }
    }

    private static int FindFittingCharCount(string text, float maxWidth, Func<string, float> measure)
    {
        int lo = 1;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (measure(text[..mid]) <= maxWidth)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo;
    }

    private void OnChatLineSubmitted(string text)
    {
        if (!ChatOpen) return;
        SubmitChatText(text);
    }

    private void OnChatLineChanged(string newText)
    {
        if (!ChatOpen || _suppressChatTickSound) return;
        // Vanilla DoUpdate_HandleChat clamps typed text width to ChatLineWidthLimit - 10
        // and plays SoundEngine.PlaySound(12) (Menu_Tick) whenever chatText changes.
        float limit = Mathf.Max(160f, ChatLineWidthLimitPixels() - 10f);
        Font? font = _chatLineEdit?.GetThemeFont("font") ?? TerrariaUiKit.GetFont();
        if (font != null && newText.Length > 1 &&
            font.GetStringSize(newText, HorizontalAlignment.Left, -1, ChatFontSize).X > limit)
        {
            int fit = FindFittingCharCount(newText, limit,
                s => font.GetStringSize(s, HorizontalAlignment.Left, -1, ChatFontSize).X);
            string trimmed = newText[..Math.Max(1, fit)];
            if (trimmed != newText && _chatLineEdit != null)
            {
                _suppressChatTickSound = true;
                _chatLineEdit.Text = trimmed;
                _chatLineEdit.CaretColumn = trimmed.Length;
                _suppressChatTickSound = false;
            }
        }
        Sound("Menu_Tick");
        _chatCaretTimer = 0f;
        _chatCaretVisible = true;
        UpdateChatInputDisplay();
    }

    private void OnChatLineGuiInput(InputEvent ev)
    {
        if (!ChatOpen) return;
        if (ev is InputEventMouseButton { Pressed: true } mouse)
        {
            if (mouse.ButtonIndex == MouseButton.WheelUp)
            {
                OffsetChatScroll(1);
                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.WheelDown)
            {
                OffsetChatScroll(-1);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (ev is not InputEventKey { Pressed: true } key) return;
        switch (key.Keycode)
        {
            case Key.Escape:
                CloseChatInternal(playSound: true);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Up:
                if (key.CtrlPressed)
                    NavigateSentChatHistory(-1);
                else
                    OffsetChatScroll(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Down:
                if (key.CtrlPressed)
                    NavigateSentChatHistory(1);
                else
                    OffsetChatScroll(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Pageup:
                OffsetChatScroll(5);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Pagedown:
                OffsetChatScroll(-5);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Tab:
                if (ChatTabCompleter != null && _chatLineEdit != null)
                {
                    string? completed = ChatTabCompleter(_chatLineEdit.Text);
                    if (!string.IsNullOrEmpty(completed))
                    {
                        ChatInputText = completed;
                        Sound("Menu_Tick");
                    }
                }
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void NavigateSentChatHistory(int direction)
    {
        if (_sentChatHistory.Count == 0 || _chatLineEdit == null) return;
        if (_sentHistoryIndex < 0)
            _sentHistoryIndex = direction < 0 ? _sentChatHistory.Count - 1 : -1;
        else
            _sentHistoryIndex += direction;

        if (_sentHistoryIndex < 0)
            _sentHistoryIndex = 0;
        if (_sentHistoryIndex >= _sentChatHistory.Count)
        {
            _sentHistoryIndex = -1;
            ChatInputText = string.Empty;
            return;
        }
        ChatInputText = _sentChatHistory[_sentHistoryIndex];
    }
}
