class_name TestPlaythroughPrehardmode
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# End-to-end pre-Hardmode playthrough regression (QA-PLAYTHROUGH-PREHARDMODE):
# 1. Surface start: starter tools, chopping natural trees, mining natural ground,
#    crafting a WorkBench-tier furniture set from gathered Wood, building an enclosed
#    house with background walls/furniture/door, and moving the Guide in (saved state).
# 2. Underground exploration: natural cave depth detection, mining natural ore with
#    the starter CopperPickaxe, and opening/looting the guaranteed underground chest.
# 3. Progression: summoning and defeating every pre-Hardmode progression boss via
#    its vanilla summon item, travelling to the Underworld, summoning Wall of Flesh
#    with Guide Voodoo Doll, defeating it to unlock Hardmode and applying the
#    Hardmode V-strip conversion to loaded terrain.

var _world: Node
var _player: CharacterBody3D
var _ui: Control


func _spawn_world(minutes: float = 600.0) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(minutes)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	_world = world
	_player = player
	_ui = ui
	return [world, player, ui]


func _set_biome_patch(world: Node, player: CharacterBody3D, block_id: String, model: int) -> void:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				tool.set_voxel(center + Vector3i(dx, dy, dz), model)
	await get_tree().physics_frame
	await get_tree().process_frame


func _clear_biome_patch(world: Node, player: CharacterBody3D) -> void:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				tool.set_voxel(center + Vector3i(dx, dy, dz), 0)
	await get_tree().physics_frame
	await get_tree().process_frame


func _player_voxel(player: CharacterBody3D) -> Vector3i:
	return Vector3i(
		int(floor(player.global_position.x / 0.5)),
		int(floor(player.global_position.y / 0.5)),
		int(floor(player.global_position.z / 0.5)))


func _find_tree_bases(world: Node, max_count: int = 4) -> Array:
	var tool = world.Terrain.get_voxel_tool()
	var result: Array = []
	var used_columns := {}
	for r in range(7, 40):
		for x in range(-r, r + 1):
			for z in range(-r, r + 1):
				if abs(x) != r and abs(z) != r:
					continue
				if abs(x) < 7 and abs(z) < 7:
					continue
				var key := Vector2i(x, z)
				if used_columns.has(key):
					continue
				var base_y := -1
				for y in range(28, 92):
					var cell := Vector3i(x, y, z)
					if int(tool.get_voxel(cell)) == 0:
						continue
					if str(world.GetVoxelBlockId(cell)) != "Trunk":
						continue
					# Lowest trunk cell in this column (below is ground or a root cell).
					base_y = y
					break
				if base_y >= 0:
					used_columns[key] = true
					result.append(Vector3i(x, base_y, z))
					if result.size() >= max_count:
						return result
	return result


func _find_solid_surface_cell(world: Node, around: Vector3i) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(2, 10):
		for dz in range(-4, 5):
			var x := around.x + dx
			var z := around.z + dz
			for y in range(around.y + 2, around.y - 12, -1):
				var cell := Vector3i(x, y, z)
				if int(tool.get_voxel(cell)) == 0:
					continue
				var id := str(world.GetVoxelBlockId(cell))
				if id in ["Grass", "Dirt", "Stone"]:
					return cell
				break
	return Vector3i.ZERO


func _find_cave_cell(world: Node) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	for r in range(6, 40, 2):
		for x in range(-r, r + 1, 2):
			for z in range(-r, r + 1, 2):
				if abs(x) != r and abs(z) != r:
					continue
				var top := -1
				for y in range(92, 2, -1):
					if int(tool.get_voxel(Vector3i(x, y, z))) != 0:
						top = y
						break
				if top < 0:
					continue
				for y in range(top - 8, maxi(2, top - 65), -1):
					var cell := Vector3i(x, y, z)
					if int(tool.get_voxel(cell)) != 0:
						continue
					if int(tool.get_voxel(cell + Vector3i.UP)) != 0:
						continue
					if int(tool.get_voxel(cell + Vector3i.DOWN)) == 0:
						continue
					return cell
	return Vector3i.ZERO


