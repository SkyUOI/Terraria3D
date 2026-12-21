extends GdUnitTestSuite

const MODEL_DIR := "res://src/entities/bosses/models"
const BATCH1_MODELS := [
	"BrainOfCthulhu",
	"BrainOfCthulhu_P2",
	"QueenBee",
	"EaterOfWorldsHead",
	"EaterOfWorldsBody",
	"EaterOfWorldsTail",
	"Retinazer",
	"Retinazer_P2",
	"Spazmatism",
	"Spazmatism_P2",
	"SkeletronPrime",
	"SkeletronPrime_P2",
]

func test_boss_batch1_models_load_with_valid_meshes() -> void:
	for model_name in BATCH1_MODELS:
		var path := "%s/%s.scn" % [MODEL_DIR, model_name]
		assert_bool(ResourceLoader.exists(path)).is_true()
		var scene: PackedScene = load(path)
		assert_object(scene).is_not_null()
		var inst: Node3D = scene.instantiate()
		assert_object(inst).is_not_null()
		var meshes := _collect_meshes(inst)
		assert_int(meshes.size()).is_greater(0)
		var total_verts := 0
		for mi in meshes:
			var aabb: AABB = mi.mesh.get_aabb()
			assert_float(aabb.size.length()).is_greater(0.5)
			for s in mi.mesh.get_surface_count():
				var arrays := mi.mesh.surface_get_arrays(s)
				total_verts += (arrays[Mesh.ARRAY_VERTEX] as PackedVector3Array).size()
		assert_int(total_verts).is_greater(100)
		inst.free()

func _collect_meshes(node: Node) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	if node is MeshInstance3D and node.mesh != null:
		out.append(node)
	for child in node.get_children():
		out.append_array(_collect_meshes(child))
	return out
