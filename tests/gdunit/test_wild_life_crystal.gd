extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const CRYSTAL_MESH_PATH := "res://resources/tiles/models/lifecrystalblock.res"
const MODEL_NAME := "lifecrystalblock"
const PART_MODEL_NAME := "lifecrystalblock_part"
const COATED_PART_MODEL_NAME := "lifecrystalblock_part_echo_coated"


func _place_crystal(world: Node, tool, anchor: Vector3i) -> void:
	var anchor_model := int(world.GetBlockModel("LifeCrystalBlock"))
	var part_model := int(world.GetBlockModel("LifeCrystalBlockPart"))
	tool.set_voxel(anchor, anchor_model)
	tool.set_voxel(anchor + Vector3i.RIGHT, part_model)
	tool.set_voxel(anchor + Vector3i.UP, part_model)
	tool.set_voxel(anchor + Vector3i.RIGHT + Vector3i.UP, part_model)


func _crystal_cells(anchor: Vector3i) -> Array[Vector3i]:
	return [
		anchor,
		anchor + Vector3i.RIGHT,
		anchor + Vector3i.UP,
		anchor + Vector3i.RIGHT + Vector3i.UP,
	]


func _drop_count(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total


func test_wild_life_crystal_mesh_fills_exact_2x2x1_block_footprint() -> void:
	assert_bool(ResourceLoader.exists(CRYSTAL_MESH_PATH)).override_failure_message(
		"Missing baked wild Life Crystal mesh").is_true()
	var mesh: Mesh = load(CRYSTAL_MESH_PATH)
	assert_object(mesh).is_not_null()
	assert_int(mesh.get_surface_count()).is_greater(0)
	var aabb := mesh.get_aabb()
	assert_vector(aabb.position).override_failure_message(
		"mesh origin must be the bottom-left anchor cell corner").is_equal_approx(
		Vector3.ZERO, Vector3(0.001, 0.001, 0.001))
	assert_float(aabb.size.x).override_failure_message("wild crystal 2-block width").is_equal_approx(2.0, 0.01)
	assert_float(aabb.size.y).override_failure_message("wild crystal 2-block height").is_equal_approx(2.0, 0.01)
	assert_float(aabb.size.z).override_failure_message(
		"2x2 tile object depth stays within one 1-block Z cell").is_equal_approx(1.0, 0.01)
	var arrays: Array = mesh.surface_get_arrays(0)
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var uvs = arrays[Mesh.ARRAY_TEX_UV]
	assert_int(verts.size()).override_failure_message("volumetric quota > 60 verts").is_greater(60)
	assert_object(uvs).override_failure_message("missing props_palette UVs").is_not_null()
	for uv in uvs:
		assert_float(uv.x).is_greater_equal(0.0)
		assert_float(uv.x).is_less_equal(1.0)
		assert_float(uv.y).is_greater_equal(0.0)
		assert_float(uv.y).is_less_equal(1.0)
	assert_bool(ResourceLoader.exists("res://resources/tiles/models/props_palette.png")).is_true()


func test_wild_life_crystal_anchor_and_part_models_keep_full_cell_collision() -> void:
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = holder["world"]
	var lib = world.Terrain.mesher.library
	assert_object(lib).is_not_null()

	var idx: int = lib.get_model_index_from_resource_name(MODEL_NAME)
	assert_int(idx).is_greater(0)
	assert_int(int(world.GetBlockModel("LifeCrystalBlock"))).override_failure_message(
		"base voxel model index must stay unchanged").is_equal(idx)
	var model = lib.get_model(idx)
	assert_bool(model is VoxelBlockyModelMesh).override_failure_message(
		"LifeCrystalBlock anchor should be an empty prop-backed mesh model").is_true()
	assert_int(model.mesh.get_surface_count()).override_failure_message(
		"voxel mesher cube geometry must be empty so only the 3D prop renders").is_equal(0)
	assert_int(int(model.collision_mask)).is_equal(1)
	var aabbs: Array = model.collision_aabbs
	assert_int(aabbs.size()).is_equal(1)
	assert_vector(aabbs[0].position).is_equal(Vector3.ZERO)
	assert_vector(aabbs[0].size).override_failure_message(
		"full-cell collision preserved for mining / falling sand / standing").is_equal(Vector3.ONE)
	assert_bool(model.is_mesh_collision_enabled(0)).is_false()

	var coated_idx: int = lib.get_model_index_from_resource_name(MODEL_NAME + "_echo_coated")
	assert_int(coated_idx).override_failure_message("echo-coated anchor alias missing").is_greater(0)
	var coated_model = lib.get_model(coated_idx)
	assert_bool(coated_model is VoxelBlockyModelMesh).is_true()
	assert_int(coated_model.mesh.get_surface_count()).is_equal(0)
	assert_int(coated_model.collision_aabbs.size()).is_equal(1)

	var part_idx: int = lib.get_model_index_from_resource_name(PART_MODEL_NAME)
	assert_int(part_idx).override_failure_message("2x2 companion part model missing").is_greater(0)
	assert_int(int(world.GetBlockModel("LifeCrystalBlockPart"))).is_equal(part_idx)
	var part_model = lib.get_model(part_idx)
	assert_bool(part_model is VoxelBlockyModelMesh).is_true()
	assert_int(part_model.mesh.get_surface_count()).is_equal(0)
	assert_int(int(part_model.collision_mask)).is_equal(1)
	var part_aabbs: Array = part_model.collision_aabbs
	assert_int(part_aabbs.size()).override_failure_message("part full-cell collision").is_equal(1)
	assert_vector(part_aabbs[0].position).is_equal(Vector3.ZERO)
	assert_vector(part_aabbs[0].size).is_equal(Vector3.ONE)
	assert_bool(part_model.is_mesh_collision_enabled(0)).is_false()

	var coated_part_idx: int = lib.get_model_index_from_resource_name(COATED_PART_MODEL_NAME)
	assert_int(coated_part_idx).is_greater(0)
	var coated_part_model = lib.get_model(coated_part_idx)
	assert_bool(coated_part_model is VoxelBlockyModelMesh).is_true()
	assert_int(coated_part_model.mesh.get_surface_count()).is_equal(0)
	assert_int(coated_part_model.collision_aabbs.size()).is_equal(1)

	var prop_lod = world.PropLod
	assert_bool(prop_lod.HasWildLifeCrystalTemplate).override_failure_message(
		"PropLodSystem did not register the wild crystal template").is_true()
	var lod0: Mesh = prop_lod.WildLifeCrystalLod0MeshForTest
	assert_object(lod0).is_not_null()
	assert_int(lod0.get_surface_count()).is_greater(0)
	var mat: ShaderMaterial = prop_lod.WildLifeCrystalMaterialForTest
	assert_object(mat).override_failure_message("missing non-swaying crystal material").is_not_null()
	assert_str(str(mat.shader.resource_path)).is_equal("res://src/block_voxel_prop.gdshader")
	assert_float(float(mat.get_shader_parameter("sway_strength"))).is_equal(0.0)
	assert_bool(bool(mat.get_shader_parameter("hide_when_echo_hidden"))).is_false()
	assert_object(mat.get_shader_parameter("prop_palette")).is_not_null()
	var coated_mat: ShaderMaterial = prop_lod.CoatedWildLifeCrystalMaterialForTest
	assert_object(coated_mat).is_not_null()
	assert_float(float(coated_mat.get_shader_parameter("sway_strength"))).is_equal(0.0)
	assert_bool(bool(coated_mat.get_shader_parameter("hide_when_echo_hidden"))).is_true()

	await Helper.dispose_world(self, world)


func test_wild_life_crystal_2x2_cells_render_once_and_use_part_block_ids() -> void:
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	# Open air above the surface so the chunk has no natural underground crystals.
	var anchor_cell := base + Vector3i(0, 10, -6)
	var chunk_coord := Vector3i(
		floori(float(anchor_cell.x) / 16.0),
		floori(float(anchor_cell.y) / 16.0),
		floori(float(anchor_cell.z) / 16.0))
	var node_name := "PropWildLifeCrystal_%d_%d_%d" % [chunk_coord.x, chunk_coord.y, chunk_coord.z]
	_place_crystal(world, tool, anchor_cell)
	var anchor_model := int(world.GetBlockModel("LifeCrystalBlock"))
	var part_model := int(world.GetBlockModel("LifeCrystalBlockPart"))
	assert_int(int(tool.get_voxel(anchor_cell))).is_equal(anchor_model)
	for cell in _crystal_cells(anchor_cell):
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			"all four 2x2 footprint cells must report LifeCrystalBlock").is_equal("LifeCrystalBlock")
	for offset in [Vector3i.RIGHT, Vector3i.UP, Vector3i.RIGHT + Vector3i.UP]:
		assert_int(int(tool.get_voxel(anchor_cell + offset))).override_failure_message(
			"companion cells use the appended part model").is_equal(part_model)

	world.PropLod.RefreshAreaNow(anchor_cell - Vector3i(2, 2, 2), anchor_cell + Vector3i(3, 4, 2))
	for _i in range(4):
		await get_tree().process_frame
	var chunk_mesh: MeshInstance3D = world.PropLod.get_node_or_null(node_name)
	assert_object(chunk_mesh).override_failure_message(
		"placed 2x2 LifeCrystalBlock did not produce its wild crystal prop chunk mesh " + node_name).is_not_null()
	assert_int(chunk_mesh.mesh.get_surface_count()).is_greater(0)
	var verts: PackedVector3Array = chunk_mesh.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	assert_int(verts.size()).override_failure_message("live chunk has exactly one 3D heart mesh").is_greater(60)

	for cell in _crystal_cells(anchor_cell):
		tool.set_voxel(cell, 0)
	world.PropLod.RefreshAreaNow(anchor_cell - Vector3i(2, 2, 2), anchor_cell + Vector3i(3, 4, 2))
	for _i in range(4):
		await get_tree().process_frame
	var gone: MeshInstance3D = world.PropLod.get_node_or_null(node_name)
	assert_object(gone).override_failure_message(
		"removing the 2x2 crystal should free its prop chunk mesh").is_null()

	tool = null
	await Helper.dispose_world(self, world)


