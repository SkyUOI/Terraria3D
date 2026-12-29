extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-SLOPES-HAMMER:
# - Hammer shape cycling (full -> half -> 4 slopes -> full) for vanilla block groups
#   (base palette, Hardmode/Aether PostRows, terrain bricks, VanillaOverhaul blocks)
# - Neighbor-driven slope orientation and WoodPlatform stair cycles
# - Base block identity, drops and persistence of shaped voxel models
# - VoxelBlockyModelMesh / Jolt collision heights and VoxelTool raycasts
# - Smooth walking up/down 45-degree slopes and platform stairs without jumping

const SHAPED_BLOCKS := [
	"Stone", "Dirt", "Sand", "Snow", "Pearlstone", "HallowedGrass", "ShimmerBlock",
	"GrayBrick", "GoldBrick", "JungleGrass", "LifeCrystalBlock", "GlowingMushroomBlock",
	"HellstoneOre", "CactusBlock", "ClayBlock", "TinOre", "DemoniteOre",
]

func _spawn_world(disable_player: bool = true) -> Array:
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
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	if disable_player:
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

func _select_hammer(player: CharacterBody3D) -> void:
	if player.CountInventoryItem("WoodenHammer") == 0:
		player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()

func _clear_box(world: Node, tool, center: Vector3i, radius_xz: int = 2, radius_y: int = 2) -> void:
	for dx in range(-radius_xz, radius_xz + 1):
		for dy in range(-radius_y, radius_y + 1):
			for dz in range(-radius_xz, radius_xz + 1):
				tool.set_voxel(center + Vector3i(dx, dy, dz), 0)

func _local_cell(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _ray_down_local(world: Node, player: CharacterBody3D, local_pos: Vector3) -> Dictionary:
	var space := player.get_world_3d().direct_space_state
	var from: Vector3 = world.Terrain.to_global(local_pos + Vector3(0, 1.5, 0))
	var to: Vector3 = world.Terrain.to_global(local_pos + Vector3(0, -1.5, 0))
	var query := PhysicsRayQueryParameters3D.create(from, to)
	query.exclude = [player.get_rid()]
	return space.intersect_ray(query)

func _voxel_ray_down(world: Node, cell: Vector3i) -> Variant:
	var tool: VoxelTool = world.Terrain.get_voxel_tool()
	var origin: Vector3 = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 2.0, cell.z + 0.5))
	return tool.raycast(origin, Vector3.DOWN, 4.0)

func _wait_until_on_floor(player: CharacterBody3D, frames_required: int = 8, max_frames: int = 240) -> bool:
	var on_floor := 0
	for _i in range(max_frames):
		await get_tree().physics_frame
		if player.is_on_floor():
			on_floor += 1
			if on_floor >= frames_required:
				return true
		else:
			on_floor = 0
	return false

