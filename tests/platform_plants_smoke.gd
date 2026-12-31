extends SceneTree

# Verifies hammerable WoodPlatform voxel variants (flat -> slopes -> half -> flat),
# neighbor orientation, mesh collision/AABB raycasts, and non-solid decorative plants
# generated on Grass that are cut by tools or replaced by block placement.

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

func base_cell() -> Vector3i:
	return Vector3i((player.global_position / 0.5).floor())

func air_cell(offset: Vector3i, min_dy := 4) -> Vector3i:
	var base := base_cell()
	for dy in range(min_dy, 24):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0:
			return c
	return base + offset + Vector3i(0, 12, 0)

func air_pair(offset: Vector3i, neighbor_offset: Vector3i) -> Vector3i:
	var base := base_cell()
	for dy in range(4, 28):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0 and current_scene.GetVoxelModel(c + neighbor_offset) == 0:
			return c
	return base + offset + Vector3i(0, 12, 0)

func place_block(cell: Vector3i, item: String) -> bool:
	player.GiveItem(item, 1)
	player.SelectItemById(item)
	return player.PlaceSelectedBlockAt(cell)

func select_item(item: String) -> void:
	if player.CountInventoryItem(item) == 0:
		player.GiveItem(item, 1)
	player.SelectItemById(item)

func select_hammer() -> void:
	select_item("WoodenHammer")

func ray_local(from_local: Vector3, to_local: Vector3) -> Dictionary:
	var space := player.get_world_3d().direct_space_state
	var terrain = current_scene.Terrain
	var q := PhysicsRayQueryParameters3D.create(terrain.to_global(from_local), terrain.to_global(to_local))
	q.exclude = [player.get_rid()]
	return space.intersect_ray(q)

func ray_down_local(local_pos: Vector3) -> Dictionary:
	return ray_local(local_pos + Vector3(0, 2, 0), local_pos + Vector3(0, -2, 0))

func wait_for_floor_hit(local_pos: Vector3, expected_y: float, tol := 0.12) -> bool:
	# Async voxel collision rebuild can exceed 7 s under heavy sequential test load.
	for _i in range(900):
		await physics_frame
		var hit := ray_down_local(local_pos)
		if not hit.is_empty():
			var local: Vector3 = current_scene.Terrain.to_local(hit.position)
			if abs(local.y - expected_y) <= tol:
				return true
	return false

func voxel_ray_down(cell: Vector3i) -> Variant:
	var tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var origin: Vector3 = current_scene.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 2.0, cell.z + 0.5))
	return tool.raycast(origin, Vector3.DOWN, 4.0 * 0.5)

