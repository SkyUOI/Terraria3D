class_name TestNaturalTorchesGrounded
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression tests for naturally generated floating/embedded torches:
# 1. Exhaustive audit across Legacy / Tower / Dome Dungeon entrances in normal worlds
#    and Remix / Drunk special seeds: every placed natural torch occupies an air cell
#    and has a valid Floor, SideWall, or BackWall support in generated terrain.
# 2. Infinite-world outer site streamer audit across LivingTree, SkyIsland, JungleTemple,
#    DesertPyramid, SwordShrine, GlowingMushroom, and Dungeon sites.
# 3. Live chunk-load lifecycle: torches spawned before chunks load re-resolve their
#    mount normal and _hadValidSupport when chunks stream in, never break while unloaded
#    due to distant edits, and break + drop 1x Torch when their support block is mined.

func _write_world(seed_value: int, world_size: String = "Medium", drunk: bool = false, remix: bool = false) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": world_size,
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": drunk,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"CreatedAt": "2027-01-02",
	}))
	f.close()

func _spawn_world(
	seed_value: int,
	world_size: String = "Medium",
	style_idx: int = -1,
	color_idx: int = -1,
	window_idx: int = -1,
	drunk: bool = false,
	remix: bool = false
) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(seed_value, world_size, drunk, remix)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = "Test"
	if style_idx >= 0 or color_idx >= 0 or window_idx >= 0:
		world.SetDungeonEntranceOverridesForTest(style_idx, color_idx, window_idx, -1)
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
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
	return [world, player]

func _cleanup(world: Node) -> void:
	world.ResetDungeonEntranceOverridesForTest()
	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func _collect_torches() -> Array:
	var list: Array = []
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			list.append(node)
	return list

func _assert_all_torches_grounded(label: String, min_count: int) -> Array:
	var torches := _collect_torches()
	assert_int(torches.size()).override_failure_message(
		"%s: expected at least %d natural torches, got %d" % [label, min_count, torches.size()]
	).is_greater_equal(min_count)
	var bad: Array[String] = []
	for t in torches:
		if not bool(t.IsCurrentMountValidInGeneratedTerrainForTest()):
			bad.append("cell=%s mode=%d normal=%s" % [str(t.VoxelPos), int(t.MountMode), str(t.MountNormal)])
	assert_int(bad.size()).override_failure_message(
		"%s: found %d floating/invalid torches: %s" % [label, bad.size(), ", ".join(bad)]
	).is_equal(0)
	return torches

func _find_torch_at(cell: Vector3i):
	for t in _collect_torches():
		if t.VoxelPos == cell:
			return t
	return null

func _wait_for_chunk_loaded(world: Node, cell: Vector3i, max_frames: int = 240) -> bool:
	for _i in range(max_frames):
		if int(world.GetVoxelModel(cell + Vector3i(0, 0, -1))) > 0:
			return true
		await get_tree().physics_frame
	return false

func test_normal_world_all_dungeon_styles_have_grounded_natural_torches() -> void:
	var styles := [
		["Legacy", 0, 0, 0],
		["Tower", 2, 1, 1],
		["Dome", 1, 2, 2],
	]
	for entry in styles:
		var label: String = entry[0]
		var holder := await _spawn_world(2026, "Medium", entry[1], entry[2], entry[3], false, false)
		var world: Node = holder[0]
		var progress = world.get_node("WorldProgress")
		_assert_all_torches_grounded("Normal-%s" % label, 25)

		# Verify the Living Tree underground room torches (exact user-reported room) are wall-mounted.
		var lt: Vector2i = progress.LivingTreeSite
		var lt_top: int = int(world.LivingTreeSurfaceY)
		for dx in [-2, 2]:
			var expected := Vector3i(lt.x + dx, lt_top - 23, lt.y - 3)
			var t = _find_torch_at(expected)
			assert_object(t).override_failure_message(
				"Normal-%s: missing LivingTree wall torch at %s" % [label, str(expected)]
			).is_not_null()
			if t != null:
				assert_int(int(t.MountMode)).override_failure_message(
					"Normal-%s: LivingTree torch must be SideWall (1)" % label
				).is_equal(1)
				assert_vector(Vector3(t.MountNormal)).is_equal(Vector3(0, 0, 1))
		await _cleanup(world)

