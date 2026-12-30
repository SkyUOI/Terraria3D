extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for the unified Bounded / Infinite WorldSiteRegistry + WorldSiteStreamer +
# Per-Dungeon Skeletron Curse + Multi-Instance Town NPC framework:
# 1. Bounded worlds contain only Region (0,0), 1 OldMan, and strictly 1 instance per town NPC type.
# 2. Infinite worlds deterministically stream outer-region Dungeons, Temples, Pyramids, Sky Islands,
#    Sky Lakes, Aether Shimmer, Beehives, chests, and per-dungeon OldMen across macro regions.
# 3. Lifting Skeletron's curse at an outer Dungeon vanishes ONLY that Dungeon's OldMan, unlocks
#    global Skeletron progression, and leaves other Dungeons' OldMen and curses intact across reload.
# 4. Infinite worlds support multiple instances of regular town NPCs (Guide#2, Merchant#2, ...)
#    with distinct vanilla names, independent Housing UI entries, and full save/reload persistence.

func _write_wld(world_name: String, seed_value: int, world_size: String) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": seed_value,
		"WorldSize": world_size,
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"CreatedAt": "2026-12-30",
	}))
	f.close()

func _cleanup_world(world_name: String) -> void:
	for path in [
		ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name),
		ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name),
	]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func _spawn_world_named(world_name: String, seed_value: int, world_size: String, clear_state: bool = true) -> Array:
	if clear_state:
		_cleanup_world(world_name)
		_write_wld(world_name, seed_value, world_size)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = world_name
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out settling in %s" % world_name).is_true()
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _gen_counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _npcs_by_id() -> Dictionary:
	var map := {}
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion():
			var key := str(npc.NpcId) if not str(npc.NpcId).is_empty() else str(npc.TypeId)
			map[key] = npc
	return map

func _chests_by_key() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			map[str(node.ChestKey)] = node
	return map

func test_bounded_world_restricts_to_core_region_and_single_npc_instances() -> void:
	var holder: Array = await _spawn_world_named("UnifiedBounded", 54321, "Medium", true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_int(int(world.GetRegionSiteCountForTest(0, 0))).is_greater(10)
	assert_int(int(world.GetRegionSiteCountForTest(1, 0))).override_failure_message(
		"Bounded worlds must not register outer region sites").is_equal(0)
	assert_int(int(world.GetRegionSiteCountForTest(-1, 1))).is_equal(0)
	assert_int(int(world.MaterializeRegionSitesForTest(1, 0))).is_equal(0)

	# Bounded worlds strictly enforce vanilla 1-per-type cap on town NPCs & OldMan.
	var second_guide = world.SpawnTownNpcInstanceForTest("Guide", player.global_position + Vector3(3, 0, 0))
	assert_object(second_guide).override_failure_message(
		"Bounded world must reject a second Guide instance").is_null()
	var second_oldman = world.SpawnTownNpcInstanceForTest("OldMan", player.global_position + Vector3(4, 0, 0), "Dungeon:1,0")
	assert_object(second_oldman).override_failure_message(
		"Bounded world must reject a second OldMan instance").is_null()

	var first_merchant = world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(5, 0, 0))
	assert_object(first_merchant).is_not_null()
	var second_merchant = world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(6, 0, 0))
	assert_object(second_merchant).override_failure_message(
		"Bounded world must reject a second Merchant instance").is_null()

	await Helper.dispose_world(self, world)
	_cleanup_world("UnifiedBounded")

