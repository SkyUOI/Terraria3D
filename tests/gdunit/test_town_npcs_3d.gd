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

func test_town_npcs_3d_models_attached_and_articulated() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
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
