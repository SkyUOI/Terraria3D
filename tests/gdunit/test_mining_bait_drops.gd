extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-KILLTILE-DROPBAIT runtime coverage:
# - cutting tile 3 plants rolls Worm/Grasshopper with deterministic overrides
# - gold luck roll converts Worm -> GoldWorm and Grasshopper -> GoldGrasshopper
# - population caps suppress extra bait critters
# - tile 62/61 crawlers select Grubby/Sluggy/Buggy and scaled 1.25 denominator
# - tile 637 AshPlants spawns HellButterfly/Lavafly and FlowerBoots + flower frame boosts 10000x
# - active Graveyard zone replaces Worm with Maggot and skips the gold critter roll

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
	world.get_node("SpawnManager").set_physics_process(false)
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.PlantSeedRollOverrideForTest = 1
	player.LuckyCloverRollOverrideForTest = 1
	player.VineCordageRollOverrideForTest = 1
	player.BaitWormRollOverrideForTest = 1
	player.BaitGrasshopperRollOverrideForTest = 1
	player.BaitCrawlerRollOverrideForTest = 1
	player.BaitAshCritterRollOverrideForTest = 1
	player.BaitCrawlerSluggyRollForTest = 1
	player.BaitCrawlerBuggyRollForTest = 1
	player.BaitAshSubtypeRollForTest = 1
	player.BaitGoldRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_critters() -> void:
	for group in ["ambient_critters", "graveyard_critters"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _critters_of(type_id: String) -> Array:
	var result := []
	for group in ["ambient_critters", "graveyard_critters"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
				result.append(node)
	return result

func _all_critters() -> Array:
	var result := []
	for group in ["ambient_critters", "graveyard_critters"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				result.append(node)
	return result

func _place_plant(tool, model: int, cell: Vector3i) -> void:
	tool.set_voxel(cell, model)

func _cut_plant(player: CharacterBody3D, world: Node, tool, cell: Vector3i, block_id: String) -> bool:
	_place_plant(tool, int(world.GetBlockModel(block_id)), cell)
	return player.HitVoxelWithTool(cell, "Picksaw")

func test_plant_bait_spawns_worm_grasshopper_gold_caps_crawlers_and_ash_bugs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 18, 10)
	for x in range(-2, 12):
		for y in range(-1, 6):
			for z in range(-2, 3):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await _clear_critters()
	player.ClearMainInventory()

	# 1. TallGrass tile 3: Worm 1/400 + Grasshopper 1/100, forced worm spawn.
	player.BaitWormRollOverrideForTest = 0
	player.BaitGrasshopperRollOverrideForTest = 1
	player.BaitGoldRollOverrideForTest = 1
	var cell := origin
	assert_bool(await _cut_plant(player, world, tool, cell, "TallGrass")).is_true()
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(400)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(100)
	var worms := _critters_of("Worm")
	assert_int(worms.size()).override_failure_message(
		"TallGrass worm roll should spawn one Worm critter").is_equal(1)
	if worms.size() == 1:
		assert_object(worms[0].get_node_or_null("Critter3dModel")).is_not_null()
		assert_bool(float(worms[0].velocity.y) > 0.0).override_failure_message(
			"KillTile_DropBait spawn should receive a vanilla upward hop velocity").is_true()
	await _clear_critters()

	# 2. Gold luck roll converts the spawned worm into GoldWorm (luck roll only on success).
	player.BaitGoldRollOverrideForTest = 0
	cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, cell, "TallGrass")).is_true()
	assert_int(_critters_of("GoldWorm").size()).override_failure_message(
		"gold RollLuck(400)==0 should replace Worm with GoldWorm").is_equal(1)
	await _clear_critters()

	# 3. Grasshopper 1/100 and GoldGrasshopper replacement.
	player.BaitWormRollOverrideForTest = 1
	player.BaitGrasshopperRollOverrideForTest = 0
	player.BaitGoldRollOverrideForTest = 1
	cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, cell, "TallGrass")).is_true()
	assert_int(_critters_of("Grasshopper").size()).is_equal(1)
	await _clear_critters()
	player.BaitGoldRollOverrideForTest = 0
	cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, cell, "TallGrass")).is_true()
	assert_int(_critters_of("GoldGrasshopper").size()).is_equal(1)
	await _clear_critters()

	# 4. Pop cap 5: five live Worms suppress any further worm roll.
	player.BaitGoldRollOverrideForTest = 1
	for i in range(5):
		var spawned = world.SpawnManager.SpawnAmbientCritterForTest(
			"Worm", player.global_position + Vector3(2.0 + i * 0.2, 1.0, 0.0))
		assert_object(spawned).is_not_null()
	player.BaitWormRollOverrideForTest = 0
	cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, cell, "TallGrass")).is_true()
	assert_int(_critters_of("Worm").size()).override_failure_message(
		"five existing Worms should cap KillTile_DropBait spawning").is_equal(5)
	await _clear_critters()

	# 5. FlowerBoots + flower frame boosts denominators 10000x and frame detection works.
	var model_yellow := int(world.GetBlockModel("YellowMarigold"))
	assert_bool(player.IsBaitFlowerFrameForTest("YellowMarigold", model_yellow)).is_true()
	assert_bool(player.IsBaitFlowerFrameForTest("TallGrass", int(world.GetBlockModel("TallGrass")))).is_false()
	player.BaitWormRollOverrideForTest = 1
	player.BaitGrasshopperRollOverrideForTest = 1
	player.GiveItem("FlowerBoots", 1)
	assert_bool(player.EquipAccessory("FlowerBoots")).is_true()
	cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, cell, "YellowMarigold")).is_true()
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(4_000_000)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(1_000_000)

	# 6. Crawler subtype rolls and 1.25 scaled denominator on tile 62 / tile 61.
	player.BaitGoldRollOverrideForTest = 1
	var crawler_cell := origin + Vector3i(0, 3, 0)
	player.BaitCrawlerRollOverrideForTest = 0
	player.BaitCrawlerSluggyRollForTest = 1
	player.BaitCrawlerBuggyRollForTest = 1
	assert_bool(await _cut_plant(player, world, tool, crawler_cell, "JungleVines")).is_true()
	assert_int(int(player.LastBaitCrawlerDenominatorForTest)).is_equal(312)
	assert_int(_critters_of("Grubby").size()).is_equal(1)
	await _clear_critters()
	player.BaitCrawlerSluggyRollForTest = 0
	player.BaitCrawlerBuggyRollForTest = 1
	crawler_cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, crawler_cell, "JungleVines")).is_true()
	assert_int(_critters_of("Sluggy").size()).is_equal(1)
	await _clear_critters()
	player.BaitCrawlerSluggyRollForTest = 1
	player.BaitCrawlerBuggyRollForTest = 0
	crawler_cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, crawler_cell, "JungleVines")).is_true()
	assert_int(_critters_of("Buggy").size()).is_equal(1)
	await _clear_critters()
	# JungleRose tile 61 is frameX>=108: FlowerBoots multiplies 80 -> 600,000 then *1.25.
	player.BaitCrawlerRollOverrideForTest = 1
	crawler_cell += Vector3i(2, 0, 0)
	assert_bool(await _cut_plant(player, world, tool, crawler_cell, "JungleRose")).is_true()
	assert_int(int(player.LastBaitCrawlerDenominatorForTest)).is_equal(1_000_000)

	# 7. AshPlants tile 637: frame 6 + FlowerBoots boosts 100 -> 1,000,000 and rolls Ash bugs.
	var ash0 := int(world.GetBlockModel("AshPlants"))
	var ash6: int = int(player.AshPlantModelForTest(6))
	assert_int(ash6).is_greater(0)
	assert_bool(player.IsBaitFlowerFrameForTest("AshPlants", ash0)).is_false()
	assert_bool(player.IsBaitFlowerFrameForTest("AshPlants", ash6)).is_true()
	player.BaitAshCritterRollOverrideForTest = 0
	player.BaitAshSubtypeRollForTest = 1
	var ash_cell := origin + Vector3i(0, 5, 0)
	tool.set_voxel(ash_cell, ash0)
	assert_bool(player.HitVoxelWithTool(ash_cell, "Picksaw")).is_true()
	assert_int(int(player.LastBaitAshCritterDenominatorForTest)).is_equal(100)
	assert_int(_critters_of("HellButterfly").size()).is_equal(1)
	await _clear_critters()
	player.BaitAshSubtypeRollForTest = 0
	ash_cell += Vector3i(2, 0, 0)
	tool.set_voxel(ash_cell, ash6)
	assert_bool(player.HitVoxelWithTool(ash_cell, "Picksaw")).is_true()
	assert_int(int(player.LastBaitAshCritterDenominatorForTest)).is_equal(1_000_000)
	assert_int(_critters_of("Lavafly").size()).is_equal(1)
	await _clear_critters()

	# 8. Non-bait plant tile 52 Vines never spawns a critter even with all rolls forced to 0.
	player.BaitWormRollOverrideForTest = 0
	player.BaitGrasshopperRollOverrideForTest = 0
	player.BaitCrawlerRollOverrideForTest = 0
	player.BaitAshCritterRollOverrideForTest = 0
	var vine_cell := origin + Vector3i(4, 3, 0)
	assert_bool(await _cut_plant(player, world, tool, vine_cell, "Vines")).is_true()
	assert_int(_all_critters().size()).override_failure_message(
		"Vines tile 52 must not run KillTile_DropBait critter rolls").is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)


