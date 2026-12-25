extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for REMIX-SURFACE-SYSTEMS-PARITY:
# Systems that previously read the normal top surface now use the relocated Remix
# playable surface band (normal surface - 220):
# - meteor crater, fallen stars and meteor showers land on the Remix surface band;
# - Hardmode V-strip generation/Survey uses the Remix surface (not the old roof/top);
# - Sleeping Angler spawns at the relocated ocean, Golfer/Wizard/etc stay in their caves;
# - PirateMap surface tolerance, pylon biome checks and Dryad purity survey are Remix-aware;
# - Mothron egg laying uses the Remix surface ground.

func _write_remix_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_remix_world_file()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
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
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.FallenStarBoostOverrideForTest = 0.0
	world.WorldEvents.SetupFallenStarNight()
	world.WorldEvents.MeteorShowerDropRollOverrideForTest = 0.0
	world.WorldEvents.MeteorDropBlockedForTest = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf


func _count_ids(world: Node, buf: VoxelBuffer, ids: Array) -> int:
	var progress = world.get_node("WorldProgress")
	var sz: Vector3i = buf.get_size()
	var total := 0
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) in ids:
					total += 1
	return total


func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total


func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _wait_for_remix_surface_chunks(world: Node, player: CharacterBody3D, playable: int) -> bool:
	player.global_position = world.Terrain.to_global(Vector3(0.5, playable + 2.5, 0.5))
	for _i in range(360):
		await get_tree().physics_frame
		if str(world.GetVoxelBlockId(Vector3i(0, playable, 0))) == "Grass":
			return true
	return false


