extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const CRYSTAL_MESH_PATH := "res://resources/tiles/models/lifecrystalblock.res"
const MODEL_NAME := "lifecrystalblock"


func test_wild_life_crystal_mesh_is_2x2_blocks_volumetric_and_palette_backed() -> void:
	assert_bool(ResourceLoader.exists(CRYSTAL_MESH_PATH)).override_failure_message(
		"Missing baked wild Life Crystal mesh").is_true()
	var mesh: Mesh = load(CRYSTAL_MESH_PATH)
	assert_object(mesh).is_not_null()
	assert_int(mesh.get_surface_count()).is_greater(0)
	var aabb := mesh.get_aabb()
	assert_float(aabb.size.x).override_failure_message("wild crystal 2-block width").is_equal_approx(2.0, 0.01)
	assert_float(aabb.size.y).override_failure_message("wild crystal 2-block height").is_equal_approx(2.0, 0.01)
	assert_float(aabb.size.z).override_failure_message("wild crystal 3D thickness").is_greater(1.2)
	assert_float(aabb.size.z).is_less(2.0)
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


func test_wild_life_crystal_library_replacement_and_prop_lod_registration() -> void:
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
		"LifeCrystalBlock cube should be replaced by empty prop-backed mesh model").is_true()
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
	assert_int(coated_idx).override_failure_message("echo-coated alias missing").is_greater(0)
	var coated_model = lib.get_model(coated_idx)
	assert_bool(coated_model is VoxelBlockyModelMesh).is_true()
	assert_int(coated_model.mesh.get_surface_count()).is_equal(0)
	assert_int(coated_model.collision_aabbs.size()).is_equal(1)

	var shaped_idx: int = lib.get_model_index_from_resource_name(MODEL_NAME + "_slope1")
	assert_int(shaped_idx).override_failure_message("hammer slope model missing").is_greater(0)
	var shaped_model = lib.get_model(shaped_idx)
	assert_bool(shaped_model is VoxelBlockyModelMesh).is_true()
	assert_int(shaped_model.mesh.get_surface_count()).is_greater(0)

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


func test_placed_wild_life_crystal_renders_in_live_prop_chunk() -> void:
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	# Open air above the surface so the chunk has no natural underground crystals.
	var crystal_cell := base + Vector3i(0, 10, -6)
	var chunk_coord := Vector3i(
		floori(float(crystal_cell.x) / 16.0),
		floori(float(crystal_cell.y) / 16.0),
		floori(float(crystal_cell.z) / 16.0))
	var node_name := "PropWildLifeCrystal_%d_%d_%d" % [chunk_coord.x, chunk_coord.y, chunk_coord.z]
	tool.set_voxel(crystal_cell - Vector3i.UP, int(world.GetBlockModel("Stone")))
	tool.set_voxel(crystal_cell, int(world.GetBlockModel("LifeCrystalBlock")))
	assert_str(str(world.GetVoxelBlockId(crystal_cell))).is_equal("LifeCrystalBlock")

	world.PropLod.RefreshAreaNow(crystal_cell - Vector3i(2, 2, 2), crystal_cell + Vector3i(2, 3, 2))
	for _i in range(4):
		await get_tree().process_frame
	var chunk_mesh: MeshInstance3D = world.PropLod.get_node_or_null(node_name)
	assert_object(chunk_mesh).override_failure_message(
		"placed LifeCrystalBlock did not produce its wild crystal prop chunk mesh " + node_name).is_not_null()
	assert_int(chunk_mesh.mesh.get_surface_count()).is_greater(0)
	var verts: PackedVector3Array = chunk_mesh.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	assert_int(verts.size()).override_failure_message("live chunk has crystal geometry").is_greater(60)

	tool.set_voxel(crystal_cell, 0)
	assert_str(str(world.GetVoxelBlockId(crystal_cell))).override_failure_message(
		"crystal voxel should be removed").is_equal("Air")
	world.PropLod.RefreshAreaNow(crystal_cell - Vector3i(2, 2, 2), crystal_cell + Vector3i(2, 3, 2))
	for _i in range(4):
		await get_tree().process_frame
	var gone: MeshInstance3D = world.PropLod.get_node_or_null(node_name)
	assert_object(gone).override_failure_message(
		"removing the only crystal in the chunk should free its prop chunk mesh").is_null()

	tool = null
	await Helper.dispose_world(self, world)
