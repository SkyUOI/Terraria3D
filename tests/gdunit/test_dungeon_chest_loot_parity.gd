extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-DUNGEON-CHEST-LOOT-VANILLA-SOURCES:
# - Vanilla WaterBolt comes from Dungeon Books tile 50 frameX=90 (style 5, tile 707),
#   not a fixed Dungeon chest entry; the compressed dungeon places a breakable
#   WaterBoltBook on the Blue vault table and each outer Dungeon floor.
# - The 3 catacomb Gold Chests carry one primary from the vanilla dungeon pool,
#   including MagicMissile in the Green wing pool, and match the shared seed helper.
# - Vanilla WorldGen.GetDungeonLootAndChestStyle: 155 Muramasa, 156 CobaltShield,
#   157 AquaScepter, 163 BlueMoon, 113 MagicMissile, 3317 Valor, 327 GoldenKey, 164 Handgun.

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

func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map

func _single_primary_check(chest, allowed: Array, label: String) -> void:
	var found: Array = []
	for item_id in allowed:
		if int(chest.CountItem(str(item_id))) > 0:
			found.append(str(item_id))
	assert_int(found.size()).override_failure_message(
		"%s primary count %d (%s), expected exactly one from %s" % [label, found.size(), str(found), str(allowed)]).is_equal(1)

func test_dungeon_chests_restore_water_bolt_and_include_magic_missile_source() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var chests := _find_chests()
	for key in ["Dungeon", "DungeonPink", "DungeonGreen"]:
		assert_bool(chests.has(key)).override_failure_message("Missing chest " + key).is_true()
	if not (chests.has("Dungeon") and chests.has("DungeonPink") and chests.has("DungeonGreen")):
		await Helper.dispose_world(self, world)
		return

	var dungeon = chests["Dungeon"]
	var pink = chests["DungeonPink"]
	var green = chests["DungeonGreen"]
	var wing0 := ["Muramasa", "CobaltShield", "AquaScepter"]
	var wing1 := ["BlueMoon", "Handgun", "Valor"]
	var wing2 := ["CobaltShield", "AquaScepter", "Muramasa", "MagicMissile"]

	# WaterBolt source moved from a fixed chest entry to the breakable Books tile 50
	# style 5 (WaterBoltBook) placed on the Blue vault table.
	assert_int(int(dungeon.CountItem("WaterBolt"))).override_failure_message(
		"Dungeon chest must not hardcode WaterBolt").is_equal(0)
	var waterbolt_books: Array = []
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WaterBoltBook":
			waterbolt_books.append(node)
	assert_int(waterbolt_books.size()).override_failure_message(
		"Compressed Dungeon must place one breakable WaterBoltBook").is_equal(1)
	assert_int(int(dungeon.CountItem("ShadowKey"))).override_failure_message(
		"Dungeon chest must keep ShadowKey").is_equal(1)
	assert_int(int(dungeon.CountItem("Bone"))).override_failure_message(
		"Dungeon chest must keep vanilla Bone count").is_equal(25)
	assert_int(int(dungeon.CountItem("HealingPotion"))).override_failure_message(
		"Dungeon chest must keep vanilla HealingPotion count").is_equal(4)
	assert_int(int(dungeon.CountItem("GoldCoin"))).override_failure_message(
		"Dungeon chest must keep vanilla GoldCoin count").is_equal(6)

	# Each wing has exactly one primary from its pool and matches the shared seed helper.
	_single_primary_check(dungeon, wing0, "Dungeon")
	_single_primary_check(pink, wing1, "DungeonPink")
	_single_primary_check(green, wing2, "DungeonGreen")
	var seed := int(world.WorldSeed)
	for spec in [[dungeon, wing0, 0, "Dungeon"], [pink, wing1, 1, "DungeonPink"], [green, wing2, 2, "DungeonGreen"]]:
		var chest = spec[0]
		var allowed: Array = spec[1]
		var wing := int(spec[2])
		var picked := ""
		for item_id in allowed:
			if int(chest.CountItem(str(item_id))) > 0:
				picked = str(item_id)
				break
		assert_str(picked).override_failure_message(
			"%s picked %s, not in %s" % [str(spec[3]), picked, str(allowed)]).is_not_empty()
		assert_str(picked).override_failure_message(
			"%s runtime pick %s != seed helper %s" % [str(spec[3]), picked, str(world.DungeonChestPrimaryForTest(seed, wing))]).is_equal(
				str(world.DungeonChestPrimaryForTest(seed, wing)))

	# Shared helper exposes MagicMissile for selectable seeds (seed 7 -> Green wing style 4).
	assert_str(str(world.DungeonChestPrimaryForTest(7, 2))).override_failure_message(
		"Seed 7 Green wing should select MagicMissile").is_equal("MagicMissile")
	await Helper.dispose_world(self, world)
