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
const BATCH3_MODELS := [
	"MourningWood",
	"Pumpking",
	"Everscream",
	"IceQueen",
	"SantaNK1",
	"MartianSaucer",
	"PirateShip",
	"Betsy",
	"DarkMage",
	"Ogre",
	"SolarPillar",
	"VortexPillar",
	"NebulaPillar",
	"StardustPillar",
]
const BATCH_A_PART_MODELS := [
	"PrimeCannon",
	"PrimeSaw",
	"PrimeVice",
	"PrimeLaser",
	"GolemFistLeft",
	"GolemFistRight",
	"Creeper",
	"PumpkingBlade",
	"MartianSaucerTurret",
	"MartianSaucerCannon",
	"MartianSaucerCore",
	"PirateShipCannon",
	"DD2EterniaCrystal",
	"DD2LanePortal",
	"SkeletronHand",
	"SkeletronHandLeft",
	"WallOfFleshEye",
	"MoonLordHead",
	"MoonLordHand",
	"MoonLordHandLeft",
	"MoonLordCore",
]
const BATCH3_BOSSES := [
	"MourningWood",
	"Pumpking",
	"Everscream",
	"IceQueen",
	"SantaNK1",
	"MartianSaucer",
	"PirateShip",
	"Betsy",
	"DarkMage",
	"DarkMageT3",
	"Ogre",
	"OgreT3",
	"SolarPillar",
	"VortexPillar",
	"NebulaPillar",
	"StardustPillar",
]
const DUNGEON_GUARDIAN_MODELS := [
	"DungeonGuardian",
]

func test_boss_batch1_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH1_MODELS)

func test_boss_batch2_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH2_MODELS)

func test_boss_batch3_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH3_MODELS)

func test_boss_batch_a_parts_and_dd2_models_load_with_valid_meshes() -> void:
	_assert_models(BATCH_A_PART_MODELS)

func test_dungeon_guardian_3d_skull_model_loads_with_real_depth() -> void:
	_assert_models(DUNGEON_GUARDIAN_MODELS)
	var scene: PackedScene = load("%s/DungeonGuardian.scn" % MODEL_DIR)
	assert_object(scene).is_not_null()
	var inst: Node3D = scene.instantiate()
	var skull := inst.get_node_or_null("DungeonGuardian/DungeonGuardianSkull") as MeshInstance3D
	assert_object(skull).override_failure_message("DungeonGuardianSkull MeshInstance3D missing").is_not_null()
	if skull != null:
		var aabb: AABB = skull.mesh.get_aabb()
		# Matches the NPC_68 billboard footprint (80x102 at 0.04 m/px) with ~1.4 m of real depth.
		assert_float(aabb.size.x).is_equal_approx(3.2, 0.01)
		assert_float(aabb.size.y).is_equal_approx(4.08, 0.01)
		assert_float(aabb.size.z).is_greater(1.2)
		assert_int(skull.mesh.get_surface_count()).is_equal(3)
		var front_mat := skull.mesh.surface_get_material(0) as BaseMaterial3D
		assert_object(front_mat).override_failure_message("DungeonGuardian front material missing").is_not_null()
		if front_mat != null:
			assert_object(front_mat.albedo_texture).override_failure_message(
				"DungeonGuardian front must use the authentic NPC_68 texture").is_not_null()
			assert_int(front_mat.texture_filter).is_equal(BaseMaterial3D.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS)
	inst.free()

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

