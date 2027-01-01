extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CHEST-DUNGEON-EIGHT-STYLE-ROTATION:
# WorldGen.GetDungeonLootAndChestStyle cycles dungeonLootStyle 0..7:
# 0 Muramasa, 1 CobaltShield, 2 AquaScepter (BubbleGun in Remix), 3 BlueMoon,
# 4 MagicMissile, 5 Valor, 6 GoldenKey (chestStyle 0 unlocked Gold Chest),
# 7 Handgun. The compressed 3-wing dungeon now exposes eight regular chest slots
# (keys Dungeon/DungeonStyle1/DungeonStyle2/DungeonPink/DungeonGreen/
# DungeonStyle5/DungeonKeyChest/DungeonStyle7) matching the cycle in order.
# Vanilla WaterBolt still drops from breakable Books tile 50 frameX=90 (style 5)
# on the Blue vault table, not from a fixed chest entry.

const STYLE_KEYS := [
	"Dungeon", "DungeonStyle1", "DungeonStyle2", "DungeonPink",
	"DungeonGreen", "DungeonStyle5", "DungeonKeyChest", "DungeonStyle7",
]
const STYLE_PRIMARIES := [
	"Muramasa", "CobaltShield", "AquaScepter", "BlueMoon",
	"MagicMissile", "Valor", "GoldenKey", "Handgun",
]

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

func _picked_primary(chest) -> String:
	var found := ""
	for item_id in STYLE_PRIMARIES:
		if int(chest.CountItem(str(item_id))) > 0:
			assert_str(found).override_failure_message(
				"%s contains multiple style primaries (%s and %s)" % [
					str(chest.ChestKey), found, str(item_id)]).is_empty()
			found = str(item_id)
	return found

func _assert_chest_grounded(world: Node, chest, label: String) -> void:
	var vp: Vector3i = chest.VoxelPos
	var probe := VoxelBuffer.new()
	probe.create(2, 3, 2)
	world.Terrain.generator.generate_block(probe, vp - Vector3i(0, 1, 0), 0)
	for dz in 2:
		for dx in 2:
			assert_int(int(probe.get_voxel(dx, 0, dz))).override_failure_message(
				"%s support at %s" % [label, str(vp + Vector3i(dx, -1, dz))]).is_greater(0)
			assert_int(int(probe.get_voxel(dx, 1, dz))).override_failure_message(
				"%s lower cell at %s" % [label, str(vp + Vector3i(dx, 0, dz))]).is_equal(0)
			assert_int(int(probe.get_voxel(dx, 2, dz))).override_failure_message(
				"%s upper cell at %s" % [label, str(vp + Vector3i(dx, 1, dz))]).is_equal(0)

func test_dungeon_eight_style_rotation_and_locked_key_chest() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var chests := _find_chests()
	for style in range(8):
		var key: String = STYLE_KEYS[style]
		var expected: String = STYLE_PRIMARIES[style]
		assert_bool(chests.has(key)).override_failure_message("Missing dungeon chest " + key).is_true()
		if not chests.has(key):
			continue
		var chest = chests[key]
		assert_str(str(world.DungeonChestPrimaryForStyleForTest(style))).override_failure_message(
			"style helper %d" % style).is_equal(expected)
		var picked := _picked_primary(chest)
		assert_str(picked).override_failure_message(
			"%s style %d primary %s != vanilla style primary %s" % [key, style, picked, expected]).is_equal(expected)
		for other in STYLE_PRIMARIES:
			if str(other) == expected:
				continue
			assert_int(int(chest.CountItem(str(other)))).override_failure_message(
				"%s should not contain pooled extra primary %s" % [key, str(other)]).is_equal(0)
		assert_bool(chest.IsLocked).override_failure_message(
			"%s lock mismatch for style %d" % [key, style]).is_equal(style != 6)
		if style != 6:
			assert_str(str(chest.LockedKeyItemId)).override_failure_message(
				"%s should require GoldenKey" % key).is_equal("GoldenKey")
		else:
			assert_str(str(chest.LockedKeyItemId)).override_failure_message(
				"DungeonKeyChest style 6 must be the unlocked Gold Chest").is_empty()
		_assert_chest_grounded(world, chest, key)

	# Style 6 (WorldGen chestStyle 0) is the locked dungeon chest key source: open it
	# without any key and confirm the GoldenKey primary is present.
	var key_chest = chests.get("DungeonKeyChest")
	if key_chest != null:
		player.ClearMainInventory()
		assert_bool(world.MainGameUi.OpenChest(key_chest)).override_failure_message(
			"DungeonKeyChest must open without a key").is_true()
		assert_bool(key_chest.IsOpen).is_true()
		world.MainGameUi.SetPlayerInventoryOpen(false)
		assert_int(key_chest.CountItem("GoldenKey")).is_equal(1)

	var dungeon = chests.get("Dungeon")
	var pink = chests.get("DungeonPink")
	var green = chests.get("DungeonGreen")
	if dungeon != null:
		assert_int(int(dungeon.CountItem("WaterBolt"))).override_failure_message(
			"Dungeon chest must not hardcode WaterBolt").is_equal(0)
		assert_int(int(dungeon.CountItem("ShadowKey"))).override_failure_message(
			"Dungeon chest must keep ShadowKey").is_equal(1)
		assert_int(int(dungeon.CountItem("Bone"))).override_failure_message(
			"Dungeon chest must keep vanilla Bone count").is_equal(25)
		assert_int(int(dungeon.CountItem("HealingPotion"))).override_failure_message(
			"Dungeon chest must keep vanilla HealingPotion count").is_equal(4)
		assert_int(int(dungeon.CountItem("GoldCoin"))).override_failure_message(
			"Dungeon chest must keep vanilla GoldCoin count").is_equal(6)
	if pink != null:
		assert_int(int(pink.CountItem("Bone"))).is_equal(20)
		assert_int(int(pink.CountItem("HealingPotion"))).is_equal(3)
		assert_int(int(pink.CountItem("GoldCoin"))).is_equal(5)
	if green != null:
		assert_int(int(green.CountItem("Bone"))).is_equal(20)
		assert_int(int(green.CountItem("RecallPotion"))).is_equal(3)
		assert_int(int(green.CountItem("GoldCoin"))).is_equal(6)

	var waterbolt_books: Array = []
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WaterBoltBook":
			waterbolt_books.append(node)
	assert_int(waterbolt_books.size()).override_failure_message(
		"Compressed Dungeon must place one breakable WaterBoltBook").is_equal(1)
	await Helper.dispose_world(self, world)
