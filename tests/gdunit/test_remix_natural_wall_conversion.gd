extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for REMIX-NATURAL-BACKGROUND-WALLS-AND-CONVERSION:
# Vanilla WorldGen.IslandHouse gives floating island Sunplate houses DiscWall (82)
# interior walls, and FinishRemixWorld converts CloudWall (73) / DiscWall (82) to
# FleshBlockWall (77) on Crimson or LesionBlockWall (233) on Corruption; Drunk+Remix
# splits by world X half. Natural sky walls seed once (flag persisted) and conversion
# runs once before player edits.

func _write_world_file(seed_value: int, evil: String, drunk: bool, remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": drunk,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, seed_value: int, evil: String,
		drunk: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(seed_value, evil, drunk, remix)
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

func _scan_house_walls(world: Node, cx: int, cz: int, top: int) -> Dictionary:
	var counts := {}
	var entries: Array = []
	for y in range(top + 1, top + 5):
		for z in range(cz - 2, cz + 3):
			for x in range(cx - 2, cx + 3):
				var air := Vector3i(x, y, z)
				for dir in DIRS:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
					entries.append([solid, normal, wall_id])
	return {"counts": counts, "entries": entries}

func _all_islands_walls(world: Node) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var s1: Vector2i = progress.SkyIslandSite
	var s2: Vector2i = progress.SkyIsland2Site
	var s3: Vector2i = progress.SkyIsland3Site
	var counts := {}
	for site in [
		[s1.x, s1.y, int(world.SkyIslandTopY)],
		[s2.x, s2.y, int(world.SkyIsland2TopY)],
		[s3.x, s3.y, int(world.SkyIsland3TopY)],
	]:
		var scan := _scan_house_walls(world, int(site[0]), int(site[1]), int(site[2]))
		for wall_id in scan["counts"]:
			counts[wall_id] = int(counts.get(wall_id, 0)) + int(scan["counts"][wall_id])
	return counts

func test_natural_sky_walls_generate_and_persist_once() -> void:
	var holder: Array = await _spawn_world(true, 2026, "Corruption", false, false)
	var world: Node = holder[0]
	assert_bool(bool(world.NaturalSkyWallsSeededForTest)).override_failure_message(
		"Normal world must mark NaturalSkyWallsSeeded").is_true()
	assert_bool(bool(world.RemixWallConversionSeededForTest)).override_failure_message(
		"Non-Remix world must not run FinishRemixWorld wall conversion").is_false()
	var counts := _all_islands_walls(world)
	assert_int(int(counts.get("DiscWall", 0))).override_failure_message(
		"Sky island houses must generate vanilla DiscWall interior walls, got %s" % str(counts)).is_greater(50)
	assert_int(counts.size()).override_failure_message(
		"Normal world natural sky walls must all be DiscWall, got %s" % str(counts)).is_equal(1)
	var progress = world.get_node("WorldProgress")
	var s1: Vector2i = progress.SkyIslandSite
	var first_scan := _scan_house_walls(world, s1.x, s1.y, int(world.SkyIslandTopY))
	var entries: Array = first_scan["entries"]
	assert_bool(entries.size() > 0).is_true()
	var sample: Array = entries[0]
	var sample_solid: Vector3i = sample[0]
	var sample_normal: Vector3i = sample[1]
	assert_str(str(world.Walls.GetWallId(sample_solid, sample_normal))).is_equal("DiscWall")
	assert_str(str(world.Walls.GetWallTexturePathForTest(sample_solid, sample_normal))).ends_with("Wall_82.png")
	var total_before := int(counts.get("DiscWall", 0))

	# Remove one natural wall, save, reload: NaturalSkyWallsSeeded prevents reseeding and
	# preserves the player's removal; saved walls/flags restore.
	assert_bool(world.Walls.RemoveWall(sample_solid, sample_normal)).is_true()
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("NaturalSkyWallsSeeded")).override_failure_message(
		"world_state.json must persist NaturalSkyWallsSeeded").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false, 2026, "Corruption", false, false)
	var world2: Node = reloaded[0]
	assert_bool(bool(world2.NaturalSkyWallsSeededForTest)).is_true()
	assert_bool(bool(world2.Walls.HasWall(sample_solid, sample_normal))).override_failure_message(
		"Removed natural sky wall must not respawn when NaturalSkyWallsSeeded is persisted").is_false()
	var counts2 := _all_islands_walls(world2)
	assert_int(int(counts2.get("DiscWall", 0))).override_failure_message(
		"Reloaded natural walls should equal saved walls without duplication").is_equal(total_before - 1)
	await Helper.dispose_world(self, world2)

