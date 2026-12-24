extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-WALL-ART-WORLD-SOURCES:
# All 39 remaining paintings/wall decorations are generated on wall faces in
# Dungeon vaults, the Underworld Fortress and the Desert Pyramid, with matching
# wall panels behind their full footprints and pickaxe detachment recovering items.

const EXPECTED_WALL_ART := [
	"WallSkeleton", "HangingSkeleton", "Catacomb", "Sunflowers", "TerrarianGothic", "GuidePicasso",
	"FatherofSomeone", "NurseLisa", "Discover", "OldMiner", "TheMerchant", "CrownoDevoursHisLunch",
	"RareEnchantment", "Outcast", "FairyGuides", "AHorribleNightforAlchemy", "MorningHunt", "CatSword",
	"LizardKing", "BannerOfTheBeast", "PaintingBouldChoices", "PaintingRemix", "Waldo", "Land",
	"FindingGold", "AmericanExplosive", "GloriousNight", "SufficientlyAdvanced", "StrangeGrowth",
	"HappyLittleTree", "StrangeDeadFellows", "Secrets", "Bioluminescence", "Wildflowers", "VikingVoyage",
	"Bifrost", "Heartlands", "ForestTroll", "AuroraBorealis",
]

const FOOTPRINT_2X3 := [
	"Waldo", "Land", "AmericanExplosive", "GloriousNight", "SufficientlyAdvanced", "StrangeGrowth",
	"HappyLittleTree", "StrangeDeadFellows", "Secrets",
]

const FOOTPRINT_3X2 := [
	"FindingGold", "Bioluminescence", "Wildflowers", "VikingVoyage", "Bifrost", "Heartlands",
	"ForestTroll", "AuroraBorealis",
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _footprint(item_id: String) -> Array:
	if item_id == "Catacomb":
		return [4, 3, -1, -1]
	if FOOTPRINT_2X3.has(item_id):
		return [2, 3, 0, -1]
	if FOOTPRINT_3X2.has(item_id):
		return [3, 2, -1, -1]
	return [3, 3, -1, -1]

func _check_generated_footprint(world: Node, air: Vector3i, normal: Vector3i, width: int, height: int, x0: int, y0: int) -> void:
	var across := Vector3i(normal.z, 0, -normal.x)
	var solid := air - normal
	var min_cell := air
	var max_cell := air
	for dx in range(width):
		for dy in range(height):
			var a := air + across * (x0 + dx) + Vector3i.UP * (y0 + dy)
			min_cell = Vector3i(mini(min_cell.x, a.x), mini(min_cell.y, a.y), mini(min_cell.z, a.z))
			max_cell = Vector3i(maxi(max_cell.x, a.x), maxi(max_cell.y, a.y), maxi(max_cell.z, a.z))
	var origin := min_cell - Vector3i(2, 2, 2)
	var size := (max_cell - min_cell) + Vector3i(5, 5, 5)
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	for dx in range(width):
		for dy in range(height):
			var a := air + across * (x0 + dx) + Vector3i.UP * (y0 + dy)
			var b := a - normal
			var la := a - origin
			var lb := b - origin
			assert_int(int(buf.get_voxel(la.x, la.y, la.z, 0))).override_failure_message(
				"wall art air cell not generated air at %s" % str(a)).is_equal(0)
			assert_int(int(buf.get_voxel(lb.x, lb.y, lb.z, 0))).override_failure_message(
				"wall art backing not generated solid at %s" % str(b)).is_greater(0)

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func test_wall_art_sites_have_walls_footprints_and_detach_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var found := {}
	for node in get_tree().get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var id := str(node.ItemId)
			if EXPECTED_WALL_ART.has(id):
				assert_bool(found.has(id)).override_failure_message("Duplicate wall art " + id).is_false()
				found[id] = node
	for id in EXPECTED_WALL_ART:
		assert_bool(found.has(id)).override_failure_message(
			"Missing generated wall art " + str(id)).is_true()
		if not found.has(id):
			continue
		var art: Node = found[id]
		var air: Vector3i = art.VoxelPos
		var normal: Vector3i = art.WallNormal
		assert_bool(normal != Vector3i.ZERO).override_failure_message(
			"%s must be wall-mounted" % str(id)).is_true()
		var fp := _footprint(id)
		var width: int = fp[0]
		var height: int = fp[1]
		var x0: int = fp[2]
		var y0: int = fp[3]
		_check_generated_footprint(world, air, normal, width, height, x0, y0)
		var across := Vector3i(normal.z, 0, -normal.x)
		var solid := air - normal
		for dx in range(width):
			for dy in range(height):
				var b: Vector3i = solid + across * (x0 + dx) + Vector3i.UP * (y0 + dy)
				assert_bool(world.Walls.HasWall(b, normal)).override_failure_message(
					"%s missing backing wall at %s" % [str(id), str(b)]).is_true()

	var catacomb: Node = found.get("Catacomb")
	assert_object(catacomb).override_failure_message("Missing Catacomb").is_not_null()
	if catacomb != null:
		var cat_normal: Vector3i = catacomb.WallNormal
		var solid: Vector3i = catacomb.VoxelPos - cat_normal
		var before := _count_drops("Catacomb")
		assert_bool(player.TryDetachWallDecoration(solid, cat_normal)).override_failure_message(
			"Detaching Catacomb should succeed").is_true()
		await get_tree().process_frame
		assert_int(_count_drops("Catacomb") - before).override_failure_message(
			"Detaching Catacomb should drop Catacomb").is_equal(1)
		assert_bool(not is_instance_valid(catacomb) or catacomb.is_queued_for_deletion()).override_failure_message(
			"Detached Catacomb should be removed").is_true()
		assert_bool(world.Walls.HasWall(solid, cat_normal)).override_failure_message(
			"Backing wall should remain after detaching art").is_true()
	await Helper.dispose_world(self, world)
