extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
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
const BATCH2_MODELS := [
	"TheDestroyer",
	"TheDestroyerBody",
	"TheDestroyerTail",
	"Plantera",
	"Plantera_P2",
	"Golem",
	"GolemHead",
	"DukeFishron",
	"QueenSlime",
	"EmpressOfLight",
	"LunaticCultist",
	"Deerclops",
]
const BATCH2_BOSSES := [
	"TheDestroyer",
	"Plantera",
	"Golem",
	"DukeFishron",
	"QueenSlime",
	"EmpressOfLight",
	"LunaticCultist",
	"Deerclops",
]

func test_boss_batch1_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH1_MODELS)

func test_boss_batch2_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH2_MODELS)

func _assert_models(names: Array) -> void:
	for model_name in names:
		var path := "%s/%s.scn" % [MODEL_DIR, model_name]
		assert_bool(ResourceLoader.exists(path)).override_failure_message(model_name).is_true()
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
				var arrays: Array = mi.mesh.surface_get_arrays(s)
				total_verts += (arrays[Mesh.ARRAY_VERTEX] as PackedVector3Array).size()
		assert_int(total_verts).is_greater(100)
		inst.free()

func test_boss_batch2_models_attach_phases_segments_and_golem_head() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 8.0, -12.0)
	for type_id in BATCH2_BOSSES:
		var boss = world.SpawnManager.SpawnBossAt(type_id, spawn_pos)
		assert_object(boss).override_failure_message(type_id).is_not_null()
		var holder = boss.get_node_or_null("Model/Model3D")
		assert_object(holder).override_failure_message(type_id).is_not_null()
		var sprite_quad = boss.MainSprite.get_node_or_null("Hd2dQuad")
		if sprite_quad != null:
			assert_bool(sprite_quad.visible).override_failure_message(type_id).is_false()
		assert_object(holder.get_node_or_null("Phase1")).override_failure_message(type_id).is_not_null()
		assert_bool(holder.get_node("Phase1").visible).is_true()
		if type_id == "Plantera":
			assert_object(holder.get_node_or_null("Phase2")).is_not_null()
			assert_bool(holder.get_node("Phase2").visible).is_false()
			boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.4)
			await get_tree().physics_frame
			await get_tree().physics_frame
			assert_int(boss.CurrentPhaseIndex).is_greater_equal(1)
			assert_bool(holder.get_node("Phase1").visible).is_false()
			assert_bool(holder.get_node("Phase2").visible).is_true()
		if type_id == "TheDestroyer":
			assert_int(boss.DestroyerVisualCount).is_equal(81)
			for i in [0, 40, 80]:
				var segment = boss.get_node("DestroyerSegment_%d" % i)
				var model = segment.get_node_or_null("Model3D")
				assert_object(model).is_not_null()
				assert_bool(model.scene_file_path.ends_with("TheDestroyerTail.scn" if i == 80 else "TheDestroyerBody.scn")).is_true()
				assert_bool(segment.get_node("Hd2dSprite").visible).is_false()
		if type_id == "Golem":
			var head = world.SpawnManager.SpawnGolemHead(boss, false, spawn_pos + Vector3.UP * 1.5)
			assert_object(head).is_not_null()
			assert_object(head.get_node_or_null("Model3D")).is_not_null()
			assert_bool(head.get_node("Model3D").scene_file_path.ends_with("GolemHead.scn")).is_true()
			assert_bool(head.get_node("Hd2dSprite").visible).is_false()
		boss.queue_free()
		await get_tree().process_frame
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await Helper.dispose_world(self, world)

func _collect_meshes(node: Node) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	if node is MeshInstance3D and node.mesh != null:
		out.append(node)
	for child in node.get_children():
		out.append_array(_collect_meshes(child))
	return out
