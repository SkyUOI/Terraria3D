extends GdUnitTestSuite

const MAIN_SCENE_PATH := "res://src/main.tscn"

var _world: Node = null
var _player: CharacterBody3D = null
var _ui: Control = null


func before_test() -> void:
	_world = load(MAIN_SCENE_PATH).instantiate()
	get_tree().root.add_child(_world)
	await get_tree().process_frame
	await get_tree().process_frame
	_player = _world.get_node("Player")
	_ui = _world.get_node("MainGameUI")
	if _world.has_node("SpawnManager/SpawnTimer"):
		_world.get_node("SpawnManager/SpawnTimer").stop()
	_ui.SetCommandPersistenceForTest(false)


func after_test() -> void:
	if _world != null and is_instance_valid(_world):
		_world.queue_free()
	_world = null
	_player = null
	_ui = null
	await get_tree().process_frame


func test_item_heal_godmode_and_buff_commands() -> void:
	_ui.ClearChatMonitor()

	# /i alias spawns item into inventory
	var before_torch: int = _player.CountInventoryItem("Torch")
	assert_bool(bool(_ui.ExecuteCommand("/i Torch 15"))).is_true()
	assert_int(_player.CountInventoryItem("Torch")).is_equal(before_torch + 15)

	# /heal restores health and mana
	_player.Health = 10
	_player.Mana = 0
	assert_bool(bool(_ui.ExecuteCommand("/heal"))).is_true()
	assert_int(int(_player.Health)).is_equal(int(_player.EffectiveMaxHealth))
	assert_int(int(_player.Mana)).is_equal(int(_player.EffectiveMaxMana))

	# /god toggles godmode on and off
	var start_god := bool(_player.Godmode)
	assert_bool(bool(_ui.ExecuteCommand("/god"))).is_true()
	assert_bool(bool(_player.Godmode)).is_equal(not start_god)
	assert_bool(bool(_ui.ExecuteCommand("!godmode"))).is_true()
	assert_bool(bool(_player.Godmode)).is_equal(start_god)

	# /buff supports vanilla numeric Buff ID (2 = Regeneration) and /clearbuffs clears it
	assert_bool(bool(_ui.ExecuteCommand("/buff 2 120"))).is_true()
	assert_bool(bool(_player.HasBuff("Regeneration"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/clearbuffs"))).is_true()
	assert_bool(bool(_player.HasBuff("Regeneration"))).is_false()


func test_teleport_warp_pos_and_social_commands() -> void:
	_ui.ClearChatMonitor()

	# /tppos moves player to requested 3D voxel coordinates
	assert_bool(bool(_ui.ExecuteCommand("/tppos 20 80 -10"))).is_true()
	assert_float(_player.global_position.x).is_equal_approx(10.25, 0.5)
	assert_float(_player.global_position.y).is_equal_approx(40.0, 0.5)
	assert_float(_player.global_position.z).is_equal_approx(-4.75, 0.5)

	# /warp add, /tppos away, /warp <name> returns to exact saved position
	var saved_pos := _player.global_position
	assert_bool(bool(_ui.ExecuteCommand("/warp add testbase"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/tppos 0 90 0"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/warp testbase"))).is_true()
	assert_float(_player.global_position.distance_to(saved_pos)).is_less(0.2)
	assert_bool(bool(_ui.ExecuteCommand("/warp del testbase"))).is_true()

	# /help, /who, /pos, /roll, /rps, /me, /nick all succeed and emit chat output
	_ui.ClearChatMonitor()
	assert_bool(bool(_ui.ExecuteCommand("/help"))).is_true()
	assert_int(int(_ui.StatusFeedCount)).is_greater(1)
	assert_bool(bool(_ui.ExecuteCommand("/who"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/pos"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/roll"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/rps"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/nick HeroTester"))).is_true()
	assert_str(str(_player.PlayerName)).is_equal("HeroTester")

	# Tab completion resolves partial command names
	assert_str(str(_ui.CompleteCommandInput("/godm"))).is_equal("/godmode ")
