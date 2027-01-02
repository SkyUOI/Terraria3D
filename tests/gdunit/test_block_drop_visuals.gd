class_name TestBlockDropVisuals
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const BLOCK_CASES := [
	["Dirt", "DirtBlock", true],
	["Grass", "DirtBlock", true],
	["Stone", "StoneBlock", true],
	["Sand", "SandBlock", true],
	["Mud", "MudBlock", true],
	["Snow", "SnowBlock", true],
	["Ice", "IceBlock", true],
	["GrayBrick", "GrayBrick", true],
	["Ebonstone", "EbonstoneBlock", true],
	["WoodPlatform", "WoodPlatform", false],
	["StonePlatform", "StonePlatform", false],
	["GoldenPlatform", "GoldenPlatform", false],
]

const NEW_ITEM_RES_CASES := [
	"WorkBench",
	"Furnace",
	"IronAnvil",
	"WoodenChair",
	"AdamantiteForge",
	"TeleportationPylonPurity",
	"PlanterasBulb",
]

const PLACED_FURNITURE_CASES := [
	"Campfire",
	"WoodenCrate",
	"Bed",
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame


func _drops(item_id: String) -> Array:
	var out := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			out.append(node)
	return out


func test_mined_blocks_drop_matching_res_models() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(12, 10, 0)
	for x in range(-2, 16):
		for y in range(-2, 6):
			for z in range(-2, 3):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)

	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectItemById("Picksaw")

	for i in range(BLOCK_CASES.size()):
		await _clear_drops()
		var case_data: Array = BLOCK_CASES[i]
		var block_id: String = case_data[0]
		var item_id: String = case_data[1]
		var is_cube: bool = case_data[2]
		var cell := origin + Vector3i(i, 0, 0)
		var model_idx := int(world.GetBlockModel(block_id))
		assert_int(model_idx).override_failure_message("Missing block model %s" % block_id).is_greater(0)
		tool.set_voxel(cell, model_idx)

		var mined := bool(player.HitVoxelWithTool(cell, "Picksaw"))
		if not mined and block_id == "Grass":
			# Vanilla KillTile(fail:true) transforms Grass -> Dirt on the first strike.
			assert_int(int(tool.get_voxel(cell))).is_equal(int(world.GetBlockModel("Dirt")))
			mined = bool(player.HitVoxelWithTool(cell, "Picksaw"))
		assert_bool(mined).override_failure_message("Failed to mine %s" % block_id).is_true()
		var spawned := _drops(item_id)
		assert_int(spawned.size()).override_failure_message(
			"Expected 1 drop for %s -> %s" % [block_id, item_id]).is_equal(1)
		if spawned.is_empty():
			continue

		var visual: MeshInstance3D = spawned[0].get_node("DropVisual")
		assert_object(visual).is_not_null()
		assert_bool(visual.mesh is ArrayMesh).override_failure_message(
			"%s drop must be ArrayMesh" % item_id).is_true()
		var mesh := visual.mesh as ArrayMesh
		assert_str(mesh.resource_name).is_equal(item_id)
		assert_str(mesh.resource_path).is_equal("res://src/items/models/%s.res" % item_id)
		assert_bool(mesh.has_meta("inventory_icon")).is_true()
		assert_bool(mesh.get_meta("inventory_icon") is Texture2D).is_true()

		var override_mat := visual.get_surface_override_material(0) as ShaderMaterial
		assert_object(override_mat).override_failure_message(
			"%s must receive item_drop_voxel.gdshader override" % item_id).is_not_null()
		assert_str(override_mat.shader.resource_path).is_equal("res://src/item_drop_voxel.gdshader")

		var aabb := mesh.get_aabb()
		var scaled_size: Vector3 = aabb.size * visual.scale
		var max_dim: float = scaled_size[scaled_size.max_axis_index()]
		assert_bool(max_dim <= 0.451).override_failure_message(
			"%s scaled max_dim=%f exceeds 0.451" % [item_id, max_dim]).is_true()
		if is_cube:
			assert_bool(mesh.has_meta("terrain_block_drop")).is_true()
			assert_float(max_dim).is_equal_approx(0.30, 0.002)
			# Verify no black 2D icon outline on the top face for common terrain blocks.
			if item_id in ["DirtBlock", "StoneBlock", "SandBlock", "GrayBrick"]:
				var arrays := mesh.surface_get_arrays(0)
				var norms: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
				var cols: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
				var top_count := 0
				var top_lum_sum := 0.0
				for vi in range(norms.size()):
					if norms[vi].y > 0.5:
						top_count += 1
						var c := cols[vi]
						top_lum_sum += (c.r + c.g + c.b) / 3.0
				assert_int(top_count).is_greater(0)
				assert_bool(top_lum_sum / float(top_count) > 0.08).override_failure_message(
					"%s top face luminance too dark: %f" % [item_id, top_lum_sum / float(top_count)]).is_true()
		else:
			assert_bool(mesh.has_meta("terrain_platform_drop")).is_true()
			assert_float(max_dim).is_equal_approx(0.36, 0.002)

	# Client-side multiplayer proxy must render the exact same .res ArrayMesh + voxel shader.
	var proxy_pos: Vector3 = world.Terrain.to_global(Vector3(origin) + Vector3.ONE * 0.5)
	world.Network.ClientSpawnDrop(77, "GrayBrick", 1, proxy_pos)
	var proxy_visual := world.get_node("NetDrop_77/DropVisual") as MeshInstance3D
	assert_object(proxy_visual).is_not_null()
	assert_bool(proxy_visual.mesh is ArrayMesh).is_true()
	assert_str(proxy_visual.mesh.resource_path).is_equal("res://src/items/models/GrayBrick.res")
	var proxy_override := proxy_visual.get_surface_override_material(0) as ShaderMaterial
	assert_object(proxy_override).is_not_null()
	assert_str(proxy_override.shader.resource_path).is_equal("res://src/item_drop_voxel.gdshader")
	world.Network.ClientRemoveDrop(77)

	# Newly modeled stations, furniture, pylons, and Plantera's Bulb use src/items/models/*.res.
	for item_id in NEW_ITEM_RES_CASES:
		var drop = world.SpawnManager.SpawnDroppedItem(item_id, 1, proxy_pos)
		assert_object(drop).override_failure_message("Failed spawning %s" % item_id).is_not_null()
		var visual: MeshInstance3D = drop.get_node("DropVisual")
		assert_bool(visual.mesh is ArrayMesh).is_true()
		assert_str(visual.mesh.resource_path).is_equal("res://src/items/models/%s.res" % item_id)
		var override_mat := visual.get_surface_override_material(0) as ShaderMaterial
		assert_object(override_mat).is_not_null()
		assert_str(override_mat.shader.resource_path).is_equal("res://src/item_drop_voxel.gdshader")
		var scaled_size: Vector3 = visual.mesh.get_aabb().size * visual.scale
		assert_bool(scaled_size[scaled_size.max_axis_index()] <= 0.451).is_true()
		drop.free()

	# Placed furniture drops reuse src/furniture/placed/*.res as 3D miniatures.
	for item_id in PLACED_FURNITURE_CASES:
		var drop = world.SpawnManager.SpawnDroppedItem(item_id, 1, proxy_pos)
		assert_object(drop).override_failure_message("Failed spawning %s" % item_id).is_not_null()
		var visual: MeshInstance3D = drop.get_node("DropVisual")
		assert_bool(visual.mesh is ArrayMesh).override_failure_message(
			"%s drop should reuse placed 3D ArrayMesh" % item_id).is_true()
		assert_str(visual.mesh.resource_path).is_equal("res://src/furniture/placed/%s.res" % item_id)
		var scaled_size: Vector3 = visual.mesh.get_aabb().size * visual.scale
		assert_bool(scaled_size[scaled_size.max_axis_index()] <= 0.451).is_true()
		drop.free()

	# Non-cube sculpted items retain their .res meshes and torch flame stays emissive.
	for item_id in ["CopperOre", "Wood", "Rope"]:
		var drop = world.SpawnManager.SpawnDroppedItem(item_id, 1, proxy_pos)
		assert_object(drop).is_not_null()
		var visual: MeshInstance3D = drop.get_node("DropVisual")
		assert_bool(visual.mesh is ArrayMesh).is_true()
		var mat0 := visual.mesh.surface_get_material(0)
		assert_bool(mat0 is StandardMaterial3D).is_true()
		var override_mat := visual.get_surface_override_material(0) as ShaderMaterial
		assert_object(override_mat).is_not_null()
		assert_str(override_mat.shader.resource_path).is_equal("res://src/item_drop_voxel.gdshader")
		drop.free()

	var torch_drop = world.SpawnManager.SpawnDroppedItem("Torch", 1, proxy_pos)
	assert_object(torch_drop).is_not_null()
	var torch_visual: MeshInstance3D = torch_drop.get_node("DropVisual")
	var torch_mesh := torch_visual.mesh as ArrayMesh
	assert_int(torch_mesh.get_surface_count()).is_equal(2)
	assert_object(torch_visual.get_surface_override_material(1)).override_failure_message(
		"Torch emissive flame surface must not be overridden").is_null()
	torch_drop.free()

	await _clear_drops()
	await Helper.dispose_world(self, world)