func test_mining_any_part_cell_removes_whole_2x2_crystal_and_drops_one() -> void:
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var anchor := base + Vector3i(8, 12, -8)
	_place_crystal(world, tool, anchor)
	var drops_before := _drop_count("LifeCrystal")
	var target_part := anchor + Vector3i.RIGHT + Vector3i.UP
	var broken := false
	for _i in range(40):
		if bool(player.HitVoxelWithTool(target_part, "Picksaw")):
			broken = true
			break
	assert_bool(broken).override_failure_message(
		"pickaxe should break the top-right part cell").is_true()
	for cell in _crystal_cells(anchor):
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			"breaking one 2x2 crystal cell must remove all four footprint cells").is_equal("Air")
	assert_int(_drop_count("LifeCrystal")).override_failure_message(
		"2x2 crystal must drop exactly one LifeCrystal").is_equal(drops_before + 1)

	# Hammering the multi-cell object must not reshape a single cell.
	var anchor2 := anchor + Vector3i(0, 0, 4)
	_place_crystal(world, tool, anchor2)
	var anchor_model := int(world.GetBlockModel("LifeCrystalBlock"))
	var part_model := int(world.GetBlockModel("LifeCrystalBlockPart"))
	assert_bool(player.HitVoxelWithTool(anchor2, "WoodenHammer")).override_failure_message(
		"hammering a 2x2 Life Crystal is rejected").is_false()
	assert_int(int(tool.get_voxel(anchor2))).is_equal(anchor_model)
	for offset in [Vector3i.RIGHT, Vector3i.UP, Vector3i.RIGHT + Vector3i.UP]:
		assert_int(int(tool.get_voxel(anchor2 + offset))).is_equal(part_model)

	tool = null
	await Helper.dispose_world(self, world)