func _find_natural_ore(world: Node) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	var ore_models := [
		int(world.GetBlockModel(str(world.Tier1Ore))),
		int(world.GetBlockModel(str(world.Tier2Ore))),
		int(world.GetBlockModel("CopperOre")),
		int(world.GetBlockModel("TinOre")),
		int(world.GetBlockModel("IronOre")),
		int(world.GetBlockModel("LeadOre")),
	]
	for x in range(-36, 37, 2):
		for z in range(-36, 37, 2):
			for y in range(4, 48, 2):
				var cell := Vector3i(x, y, z)
				var model := int(tool.get_voxel(cell))
				if model > 0 and ore_models.has(model):
					return cell
	return Vector3i.ZERO


func _clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "worm_segment", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null


func _defeat_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	var type_id := str(boss.TypeId)
	if type_id == "BrainOfCthulhu":
		boss.ForceBrainPhase2()
	elif type_id == "EaterOfWorlds":
		for i in range(int(boss.SegmentCount)):
			if boss.IsSegmentAlive(i):
				boss.ForceWormSegmentDamageForTest(i, 999999)
		await get_tree().process_frame
		await get_tree().physics_frame
		return
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame


func test_start_gathering_crafting_housing_and_guide_movein() -> void:
	var holder: Array = await _spawn_world(540.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(world.IsHardmode).override_failure_message("Fresh world should start pre-Hardmode").is_false()
	assert_bool(world.get_node("WorldProgress").PlanHardmodeActive).is_false()
	for starter in ["CopperShortsword", "CopperPickaxe", "CopperAxe"]:
		assert_int(player.CountInventoryItem(starter)).override_failure_message(
			"Starter tool missing: " + starter).is_equal(1)
	assert_bool(player.SelectItemById("CopperAxe")).override_failure_message(
		"Starter CopperAxe must be selectable").is_true()

	# 1. Chop natural surface trees with the starter axe and collect enough Wood for crafting.
	var wood_target := 24
	var chop_attempts := 0
	while player.CountInventoryItem("Wood") < wood_target and chop_attempts < 5:
		var trees := _find_tree_bases(world, 6)
		assert_int(trees.size()).override_failure_message(
			"Expected generated surface trees near spawn").is_greater(0)
		var chopped_any := false
		for base in trees:
			var cell: Vector3i = base
			if int(world.Terrain.get_voxel_tool().get_voxel(cell)) == 0:
				continue
			var before := int(player.CountInventoryItem("Wood"))
			if not player.MineVoxelAt(cell, true):
				continue
			player.CollectAllWorldDropsForTest()
			chop_attempts += 1
			chopped_any = true
			assert_int(player.CountInventoryItem("Wood")).override_failure_message(
				"Chopping a natural tree should add Wood to inventory").is_greater(before)
			if player.CountInventoryItem("Wood") >= wood_target:
				break
		if not chopped_any:
			break
	assert_int(player.CountInventoryItem("Wood")).override_failure_message(
		"Natural tree chopping should gather at least %d Wood, got %d" % [wood_target, player.CountInventoryItem("Wood")]).is_greater_equal(wood_target)

	# 2. Mine natural surface ground with the starter pickaxe.
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	var pcell := _player_voxel(player)
	var ground_cell := _find_solid_surface_cell(world, pcell)
	assert_bool(ground_cell != Vector3i.ZERO).override_failure_message(
		"Expected solid natural ground near spawn").is_true()
	if ground_cell != Vector3i.ZERO:
		var block_id := str(world.GetVoxelBlockId(ground_cell))
		var drop_id := str(world.GetBlockDropItemId(block_id))
		assert_bool(not drop_id.is_empty()).override_failure_message(
			"Natural ground block should have a drop").is_true()
		var drop_before := int(player.CountInventoryItem(drop_id))
		assert_bool(player.MineVoxelAt(ground_cell, false)).override_failure_message(
			"Mining natural ground with pickaxe failed").is_true()
		assert_int(world.GetVoxelModel(ground_cell)).override_failure_message(
			"Mined ground cell should become air").is_equal(0)
		player.CollectAllWorldDropsForTest()
		if not drop_id.is_empty():
			assert_int(int(player.CountInventoryItem(drop_id))).override_failure_message(
				"Mining %s should add %s" % [block_id, drop_id]).is_greater(drop_before)

	# 3. Craft the house furniture set from the harvested Wood and a gathered Gel/Torch recipe.
	player.GiveItem("Gel", 1)
	for recipe in ["WoodenTable", "WoodenChair", "WoodenDoor", "Torch"]:
		assert_bool(player.CraftItem(recipe)).override_failure_message(
			"Crafting %s from gathered materials failed" % recipe).is_true()
	assert_int(player.CountInventoryItem("WoodenTable")).is_equal(1)
	assert_int(player.CountInventoryItem("WoodenChair")).is_equal(1)
	assert_int(player.CountInventoryItem("WoodenDoor")).is_equal(1)
	assert_int(player.CountInventoryItem("Torch")).is_equal(3)

	# 4. Build an enclosed 5x3x4 (60-tile vanilla minimum) room with a door around the player.
	var px := int(floor(player.global_position.x / 0.5))
	var py := int(floor(player.global_position.y / 0.5))
	var pz := int(floor(player.global_position.z / 0.5))
	player.GiveItem("StoneBlock", 200)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	var floor_y := py - 3
	var interior_bottom := py - 2
	var ceiling_y := py + 2
	var door_cell := Vector3i(px + 3, interior_bottom, pz)
	var wall_failures := 0
	for dx in range(-3, 4):
		for dz in range(-2, 3):
			var c := Vector3i(px + dx, floor_y, pz + dz)
			if world.GetVoxelModel(c) == 0 and not player.PlaceSelectedBlockAt(c):
				wall_failures += 1
	for y in range(interior_bottom, ceiling_y + 1):
		for dx in range(-3, 4):
			for dz in range(-2, 3):
				var edge: bool = abs(dx) == 3 or abs(dz) == 2 or y == ceiling_y
				if not edge:
					continue
				var c := Vector3i(px + dx, y, pz + dz)
				if c == door_cell:
					continue
				if world.GetVoxelModel(c) != 0:
					continue
				if not player.PlaceSelectedBlockAt(c):
					wall_failures += 1
	assert_int(wall_failures).override_failure_message(
		"Failed to place %d enclosed room blocks" % wall_failures).is_equal(0)
	# Clear any natural terrain inside the 5x3x4 interior / doorway before furnishing.
	var build_tool = world.Terrain.get_voxel_tool()
	for y in range(interior_bottom, ceiling_y):
		for dx in range(-2, 3):
			for dz in range(-1, 2):
				build_tool.set_voxel(Vector3i(px + dx, y, pz + dz), 0)
	build_tool.set_voxel(door_cell, 0)
	await get_tree().process_frame

	# Open air / incomplete room cannot house an NPC.
	assert_bool(world.CheckHousingNear(player.global_position, 8.0)).override_failure_message(
		"Unfinished room without furniture/walls/door must not count as valid housing").is_false()

	for item_id in ["Torch", "WoodenTable", "WoodenChair", "WoodenDoor"]:
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select crafted " + item_id).is_true()
	var placement := {
		"Torch": Vector3i(px - 2, interior_bottom, pz - 1),
		"WoodenTable": Vector3i(px - 2, interior_bottom, pz + 1),
		"WoodenChair": Vector3i(px + 2, interior_bottom, pz + 1),
		"WoodenDoor": door_cell,
	}
	for item_id in ["Torch", "WoodenTable", "WoodenChair", "WoodenDoor"]:
		assert_bool(player.SelectItemById(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(placement[item_id])).override_failure_message(
			"Failed to place housing item " + item_id).is_true()

	# Background walls are required for vanilla-style NPC housing.
	assert_bool(world.CheckHousingNear(player.global_position, 8.0)).override_failure_message(
		"Room without background walls must not count as valid NPC housing").is_false()
	assert_bool(world.Walls.PlaceWall(Vector3i(px - 3, interior_bottom + 1, pz), Vector3i.RIGHT, "WoodWall")).is_true()
	assert_bool(world.Walls.PlaceWall(Vector3i(px + 3, interior_bottom + 1, pz), Vector3i.LEFT, "StoneWall")).is_true()
	assert_bool(world.Walls.PlaceWall(Vector3i(px, interior_bottom + 1, pz - 2), Vector3i.BACK, "WoodWall")).is_true()
	assert_bool(world.Walls.PlaceWall(Vector3i(px, interior_bottom + 1, pz + 2), Vector3i.FORWARD, "WoodWall")).is_true()
	assert_bool(world.CheckHousingNear(player.global_position, 8.0)).override_failure_message(
		"Enclosed room with walls, background walls, door, light, table and chair should be valid housing").is_true()

	# 5. Guide moves into the valid house and persists HasMovedIn with the world.
	var guide: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Guide":
			guide = npc
			break
	assert_object(guide).override_failure_message("Guide NPC not spawned").is_not_null()
	if guide != null:
		guide.global_position = player.global_position
		guide.HomePosition = guide.global_position
		guide.HasMovedIn = world.CheckHousingNear(guide.global_position, 8.0)
		assert_bool(guide.HasMovedIn).override_failure_message(
			"Guide should be considered moved in within valid housing").is_true()
		world.SaveAllState()
		await get_tree().process_frame
		var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
		assert_bool(FileAccess.file_exists(state_path)).is_true()
		if FileAccess.file_exists(state_path):
			var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
			assert_object(parsed).is_not_null()
			if parsed is Dictionary:
				var npc_states = parsed.get("NpcStates", [])
				var guide_saved := false
				for entry in npc_states:
					if entry is Dictionary and str(entry.get("NpcId", "")) == "Guide" and bool(entry.get("HasMovedIn", false)):
						guide_saved = true
				assert_bool(guide_saved).override_failure_message(
					"world_state.json should persist Guide HasMovedIn=true").is_true()

	await Helper.dispose_world(self, world)


func test_underground_cave_exploration_ore_and_chest_loot() -> void:
	var holder: Array = await _spawn_world(540.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var terrain = world.Terrain

	# 1. Explore a generated natural cave: teleport player into the air pocket and verify depth.
	var cave_cell := _find_cave_cell(world)
	assert_bool(cave_cell != Vector3i.ZERO).override_failure_message(
		"Expected a generated natural cave pocket near spawn").is_true()
	if cave_cell != Vector3i.ZERO:
		player.global_position = terrain.to_global(Vector3(cave_cell.x + 0.5, cave_cell.y + 0.6, cave_cell.z + 0.5))
		player.velocity = Vector3.ZERO
		for _i in range(4):
			await get_tree().process_frame
		assert_int(int(world.DayCycleNode.CurrentDepth)).override_failure_message(
			"Entering a natural underground cave should switch current depth to Underground").is_equal(1)
		assert_bool(world.CheckHousingNear(player.global_position, 8.0)).override_failure_message(
			"Natural cave air pocket must not count as valid housing").is_false()

	# 2. Mine a natural ore vein with the starter CopperPickaxe.
	var ore_cell := _find_natural_ore(world)
	assert_bool(ore_cell != Vector3i.ZERO).override_failure_message(
		"Expected a natural CopperOre/IronOre vein near spawn").is_true()
	if ore_cell != Vector3i.ZERO:
		player.global_position = terrain.to_global(Vector3(ore_cell.x + 0.5, ore_cell.y + 1.5, ore_cell.z + 0.5))
		player.velocity = Vector3.ZERO
		for _i in range(4):
			await get_tree().process_frame
		assert_int(int(world.DayCycleNode.CurrentDepth)).override_failure_message(
			"Player at natural ore depth should be underground").is_greater_equal(1)
		var ore_block := str(world.GetVoxelBlockId(ore_cell))
		var ore_drop := str(world.GetBlockDropItemId(ore_block))
		assert_bool(ore_drop.ends_with("Ore")).override_failure_message(
			"Ore block should drop an ore item, got " + ore_drop).is_true()
		var ore_before := int(player.CountInventoryItem(ore_drop))
		assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
		assert_bool(player.MineVoxelAt(ore_cell, false)).override_failure_message(
			"Mining natural %s with CopperPickaxe failed" % ore_block).is_true()
		assert_int(world.GetVoxelModel(ore_cell)).is_equal(0)
		player.CollectAllWorldDropsForTest()
		assert_int(int(player.CountInventoryItem(ore_drop))).override_failure_message(
			"Mining %s should add %s" % [ore_block, ore_drop]).is_greater(ore_before)

	# 3. Find the guaranteed underground chasm chest for the world's evil biome, enter the chasm,
	#    open it and loot the vanilla reward through the real chest UI/loot flow.
	var progress = world.get_node("WorldProgress")
	var chasm_key := "Crimson" if bool(progress.PlanHasCrimson) and not bool(progress.PlanHasCorruption) else "Shadow"
	var expected_reward := "LifeCrystal" if chasm_key == "Crimson" else "ShadowOrb"
	var chest: Node = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == chasm_key:
			chest = node
			break
	assert_object(chest).override_failure_message(
		"Expected guaranteed underground %s chasm chest" % chasm_key).is_not_null()
	if chest != null:
		player.global_position = chest.global_position + Vector3(0.0, 1.0, 1.4)
		player.velocity = Vector3.ZERO
		for _i in range(4):
			await get_tree().process_frame
		assert_int(int(world.DayCycleNode.CurrentDepth)).override_failure_message(
			"Player at the chasm chest should be underground").is_greater_equal(1)
		var reward_before := int(player.CountInventoryItem(expected_reward))
		ui.OpenChest(chest)
		await get_tree().process_frame
		assert_bool(chest.IsOpen).override_failure_message(
			"Opening the %s chasm chest should animate it open" % chasm_key).is_true()
		assert_bool(ui.PlayerInventoryOpen).override_failure_message(
			"Opening a chest should show the inventory/chest UI").is_true()
		var panel = ui.find_child("VanillaChestLayer", true, false)
		assert_object(panel).override_failure_message("Chest action panel not found").is_not_null()
		if panel != null:
			var actions = panel.get_child(panel.get_child_count() - 1)
			actions.get_child(0).pressed.emit()
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem(expected_reward))).override_failure_message(
			"Looting the %s chasm chest should grant %s" % [chasm_key, expected_reward]).is_equal(reward_before + 1)
		ui.SetPlayerInventoryOpen(false)
		await get_tree().process_frame

	await Helper.dispose_world(self, world)


func test_prehardmode_bosses_underworld_wall_of_flesh_and_hardmode_conversion() -> void:
	var holder: Array = await _spawn_world(180.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos := player.global_position
	var summon_cases := [
		["SlimeCrown", "KingSlime"],
		["SuspiciousLookingEye", "EyeOfCthulhu"],
		["WormFood", "EaterOfWorlds"],
		["BloodySpine", "BrainOfCthulhu"],
		["Abeemination", "QueenBee"],
		["ClothierVoodooDoll", "Skeletron"],
	]
	var biome_blocks := {
		"WormFood": "Ebonstone",
		"BloodySpine": "Crimstone",
		"Abeemination": "JungleGrass",
	}
	for entry in summon_cases:
		var item_id := str(entry[0])
		var type_id := str(entry[1])
		await _clear_bosses()
		var biome_block: String = str(biome_blocks.get(item_id, ""))
		if not biome_block.is_empty():
			await _set_biome_patch(world, player, biome_block, int(world.GetBlockModel(biome_block)))
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select summon item " + item_id).is_true()
		assert_bool(player.CountInventoryItem(item_id) >= 1).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"Summon item should be consumed: " + item_id).is_equal(0)
		var boss := _find_boss(type_id)
		assert_object(boss).override_failure_message(
			"Summon item %s did not spawn %s" % [item_id, type_id]).is_not_null()
		if boss != null:
			await _defeat_boss(boss)
			await get_tree().process_frame
			assert_bool(world.IsBossDefeated(type_id)).override_failure_message(
				"Defeating %s should persist boss-defeated progression" % type_id).is_true()
			assert_bool(world.IsHardmode).override_failure_message(
				"Hardmode must stay locked before Wall of Flesh").is_false()
		if not biome_block.is_empty():
			await _clear_biome_patch(world, player)
	await _clear_bosses()

	# Travel to the Underworld (depth layer 3) and summon Wall of Flesh with Guide Voodoo Doll.
	player.global_position = Vector3(spawn_pos.x, -190.0, spawn_pos.z)
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await get_tree().process_frame
	assert_int(int(world.DayCycleNode.CurrentDepth)).override_failure_message(
		"Player at world Y -190 should be in the Underworld").is_equal(3)
	var wp = world.get_node("WorldProgress")
	assert_bool(wp.HardmodeApplied).is_false()
	player.GiveItem("GuideVoodooDoll", 1)
	assert_bool(player.SelectItemById("GuideVoodooDoll")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("GuideVoodooDoll"))).is_equal(0)
	var wof := _find_boss("WallOfFlesh")
	assert_object(wof).override_failure_message(
		"Guide Voodoo Doll did not summon Wall of Flesh in the Underworld").is_not_null()
	if wof != null:
		assert_int(int(wof.WallOfFleshEyesAlive)).is_equal(2)
		assert_int(int(wof.WallOfFleshHungryAlive)).is_equal(11)
		await _defeat_boss(wof)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(world.IsBossDefeated("WallOfFlesh")).override_failure_message(
			"Defeating Wall of Flesh should record progression").is_true()
		assert_bool(world.IsHardmode).override_failure_message(
			"Defeating Wall of Flesh should unlock Hardmode").is_true()
		# Return to surface spawn so the V-strip cells load, then verify conversion ran.
		player.global_position = spawn_pos
		player.velocity = Vector3.ZERO
		for _i in range(2):
			await get_tree().process_frame
		assert_bool(wp.HardmodeApplied).override_failure_message(
			"WorldProgress should apply Hardmode V-strip after unlock").is_true()
		assert_bool(wp.PlanHardmodeActive).is_true()
		var converted := 0
		for _i in range(120):
			await get_tree().process_frame
			converted = int(wp.HardmodeConvertedCells)
			if converted > 0:
				break
		assert_int(converted).override_failure_message(
			"Hardmode V-strip should convert loaded terrain blocks near spawn").is_greater(0)

	for entry in summon_cases:
		assert_bool(world.IsBossDefeated(str(entry[1]))).override_failure_message(
			"Missing pre-Hardmode boss defeat progression: " + str(entry[1])).is_true()
	assert_bool(world.IsBossDefeated("WallOfFlesh")).is_true()
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
		if parsed is Dictionary:
			assert_bool(bool(parsed.get("IsHardmode", false))).override_failure_message(
				"world_state.json should persist Hardmode after Wall of Flesh").is_true()
			var defeated = parsed.get("DefeatedBosses", [])
			for entry in summon_cases:
				assert_bool(defeated.has(str(entry[1]))).override_failure_message(
					"world_state.json missing defeated boss " + str(entry[1])).is_true()
			assert_bool(defeated.has("WallOfFlesh")).is_true()
	await _clear_bosses()
	await Helper.dispose_world(self, world)