func test_infinite_world_streams_outer_structures_and_independent_per_dungeon_curses() -> void:
	var holder: Array = await _spawn_world_named("UnifiedInfinite", 77777, "Infinite", true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# 1. Outer macro regions deterministically host full sets of structures.
	var r10_count := int(world.GetRegionSiteCountForTest(1, 0))
	var rm11_count := int(world.GetRegionSiteCountForTest(-1, 1))
	assert_int(r10_count).override_failure_message("Infinite region (1,0) must generate sites").is_greater_equal(12)
	assert_int(rm11_count).override_failure_message("Infinite region (-1,1) must generate sites").is_greater_equal(12)

	var d0: Dictionary = world.GetRegionDungeonSiteForTest(0, 0)
	var d1: Dictionary = world.GetRegionDungeonSiteForTest(1, 0)
	var d2: Dictionary = world.GetRegionDungeonSiteForTest(-1, 1)
	assert_str(str(d0.get("site_key", ""))).is_equal("Dungeon:0,0")
	assert_str(str(d1.get("site_key", ""))).is_equal("Dungeon:1,0")
	assert_str(str(d2.get("site_key", ""))).is_equal("Dungeon:-1,1")

	# 2. Outer region terrain chunks genuinely generate Dungeon bricks, Temple bricks, and Sky Islands!
	var d1_counts := _gen_counts(world, Vector3i(int(d1["x"]) - 16, int(d1["anchor_y"]) - 65, int(d1["z"]) - 16), Vector3i(33, 76, 33))
	assert_int(int(d1_counts.get("BlueDungeonBrick", 0))).override_failure_message(
		"Outer Dungeon:1,0 must stamp BlueDungeonBrick voxels").is_greater(300)
	assert_int(int(d1_counts.get("PinkDungeonBrick", 0))).is_greater(200)
	assert_int(int(d1_counts.get("GreenDungeonBrick", 0))).is_greater(200)

	var r10_sites: Array = world.GetRegionSitesSummaryForTest(1, 0)
	var outer_temple := {}
	var outer_sky := {}
	for raw in r10_sites:
		var s: Dictionary = raw
		if str(s["kind"]) == "JungleTemple":
			outer_temple = s
		elif str(s["kind"]) == "SkyIsland" and outer_sky.is_empty():
			outer_sky = s
	assert_bool(not outer_temple.is_empty()).is_true()
	var t1_counts := _gen_counts(world, Vector3i(int(outer_temple["x"]) - 13, int(outer_temple["anchor_y"]) - 32, int(outer_temple["z"]) - 13), Vector3i(27, 36, 27))
	assert_int(int(t1_counts.get("LihzahrdBrick", 0))).override_failure_message(
		"Outer JungleTemple:1,0 must stamp LihzahrdBrick voxels").is_greater(1000)
	assert_bool(not outer_sky.is_empty()).is_true()
	var sky1_counts := _gen_counts(world, Vector3i(int(outer_sky["x"]) - 14, int(outer_sky["anchor_y"]) - 9, int(outer_sky["z"]) - 12), Vector3i(28, 17, 24))
	assert_int(int(sky1_counts.get("Cloud", 0))).override_failure_message(
		"Outer SkyIsland:1,0 must stamp Cloud voxels").is_greater(60)
	assert_int(int(sky1_counts.get("SunplateBlock", 0))).is_greater(30)

	# 3. Stream/materialize region (1,0) and (-1,1) -> spawns outer chests, outer Shimmer, and 2 MORE OldMen!
	assert_int(int(world.MaterializeRegionSitesForTest(1, 0))).is_greater_equal(12)
	assert_int(int(world.MaterializeRegionSitesForTest(-1, 1))).is_greater_equal(12)
	assert_int(int(world.MaterializedOuterSiteCountForTest)).is_greater_equal(24)

	var chests := _chests_by_key()
	assert_bool(chests.has("Dungeon:1,0:Dungeon")).override_failure_message(
		"Outer Dungeon:1,0 chest must be materialized").is_true()
	assert_bool(chests.has("JungleTemple:1,0:JungleTemple")).is_true()
	assert_bool(chests.has("SkyIsland:1,0:0:Skyware")).is_true()
	assert_int(int(world.FluidSystem.FluidVolumeType("Aether:1,0:Shimmer"))).override_failure_message(
		"Outer Aether:1,0 must register a Shimmer fluid volume (type 4)").is_equal(4)
	assert_int(int(world.FluidSystem.FluidVolumeType("Beehive:1,0:Honey"))).is_equal(3)

	var npcs := _npcs_by_id()
	assert_bool(npcs.has("OldMan")).override_failure_message("Core OldMan missing: %s" % str(npcs.keys())).is_true()
	assert_bool(npcs.has("OldMan@Dungeon:1,0")).override_failure_message("Outer OldMan@Dungeon:1,0 missing").is_true()
	assert_bool(npcs.has("OldMan@Dungeon:-1,1")).override_failure_message("Outer OldMan@Dungeon:-1,1 missing").is_true()
	assert_str(str(npcs["OldMan"].BoundSiteKey)).is_equal("Dungeon:0,0")
	assert_str(str(npcs["OldMan@Dungeon:1,0"].BoundSiteKey)).is_equal("Dungeon:1,0")

	# 4. Per-Dungeon Curse: defeat Skeletron summoned for Dungeon:1,0.
	assert_bool(bool(world.IsDungeonCleared("Dungeon:0,0"))).is_false()
	assert_bool(bool(world.IsDungeonCleared("Dungeon:1,0"))).is_false()
	assert_bool(bool(world.IsDungeonAtVoxelCleared(int(d1["x"]), int(d1["z"])))).is_false()
	var skeletron = world.SpawnManager.SpawnBossNearPlayer("Skeletron")
	assert_object(skeletron).is_not_null()
	skeletron.SourceDungeonSiteKey = "Dungeon:1,0"
	skeletron.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame

	assert_bool(bool(world.IsBossDefeated("Skeletron"))).override_failure_message(
		"Defeating outer Skeletron must still unlock global Skeletron progression").is_true()
	assert_bool(bool(world.IsDungeonCleared("Dungeon:1,0"))).override_failure_message(
		"Dungeon:1,0 must now be cleared").is_true()
	assert_bool(bool(world.IsDungeonAtVoxelCleared(int(d1["x"]), int(d1["z"])))).is_true()
	assert_bool(bool(world.IsDungeonCleared("Dungeon:0,0"))).override_failure_message(
		"Core Dungeon:0,0 must remain cursed independently").is_false()
	assert_bool(bool(world.IsDungeonAtVoxelCleared(int(d0["x"]), int(d0["z"])))).is_false()
	assert_bool(bool(world.IsDungeonCleared("Dungeon:-1,1"))).is_false()

	var npcs_after := _npcs_by_id()
	assert_bool(npcs_after.has("OldMan@Dungeon:1,0")).override_failure_message(
		"OldMan@Dungeon:1,0 must vanish once Dungeon:1,0 is cleared").is_false()
	assert_bool(npcs_after.has("OldMan")).override_failure_message(
		"Core OldMan must remain alive while Dungeon:0,0 is still cursed").is_true()
	assert_bool(npcs_after.has("OldMan@Dungeon:-1,1")).override_failure_message(
		"OldMan@Dungeon:-1,1 must remain alive while Dungeon:-1,1 is still cursed").is_true()

	# 5. Save & reload preserves per-dungeon cleared set and does not respawn OldMan@Dungeon:1,0.
	world.SaveAllState()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world_named("UnifiedInfinite", 77777, "Infinite", false)
	var world2: Node = reloaded[0]
	assert_bool(bool(world2.IsDungeonCleared("Dungeon:1,0"))).is_true()
	assert_bool(bool(world2.IsDungeonCleared("Dungeon:0,0"))).is_false()
	world2.MaterializeRegionSitesForTest(1, 0)
	await get_tree().process_frame
	var npcs_reloaded := _npcs_by_id()
	assert_bool(npcs_reloaded.has("OldMan@Dungeon:1,0")).override_failure_message(
		"Cleared Dungeon:1,0 must not respawn its OldMan on reload").is_false()
	assert_bool(npcs_reloaded.has("OldMan")).override_failure_message(
		"Uncleared Dungeon:0,0 must retain its OldMan on reload").is_true()

	await Helper.dispose_world(self, world2)
	_cleanup_world("UnifiedInfinite")

func test_infinite_world_multi_instance_town_npcs_housing_and_persistence() -> void:
	var holder: Array = await _spawn_world_named("UnifiedTownMulti", 88888, "Infinite", true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Spawn a second Guide plus two independent Merchants in an Infinite world.
	var guide2 = world.SpawnTownNpcInstanceForTest("Guide", player.global_position + Vector3(3.0, 0.0, 0.0))
	var merchant1 = world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(-4.0, 0.0, 0.0))
	var merchant2 = world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(-8.0, 0.0, 4.0))
	assert_object(guide2).override_failure_message("Infinite world must allow Guide#2").is_not_null()
	assert_object(merchant1).is_not_null()
	assert_object(merchant2).override_failure_message("Infinite world must allow Merchant#2").is_not_null()
	assert_str(str(guide2.NpcId)).is_equal("Guide#2")
	assert_str(str(merchant1.NpcId)).is_equal("Merchant")
	assert_str(str(merchant2.NpcId)).is_equal("Merchant#2")

	var npcs := _npcs_by_id()
	assert_bool(str(npcs["Guide"].GivenName) != str(guide2.GivenName)).override_failure_message(
		"Multiple Guide instances should receive distinct vanilla names (%s vs %s)" % [
			str(npcs["Guide"].GivenName), str(guide2.GivenName)]).is_true()
	assert_bool(str(merchant1.GivenName) != str(merchant2.GivenName)).override_failure_message(
		"Multiple Merchant instances should receive distinct vanilla names").is_true()

	# Housing UI exposes separate entries for every instance by NpcId.
	ui.ShowHousingPage()
	await get_tree().process_frame
	assert_object(ui.find_child("Housing_Guide", true, false)).is_not_null()
	assert_object(ui.find_child("Housing_Guide#2", true, false)).override_failure_message(
		"Housing UI must render independent entry Housing_Guide#2").is_not_null()
	assert_object(ui.find_child("Housing_Merchant", true, false)).is_not_null()
	assert_object(ui.find_child("Housing_Merchant#2", true, false)).override_failure_message(
		"Housing UI must render independent entry Housing_Merchant#2").is_not_null()
	ui.SetPlayerInventoryOpen(false)

	# Distinct home positions persist cleanly across save/reload for every instance.
	var home1: Vector3 = player.global_position + Vector3(5.0, 0.0, -3.0)
	var home2: Vector3 = player.global_position + Vector3(95.0, 0.0, -40.0)
	merchant1.HomePosition = home1
	merchant1.HasMovedIn = true
	merchant2.HomePosition = home2
	merchant2.HasMovedIn = true
	guide2.HomePosition = home2 + Vector3(2.0, 0.0, 0.0)
	guide2.HasMovedIn = true
	var guide2_name := str(guide2.GivenName)
	var merchant2_name := str(merchant2.GivenName)
	world.SaveAllState()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world_named("UnifiedTownMulti", 88888, "Infinite", false)
	var world2: Node = reloaded[0]
	var npcs2 := _npcs_by_id()
	assert_bool(npcs2.has("Guide")).is_true()
	assert_bool(npcs2.has("Guide#2")).override_failure_message(
		"Reloaded Infinite world must restore Guide#2, got %s" % str(npcs2.keys())).is_true()
	assert_bool(npcs2.has("Merchant")).is_true()
	assert_bool(npcs2.has("Merchant#2")).override_failure_message(
		"Reloaded Infinite world must restore Merchant#2, got %s" % str(npcs2.keys())).is_true()
	if npcs2.has("Guide#2"):
		assert_str(str(npcs2["Guide#2"].GivenName)).is_equal(guide2_name)
	if npcs2.has("Merchant#2"):
		assert_bool(bool(npcs2["Merchant#2"].HasMovedIn)).is_true()
		assert_bool(npcs2["Merchant#2"].HomePosition.distance_to(home2) < 0.25).is_true()
		assert_str(str(npcs2["Merchant#2"].GivenName)).is_equal(merchant2_name)

	await Helper.dispose_world(self, world2)
	_cleanup_world("UnifiedTownMulti")