func test_remix_and_drunk_worlds_have_grounded_natural_torches() -> void:
	# 1. Remix: verify starting mound floor torches sit at sy + 1 with Floor mount.
	var remix_holder := await _spawn_world(2026, "Medium", -1, -1, -1, false, true)
	var remix_world: Node = remix_holder[0]
	var sy: int = int(remix_world.RemixSpawnFloorY)
	_assert_all_torches_grounded("Remix", 25)
	for pos in [
		Vector3i(-3, sy + 1, -2),
		Vector3i(3, sy + 1, 2),
		Vector3i(-3, sy + 1, 2),
		Vector3i(3, sy + 1, -2),
	]:
		var t = _find_torch_at(pos)
		assert_object(t).override_failure_message("Remix mound missing floor torch at %s" % str(pos)).is_not_null()
		if t != null:
			assert_int(int(t.MountMode)).is_equal(0) # Floor
			assert_vector(Vector3(t.MountNormal)).is_equal(Vector3(0, 1, 0))
	await _cleanup(remix_world)

	# 2. Drunk: verify buried Dungeon entrance torches and all other structure torches.
	var drunk_holder := await _spawn_world(5162020, "Medium", -1, -1, -1, true, false)
	var drunk_world: Node = drunk_holder[0]
	_assert_all_torches_grounded("Drunk", 25)
	await _cleanup(drunk_world)

func test_infinite_world_streamed_outer_torches_are_grounded() -> void:
	var holder := await _spawn_world(2026, "Infinite", -1, -1, -1, false, false)
	var world: Node = holder[0]
	var core_count := _collect_torches().size()
	var materialized := int(world.MaterializeRegionSitesForTest(1, 0))
	assert_int(materialized).is_greater_equal(12)
	var torches := _assert_all_torches_grounded("Infinite-Region(1,0)", core_count + 8)
	assert_int(torches.size()).override_failure_message(
		"Expected outer region (1,0) streaming to add grounded natural torches"
	).is_greater(core_count)
	await _cleanup(world)

