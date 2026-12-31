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
	_ui.SetCommandPersistenceForTest(false)


func after_test() -> void:
	if _world != null and is_instance_valid(_world):
		_world.queue_free()
	_world = null
	_ui = null
	await get_tree().process_frame


func test_time_weather_events_and_modes() -> void:
	assert_bool(bool(_ui.ExecuteCommand("/time night"))).is_true()
	assert_bool(bool(_world.DayCycleNode.IsNight)).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/time noon"))).is_true()
	assert_bool(bool(_world.DayCycleNode.IsNight)).is_false()

	assert_bool(bool(_ui.ExecuteCommand("/rain on"))).is_true()
	assert_bool(bool(_world.WorldEvents.IsRaining)).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/rain off"))).is_true()
	assert_bool(bool(_world.WorldEvents.IsRaining)).is_false()

	assert_bool(bool(_ui.ExecuteCommand("/bloodmoon on"))).is_true()
	assert_bool(bool(_world.WorldEvents.IsBloodMoon)).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/bloodmoon off"))).is_true()
	assert_bool(bool(_world.WorldEvents.IsBloodMoon)).is_false()

	assert_bool(bool(_ui.ExecuteCommand("/eclipse on"))).is_true()
	assert_bool(bool(_world.WorldEvents.IsSolarEclipse)).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/eclipse off"))).is_true()

	# Vanilla Main.StartInvasion requires an active player with at least 200 max life.
	_world.Player.HealthMax = 400
	_world.Player.Health = 400
	assert_bool(bool(_ui.ExecuteCommand("/invade goblin"))).is_true()
	assert_str(str(_world.WorldEvents.ActiveInvasion)).is_equal("GoblinArmy")
	assert_bool(bool(_ui.ExecuteCommand("/invade stop"))).is_true()
	assert_str(str(_world.WorldEvents.ActiveInvasion)).is_empty()

	assert_bool(bool(_ui.ExecuteCommand("/worldmode master"))).is_true()
	assert_str(str(_world.WorldDifficulty)).is_equal("Master")
	assert_bool(bool(_ui.ExecuteCommand("/hardmode on"))).is_true()
	assert_bool(bool(_world.IsHardmode)).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/worldinfo"))).is_true()


func test_spawnmob_spawnboss_butcher_and_spawn_tuning() -> void:
	assert_bool(bool(_ui.ExecuteCommand("/maxspawns 25"))).is_true()
	assert_int(int(_world.SpawnManager.MaxSpawns)).is_equal(25)
	assert_bool(bool(_ui.ExecuteCommand("/spawnrate 1.5"))).is_true()
	assert_float(float(_world.SpawnManager.SpawnInterval)).is_equal_approx(1.5, 0.05)

	assert_bool(bool(_ui.ExecuteCommand("/spawnboss ks 1"))).is_true()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_greater_equal(1)

	assert_bool(bool(_ui.ExecuteCommand("/butcher"))).is_true()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_equal(0)

	assert_bool(bool(_ui.ExecuteCommand("/renamenpc Guide BobTheGuide"))).is_true()
	var renamed := false
	for npc in get_tree().get_nodes_in_group("npc"):
		if str(npc.TypeId) == "Guide" and npc.has_meta("tshock_given_name") and str(npc.get_meta("tshock_given_name")) == "BobTheGuide":
			renamed = true
	assert_bool(renamed).is_true()