func run_checks():
	# 1. WoodPlatform is a voxel block with the vanilla platform hammer cycle 0 -> 2 -> 3 -> 1 -> 0.
	var platform_cell := air_cell(Vector3i(4, 0, -3))
	if not place_block(platform_cell, "WoodPlatform"):
		return fail("Could not place WoodPlatform voxel.")
	if current_scene.GetVoxelBlockId(platform_cell) != "WoodPlatform" or current_scene.GetVoxelShape(platform_cell) != 0:
		return fail("Fresh platform must be shape 0 WoodPlatform.")
	select_hammer()
	for shape in [2, 3, 1, 0]:
		if not player.HammerVoxelAt(platform_cell):
			return fail("Platform hammer strike failed (wanted shape %d)." % shape)
		if current_scene.GetVoxelShape(platform_cell) != shape:
			return fail("Platform cycle expected shape %d, got %d." % [shape, current_scene.GetVoxelShape(platform_cell)])
		if current_scene.GetVoxelBlockId(platform_cell) != "WoodPlatform":
			return fail("Hammered platform lost its block identity.")

	# 1b. Real UseSelectedItem camera ray hammers a platform. WoodenHammer has
	# tileBoost -1 (vanilla Simple reach X 4, Y 2); aim at the air cell at player height.
	var use_cell := air_cell(Vector3i(0, 0, -3), 0)
	if not place_block(use_cell, "WoodPlatform"):
		return fail("Could not place platform for UseSelectedItem hammer test.")
	select_hammer()
	var cam: Camera3D = root.get_camera_3d()
	# WoodPlatform is a thin slab at the cell top; aim at that top surface instead of
	# the empty lower half of the cell.
	var target_world: Vector3 = current_scene.Terrain.to_global(Vector3(use_cell.x + 0.5, use_cell.y + 0.95, use_cell.z + 0.5))
	cam.look_at(target_world, Vector3.UP)
	await physics_frame
	await physics_frame
	player.UseSelectedItem()
	await process_frame
	if current_scene.GetVoxelShape(use_cell) != 2 or current_scene.GetVoxelBlockId(use_cell) != "WoodPlatform":
		return fail("UseSelectedItem hammer did not turn aimed platform into slope1.")

	# 2. Solid right neighbor flips platform stair orientation (0 -> slope2 -> slope1 -> half -> flat).
	var right_cell := air_pair(Vector3i(7, 0, -3), Vector3i.RIGHT)
	if not place_block(right_cell, "WoodPlatform"):
		return fail("Could not place platform orientation test block.")
	if not place_block(right_cell + Vector3i.RIGHT, "StoneBlock"):
		return fail("Could not place solid right neighbor for platform orientation test.")
	select_hammer()
	for shape in [3, 2, 1, 0]:
		if not player.HammerVoxelAt(right_cell):
			return fail("Platform orientation hammer failed (wanted %d)." % shape)
		if current_scene.GetVoxelShape(right_cell) != shape:
			return fail("Platform neighbor orientation expected shape %d, got %d." % [shape, current_scene.GetVoxelShape(right_cell)])

	# 2b. Diagonal platform neighbor (right-up in Y-up world = x+1,y-1 in Terraria) flips orientation.
	var diag_cell := air_pair(Vector3i(-7, 0, -3), Vector3i(1, 1, 0))
	if not place_block(diag_cell, "WoodPlatform") or not place_block(diag_cell + Vector3i(1, 1, 0), "WoodPlatform"):
		return fail("Could not place diagonal platform neighbors.")
	select_hammer()
	if not player.HammerVoxelAt(diag_cell) or current_scene.GetVoxelShape(diag_cell) != 3:
		return fail("Diagonal platform neighbor did not flip first stair to slope2.")

	# 3. Flat platform collision top is at the cell top, and VoxelTool raycast hits its slab AABB.
	var flat_cell := air_cell(Vector3i(4, 0, 4))
	if not place_block(flat_cell, "WoodPlatform"):
		return fail("Could not place flat platform collision block.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.5, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 1.0):
		return fail("Flat platform collision top is not at cell top.")
	var flat_rc = voxel_ray_down(flat_cell)
	if flat_rc == null or flat_rc.position != flat_cell:
		return fail("VoxelTool raycast missed the flat platform.")

	# 4. Slope1 platform top descends from high -X to low +X; slope2 is mirrored.
	select_hammer()
	player.HammerVoxelAt(flat_cell) # slope1 (shape 2)
	if current_scene.GetVoxelShape(flat_cell) != 2:
		return fail("Platform did not enter slope1.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.15, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 0.85):
		return fail("Platform slope1 high side collision wrong.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.85, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 0.15):
		return fail("Platform slope1 low side collision wrong.")
	player.HammerVoxelAt(flat_cell) # slope2 (shape 3)
	if current_scene.GetVoxelShape(flat_cell) != 3:
		return fail("Platform did not enter slope2.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.15, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 0.15):
		return fail("Platform slope2 low side collision wrong.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.85, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 0.85):
		return fail("Platform slope2 high side collision wrong.")

	# 5. Half platform sits at half height and still raycasts.
	player.HammerVoxelAt(flat_cell) # half (shape 1)
	if current_scene.GetVoxelShape(flat_cell) != 1:
		return fail("Platform did not enter half shape.")
	if not await wait_for_floor_hit(Vector3(flat_cell.x + 0.5, flat_cell.y, flat_cell.z + 0.5), flat_cell.y + 0.5):
		return fail("Half platform collision top is not at half height.")
	var half_rc = voxel_ray_down(flat_cell)
	if half_rc == null or half_rc.position != flat_cell:
		return fail("VoxelTool raycast missed the half platform.")

	# 6. Pickaxe breaks hammered platform and drops WoodPlatform (tile 19, IronPickaxe 40 -> 3 hits).
	var platform_before: int = player.CountInventoryItem("WoodPlatform")
	if player.HitVoxelWithTool(flat_cell, "IronPickaxe") or player.HitVoxelWithTool(flat_cell, "IronPickaxe"):
		return fail("IronPickaxe should not break the platform before 3 hits.")
	if not player.HitVoxelWithTool(flat_cell, "IronPickaxe"):
		return fail("IronPickaxe third hit should break the half platform.")
	if current_scene.GetVoxelModel(flat_cell) != 0:
		return fail("Platform was not removed after breaking.")
	player.CollectAllWorldDropsForTest()
	if player.CountInventoryItem("WoodPlatform") != platform_before + 1:
		return fail("Breaking WoodPlatform did not drop a WoodPlatform item.")

	# 7. Generator places deterministic non-solid decorative plants on grass.
	var found_plants := 0
	var plant_ids := ["TallGrass", "YellowMarigold", "SkyBlueFlower"]
	var base := base_cell()
	for x in range(base.x - 14, base.x + 15):
		for z in range(base.z - 14, base.z + 15):
			for y in range(base.y - 6, base.y + 10):
				var id: String = current_scene.GetVoxelBlockId(Vector3i(x, y, z))
				if id in plant_ids:
					found_plants += 1
	if found_plants < 5:
		return fail("Expected generated decorative plants near spawn, found only %d." % found_plants)

	# 8. Plant model is non-colliding physically, but targetable by VoxelTool raycasts.
	var plant_cell := air_cell(Vector3i(-3, 0, 2), 0)
	var tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var marigold_model: int = current_scene.GetBlockModel("YellowMarigold")
	if marigold_model <= 0:
		return fail("YellowMarigold voxel model is missing.")
	tool.set_voxel(plant_cell, marigold_model)
	var plant_hit := ray_local(
		Vector3(plant_cell.x + 0.5, plant_cell.y + 1.8, plant_cell.z + 0.5),
		Vector3(plant_cell.x + 0.5, plant_cell.y + 0.1, plant_cell.z + 0.5))
	if not plant_hit.is_empty():
		return fail("Decorative plant should not have physics collision.")
	var plant_rc = voxel_ray_down(plant_cell)
	if plant_rc == null or plant_rc.position != plant_cell:
		return fail("VoxelTool raycast missed the decorative plant.")
	if current_scene.GetBlockDropItemId("YellowMarigold") != "":
		return fail("Decorative flowers should not drop a block item.")

	# 9. Real hammer swing cuts a targeted plant through the camera terrain raycast.
	select_hammer()
	var plant_target: Vector3 = current_scene.Terrain.to_global(Vector3(plant_cell.x + 0.5, plant_cell.y + 0.5, plant_cell.z + 0.5))
	cam.look_at(plant_target, Vector3.UP)
	await physics_frame
	await physics_frame
	player.UseSelectedItem()
	await process_frame
	if current_scene.GetVoxelModel(plant_cell) != 0:
		return fail("UseSelectedItem hammer did not cut the targeted decorative plant.")

	# 10. Placing a block replaces a decorative plant; pickaxe cutting also removes one.
	var place_cell := air_cell(Vector3i(-4, 0, 8))
	tool.set_voxel(place_cell, current_scene.GetBlockModel("TallGrass"))
	if not place_block(place_cell, "StoneBlock"):
		return fail("Placing StoneBlock over a decorative plant failed.")
	if current_scene.GetVoxelBlockId(place_cell) != "Stone" or current_scene.GetVoxelShape(place_cell) != 0:
		return fail("StoneBlock did not replace the decorative plant.")
	var cut_cell := air_cell(Vector3i(-7, 0, 8))
	tool.set_voxel(cut_cell, current_scene.GetBlockModel("SkyBlueFlower"))
	if not player.HitVoxelWithTool(cut_cell, "IronPickaxe"):
		return fail("IronPickaxe did not cut the decorative flower.")
	if current_scene.GetVoxelModel(cut_cell) != 0:
		return fail("Decorative flower was not removed by cutting.")

	print("Platform hammer cycling, slopes, collision, raycast, and decorative plants passed!")
	tool = null
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(0)

func fail(reason: String):
	push_error("PLATFORM_PLANTS_FAIL: " + reason)
	quit(1)
