extends SceneTree

# Verifies vanilla hammer shape cycling (full -> half -> 4 slopes -> full), neighbor-driven
# slope orientation, persistent base block identity, mesh-collision walkability and raycasts.

var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func air_cell(offset: Vector3i, min_dy := 4) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(min_dy, 24):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0:
			return c
	return base + offset + Vector3i(0, 12, 0)

func place_block(cell: Vector3i, item := "StoneBlock") -> bool:
	player.GiveItem(item, 1)
	player.SelectItemById(item)
	return player.PlaceSelectedBlockAt(cell)

func select_hammer(item := "WoodenHammer") -> void:
	if player.CountInventoryItem(item) == 0:
		player.GiveItem(item, 1)
	player.SelectItemById(item)

func ray_down_local(local_pos: Vector3) -> Dictionary:
	var space := player.get_world_3d().direct_space_state
	var terrain = current_scene.Terrain
	var from: Vector3 = terrain.to_global(local_pos + Vector3(0, 2, 0))
	var to: Vector3 = terrain.to_global(local_pos + Vector3(0, -2, 0))
	var q := PhysicsRayQueryParameters3D.create(from, to)
	q.exclude = [player.get_rid()]
	return space.intersect_ray(q)

func wait_for_floor_hit(local_pos: Vector3, expected_y: float, tol := 0.12) -> bool:
	# Voxel collision mesh blocks are rebuilt asynchronously after edits; allow
	# up to 15 s under heavy sequential test load instead of a ~7 s limit.
	for _i in range(900):
		await physics_frame
		var hit := ray_down_local(local_pos)
		if not hit.is_empty():
			var local: Vector3 = current_scene.Terrain.to_local(hit.position)
			if abs(local.y - expected_y) <= tol:
				return true
	return false

