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


func test_mined_blocks_drop_matching_atlas_meshes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var lib: VoxelBlockyLibrary = load("res://src/blocks_library.tres")
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(12, 10, 0)
	for x in range(-2, 14):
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
		assert_bool(mined).override_failure_message(
			"Failed to mine %s" % block_id).is_true()
		var spawned := _drops(item_id)
		assert_int(spawned.size()).override_failure_message(
			"Expected 1 drop for %s -> %s" % [block_id, item_id]).is_equal(1)
		if spawned.is_empty():
			continue
		var drop = spawned[0]
		var visual: MeshInstance3D = drop.get_node("DropVisual")
		assert_object(visual).is_not_null()
		assert_bool(visual.mesh is ArrayMesh).override_failure_message(
			"%s drop must be ArrayMesh" % item_id).is_true()
		var mesh := visual.mesh as ArrayMesh
		assert_str(mesh.resource_name).is_equal(item_id)
		assert_bool(mesh.has_meta("inventory_icon")).is_true()
		assert_bool(mesh.get_meta("inventory_icon") is Texture2D).is_true()

		var mat := mesh.surface_get_material(0) as ShaderMaterial
		assert_object(mat).override_failure_message(
			"%s drop must use ShaderMaterial" % item_id).is_not_null()
		assert_str(mat.shader.resource_path).is_equal("res://src/block_drop.gdshader")
		var atlas_param = mat.get_shader_parameter("atlas")
		assert_bool(atlas_param is Texture2D).override_failure_message(
			"%s drop shader must bind atlas texture" % item_id).is_true()

		var aabb := mesh.get_aabb()
		assert_bool(aabb.get_center().length() < 0.001).override_failure_message(
			"%s drop mesh must be centered, got center=%s" % [item_id, str(aabb.get_center())]).is_true()
		var scaled_size: Vector3 = aabb.size * visual.scale
		var max_dim: float = scaled_size[scaled_size.max_axis_index()]
		assert_bool(max_dim > 0.25 and max_dim <= 0.451).override_failure_message(
			"%s scaled max_dim=%f out of range (0.25, 0.451]" % [item_id, max_dim]).is_true()

		if is_cube:
			var arrays := mesh.surface_get_arrays(0)
			var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
			var uvs: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
			assert_int(verts.size()).override_failure_message(
				"%s cube drop must have 24 vertices" % item_id).is_equal(24)
			assert_int(indices.size()).override_failure_message(
				"%s cube drop must have 36 indices" % item_id).is_equal(36)
			var cube_model := lib.get_model(model_idx) as VoxelBlockyModelCube
			assert_object(cube_model).is_not_null()
			# Grass drops DirtBlock whose atlas row matches Dirt (not Grass).
			var expected_model := cube_model
			if item_id == "DirtBlock" and block_id == "Grass":
				expected_model = lib.get_model(int(world.GetBlockModel("Dirt"))) as VoxelBlockyModelCube
			var expected_row: int = expected_model.get_tile(VoxelBlockyModel.SIDE_POSITIVE_Z).y
			var atlas_size: Vector2 = mat.get_shader_parameter("atlas_size")
			for uv in uvs:
				var row := int(floor(uv.y * atlas_size.y))
				assert_int(row).override_failure_message(
					"%s UV row %d != expected %d" % [item_id, row, expected_row]).is_equal(expected_row)

	# Client-side multiplayer proxy must use the exact same block_drop.gdshader ArrayMesh.
	var proxy_pos: Vector3 = world.Terrain.to_global(Vector3(origin) + Vector3.ONE * 0.5)
	world.Network.ClientSpawnDrop(77, "DirtBlock", 1, proxy_pos)
	var proxy_visual := world.get_node("NetDrop_77/DropVisual") as MeshInstance3D
	assert_object(proxy_visual).is_not_null()
	assert_bool(proxy_visual.mesh is ArrayMesh).is_true()
	var proxy_mat := proxy_visual.mesh.surface_get_material(0) as ShaderMaterial
	assert_object(proxy_mat).is_not_null()
	assert_str(proxy_mat.shader.resource_path).is_equal("res://src/block_drop.gdshader")
	world.Network.ClientRemoveDrop(77)

	# Non-cube sculpted items retain their .res meshes and lighting behavior.
	for item_id in ["CopperOre", "Wood", "Rope"]:
		var drop = world.SpawnManager.SpawnDroppedItem(item_id, 1, proxy_pos)
		assert_object(drop).is_not_null()
		var visual: MeshInstance3D = drop.get_node("DropVisual")
		assert_bool(visual.mesh is ArrayMesh).is_true()
		var mat0 := visual.mesh.surface_get_material(0)
		assert_bool(mat0 is StandardMaterial3D).override_failure_message(
			"%s must keep its .res ArrayMesh" % item_id).is_true()
		var override_mat := visual.get_surface_override_material(0) as ShaderMaterial
		assert_object(override_mat).override_failure_message(
			"%s must receive item_drop_voxel.gdshader override" % item_id).is_not_null()
		assert_str(override_mat.shader.resource_path).is_equal("res://src/item_drop_voxel.gdshader")
		drop.free()

	var torch_drop = world.SpawnManager.SpawnDroppedItem("Torch", 1, proxy_pos)
	assert_object(torch_drop).is_not_null()
	var torch_visual: MeshInstance3D = torch_drop.get_node("DropVisual")
	var torch_mesh := torch_visual.mesh as ArrayMesh
	assert_int(torch_mesh.get_surface_count()).is_equal(2)
	var torch_flame_override := torch_visual.get_surface_override_material(1)
	assert_object(torch_flame_override).override_failure_message(
		"Torch emissive flame surface must not be overridden").is_null()
	torch_drop.free()

	# Existing .res assets remain intact for ItemArt / DropVisual.ModelFor compatibility.
	for item_id in ["DirtBlock", "StoneBlock", "IceBlock", "GrayBrick"]:
		assert_bool(world.SpawnManager.SpawnDroppedItem(item_id, 1, proxy_pos) != null).is_true()
		var res_exists := ResourceLoader.exists("res://src/items/models/%s.res" % item_id)
		if item_id != "GrayBrick":
			assert_bool(res_exists).is_true()
	await _clear_drops()
	await Helper.dispose_world(self, world)
