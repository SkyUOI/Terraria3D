extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const EXPECTED_3D := [
	"Guide",
	"Merchant",
	"Nurse",
	"ArmsDealer",
	"Dryad",
	"Demolitionist",
	"GoblinTinkerer",
	"Clothier",
	"DyeTrader",
	"Wizard",
	"Mechanic",
	"Steampunker",
	"BestiaryGirl",
	"Golfer",
	"Cyborg",
	"PartyGirl",
	"WitchDoctor",
	"Pirate",
	"Stylist",
	"Truffle",
	"Painter",
	"Princess",
	"SantaClaus",
	"SkeletonMerchant",
	"Angler",
	"TaxCollector",
	"TravellingMerchant",
	"OldMan",
]

const BOUND_3D := [
	"BoundGoblin",
	"BoundWizard",
	"BoundMechanic",
	"WebbedStylist",
	"SleepingAngler",
	"BartenderUnconscious",
	"GolferRescue",
]

func test_all_36_town_and_bound_npc_models_load_with_valid_meshes() -> void:
	var all_ids := EXPECTED_3D.duplicate()
	all_ids.append("Tavernkeep")
	all_ids.append_array(BOUND_3D)
	for id in all_ids:
		var path := "res://src/entities/npcs/models/%s.scn" % id
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing 3D scene: " + path).is_true()
		var ps: PackedScene = load(path)
		assert_object(ps).override_failure_message(id).is_not_null()
		var inst: Node3D = ps.instantiate()
		assert_object(inst).is_not_null()
		var mesh_count := 0
		for child in inst.get_children():
			if child is MeshInstance3D and child.mesh != null:
				mesh_count += 1
		assert_int(mesh_count).override_failure_message("No meshes in " + id).is_greater(0)
		if id not in BOUND_3D:
			assert_object(inst.get_node_or_null("ArmL")).override_failure_message(id + " missing ArmL").is_not_null()
			assert_object(inst.get_node_or_null("ArmR")).override_failure_message(id + " missing ArmR").is_not_null()
			assert_object(inst.get_node_or_null("LegL")).override_failure_message(id + " missing LegL").is_not_null()
			assert_object(inst.get_node_or_null("LegR")).override_failure_message(id + " missing LegR").is_not_null()
		inst.free()

func test_bound_town_npcs_attach_3d_models_in_world() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	world.SpawnManager.SpawnTimer.stop()
	var pos: Vector3 = player.global_position + Vector3(2.0, 0.0, -3.0)
	for id in ["BoundGoblin", "BoundWizard", "BoundMechanic", "WebbedStylist", "SleepingAngler", "GolferRescue"]:
		var npc = world.SpawnBoundTownNpcAt(id, pos, true)
		assert_object(npc).override_failure_message(id).is_not_null()
		if npc != null:
			assert_object(npc.get_node_or_null("Npc3dModel")).override_failure_message("Missing Npc3dModel on " + id).is_not_null()
			var sprite = npc.get_node_or_null("Hd2dSprite")
			if sprite != null:
				assert_bool(sprite.visible).is_false()
			npc.queue_free()
			await get_tree().process_frame
	# Also verify Unconscious Tavernkeep (NPC 579) mounts its 3D model and hides 2D billboard
	world.MarkBossDefeated("BrainOfCthulhu")
	assert_bool(bool(world.TryRollUnconsciousBartenderSpawn(0))).is_true()
	var bartender: Node = null
	for n in get_tree().get_nodes_in_group("bartender_unconscious"):
		if is_instance_valid(n):
			bartender = n
			break
	assert_object(bartender).override_failure_message("BartenderUnconscious missing").is_not_null()
	if bartender != null:
		assert_object(bartender.get_node_or_null("Npc3dModel")).override_failure_message(
			"Missing Npc3dModel on BartenderUnconscious").is_not_null()
		var bs = bartender.get_node_or_null("Hd2dSprite")
		if bs != null:
			assert_bool(bs.visible).is_false()
		bartender.queue_free()
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_town_npcs_3d_models_attached_and_articulated() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	# Populate the full town NPC roster explicitly (normal vanilla worlds start with only Guide + OldMan).
	Helper.populate_town_npcs_for_test(world)
	# Santa Claus arrives only after the Frost Legion is defeated during the Christmas season.
	world.XMasSeasonOverrideForTest = 1
	world.MarkFrostLegionDefeated()
	world.TrySpawnSantaClausIfEligible()
	await get_tree().process_frame
	var found := {}
	for node in get_tree().get_nodes_in_group("npc"):
		if node.TypeId in EXPECTED_3D:
			var model = node.get_node_or_null("Npc3dModel")
			assert_object(model).override_failure_message("Missing Npc3dModel on " + node.TypeId).is_not_null()
			assert_object(model.get_node_or_null("ArmL")).is_not_null()
			assert_object(model.get_node_or_null("ArmR")).is_not_null()
			assert_object(model.get_node_or_null("LegL")).is_not_null()
			assert_object(model.get_node_or_null("LegR")).is_not_null()
			var sprite = node.get_node_or_null("Hd2dSprite")
			if sprite != null:
				assert_bool(sprite.visible).is_false()
			found[node.TypeId] = true
	for id in EXPECTED_3D:
		assert_bool(found.has(id)).override_failure_message("Missing spawned NPC: " + id).is_true()
	await Helper.dispose_world(self, world)
