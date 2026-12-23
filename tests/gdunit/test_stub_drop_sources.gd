extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DROP-SOURCES-ZOMBIE-GOLEM-MIMIC:
# Vanilla ItemDropDatabase MobiusStrip 1/6 from Golem (non-expert) and 1/6 from
# GolemBossBag; accessory grants whipRangeMultiplier +0.1. OuroborosRing inherits it.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0006) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func test_mobius_strip_whip_range_and_golem_bag_source() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var base_range := float(player.WhipRangeMultiplier)
	_close(base_range, 1.0, "Base whip range")
	player.ClearMainInventory()
	player.GiveItem("MobiusStrip", 1)
	assert_bool(player.EquipAccessory("MobiusStrip")).override_failure_message(
		"MobiusStrip should equip as accessory").is_true()
	_close(float(player.WhipRangeMultiplier), base_range + 0.1, "MobiusStrip whip range")
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	player.GiveItem("OuroborosRing", 1)
	assert_bool(player.EquipAccessory("OuroborosRing")).override_failure_message(
		"OuroborosRing should equip as accessory").is_true()
	_close(float(player.WhipRangeMultiplier), base_range + 0.1, "OuroborosRing inherited MobiusStrip whip range")
	player.SpecialEquip.ClearAccessoriesForTest()

	# Vanilla Player.OpenBossBag case 3329: 1/6 Mobius Strip. Seeded so deterministic.
	seed(20261223)
	var found := false
	for _i in range(240):
		player.ClearMainInventory()
		player.GiveItem("GolemBossBag", 1)
		assert_bool(player.SelectItemById("GolemBossBag")).override_failure_message(
			"Could not select GolemBossBag").is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		if int(player.CountInventoryItem("MobiusStrip")) > 0:
			found = true
			break
	assert_bool(found).override_failure_message(
		"GolemBossBag never granted MobiusStrip in 240 seeded opens (vanilla 1/6)").is_true()
	await Helper.dispose_world(self, world)
