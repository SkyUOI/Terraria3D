extends GdUnitTestSuite

const MAIN_SCENE_PATH := "res://src/main.tscn"

var _world: Node = null
var _ui: Control = null


func before_test() -> void:
	_world = load(MAIN_SCENE_PATH).instantiate()
	get_tree().root.add_child(_world)
	await get_tree().process_frame
	await get_tree().process_frame
	_ui = _world.get_node("MainGameUI")
	if _world.has_node("SpawnManager/SpawnTimer"):
		_world.get_node("SpawnManager/SpawnTimer").stop()


func after_test() -> void:
	if _world != null and is_instance_valid(_world):
		_world.queue_free()
	_world = null
	_ui = null
	await get_tree().process_frame


func test_vanilla_chat_input_geometry_and_gating() -> void:
	assert_bool(bool(_ui.ChatOpen)).is_false()
	assert_bool(bool(_ui.BlocksWorldInput)).is_false()
	assert_bool(bool(_ui.BlocksMovement)).is_false()

	var bar := _ui.find_child("VanillaChatInputBar", true, false) as Control
	var back := _ui.find_child("TextBack", true, false) as NinePatchRect
	assert_object(bar).is_not_null()
	assert_object(back).is_not_null()
	assert_object(back.texture).is_not_null()
	assert_bool(bar.visible).is_false()

	_ui.OpenChat()
	await get_tree().process_frame

	assert_bool(bool(_ui.ChatOpen)).is_true()
	assert_bool(bar.visible).is_true()
	assert_bool(bool(_ui.BlocksWorldInput)).is_true()
	assert_bool(bool(_ui.BlocksMovement)).is_true()

	var hud_root := _ui.find_child("VanillaHudRoot", true, false) as Control
	var hud_size := hud_root.size
	var rect: Rect2 = _ui.ChatInputBarRectForTest
	assert_float(rect.position.x).is_equal_approx(78.0, 1.0)
	assert_float(rect.position.y).is_equal_approx(hud_size.y - 36.0, 1.0)
	assert_float(rect.size.y).is_equal_approx(32.0, 0.5)
	if hud_size.x > 800.0:
		assert_float(rect.size.x).is_equal_approx(hud_size.x - 300.0, 1.0)

	# Escape closes chat without toggling inventory.
	_ui.HandleEscape()
	await get_tree().process_frame
	assert_bool(bool(_ui.ChatOpen)).is_false()
	assert_bool(bool(_ui.PlayerInventoryOpen)).is_false()
	assert_bool(bool(_ui.BlocksWorldInput)).is_false()


func test_remade_chat_monitor_fade_scroll_and_history_cap() -> void:
	_ui.ClearChatMonitor()
	for i in range(15):
		_ui.AddChatMessage("Chat line %d" % i, Color.WHITE)

	assert_int(int(_ui.ChatHistoryCount)).is_equal(15)
	assert_int(int(_ui.StatusFeedCount)).is_equal(10)
	assert_str(str(_ui.StatusFeedText(9))).is_equal("Chat line 14")
	assert_str(str(_ui.StatusFeedText(0))).is_equal("Chat line 5")

	# Vanilla RemadeChatMonitor bottom line sits at x=88 cleanly above the H-36 input bar.
	var hud_root := _ui.find_child("VanillaHudRoot", true, false) as Control
	var newest_rect: Rect2 = _ui.ChatLineRectForTest(9)
	assert_float(newest_rect.position.x).is_equal_approx(88.0, 1.0)
	assert_float(newest_rect.position.y).is_equal_approx(hud_root.size.y - 64.0, 1.0)

	# Closed chat expires messages after 10 seconds (600 ticks).
	_ui.AdvanceChatTimersForTest(10.5)
	assert_int(int(_ui.StatusFeedCount)).is_equal(0)

	# Opening chat reveals full history and supports scrolling.
	_ui.OpenChat()
	assert_int(int(_ui.StatusFeedCount)).is_equal(10)
	assert_str(str(_ui.StatusFeedText(9))).is_equal("Chat line 14")

	_ui.OffsetChatScroll(3)
	assert_int(int(_ui.ChatScrollOffset)).is_equal(3)
	assert_str(str(_ui.StatusFeedText(9))).is_equal("Chat line 11")

	# Closing chat resets scroll offset back to 0.
	_ui.CloseChatSilent()
	assert_int(int(_ui.ChatScrollOffset)).is_equal(0)
	assert_int(int(_ui.StatusFeedCount)).is_equal(0)


func test_submit_chat_adds_player_message() -> void:
	_ui.ClearChatMonitor()
	_ui.OpenChat()
	_ui.ChatInputText = "Hello Terraria3D"
	_ui.SubmitChatInput()
	await get_tree().process_frame

	assert_bool(bool(_ui.ChatOpen)).is_false()
	assert_int(int(_ui.StatusFeedCount)).is_equal(1)
	assert_str(str(_ui.StatusFeedText(0))).contains("Hello Terraria3D")