func test_graveyard_plant_bait_spawns_maggot_without_gold_roll() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 5, -10)
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(origin.x - 2, origin.x + 32):
		for z in range(origin.z - 1, origin.z + 2):
			tool.set_voxel(Vector3i(x, origin.y - 1, z), stone)
			for y in range(0, 8):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Sunflower":
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	# Seven 2x2 tombstones = 28 tombstone tiles -> vanilla Graveyard threshold 28.
	var tombstones := ["Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone", "Obelisk", "RichGravestone1"]
	for i in range(tombstones.size()):
		player.ClearMainInventory()
		player.GiveItem(str(tombstones[i]), 1)
		assert_bool(player.SelectItemById(str(tombstones[i]))).is_true()
		assert_bool(player.PlaceSelectedBlockAt(origin + Vector3i(i * 2, 0, 0))).override_failure_message(
			"Could not place graveyard tombstone %d" % i).is_true()
	world.Graveyard.RefreshNow()
	assert_bool(bool(world.Graveyard.ZoneActive)).override_failure_message(
		"seven tombstones must activate ZoneGraveyard").is_true()
	assert_bool(player.IsInGraveyardZone()).is_true()

	# Even with gold RollLuck forced to 0, graveyard DropBait picks Maggot (NPC 606)
	# instead of checking the gold worm replacement (num7 == 357 only).
	await _clear_critters()
	player.ClearMainInventory()
	player.BaitWormRollOverrideForTest = 0
	player.BaitGrasshopperRollOverrideForTest = 1
	player.BaitGoldRollOverrideForTest = 0
	var plant_cell := origin + Vector3i(20, 2, 0)
	assert_bool(await _cut_plant(player, world, tool, plant_cell, "TallGrass")).is_true()
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(400)
	assert_int(_critters_of("Worm").size()).override_failure_message(
		"Graveyard TallGrass must not spawn a regular Worm").is_equal(0)
	assert_int(_critters_of("GoldWorm").size()).override_failure_message(
		"Graveyard Maggot branch must skip gold RollLuck replacement").is_equal(0)
	var maggots := _critters_of("Maggot")
	assert_int(maggots.size()).override_failure_message(
		"Graveyard TallGrass DropBait must spawn one Maggot").is_equal(1)
	if maggots.size() == 1:
		assert_object(maggots[0].get_node_or_null("Critter3dModel")).is_not_null()
		assert_bool(bool(world.WorldEvents.HasBestiarySighted("Maggot"))).override_failure_message(
			"spawned Maggot should record Bestiary sighting").is_true()

	tool = null
	await Helper.dispose_world(self, world)