func test_chunk_load_lifecycle_reanchor_and_support_loss_drop() -> void:
	var holder := await _spawn_world(2026, "Medium", 0, 0, 0, false, false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	await _clear_group("dropped_item")

	var lt: Vector2i = progress.LivingTreeSite
	var lt_top: int = int(world.LivingTreeSurfaceY)
	var left_cell := Vector3i(lt.x - 2, lt_top - 23, lt.y - 3)
	var right_cell := Vector3i(lt.x + 2, lt_top - 23, lt.y - 3)
	var left_torch = _find_torch_at(left_cell)
	var right_torch = _find_torch_at(right_cell)
	assert_object(left_torch).is_not_null()
	assert_object(right_torch).is_not_null()

	# Pick a distant unloaded Sky Island North-wall-only cell (open air on West/East) to verify
	# the unloaded -> loaded lifecycle without corner tie-breaking ambiguity.
	var sky: Vector2i = progress.SkyIslandSite
	var sky_top: int = int(world.SkyIslandTopY)
	var legacy_cell := Vector3i(sky.x, sky_top + 3, sky.y - 2)
	var torch_script = load("res://src/PlacedTorch.cs")
	assert_int(int(world.GetVoxelModel(legacy_cell + Vector3i(0, 0, -1)))).override_failure_message(
		"Sky Island house should start unloaded from spawn for this lifecycle test"
	).is_equal(0)

	# Simulate an old-save wall-adjacent torch saved with wrong MountNormal = (0,0,0) before chunks load.
	var legacy_torch = torch_script.new()
	legacy_torch.TorchStyle = 0
	legacy_torch.MountNormal = Vector3i.ZERO
	legacy_torch.position = world.Terrain.to_global(Vector3(legacy_cell) + Vector3(0.5, 0.0, 0.5))
	legacy_torch.add_to_group("placed_torch")
	world.add_child(legacy_torch)

	# Unrelated terrain edits while the Sky Island chunk is unloaded must NEVER destroy torches there.
	var spawn_cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	world.RecordVoxelEditForTest(spawn_cell + Vector3i(0, 5, 0), world.GetBlockModel("Stone"))
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(legacy_torch.is_queued_for_deletion()).is_false()
	assert_bool(left_torch.is_queued_for_deletion()).is_false()
	assert_bool(right_torch.is_queued_for_deletion()).is_false()

	# Teleport player into the Sky Island house and wait for chunk streaming.
	player.global_position = world.Terrain.to_global(Vector3(sky.x, sky_top + 1, sky.y) + Vector3(0.5, 0.2, 0.5))
	var sky_loaded := await _wait_for_chunk_loaded(world, legacy_cell, 240)
	assert_bool(sky_loaded).override_failure_message("Timed out waiting for Sky Island house chunks").is_true()
	for _i in range(10):
		await get_tree().physics_frame
	assert_bool(bool(legacy_torch.HasValidSupport)).override_failure_message(
		"legacy_reloaded Sky Island torch must mark HasValidSupport=true once chunk loads"
	).is_true()
	assert_int(int(legacy_torch.MountMode)).override_failure_message(
		"legacy_reloaded Sky Island torch must resolve SideWall (1) once chunk loads"
	).is_equal(1)
	assert_vector(Vector3(legacy_torch.MountNormal)).is_equal(Vector3(0, 0, 1))
	var legacy_pivot: Node3D = legacy_torch.get_node("TorchPivot")
	assert_float(legacy_pivot.basis.y.dot(Vector3(0, 0, 1))).override_failure_message(
		"legacy_reloaded torch must visibly tilt outward from the North Sunplate wall"
	).is_greater(0.35)

	# Teleport player into the Living Tree underground chamber and verify wall torch + support-loss drop.
	player.global_position = world.Terrain.to_global(Vector3(lt.x, lt_top - 24, lt.y) + Vector3(0.5, 0.2, 0.5))
	var loaded := await _wait_for_chunk_loaded(world, right_cell, 240)
	assert_bool(loaded).override_failure_message("Timed out waiting for Living Tree chamber chunks").is_true()
	for _i in range(10):
		await get_tree().physics_frame

	assert_bool(bool(right_torch.HasValidSupport)).override_failure_message(
		"right_natural Living Tree torch must mark HasValidSupport=true once chunk loads"
	).is_true()
	assert_int(int(right_torch.MountMode)).override_failure_message(
		"right_natural Living Tree torch must resolve SideWall (1) once chunk loads"
	).is_equal(1)
	assert_vector(Vector3(right_torch.MountNormal)).is_equal(Vector3(0, 0, 1))
	var pivot: Node3D = right_torch.get_node("TorchPivot")
	assert_float(pivot.basis.y.dot(Vector3(0, 0, 1))).override_failure_message(
		"right_natural Living Tree torch must visibly tilt outward from the North LivingWood wall"
	).is_greater(0.35)

	# Mine the supporting LivingWood block behind the right torch -> breaks and drops 1x Torch!
	var support_cell := right_cell + Vector3i(0, 0, -1)
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(support_cell, 0)
	world.RecordVoxelEditForTest(support_cell, 0)
	for _i in range(6):
		await get_tree().physics_frame
	assert_bool(not is_instance_valid(right_torch) or right_torch.is_queued_for_deletion()).override_failure_message(
		"Mining the wall behind a loaded Living Tree torch must break it"
	).is_true()
	await get_tree().process_frame
	var dropped := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "Torch":
			dropped += int(node.Amount)
	assert_int(dropped).override_failure_message("Breaking Living Tree torch should drop 1x Torch").is_equal(1)

	await _cleanup(world)