func test_remix_converts_cloud_and_disc_walls_to_evil() -> void:
	var holder: Array = await _spawn_world(true, 2026, "Corruption", false, true)
	var world: Node = holder[0]
	assert_bool(bool(world.NaturalSkyWallsSeededForTest)).is_true()
	assert_bool(bool(world.RemixWallConversionSeededForTest)).override_failure_message(
		"Remix world must mark RemixWallConversionSeeded").is_true()
	assert_str(str(world.RemixFinishWallIdForXForTest(-5))).is_equal("LesionBlockWall")
	assert_str(str(world.RemixFinishWallIdForXForTest(5))).is_equal("LesionBlockWall")
	var counts := _all_islands_walls(world)
	assert_int(int(counts.get("LesionBlockWall", 0))).override_failure_message(
		"Remix Corruption must convert natural DiscWall to LesionBlockWall, got %s" % str(counts)).is_greater(50)
	assert_int(int(counts.get("DiscWall", 0))).override_failure_message(
		"Remix must remove original DiscWall").is_equal(0)
	assert_int(int(counts.get("FleshBlockWall", 0))).is_equal(0)
	var progress = world.get_node("WorldProgress")
	var s1: Vector2i = progress.SkyIslandSite
	var first_scan := _scan_house_walls(world, s1.x, s1.y, int(world.SkyIslandTopY))
	var entries: Array = first_scan["entries"]
	var sample: Array = entries[0]
	assert_str(str(world.Walls.GetWallTexturePathForTest(sample[0], sample[1]))).ends_with("Wall_233.png")

	# CloudWall (73) is also converted by FinishRemixWorld; variant is preserved.
	var solid := Vector3i(40, 180, 40)
	var normal := Vector3i.RIGHT
	assert_bool(world.Walls.PlaceWallWithVariant(solid, normal, "CloudWall", 2)).is_true()
	assert_int(int(world.ConvertRemixWallsForTest())).override_failure_message(
		"ConvertRemixWalls must convert CloudWall").is_equal(1)
	assert_str(str(world.Walls.GetWallId(solid, normal))).is_equal("LesionBlockWall")
	assert_int(int(world.Walls.GetWallStoredVariantForTest(solid, normal))).is_equal(2)
	assert_str(str(world.Walls.GetWallTexturePathForTest(solid, normal))).ends_with("Wall_233.png")
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("RemixWallConversionSeeded")).override_failure_message(
		"world_state.json must persist RemixWallConversionSeeded").is_true()
	await Helper.dispose_world(self, world)

func test_drunk_remix_splits_sky_wall_conversion_by_world_x() -> void:
	var holder: Array = await _spawn_world(true, 2026, "Corruption", true, true)
	var world: Node = holder[0]
	assert_bool(bool(world.DrunkWorldActiveForTest)).is_true()
	assert_bool(bool(world.RemixWallConversionSeededForTest)).is_true()
	var progress = world.get_node("WorldProgress")
	var s1: Vector2i = progress.SkyIslandSite
	var s2: Vector2i = progress.SkyIsland2Site
	var id_pos := str(world.RemixFinishWallIdForXForTest(s1.x))
	var id_neg := str(world.RemixFinishWallIdForXForTest(s2.x))
	assert_bool(id_pos != id_neg).override_failure_message(
		"Drunk+Remix must split Crimson FleshBlockWall and Corruption LesionBlockWall by X side").is_true()
	var pos_scan := _scan_house_walls(world, s1.x, s1.y, int(world.SkyIslandTopY))
	var pos_counts: Dictionary = pos_scan["counts"]
	assert_int(int(pos_counts.get(id_pos, 0))).override_failure_message(
		"Sky island 1 must use %s, got %s" % [id_pos, str(pos_counts)]).is_greater(20)
	var other_pos := "FleshBlockWall" if id_pos == "LesionBlockWall" else "LesionBlockWall"
	assert_int(int(pos_counts.get(other_pos, 0))).is_equal(0)
	var neg_scan := _scan_house_walls(world, s2.x, s2.y, int(world.SkyIsland2TopY))
	var neg_counts: Dictionary = neg_scan["counts"]
	assert_int(int(neg_counts.get(id_neg, 0))).override_failure_message(
		"Negative-X sky island must use %s, got %s" % [id_neg, str(neg_counts)]).is_greater(20)
	var other_neg := "FleshBlockWall" if id_neg == "LesionBlockWall" else "LesionBlockWall"
	assert_int(int(neg_counts.get(other_neg, 0))).is_equal(0)
	var wall_path := str(world.Walls.GetWallTexturePathForTest(
		neg_scan["entries"][0][0], neg_scan["entries"][0][1]))
	var expected_suffix := "Wall_77.png" if id_neg == "FleshBlockWall" else "Wall_233.png"
	assert_bool(wall_path.ends_with(expected_suffix)).override_failure_message(
		"Drunk+Remix wall material for %s must be %s, got %s" % [id_neg, expected_suffix, wall_path]).is_true()
	await Helper.dispose_world(self, world)