func test_hammer_shape_cycles_all_block_groups_and_platforms() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _local_cell(world, player)

	# 1. Every representative block group from BlockPalette can be hammered through all 5 shapes.
	_select_hammer(player)
	for index in range(SHAPED_BLOCKS.size()):
		var block_id := str(SHAPED_BLOCKS[index])
		var model: int = int(world.GetBlockModel(block_id))
		assert_bool(model > 0).override_failure_message("Missing base model for %s" % block_id).is_true()
		var cell := base + Vector3i(4 + index * 2, 12, 4)
		tool.value = model
		tool.set_voxel(cell, model)
		assert_str(str(world.GetVoxelBlockId(cell))).is_equal(block_id)
		for expected_shape in [1, 2, 3, 4, 5, 0]:
			var hit_ok: bool = bool(player.HitVoxelWithTool(cell, "WoodenHammer"))
			assert_bool(hit_ok).override_failure_message(
				"Hammer failed for %s while cycling to shape %d" % [block_id, expected_shape]).is_true()
			assert_int(int(world.GetVoxelShape(cell))).override_failure_message(
				"%s expected shape %d" % [block_id, expected_shape]).is_equal(expected_shape)
			assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
				"%s lost base block identity at shape %d" % [block_id, expected_shape]).is_equal(block_id)

	# 2. Hardmode/Aether and brick shapes are registered and mined with base drops.
	var pearl_cell := base + Vector3i(4, 16, 8)
	tool.set_voxel(pearl_cell, int(world.GetBlockModel("Pearlstone")))
	_select_hammer(player)
	assert_bool(player.HammerVoxelAt(pearl_cell)).is_true()
	assert_bool(player.HammerVoxelAt(pearl_cell)).is_true()
	assert_int(int(world.GetVoxelShape(pearl_cell))).is_equal(2)
	assert_str(str(world.GetVoxelBlockId(pearl_cell))).is_equal("Pearlstone")
	# Shaped blocks persist with their exact shaped model ID.
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	var persisted_model := -1
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary and int(edit.get("X", 0)) == pearl_cell.x and \
				int(edit.get("Y", 0)) == pearl_cell.y and int(edit.get("Z", 0)) == pearl_cell.z:
				persisted_model = int(edit.get("ModelId", -1))
	assert_int(persisted_model).override_failure_message(
		"Shaped voxel edit was not persisted with its model ID").is_equal(
		int(world.GetVoxelModel(pearl_cell)))
	var pearl_before: int = int(player.CountInventoryItem("PearlstoneBlock"))
	assert_bool(player.HitVoxelWithTool(pearl_cell, "Picksaw")).is_true()
	assert_int(int(world.GetVoxelModel(pearl_cell))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("PearlstoneBlock"))).override_failure_message(
		"Mining a shaped Pearlstone block should drop one PearlstoneBlock").is_equal(pearl_before + 1)

	# 3. Platform hammer cycle 0 -> 2 -> 3 -> 1 -> 0 for base, late and terrain platforms.
	for platform_id in ["WoodPlatform", "GoldenPlatform", "SkywarePlatform", "EbonwoodPlatform"]:
		var cell := base + Vector3i(4, 18, 12 + (int(platform_id.hash()) % 3))
		var platform_model: int = int(world.GetBlockModel(str(platform_id)))
		tool.set_voxel(cell, platform_model)
		_select_hammer(player)
		for expected_shape in [2, 3, 1, 0]:
			assert_bool(player.HammerVoxelAt(cell)).override_failure_message(
				"Platform hammer failed for %s (wanted %d)" % [platform_id, expected_shape]).is_true()
			assert_int(int(world.GetVoxelShape(cell))).override_failure_message(
				"%s expected platform shape %d" % [platform_id, expected_shape]).is_equal(expected_shape)
			assert_str(str(world.GetVoxelBlockId(cell))).is_equal(str(platform_id))

	# 4. Trunks, leaves and cobwebs are not shaped.
	var trunk_cell := base + Vector3i(4, 20, 16)
	tool.set_voxel(trunk_cell, int(world.GetBlockModel("BorealTrunk")))
	_select_hammer(player)
	assert_bool(player.HammerVoxelAt(trunk_cell)).is_false()
	assert_int(int(world.GetVoxelShape(trunk_cell))).is_equal(0)
	assert_str(str(world.GetVoxelBlockId(trunk_cell))).is_equal("BorealTrunk")

	await Helper.dispose_world(self, world)

