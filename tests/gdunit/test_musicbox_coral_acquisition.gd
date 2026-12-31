extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# ITEM-MUSICBOX-CORAL runtime regression:
# - Vanilla 1/540 music-box recording into every mapped MusicBox item with Item_166 SFX.
# - Current audible cue priority: active music box > Party Girl Otherworld swap > SoundManager route.
# - Deterministic natural ocean coral harvest via pickaxe (direct + real camera ray) and persistence.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor").is_true()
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
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, cycle, events, sm]

func _select_blank_box(player) -> void:
	player.ClearMainInventory()
	player.GiveItem("MusicBox", 1)
	assert_bool(player.SelectItemById("MusicBox")).is_true()

func test_musicbox_recording_and_ocean_coral_harvest():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var cycle = holder[2]
	var sm = holder[4]

	# SoundManager normal day route is cue 1 and the current audible cue reports it.
	sm.AlternateMusicRollForTest = 0
	sm.ResetAlternateMusicStateForTest(1, 4)
	sm.ResetMusicRouteCache()
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	_select_blank_box(player)
	assert_int(int(player.CurrentMusicCueForTest)).is_equal(1)

	# Vanilla 1/540 roll: nonzero misses, zero records, invalid cues preserve the blank box.
	assert_bool(player.TryRecordMusicBoxRollForTest(1, 1)).is_false()
	assert_str(player.SelectedItemIdForTest).is_equal("MusicBox")
	assert_int(int(player.MusicBoxesRecorded)).is_equal(0)
	for ignored_cue in [0, 28, 45, 50, 102, 105]:
		assert_bool(player.TryRecordMusicBoxForTest(int(ignored_cue), true)).override_failure_message(
			"cue %d must not record" % int(ignored_cue)).is_false()
		assert_str(player.SelectedItemIdForTest).is_equal("MusicBox")
	_select_blank_box(player)
	assert_bool(player.TryRecordMusicBoxRollForTest(1, 0)).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("MusicBoxOverworldDay")
	assert_int(player.CountInventoryItem("MusicBox")).is_equal(0)
	assert_int(player.CountInventoryItem("MusicBoxOverworldDay")).is_equal(1)
	assert_int(int(player.MusicBoxesRecorded)).is_equal(1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_166")
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player.global_position + Vector3.UP * 0.9))).override_failure_message("Recording SFX should play at the player").is_true()
	# Recorded box is no longer blank.
	assert_bool(player.TryRecordMusicBoxForTest(1, true)).is_false()

	# Representative cues across normal, boss, Otherworld, and special mappings.
	for entry in [[62, "MusicBoxOWRain"], [103, "MusicBoxRainbowBoulder"],
			[104, "MusicBoxSkeletron"], [30, "MusicBoxPumpkinMoon"]]:
		_select_blank_box(player)
		assert_bool(player.TryRecordMusicBoxForTest(int(entry[0]), true)).is_true()
		assert_str(player.SelectedItemIdForTest).is_equal(str(entry[1]))

	# Current cue follows an active placed music box, and recording captures that song.
	_select_blank_box(player)
	var cell := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 6, -4)
	# Small-decor placement requires a valid floor support; seed a clear shelf so the
	# test does not depend on whatever terrain/tree happens to sit at the seed offset.
	var place_tool = world.Terrain.get_voxel_tool()
	place_tool.set_voxel(cell, 0)
	place_tool.set_voxel(cell + Vector3i.DOWN, int(world.GetBlockModel("Stone")))
	player.ClearMainInventory()
	player.GiveItem("MusicBoxUnderground", 1)
	assert_bool(player.SelectItemById("MusicBoxUnderground")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	var box = get_tree().get_nodes_in_group("placed_furniture").back()
	assert_int(int(box.MusicCue)).is_equal(4)
	box.ToggleFixture()
	cycle._process(4.0)
	assert_int(int(cycle.ActiveBoxCue)).is_equal(4)
	sm.TickMusicForTest(0.02)
	assert_bool(bool(sm.MusicRoutingDeferred)).is_true()
	assert_int(int(player.CurrentMusicCueForTest)).is_equal(4)
	_select_blank_box(player)
	assert_bool(player.TryRecordMusicBoxForTest(-1, true)).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("MusicBoxUnderground")
	box.free()
	cycle._process(4.0)
	sm.TickMusicForTest(0.02)
	assert_int(int(cycle.ActiveBoxCue)).is_equal(-1)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)

	# Party Girl Otherworld swap cue drives recording once the box is gone.
	assert_bool(world.TogglePartyGirlMusicSwapForTest()).is_true()
	var swap = world.DayCycleNode.get_node_or_null("MusicSwapController")
	assert_object(swap).override_failure_message("Missing MusicSwapController").is_not_null()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(swap.SwapActive)).is_true()
	assert_int(int(swap.SelectedSwapCue)).is_equal(63)
	assert_int(int(player.CurrentMusicCueForTest)).is_equal(63)
	_select_blank_box(player)
	assert_bool(player.TryRecordMusicBoxForTest(-1, true)).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("MusicBoxOWDay")
	assert_bool(world.TogglePartyGirlMusicSwapForTest()).is_false()

	# Natural coral sites: deterministic ocean seabed population, pickaxe harvest drops Coral.
	assert_int(int(world.ExpectedOceanCoralCount)).is_equal(48)
	assert_int(int(world.NaturalOceanCoralCount)).is_equal(48)
	var first_coral = get_tree().get_nodes_in_group("ocean_coral")[0]
	assert_object(first_coral).is_not_null()
	var first_pos: Vector3i = first_coral.VoxelPos
	assert_bool(abs(first_pos.x) > 167 and first_pos.y < 44).override_failure_message("Coral must sit inside a submerged ocean strip").is_true()
	assert_bool(world.OceanCoralAt(first_pos) == first_coral).is_true()

	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.MineVoxelAt(first_pos, false)).is_true()
	assert_bool(world.IsCoralHarvested(first_pos)).is_true()
	await get_tree().process_frame
	assert_bool(world.OceanCoralAt(first_pos) == null).is_true()
	var drops := get_tree().get_nodes_in_group("dropped_item").slice(drops_before)
	assert_int(drops.filter(func(d): return d.ItemId == "Coral").size()).is_equal(1)
	assert_int(int(world.NaturalOceanCoralCount)).is_equal(47)

	# EnsureOceanCoral restores unharvested sites only; harvested site stays gone.
	world.EnsureOceanCoral()
	await get_tree().process_frame
	assert_bool(world.OceanCoralAt(first_pos) == null).is_true()
	assert_int(int(world.NaturalOceanCoralCount)).is_equal(47)

	# HitVoxelWithTool requires pickaxe power.
	var second_coral = get_tree().get_nodes_in_group("ocean_coral")[0]
	var second_pos: Vector3i = second_coral.VoxelPos
	assert_bool(player.HitVoxelWithTool(second_pos, "CopperAxe")).is_false()
	assert_bool(world.IsCoralHarvested(second_pos)).is_false()
	var drops_before_pick := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.HitVoxelWithTool(second_pos, "CopperPickaxe")).is_true()
	await get_tree().process_frame
	var pick_drops := get_tree().get_nodes_in_group("dropped_item").slice(drops_before_pick)
	assert_int(pick_drops.filter(func(d): return d.ItemId == "Coral").size()).is_equal(1)
	assert_int(int(world.NaturalOceanCoralCount)).is_equal(46)

	# Real camera-ray pickaxe swing harvests a third coral node (TryMineFurniture path).
	var third_coral = get_tree().get_nodes_in_group("ocean_coral")[0]
	var third_pos: Vector3i = third_coral.VoxelPos
	# The camera ray is clipped to the player's tile-reach box, so place the player at
	# the remote ocean site before swinging (as in real gameplay).
	player.global_position = third_coral.global_position
	var camera: Camera3D = get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	camera.global_position = third_coral.global_position + Vector3(1.4, 0.7, 1.4)
	camera.look_at(third_coral.global_position + Vector3.UP * 0.15, Vector3.UP)
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	var drops_before_ray := get_tree().get_nodes_in_group("dropped_item").size()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(world.IsCoralHarvested(third_pos)).override_failure_message("Camera-ray pickaxe swing must harvest ocean coral").is_true()
	var ray_drops := get_tree().get_nodes_in_group("dropped_item").slice(drops_before_ray)
	assert_int(ray_drops.filter(func(d): return d.ItemId == "Coral").size()).is_equal(1)
	assert_int(int(world.NaturalOceanCoralCount)).is_equal(45)

	# Harvested sites persist in world_state.json.
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("HarvestedCoralSites")).is_true()
	assert_bool(state_text.contains("%d_%d_%d" % [first_pos.x, first_pos.y, first_pos.z])).is_true()

	await Helper.dispose_world(self, world)