func test_remix_surface_events_hardmode_npcs_pirates_pylons_mothron() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var progress = world.get_node("WorldProgress")
	var ui: Control = world.get_node("MainGameUI")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	assert_int(playable).is_equal(-170)
	var chunks_ok := await _wait_for_remix_surface_chunks(world, player, playable)
	assert_bool(chunks_ok).override_failure_message(
		"Remix surface chunks around player did not load").is_true()

	# 1. Fallen stars fall into the 28-block Remix headroom and land on the relocated surface.
	events.FallenStarBoostOverrideForTest = 0.0
	events.SetupFallenStarNight()
	await _clear_group("fallen_star_pickup")
	var landed_before := int(events.FallenStarsLanded)
	assert_bool(events.SpawnFallenStar()).override_failure_message(
		"Remix SpawnFallenStar should spawn inside the headroom").is_true()
	var deadline := Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and int(events.FallenStarsLanded) <= landed_before:
		await get_tree().process_frame
	assert_int(int(events.FallenStarsLanded)).override_failure_message(
		"Remix fallen star must land").is_greater(landed_before)
	var pickups := get_tree().get_nodes_in_group("fallen_star_pickup")
	assert_bool(pickups.size() > 0).is_true()
	if pickups.size() > 0:
		var pickup = pickups[0]
		var plocal: Vector3 = world.Terrain.to_local(pickup.global_position)
		var target_surface := int(progress.GetPlayableSurfaceHeightAt(
			int(floor(plocal.x)), int(floor(plocal.z))))
		assert_float(plocal.y).override_failure_message(
			"Remix fallen star should land at relocated surface %.1f, got %.1f" % [
				float(target_surface), plocal.y]).is_between(target_surface - 1.5, target_surface + 4.5)
		assert_float(plocal.y).is_less(-100.0)
	await _clear_group("fallen_star_pickup")

	# 2. Meteor shower stars also land on the Remix surface and drop Meteorite there.
	events.MeteorShowerDropRollOverrideForTest = 0.0
	assert_bool(events.StartMeteorShower()).override_failure_message(
		"Remix Meteor Shower should start at night").is_true()
	await _clear_group("dropped_item")
	var impacts_before := int(events.MeteorShowerImpacts)
	var drops_before := int(events.MeteorShowerDropsSpawned)
	events.SpawnMeteorShowerStar()
	deadline = Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and int(events.MeteorShowerImpacts) <= impacts_before:
		await get_tree().process_frame
	assert_int(int(events.MeteorShowerImpacts)).override_failure_message(
		"Remix meteor shower star must impact").is_greater(impacts_before)
	if int(events.MeteorShowerDropsSpawned) > drops_before:
		var meteor_drop: Node = null
		for node in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(node) and str(node.ItemId) == "Meteorite":
				meteor_drop = node
				break
		assert_object(meteor_drop).is_not_null()
		if meteor_drop != null:
			var mlocal: Vector3 = world.Terrain.to_local(meteor_drop.global_position)
			var msurf := int(progress.GetPlayableSurfaceHeightAt(
				int(floor(mlocal.x)), int(floor(mlocal.z))))
			assert_float(mlocal.y).override_failure_message(
				"Remix meteor shower drop should sit above relocated surface").is_between(
					msurf - 1.0, msurf + 6.0)
	events.StopMeteorShower()
	events.MeteorShowerDropRollOverrideForTest = -1.0
	await _clear_group("dropped_item")

	# 3. Main meteor crater targets the Remix surface band and embeds Meteorite blocks.
	player.global_position = world.Terrain.to_global(Vector3(0.5, playable + 2.5, 0.5))
	await get_tree().process_frame
	assert_bool(events.DropMeteor()).override_failure_message(
		"DropMeteor should succeed on Remix surface").is_true()
	assert_int(int(events.LastMeteorBlockCount)).is_greater(10)
	var center: Vector3i = events.LastMeteorCenter
	assert_int(int(center.y)).override_failure_message(
		"Meteor center must be the Remix playable surface height").is_equal(
			int(progress.GetPlayableSurfaceHeightAt(center.x, center.z)))
	assert_float(float(center.y)).is_less(-100.0)
	var sample: Vector3i = events.LastMeteorSampleCell
	var tool = world.Terrain.get_voxel_tool()
	assert_int(int(tool.get_voxel(sample))).override_failure_message(
		"Meteor sample cell %s must be Meteorite" % str(sample)).is_equal(
			int(world.GetBlockModel("Meteorite")))
	assert_float(float(sample.y)).is_between(float(center.y) - 20.0, float(center.y) + 2.0)

	# 4. Bound Town NPC sites: Sleeping Angler at relocated ocean; Golfer/Wizard in caves.
	var angler_site: Vector3 = world.GetBoundTownNpcSpawnSite("SleepingAngler")
	var angler_local: Vector3 = world.Terrain.to_local(angler_site)
	var ocean_site_x: int = int(progress.OceanStartX) + 6
	var ocean_playable := int(progress.GetPlayableSurfaceHeightAt(ocean_site_x, 0))
	assert_float(angler_local.y).override_failure_message(
		"Sleeping Angler site must sit on the relocated ocean shore").is_equal_approx(
			float(ocean_playable) + 2.1, 0.2)
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", angler_site))).override_failure_message(
		"Sleeping Angler must be valid at relocated Remix ocean").is_true()
	var old_angler_pos: Vector3 = world.Terrain.to_global(Vector3(
		angler_local.x, progress.GetSurfaceHeightAt(ocean_site_x, 0) + 2.1, 0.5))
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", old_angler_pos))).override_failure_message(
		"Sleeping Angler must not be valid on the old top elevation in Remix").is_false()
	var golfer_site: Vector3 = world.GetBoundTownNpcSpawnSite("GolferRescue")
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("GolferRescue", golfer_site))).is_true()
	var wizard_site: Vector3 = world.GetBoundTownNpcSpawnSite("BoundWizard")
	world.SetHardmodeForTest(true)
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundWizard", wizard_site))).is_true()
	world.SetHardmodeForTest(false)
	var angler = world.SpawnBoundTownNpcAt("SleepingAngler", angler_site, true)
	assert_object(angler).override_failure_message("Could not spawn Remix SleepingAngler").is_not_null()
	if angler != null:
		var alocal: Vector3 = world.Terrain.to_local(angler.global_position)
		assert_float(alocal.y).is_between(float(ocean_playable) - 4.0, float(ocean_playable) + 12.0)
		angler.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame

	# 5. Pylon biome checks are Remix-aware: Purity surface, Ocean shore, Underworld spawn.
	var probe = load("res://src/PlacedPylon.cs").new()
	probe.PylonType = "Purity"
	probe.VoxelPos = Vector3i(0, playable + 1, 0)
	world.add_child(probe)
	await get_tree().process_frame
	assert_bool(bool(world.PylonAcceptsBiome(probe))).override_failure_message(
		"Purity pylon must accept the Remix surface band").is_true()
	probe.PylonType = "Ocean"
	var ocean_cell := Vector3i(int(progress.OceanStartX) + 10,
		int(progress.GetPlayableSurfaceHeightAt(int(progress.OceanStartX) + 10, 0)) + 1, 0)
	probe.VoxelPos = ocean_cell
	assert_bool(bool(world.PylonAcceptsBiome(probe))).override_failure_message(
		"Ocean pylon must accept the relocated Remix ocean").is_true()
	probe.PylonType = "Purity"
	assert_bool(bool(world.PylonAcceptsBiome(probe))).override_failure_message(
		"Purity pylon must reject ocean band").is_false()
	probe.PylonType = "Underworld"
	probe.VoxelPos = Vector3i(0, int(world.RemixSpawnFloorY) + 1, 0)
	assert_bool(bool(world.PylonAcceptsBiome(probe))).override_failure_message(
		"Underworld pylon must accept the Remix Underworld spawn").is_true()
	probe.queue_free()
	await get_tree().process_frame

	# 6. Mothron egg laying targets the Remix surface band, not the old top surface.
	player.global_position = world.Terrain.to_global(Vector3(0.5, playable + 2.5, 0.5))
	var mothron = events.SpawnMothronEnemyForTest(477,
		player.global_position + Vector3(0.0, 5.0, 4.0))
	assert_object(mothron).override_failure_message("Could not spawn Mothron for Remix egg test").is_not_null()
	if mothron != null:
		mothron.ForceMothronAttackForTest("LayEgg")
		for _i in range(480):
			await get_tree().physics_frame
			if int(mothron.EggsLaidCount) >= 1:
				break
		assert_int(int(mothron.EggsLaidCount)).override_failure_message(
			"Mothron should lay an egg on Remix surface").is_greater_equal(1)
		var egg: Node = null
		for node in get_tree().get_nodes_in_group("mothron_young"):
			if is_instance_valid(node) and str(node.TypeId) == "MothronEgg":
				egg = node
				break
		assert_object(egg).override_failure_message("Mothron egg missing after LayEgg").is_not_null()
		if egg != null:
			var elocal: Vector3 = world.Terrain.to_local(egg.global_position)
			var esurf := int(progress.GetPlayableSurfaceHeightAt(
				int(floor(elocal.x)), int(floor(elocal.z))))
			assert_float(elocal.y).override_failure_message(
				"Remix Mothron egg should rest near relocated surface %.1f, got %.1f" % [
					float(esurf), elocal.y]).is_between(esurf - 2.0, esurf + 8.0)
			assert_float(elocal.y).is_less(-100.0)
			egg.queue_free()
		mothron.queue_free()
		await get_tree().process_frame
		await _clear_group("mothron_enemy")

	# 7. Remix Hardmode V-strip is generated around the relocated surface, not the top rock.
	var dryad_before := str(ui.GetDryadWorldStatusDialogForTest())
	assert_bool(dryad_before.contains(str(world.WorldName))).override_failure_message(
		"Remix Dryad survey should format world status: " + dryad_before).is_true()
	var hallow_side := int(progress.VHallowSide)
	var evil_side := int(progress.VEvilSide)
	var arm_depth := 100
	var arm_x: int = int(round(72.0 - float(arm_depth) * 72.0 / 150.0))
	var hx := hallow_side * arm_x
	var ex := evil_side * arm_x
	var surf_h := int(progress.GetPlayableSurfaceHeightAt(hx, 0))
	var surf_e := int(progress.GetPlayableSurfaceHeightAt(ex, 0))
	var chunk_size := Vector3i(16, 16, 9)
	var hallow_origin := Vector3i(hx - 8, surf_h - arm_depth - 8, -4)
	var evil_origin := Vector3i(ex - 8, surf_e - arm_depth - 8, -4)
	var hallow_ids := ["HallowedGrass", "Pearlstone", "Pearlsand"]
	var evil_ids := ["Ebonstone", "CorruptGrass"] if str(progress.PlanEvil) == "Corruption" else ["Crimstone", "CrimsonGrass"]
	assert_int(_count_ids(world, _gen(world, hallow_origin, chunk_size), hallow_ids)).is_equal(0)
	assert_int(_count_ids(world, _gen(world, evil_origin, chunk_size), evil_ids)).is_equal(0)
	var old_hallow_origin := Vector3i(hx - 8, int(progress.GetSurfaceHeightAt(hx, 0)) - arm_depth - 8, -4)
	progress.ApplyHardmodeNow()
	progress.set_process(false)
	assert_bool(bool(progress.PlanHardmodeActive)).is_true()
	assert_int(_count_ids(world, _gen(world, hallow_origin, chunk_size), hallow_ids)).override_failure_message(
		"Remix V-strip Hallow arm must generate at relocated surface").is_greater(0)
	assert_int(_count_ids(world, _gen(world, evil_origin, chunk_size), evil_ids)).override_failure_message(
		"Remix V-strip evil arm must generate at relocated surface").is_greater(0)
	assert_int(_count_ids(world, _gen(world, old_hallow_origin, chunk_size), hallow_ids)).override_failure_message(
		"Old normal-surface V-strip location must remain unconverted").is_equal(0)
	var dryad_after := str(ui.GetDryadWorldStatusDialogForTest())
	assert_bool(dryad_after.contains(str(world.WorldName))).is_true()

	# 8. PirateMap Conditions.PirateMap uses the relocated surface tolerance in Remix.
	var ocean_x: int = int(progress.OceanStartX) + 10
	var ocean_surface := int(progress.GetPlayableSurfaceHeightAt(ocean_x, 0))
	var ocean_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface + 2.5, 0.5))
	var enemy = events.SpawnPirateEnemyForTest(212, ocean_pos)
	assert_object(enemy).override_failure_message("Could not spawn pirate enemy for drop test").is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = ocean_pos
		await _clear_group("dropped_item")
		var edge_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface - 9.5, 0.5))
		var deep_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface - 11.0, 0.5))
		var inland_x: int = int(progress.OceanStartX) - 5
		var inland_surf := int(progress.GetPlayableSurfaceHeightAt(inland_x, 0))
		var inland_pos: Vector3 = world.Terrain.to_global(Vector3(inland_x + 0.5, inland_surf + 2.5, 0.5))
		assert_bool(bool(world.CanDropPirateMapForTest(enemy, ocean_pos, false))).override_failure_message(
			"Remix ocean surface kill should satisfy PirateMap").is_true()
		assert_bool(bool(world.CanDropPirateMapForTest(enemy, edge_pos, false))).is_true()
		assert_bool(bool(world.CanDropPirateMapForTest(enemy, deep_pos, false))).override_failure_message(
			"Kill 11 blocks below Remix playable surface must not qualify").is_false()
		assert_bool(bool(world.CanDropPirateMapForTest(enemy, inland_pos, false))).is_false()
		assert_bool(bool(world.TryDropPirateMapForTest(enemy, 0))).override_failure_message(
			"Forced PirateMap roll should drop item in Remix ocean").is_true()
		await get_tree().process_frame
		assert_int(_count_dropped("PirateMap")).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame

	world.SetSpecialSeedFlagsForTest(false, false, false)
	await Helper.dispose_world(self, world)