func test_slope_orientation_neighbors_and_collision_meshes() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _local_cell(world, player)
	_select_hammer(player)

	var stone: int = int(world.GetBlockModel("Stone"))

	# 1. Isolated block: full -> half -> 4 slopes -> full.
	var cell := base + Vector3i(3, 12, -4)
	_clear_box(world, tool, cell)
	tool.set_voxel(cell, stone)
	for expected_shape in [1, 2, 3, 4, 5, 0]:
		assert_bool(player.HammerVoxelAt(cell)).is_true()
		assert_int(int(world.GetVoxelShape(cell))).is_equal(expected_shape)

	# 2. Right-side solid neighbor flips slope order: [1, 3, 2, 5, 4, 0].
	var right_cell := base + Vector3i(7, 12, -4)
	_clear_box(world, tool, right_cell)
	tool.set_voxel(right_cell, stone)
	tool.set_voxel(right_cell + Vector3i.RIGHT, stone)
	for expected_shape in [1, 3, 2, 5, 4, 0]:
		assert_bool(player.HammerVoxelAt(right_cell)).is_true()
		assert_int(int(world.GetVoxelShape(right_cell))).override_failure_message(
			"Right-neighbor hammer expected shape %d" % expected_shape).is_equal(expected_shape)

	# 2b. Sloped/half neighbors are not full solid tiles (WorldGen.SolidTile), so they do not flip order.
	var shaped_neighbor_cell := base + Vector3i(19, 12, -4)
	var shaped_neighbor := shaped_neighbor_cell + Vector3i.RIGHT
	_clear_box(world, tool, shaped_neighbor_cell)
	tool.set_voxel(shaped_neighbor_cell, stone)
	tool.set_voxel(shaped_neighbor, stone)
	assert_bool(player.HammerVoxelAt(shaped_neighbor)).is_true()
	assert_int(int(world.GetVoxelShape(shaped_neighbor))).is_equal(1)
	for expected_shape in [1, 2, 3, 4, 5, 0]:
		assert_bool(player.HammerVoxelAt(shaped_neighbor_cell)).is_true()
		assert_int(int(world.GetVoxelShape(shaped_neighbor_cell))).override_failure_message(
			"Half-block neighbor should not flip slope order (expected %d)" % expected_shape).is_equal(expected_shape)

	# 3. Ceiling support flips to bottom-slope order: [1, 4, 5, 2, 3, 0].
	var ceiling_cell := base + Vector3i(11, 12, -4)
	var ceiling_neighbor := ceiling_cell + Vector3i.UP
	_clear_box(world, tool, ceiling_cell)
	tool.set_voxel(ceiling_cell, stone)
	tool.set_voxel(ceiling_neighbor, stone)
	for expected_shape in [1, 4, 5, 2, 3, 0]:
		assert_bool(player.HammerVoxelAt(ceiling_cell)).is_true()
		assert_int(int(world.GetVoxelShape(ceiling_cell))).override_failure_message(
			"Ceiling[] hammer expected shape %d (got %d)" % [expected_shape, int(world.GetVoxelShape(ceiling_cell))]).is_equal(expected_shape)

	# 4. Platform orientation: right solid neighbor -> [3, 2, 1, 0]; right-up diagonal -> shape 3.
	var platform_model: int = int(world.GetBlockModel("WoodPlatform"))
	var platform_cell := base + Vector3i(15, 12, -4)
	_clear_box(world, tool, platform_cell)
	tool.set_voxel(platform_cell, platform_model)
	tool.set_voxel(platform_cell + Vector3i.RIGHT, stone)
	for expected_shape in [3, 2, 1, 0]:
		assert_bool(player.HammerVoxelAt(platform_cell)).is_true()
		assert_int(int(world.GetVoxelShape(platform_cell))).is_equal(expected_shape)
	var diag_cell := base + Vector3i(3, 12, 0)
	_clear_box(world, tool, diag_cell)
	tool.set_voxel(diag_cell, platform_model)
	tool.set_voxel(diag_cell + Vector3i(1, 1, 0), platform_model)
	assert_bool(player.HammerVoxelAt(diag_cell)).is_true()
	assert_int(int(world.GetVoxelShape(diag_cell))).is_equal(3)

	# 5. Physical collision height checks (Jolt mesh / AABB) for stone half, slopes and platform.
	var stone_checks: Array = []
	var half_cell := base + Vector3i(3, 14, 4)
	_clear_box(world, tool, half_cell)
	tool.set_voxel(half_cell, stone)
	assert_bool(player.HammerVoxelAt(half_cell)).is_true()
	assert_int(int(world.GetVoxelShape(half_cell))).is_equal(1)
	stone_checks.append([half_cell, 0.5, half_cell.y + 0.5])

	var slope1_cell := base + Vector3i(7, 14, 4)
	_clear_box(world, tool, slope1_cell)
	tool.set_voxel(slope1_cell, stone)
	player.HammerVoxelAt(slope1_cell)
	player.HammerVoxelAt(slope1_cell)
	assert_int(int(world.GetVoxelShape(slope1_cell))).is_equal(2)
	stone_checks.append([slope1_cell, 0.15, slope1_cell.y + 0.85])
	stone_checks.append([slope1_cell, 0.85, slope1_cell.y + 0.15])

	var slope2_cell := base + Vector3i(11, 14, 4)
	_clear_box(world, tool, slope2_cell)
	tool.set_voxel(slope2_cell, stone)
	for _i in range(3):
		player.HammerVoxelAt(slope2_cell)
	assert_int(int(world.GetVoxelShape(slope2_cell))).is_equal(3)
	stone_checks.append([slope2_cell, 0.15, slope2_cell.y + 0.15])
	stone_checks.append([slope2_cell, 0.85, slope2_cell.y + 0.85])

	var platform_flat := base + Vector3i(15, 14, 4)
	_clear_box(world, tool, platform_flat)
	tool.set_voxel(platform_flat, platform_model)
	assert_bool(player.HammerVoxelAt(platform_flat)).is_true()
	assert_int(int(world.GetVoxelShape(platform_flat))).is_equal(2)
	stone_checks.append([platform_flat, 0.15, platform_flat.y + 0.85])
	stone_checks.append([platform_flat, 0.85, platform_flat.y + 0.15])

	# Voxel collision meshes rebuild asynchronously; wait once for the shared chunk batch.
	var collision_ready := false
	var missing_checks: Array = []
	for _i in range(360):
		await get_tree().physics_frame
		missing_checks = []
		for check in stone_checks:
			var check_cell: Vector3i = check[0]
			var floor_hit := _ray_down_local(world, player, Vector3(check_cell.x + float(check[1]), check_cell.y, check_cell.z + 0.5))
			if floor_hit.is_empty() or absf(world.Terrain.to_local(floor_hit.position).y - float(check[2])) > 0.1:
				missing_checks.append([check_cell, check[1], check[2], "MISS" if floor_hit.is_empty() else str(world.Terrain.to_local(floor_hit.position).y)])
		if missing_checks.is_empty():
			collision_ready = true
			break
	assert_bool(collision_ready).override_failure_message(
		"Jolt shaped collision mismatch after rebuild: %s" % str(missing_checks)).is_true()

	# 6. VoxelTool raycasts use shaped AABB approximations for every hammered cell.
	for ray_cell in [half_cell, slope1_cell, slope2_cell, platform_flat]:
		var rc = _voxel_ray_down(world, ray_cell)
		assert_object(rc).override_failure_message(
			"VoxelTool raycast missed shaped cell %s" % str(ray_cell)).is_not_null()
		if rc != null:
			assert_str(str(rc.position)).override_failure_message(
				"VoxelTool raycast hit %s instead of %s" % [str(rc.position), str(ray_cell)]).is_equal(str(ray_cell))

	await Helper.dispose_world(self, world)