func run_checks():
	select_hammer()
	# 1. Isolated block cycles full -> half -> slope1 -> slope2 -> slope3 -> slope4 -> full.
	var cell := air_cell(Vector3i(3, 0, 3))
	if not place_block(cell):
		return fail("Could not place StoneBlock for hammer cycle.")
	select_hammer()
	if current_scene.GetVoxelShape(cell) != 0 or current_scene.GetVoxelBlockId(cell) != "Stone":
		return fail("Fresh placed block must be a full Stone block.")
	for shape in [1, 2, 3, 4, 5, 0]:
		if not player.HammerVoxelAt(cell):
			return fail("Hammer strike failed while cycling to shape %d." % shape)
		if current_scene.GetVoxelShape(cell) != shape:
			return fail("Expected shape %d after hammer, got %d." % [shape, current_scene.GetVoxelShape(cell)])
		if current_scene.GetVoxelBlockId(cell) != "Stone":
			return fail("Hammered shape lost its base block identity.")

	# 1b. Real UseSelectedItem path: camera ray + WoodenHammer pounds the targeted block.
	# WoodenHammer has tileBoost -1 (vanilla Simple reach: X 4, Y 2), so target the
	# first air cell at the player's height instead of dy=4 which is outside reach.
	var use_cell := air_cell(Vector3i(0, 0, -2), 0)
	if current_scene.GetVoxelModel(use_cell) != 0:
		return fail("UseSelectedItem hammer cell is not air.")
	if not place_block(use_cell):
		return fail("Could not place block for UseSelectedItem hammer test.")
	select_hammer()
	var use_cam: Camera3D = root.get_camera_3d()
	var target_world: Vector3 = current_scene.Terrain.to_global(Vector3(use_cell.x + 0.5, use_cell.y + 0.5, use_cell.z + 0.5))
	use_cam.look_at(target_world, Vector3.UP)
	await physics_frame
	await physics_frame
	var before_use_model: int = current_scene.GetVoxelModel(use_cell)
	player.UseSelectedItem()
	await process_frame
	if current_scene.GetVoxelShape(use_cell) != 1 or current_scene.GetVoxelModel(use_cell) == before_use_model:
		return fail("UseSelectedItem with WoodenHammer did not pound the aimed block to half shape.")
	if current_scene.GetVoxelBlockId(use_cell) != "Stone":
		return fail("UseSelectedItem hammer changed the block identity.")

	# 2. Mining a shaped block uses the base block's stats and drops StoneBlock.
	if not player.HammerVoxelAt(cell):
		return fail("Could not hammer to half block for mining test.")
	var stone_before: int = player.CountInventoryItem("StoneBlock")
	player.HitVoxelWithTool(cell, "IronPickaxe")
	player.HitVoxelWithTool(cell, "IronPickaxe")
	if not player.HitVoxelWithTool(cell, "IronPickaxe"):
		return fail("IronPickaxe should break the hammered half Stone block in 3 hits.")
	if current_scene.GetVoxelModel(cell) != 0:
		return fail("Hammered block was not removed after breaking.")
	# Vanilla Item.NewItem drops are physical DroppedItem nodes; collect them before
	# checking the inventory.
	player.CollectAllWorldDropsForTest()
	if player.CountInventoryItem("StoneBlock") != stone_before + 1:
		return fail("Breaking a shaped block did not drop the base StoneBlock item.")

	# 3. Right neighbor flips slope orientation (num12=2, num13=1).
	var cell_right := air_cell(Vector3i(6, 0, 3))
	if not place_block(cell_right):
		return fail("Could not place orientation test block.")
	var right_neighbor := cell_right + Vector3i.RIGHT
	if current_scene.GetVoxelModel(right_neighbor) != 0:
		return fail("Right neighbor cell is not air.")
	if not place_block(right_neighbor):
		return fail("Could not place right neighbor block.")
	select_hammer()
	for shape in [1, 3, 2, 5, 4, 0]:
		if not player.HammerVoxelAt(cell_right):
			return fail("Orientation hammer strike failed (wanted shape %d)." % shape)
		if current_scene.GetVoxelShape(cell_right) != shape:
			return fail("Neighbor orientation expected shape %d, got %d." % [shape, current_scene.GetVoxelShape(cell_right)])

	# 4. Ceiling support flips to bottom-slope order (slope3, slope4, slope1, slope2).
	var cell_up := air_cell(Vector3i(6, 0, 6))
	if not place_block(cell_up):
		return fail("Could not place ceiling test block.")
	var upper := cell_up + Vector3i.UP
	if current_scene.GetVoxelModel(upper) != 0 or not place_block(upper):
		return fail("Could not place ceiling support block.")
	select_hammer()
	for shape in [1, 4, 5, 2, 3, 0]:
		if not player.HammerVoxelAt(cell_up):
			return fail("Ceiling hammer strike failed (wanted shape %d)." % shape)
		if current_scene.GetVoxelShape(cell_up) != shape:
			return fail("Ceiling orientation expected shape %d, got %d." % [shape, current_scene.GetVoxelShape(cell_up)])

	# 5. Mesh collision: slope1 top descends from high-left (+Y at low X) to low-right.
	var slope_cell := air_cell(Vector3i(3, 0, 6))
	if not place_block(slope_cell):
		return fail("Could not place collision slope block.")
	select_hammer()
	player.HammerVoxelAt(slope_cell) # half
	player.HammerVoxelAt(slope_cell) # slope1
	if current_scene.GetVoxelShape(slope_cell) != 2:
		return fail("Collision test block is not slope1.")
	if not await wait_for_floor_hit(Vector3(slope_cell.x + 0.15, slope_cell.y, slope_cell.z + 0.5),
			slope_cell.y + 0.85):
		return fail("Slope1 high side collision missing/wrong (ray did not hit at +0.85).")
	if not await wait_for_floor_hit(Vector3(slope_cell.x + 0.85, slope_cell.y, slope_cell.z + 0.5),
			slope_cell.y + 0.15):
		return fail("Slope1 low side collision missing/wrong (ray did not hit at +0.15).")

	# 6. Half-block collision is exactly half height.
	var half_cell := air_cell(Vector3i(3, 0, 9))
	if not place_block(half_cell):
		return fail("Could not place half-block collision test block.")
	select_hammer()
	if not player.HammerVoxelAt(half_cell) or current_scene.GetVoxelShape(half_cell) != 1:
		return fail("Could not create half block.")
	if not await wait_for_floor_hit(Vector3(half_cell.x + 0.5, half_cell.y, half_cell.z + 0.5),
			half_cell.y + 0.5):
		return fail("Half-block collision top is not at half height.")

	# 7. VoxelTool raycast uses shaped collision AABBs (interactive hammer/placement target).
	var tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var ray_origin: Vector3 = current_scene.Terrain.to_global(
		Vector3(slope_cell.x + 0.4, slope_cell.y + 2.0, slope_cell.z + 0.5))
	var rc = tool.raycast(ray_origin, Vector3.DOWN, 4.0 * 0.5)
	if rc == null or rc.position != slope_cell:
		return fail("VoxelTool raycast missed the hammered slope.")

	print("Hammer full/half/4 slopes cycling, orientation, drops, collision and raycast passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("HAMMER_SHAPES_FAIL: " + reason)
	quit(1)