func test_boss_batch3_event_bosses_and_pillars_attach_3d_models() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 10.0, -14.0)
	for type_id in BATCH3_BOSSES:
		var boss = world.SpawnManager.SpawnBossAt(type_id, spawn_pos)
		assert_object(boss).override_failure_message(type_id).is_not_null()
		await get_tree().physics_frame
		var holder = boss.get_node_or_null("Model/Model3D")
		assert_object(holder).override_failure_message(type_id).is_not_null()
		var sprite_quad = boss.MainSprite.get_node_or_null("Hd2dQuad")
		if sprite_quad != null:
			assert_bool(sprite_quad.visible).override_failure_message(type_id).is_false()
		assert_object(holder.get_node_or_null("Phase1")).override_failure_message(type_id).is_not_null()
		assert_bool(holder.get_node("Phase1").visible).is_true()
		if type_id == "Betsy":
			var wing_l = boss.get_node_or_null("BetsyWingLeft")
			var wing_r = boss.get_node_or_null("BetsyWingRight")
			if wing_l != null:
				assert_bool(wing_l.visible).is_false()
			if wing_r != null:
				assert_bool(wing_r.visible).is_false()
		if type_id == "PirateShip":
			for child in boss.get_children():
				if str(child.name).begins_with("PirateShip_"):
					var q = child.get_node_or_null("Hd2dQuad")
					if q != null:
						assert_bool(q.visible).override_failure_message(str(child.name)).is_false()
		if type_id == "SolarPillar":
			var rot_before: float = holder.rotation.y
			await get_tree().process_frame
			await get_tree().process_frame
			assert_float(holder.rotation.y).is_greater(rot_before)
		if type_id == "Pumpking":
			assert_object(holder.get_node_or_null("PumpkingBladeLeft")).is_not_null()
			assert_object(holder.get_node_or_null("PumpkingBladeRight")).is_not_null()
			for arm_name in ["PumpkingArmLeft", "PumpkingArmRight"]:
				var arm = boss.get_node_or_null(arm_name)
				if arm != null:
					var aq = arm.get_node_or_null("Hd2dQuad")
					if aq != null:
						assert_bool(aq.visible).override_failure_message(arm_name).is_false()
		if type_id == "MartianSaucer":
			assert_object(holder.get_node_or_null("MartianSaucerCore")).is_not_null()
		boss.queue_free()
		await get_tree().process_frame
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await Helper.dispose_world(self, world)

