extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ALL_22_TILE_PROPS := [
	"tallgrass",
	"yellowmarigold",
	"skyblueflower",
	"abigailsflower",
	"junglerose",
	"vines",
	"hallowedplants",
	"cobwebblock",
	"mushroomplants",
	"junglevines",
	"larva",
	"ashplants",
	"ashplants_f1",
	"ashplants_f2",
	"ashplants_f3",
	"ashplants_f4",
	"ashplants_f5",
	"ashplants_f6",
	"ashplants_f7",
	"ashplants_f8",
	"ashplants_f9",
	"ashplants_f10",
]

func test_all_22_baked_3d_tile_prop_meshes_load_valid_and_volumetric() -> void:
	for prop_name in ALL_22_TILE_PROPS:
		var path := "res://resources/tiles/models/%s.res" % prop_name
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing " + path).is_true()
		var mesh: Mesh = load(path)
		assert_object(mesh).override_failure_message(prop_name).is_not_null()
		assert_int(mesh.get_surface_count()).override_failure_message(prop_name).is_greater(0)
		var aabb: AABB = mesh.get_aabb()
		assert_float(aabb.size.x).override_failure_message(prop_name + " X").is_greater(0.25)
		assert_float(aabb.size.y).override_failure_message(prop_name + " Y").is_greater(0.45)
		assert_float(aabb.size.z).override_failure_message(prop_name + " Z").is_greater(0.25)
		var arrays: Array = mesh.surface_get_arrays(0)
		var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var uvs = arrays[Mesh.ARRAY_TEX_UV]
		assert_int(verts.size()).override_failure_message(prop_name + " verts (must not be 2 crossed quads)").is_greater(60)
		assert_object(uvs).override_failure_message(prop_name + " missing palette UVs").is_not_null()
	assert_bool(ResourceLoader.exists("res://resources/tiles/models/props_palette.png")).is_true()

func test_block_palette_replaces_all_crossed_quads_and_plantera_bulb_with_3d_models() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()

	var lib = world.Terrain.mesher.library
	assert_object(lib).is_not_null()

	for prop_name in ALL_22_TILE_PROPS:
		var idx: int = lib.get_model_index_from_resource_name(prop_name)
		assert_int(idx).override_failure_message("Unregistered model " + prop_name).is_greater(0)
		var model = lib.get_model(idx)
		assert_bool(model is VoxelBlockyModelMesh).override_failure_message(prop_name).is_true()
		assert_object(model.mesh).override_failure_message(prop_name).is_not_null()
		var mat = model.get_material_override(0)
		assert_bool(mat is ShaderMaterial).override_failure_message(prop_name + " material").is_true()
		assert_str(str(mat.shader.resource_path)).override_failure_message(prop_name + " shader").is_equal(
			"res://src/block_voxel_prop.gdshader")
		var lod0_mesh: Mesh = world.PropLod.GetLod0MeshForTest(prop_name)
		assert_object(lod0_mesh).override_failure_message(prop_name + " missing PropLod LOD0 mesh").is_not_null()
		var verts: PackedVector3Array = lod0_mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		assert_int(verts.size()).override_failure_message(prop_name + " 3D LOD0 verts").is_greater(60)
		var lod1_mesh: Mesh = world.PropLod.GetLod1MeshForTest(prop_name)
		assert_object(lod1_mesh).override_failure_message(prop_name + " missing PropLod LOD1 mesh").is_not_null()
		var lod1_verts: PackedVector3Array = lod1_mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		assert_int(lod1_verts.size()).override_failure_message(prop_name + " LOD1 low-poly verts").is_less_equal(24)

	# Verify echo-coated variants for legacy cutout props also use coated block_voxel_prop.gdshader
	for coated_base in ["tallgrass", "yellowmarigold", "cobwebblock"]:
		var c_idx: int = lib.get_model_index_from_resource_name(coated_base + "_echo_coated")
		assert_int(c_idx).override_failure_message(coated_base + "_echo_coated").is_greater(0)
		var c_mat = lib.get_model(c_idx).get_material_override(0)
		assert_bool(c_mat is ShaderMaterial).is_true()
		assert_str(str(c_mat.shader.resource_path)).is_equal("res://src/block_voxel_prop.gdshader")
		assert_bool(bool(c_mat.get_shader_parameter("hide_when_echo_hidden"))).is_true()
		var c_lod0_mat = world.PropLod.GetLod0MaterialForTest(coated_base + "_echo_coated")
		assert_object(c_lod0_mat).is_not_null()
		assert_bool(bool(c_lod0_mat.get_shader_parameter("hide_when_echo_hidden"))).is_true()

	# Verify Plantera's Bulb mounts 3D PlanteraBulb.scn and suppresses 2D Hd2dQuad
	var BulbScript = load("res://src/entities/bosses/PlanteraBulb.cs")
	var bulb = BulbScript.new()
	bulb.BulbId = "test_3d_bulb"
	world.add_child(bulb)
	bulb.global_position = player.global_position + Vector3(0.0, 1.0, -3.0)
	assert_object(bulb.get_node_or_null("Model3D")).override_failure_message("Missing PlanteraBulb Model3D").is_not_null()
	var hd = bulb.get_node_or_null("Hd2dSprite")
	assert_object(hd).is_not_null()
	var quad = hd.get_node_or_null("Hd2dQuad")
	if quad != null:
		assert_bool(quad.visible).override_failure_message("PlanteraBulb 2D quad still visible").is_false()
	bulb.queue_free()
	await get_tree().process_frame

	await Helper.dispose_world(self, world)
