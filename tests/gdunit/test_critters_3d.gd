extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const MODEL_DIR := "res://src/entities/critters/models"

const BATCH_B_CRITTERS := [
	"Bunny",
	"Squirrel",
	"SquirrelRed",
	"Mouse",
	"Bird",
	"BirdBlue",
	"BirdRed",
	"Duck",
	"DuckWhite",
	"Penguin",
	"Seagull",
	"Owl",
	"Frog",
	"Goldfish",
	"Worm",
	"TruffleWorm",
	"EnchantedNightcrawler",
	"Snail",
	"GlowingSnail",
	"Grasshopper",
	"Scorpion",
	"ScorpionBlack",
	"Butterfly",
	"Firefly",
	"LightningBug",
	"Grubby",
	"Sluggy",
	"Buggy",
	"Turtle",
	"TurtleJungle",
	"LadyBug",
	"Dolphin",
]

const BATCH_C1_CRITTERS := [
	"BlackDragonfly",
	"BlueDragonfly",
	"GreenDragonfly",
	"OrangeDragonfly",
	"RedDragonfly",
	"YellowDragonfly",
	"ScarletMacaw",
	"BlueMacaw",
	"Toucan",
	"YellowCockatiel",
	"GrayCockatiel",
	"Grebe",
	"Grebe2",
	"PenguinBlack",
	"FairyCritterPink",
	"FairyCritterGreen",
	"FairyCritterBlue",
	"EmpressButterfly",
	"HellButterfly",
	"Lavafly",
	"MagmaSnail",
	"Shimmerfly",
	"Stinkbug",
	"Maggot",
	"Rat",
	"WaterStrider",
	"Pupfish",
	"SeaTurtle",
	"Seahorse",
	"Pufferfish",
	"BunnySlimed",
	"BunnyXmas",
	"PartyBunny",
	"BoundTownSlimeYellow",
]

const BATCH_C2_CRITTERS := [
	"GoldfishWalker",
	"Duck2",
	"DuckWhite2",
	"Seagull2",
	"OwlMimic",
	"GoldBird",
	"GoldBunny",
	"GoldButterfly",
	"GoldFrog",
	"GoldGrasshopper",
	"GoldMouse",
	"GoldWorm",
	"SquirrelGold",
	"GoldGoldfish",
	"GoldGoldfishWalker",
	"GoldDragonfly",
	"GoldLadyBug",
	"GoldWaterStrider",
	"GoldSeahorse",
	"GemSquirrelAmethyst",
	"GemSquirrelTopaz",
	"GemSquirrelSapphire",
	"GemSquirrelEmerald",
	"GemSquirrelRuby",
	"GemSquirrelDiamond",
	"GemSquirrelAmber",
	"GemBunnyAmethyst",
	"GemBunnyTopaz",
	"GemBunnySapphire",
	"GemBunnyEmerald",
	"GemBunnyRuby",
	"GemBunnyDiamond",
	"GemBunnyAmber",
]

const CATALOG_CRITTERS_LIVE := [
	"Bunny",
	"Squirrel",
	"SquirrelRed",
	"Mouse",
	"Bird",
	"Duck",
	"DuckWhite",
	"Penguin",
	"PenguinBlack",
	"Seagull",
	"Owl",
	"Frog",
	"Goldfish",
	"Snail",
	"GlowingSnail",
	"Grasshopper",
	"Scorpion",
	"Firefly",
	"LightningBug",
	"Grubby",
	"Sluggy",
	"Buggy",
	"Turtle",
	"TurtleJungle",
	"Dolphin",
	"BlackDragonfly",
	"BlueDragonfly",
	"GreenDragonfly",
	"OrangeDragonfly",
	"RedDragonfly",
	"YellowDragonfly",
	"GoldDragonfly",
	"ScarletMacaw",
	"BlueMacaw",
	"Toucan",
	"YellowCockatiel",
	"GrayCockatiel",
	"GoldGoldfishWalker",
	"Grebe2",
	"SeaTurtle",
	"BoundTownSlimeYellow",
	"OwlMimic",
	"Duck2",
	"DuckWhite2",
	"Seagull2",
]

func _assert_models_valid(names: Array) -> void:
	for name in names:
		var path := "%s/%s.scn" % [MODEL_DIR, name]
		assert_bool(ResourceLoader.exists(path)).override_failure_message(name).is_true()
		var ps: PackedScene = load(path)
		assert_object(ps).override_failure_message(name).is_not_null()
		var inst: Node3D = ps.instantiate()
		assert_object(inst).is_not_null()
		var mesh_count := 0
		for child in inst.get_children():
			if child is MeshInstance3D and child.mesh != null:
				mesh_count += 1
				assert_float(child.mesh.get_aabb().size.length()).is_greater(0.1)
		assert_int(mesh_count).override_failure_message("No mesh in " + name).is_greater(0)
		inst.free()

func test_all_99_critter_models_load_with_valid_meshes() -> void:
	assert_int(BATCH_B_CRITTERS.size() + BATCH_C1_CRITTERS.size() + BATCH_C2_CRITTERS.size()).is_equal(99)
	_assert_models_valid(BATCH_B_CRITTERS)
	_assert_models_valid(BATCH_C1_CRITTERS)
	_assert_models_valid(BATCH_C2_CRITTERS)

func test_ambient_and_graveyard_critters_attach_3d_models_and_suppress_2d_quad() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var pos: Vector3 = player.global_position + Vector3(0.0, 0.5, -3.0)
	for type_id in CATALOG_CRITTERS_LIVE:
		var critter = world.SpawnManager.SpawnAmbientCritterForTest(type_id, pos)
		assert_object(critter).override_failure_message(type_id).is_not_null()
		if critter != null:
			assert_object(critter.get_node_or_null("Critter3dModel")).override_failure_message(
				"Missing Critter3dModel on " + type_id).is_not_null()
			var quad = critter.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
			if quad != null:
				assert_bool(quad.visible).override_failure_message(type_id).is_false()
			critter.queue_free()
			await get_tree().process_frame
	for gy_id in ["Maggot", "Rat"]:
		var gy = world.SpawnManager.SpawnGraveyardCritter(gy_id, pos)
		assert_object(gy).override_failure_message(gy_id).is_not_null()
		if gy != null:
			assert_object(gy.get_node_or_null("Critter3dModel")).override_failure_message(
				"Missing Critter3dModel on " + gy_id).is_not_null()
			var quad = gy.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
			if quad != null:
				assert_bool(quad.visible).override_failure_message(gy_id).is_false()
			gy.queue_free()
			await get_tree().process_frame
	await Helper.dispose_world(self, world)