func test_boss_batch_a_parts_attach_3d_models_at_runtime() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var pos: Vector3 = player.global_position + Vector3(0.0, 8.0, -10.0)

	var prime = world.SpawnManager.SpawnBossAt("SkeletronPrime", pos)
	assert_object(prime).is_not_null()
	for kind in ["Cannon", "Saw", "Vice", "Laser"]:
		var arm = world.SpawnManager.SpawnPrimeArm(prime, kind, 0, pos)
		assert_object(arm).is_not_null()
		assert_object(arm.get_node_or_null("Model3D")).override_failure_message("Prime" + kind).is_not_null()
		assert_bool(arm.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	prime.queue_free()

	var golem = world.SpawnManager.SpawnBossAt("Golem", pos)
	assert_object(golem).is_not_null()
	for left in [true, false]:
		var fist = world.SpawnManager.SpawnGolemFist(golem, left, pos)
		assert_object(fist).is_not_null()
		assert_object(fist.get_node_or_null("Model3D")).is_not_null()
		assert_bool(fist.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	golem.queue_free()

	var brain = world.SpawnManager.SpawnBossAt("BrainOfCthulhu", pos)
	assert_object(brain).is_not_null()
	var creeper = world.SpawnManager.SpawnComCreeper(brain, pos)
	assert_object(creeper).is_not_null()
	assert_object(creeper.get_node_or_null("Model3D")).is_not_null()
	assert_bool(creeper.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	brain.queue_free()

	var saucer = world.SpawnManager.SpawnBossAt("MartianSaucer", pos)
	assert_object(saucer).is_not_null()
	for turret in [true, false]:
		var spart = world.SpawnManager.SpawnMartianSaucerPart(saucer, turret, true, pos)
		assert_object(spart).is_not_null()
		assert_object(spart.get_node_or_null("Model3D")).is_not_null()
		assert_bool(spart.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	saucer.queue_free()

	var ship = world.SpawnManager.SpawnBossAt("PirateShip", pos)
	assert_object(ship).is_not_null()
	var cannon = world.SpawnManager.SpawnPirateShipCannon(ship, 0, pos)
	assert_object(cannon).is_not_null()
	assert_object(cannon.get_node_or_null("Model3D")).is_not_null()
	assert_bool(cannon.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	ship.queue_free()

	# Legacy boss parts upgraded to 3D: Moon Lord (Core/Head/Hands/TrueEye), Skeletron (Hands), Wall of Flesh (Eyes/Hungry)
	var moon = world.SpawnManager.SpawnBossAt("MoonLord", pos)
	assert_object(moon).is_not_null()
	await get_tree().physics_frame
	assert_object(moon.get_node_or_null("Model3D")).override_failure_message("MoonLordCore").is_not_null()
	assert_bool(moon.get_node("MoonLordCoreSprite").get_node("Hd2dQuad").visible).is_false()
	var ml_eye = world.SpawnManager.SpawnMoonLordTrueEye(moon, pos, 0)
	assert_object(ml_eye).is_not_null()
	assert_object(ml_eye.get_node_or_null("Enemy3dModel")).override_failure_message("MoonLordTrueEye").is_not_null()
	assert_bool(ml_eye.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.OwnerBoss == moon and str(part.PartKind) in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			assert_object(part.get_node_or_null("Model3D")).override_failure_message(str(part.PartKind)).is_not_null()
			assert_bool(part.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	moon.queue_free()

	var skel = world.SpawnManager.SpawnBossAt("Skeletron", pos)
	assert_object(skel).is_not_null()
	await get_tree().physics_frame
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.OwnerBoss == skel and str(part.PartKind) == "SkeletronHand":
			assert_object(part.get_node_or_null("Model3D")).is_not_null()
			assert_bool(part.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	skel.queue_free()

	var wof = world.SpawnManager.SpawnBossAt("WallOfFlesh", pos)
	assert_object(wof).is_not_null()
	await get_tree().physics_frame
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.OwnerBoss == wof:
			if str(part.PartKind) == "WallOfFleshEye":
				assert_object(part.get_node_or_null("Model3D")).is_not_null()
				assert_bool(part.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
			elif str(part.PartKind) == "WallOfFleshHungry":
				assert_object(part.get_node_or_null("Enemy3dModel")).is_not_null()
				assert_bool(part.get_node("Hd2dSprite").get_node("Hd2dQuad").visible).is_false()
	wof.queue_free()

	await get_tree().process_frame
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await Helper.dispose_world(self, world)

func test_dungeon_guardian_spawn_attaches_3d_model_and_hides_billboard() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var pos: Vector3 = player.global_position + Vector3(0.0, 8.0, -12.0)
	var guardian = world.SpawnManager.SpawnBossAt("DungeonGuardian", pos)
	assert_object(guardian).is_not_null()
	if guardian != null:
		assert_str(guardian.MainSprite.SpriteName).is_equal("NPC_68")
		var holder = guardian.get_node_or_null("Model/Model3D")
		assert_object(holder).override_failure_message(
			"DungeonGuardian must attach its dedicated 3D model under Model/Model3D").is_not_null()
		if holder != null:
			var skull = holder.get_node_or_null("Phase1/DungeonGuardian/DungeonGuardianSkull") as MeshInstance3D
			assert_object(skull).override_failure_message(
				"DungeonGuardian Phase1 must contain the sculpted DungeonGuardianSkull mesh").is_not_null()
			if skull != null:
				assert_float(skull.mesh.get_aabb().size.z).is_greater(1.2)
		var quad = guardian.MainSprite.get_node_or_null("Hd2dQuad") as MeshInstance3D
		assert_object(quad).is_not_null()
		if quad != null:
			assert_bool(quad.visible).override_failure_message(
				"Legacy NPC_68 billboard quad must stay hidden once the 3D skull is attached").is_false()
		for _i in range(2):
			await get_tree().physics_frame
		var model = guardian.get_node("Model") as Node3D
		assert_float(absf(model.rotation.z)).override_failure_message(
			"Vanilla Dungeon Guardian spin should still roll the 3D model holder").is_greater(0.01)
		guardian.queue_free()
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