func test_smooth_walking_up_and_down_stone_slopes_and_platform_stairs() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _local_cell(world, player)
	var x0 := base.x - 5
	var z0 := base.z
	var floor_y := base.y + 16
	const LANE_WIDTH := 5

	# Build two parallel 5-wide ramps in the loaded sky chunks:
	# lane 0 (center z0+0.5) = stone slopes (shape3 up / shape2 down),
	# lane 1 (center z0+8.5) = WoodPlatform stairs.
	# Ramp cells ascend diagonally: cell i at (x0+5+i, floor_y+1+i), top from F+i to F+i+1.
	# Landing continues F+4; descent mirrors to flat floor F.
	var stone: int = int(world.GetBlockModel("Stone"))
	var platform: int = int(world.GetBlockModel("WoodPlatform"))
	var stone_up: int = int(world.GetBlockModel("Stone", 3))
	var stone_down: int = int(world.GetBlockModel("Stone", 2))
	var platform_up: int = int(world.GetBlockModel("WoodPlatform", 3))
	var platform_down: int = int(world.GetBlockModel("WoodPlatform", 2))
	assert_bool(stone_up > 0 and stone_down > 0 and platform_up > 0 and platform_down > 0).is_true()

	for lane in range(2):
		var z_min := z0 - 2 + lane * 8
		var floor_model: int = stone if lane == 0 else platform
		var up_model: int = stone_up if lane == 0 else platform_up
		var down_model: int = stone_down if lane == 0 else platform_down
		for dz in range(LANE_WIDTH):
			var z := z_min + dz
			# Player start floor x0-9 .. x0+5.
			for x in range(x0 - 9, x0 + 6):
				tool.set_voxel(Vector3i(x, floor_y, z), floor_model)
				tool.set_voxel(Vector3i(x, floor_y + 1, z), 0)
			# Clear air above the whole walking lane.
			for x in range(x0 - 9, x0 + 30):
				for y in range(floor_y + 1, floor_y + 9):
					tool.set_voxel(Vector3i(x, y, z), 0)
			# Ascending ramp x0+5 .. x0+8 (4 cells), reaching top F+4 at x0+9.
			for i in range(4):
				tool.set_voxel(Vector3i(x0 + 5 + i, floor_y + 1 + i, z), up_model)
			# Landing x0+9 .. x0+13 at y=floor_y+4, top = F+4.
			for x in range(x0 + 9, x0 + 14):
				tool.set_voxel(Vector3i(x, floor_y + 4, z), floor_model)
			# Descending ramp x0+14 .. x0+17 (4 cells), reaching F at x0+18.
			for i in range(4):
				tool.set_voxel(Vector3i(x0 + 14 + i, floor_y + 4 - i, z), down_model)
			# Base floor continuing x0+18 .. x0+29.
			for x in range(x0 + 18, x0 + 30):
				tool.set_voxel(Vector3i(x, floor_y, z), floor_model)
				for y in range(floor_y + 1, floor_y + 9):
					tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame

	# Wait once for both lanes' collision meshes to stream before walking.
	var lanes_ready := false
	for _i in range(420):
		await get_tree().physics_frame
		var stone_hit := _ray_down_local(world, player, Vector3(x0 - 4.5, floor_y + 1, z0 + 0.5))
		var plat_hit := _ray_down_local(world, player, Vector3(x0 - 4.5, floor_y + 1, z0 + 8.5))
		if not stone_hit.is_empty() and not plat_hit.is_empty() and \
			absf(world.Terrain.to_local(stone_hit.position).y - (floor_y + 1.0)) <= 0.1 and \
			absf(world.Terrain.to_local(plat_hit.position).y - (floor_y + 1.0)) <= 0.1:
			lanes_ready = true
			break
	assert_bool(lanes_ready).override_failure_message(
		"Stone/platform lane collision never appeared").is_true()
	player.Speed = 8

	for lane in range(2):
		var z_center := z0 + 0.5 + lane * 8.0
		var lane_name := "stone slope" if lane == 0 else "platform stairs"
		player.global_position = world.Terrain.to_global(Vector3(x0 - 6.5, floor_y + 1 + 2.6, z_center))
		player.velocity = Vector3.ZERO
		player.rotation = Vector3.ZERO
		assert_bool(await _wait_until_on_floor(player, 8)).override_failure_message(
			"Player did not settle on %s lane" % lane_name).is_true()
		for _i in range(12):
			await get_tree().physics_frame
		var start_local: Vector3 = world.Terrain.to_local(player.global_position)
		var start_y := start_local.y
		var peak_y := start_y
		var min_y := start_y
		var max_frame_step := 0.0
		var floor_frames := 0
		var sample_frames := 0
		var prev_y := start_y
		Input.action_press("move_right")
		for _i in range(130):
			await get_tree().physics_frame
			var cur: Vector3 = world.Terrain.to_local(player.global_position)
			peak_y = maxf(peak_y, cur.y)
			min_y = minf(min_y, cur.y)
			max_frame_step = maxf(max_frame_step, absf(cur.y - prev_y))
			prev_y = cur.y
			sample_frames += 1
			if player.is_on_floor():
				floor_frames += 1
		Input.action_release("move_right")
		var end_local: Vector3 = world.Terrain.to_local(player.global_position)
		var climbed := peak_y - start_y
		var finished_flat := absf(end_local.y - start_y)
		assert_bool(end_local.x > x0 + 20.0).override_failure_message(
			"%s: player did not traverse ramps (start x=%.2f end x=%.2f)" % [
				lane_name, start_local.x, end_local.x]).is_true()
		assert_bool(climbed > 3.5).override_failure_message(
			"%s: player did not climb the ramp (climb=%.2f local cells)" % [lane_name, climbed]).is_true()
		assert_bool(finished_flat < 0.8).override_failure_message(
			"%s: player did not return to floor height after descent (delta=%.2f)" % [
				lane_name, finished_flat]).is_true()
		assert_bool(min_y > start_y - 0.8).override_failure_message(
			"%s: player fell through slope geometry (min=%.2f start=%.2f)" % [
				lane_name, min_y, start_y]).is_true()
		assert_bool(max_frame_step < 0.7).override_failure_message(
			"%s: vertical motion was not smooth (max step=%.2f local cells)" % [
				lane_name, max_frame_step]).is_true()
		assert_bool(float(floor_frames) / float(sample_frames) > 0.75).override_failure_message(
			"%s: player left floor too often (%d/%d frames)" % [
				lane_name, floor_frames, sample_frames]).is_true()
		for _i in range(10):
			await get_tree().physics_frame

	Input.action_release("move_right")
	await Helper.dispose_world(self, world)
