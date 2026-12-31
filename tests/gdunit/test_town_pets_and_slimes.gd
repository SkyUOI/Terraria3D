extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-PETS-SLIMES-PARITY-BATCH:
# - Vanilla town pets (TownCat 637, TownDog 638, TownBunny 656) and eight town slimes
#   (670, 678-684): vanilla sprite frames (28/28/27/14) with locomotion ranges from
#   Main.npcFrameCount - ExtraFramesCount, portraits, names, bestiary heads and vanilla
#   Cat/Dog/Bunny/Slime chatter lines.
# - Vanilla IsTownPet petting action + ShopHelper.ProcessMood early return (neutral mood).

const TOWN_NPCS := {
	"TownCat": {
		"chatter_count": 3,
		"sprite": "NPC_637", "frames": 28, "walk_frames": 9,
		"portrait": "Portrait_TownCat.png", "name_key": "Town.CatNames_Siamese.Zen",
		"head": "NPC_Head_27.png", "chatter": "CatChatter",
	},
	"TownDog": {
		"chatter_count": 3,
		"sprite": "NPC_638", "frames": 28, "walk_frames": 16,
		"portrait": "Portrait_TownDog.png", "name_key": "Town.DogNames_Labrador.Penny",
		"head": "NPC_Head_33.png", "chatter": "DogChatter",
	},
	"TownBunny": {
		"chatter_count": 2,
		"sprite": "NPC_656", "frames": 27, "walk_frames": 6,
		"portrait": "Portrait_TownBunny.png", "name_key": "Town.BunnyNames_White.Bunnicula",
		"head": "NPC_Head_39.png", "chatter": "BunnyChatter",
	},
	"TownSlimeBlue": {
		"chatter_count": 3,
		"sprite": "NPC_670", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeBlue.png", "name_key": "Town.SlimeNames_Blue.Steve",
		"head": "NPC_Head_46.png", "chatter": "SlimeBlueChatter",
	},
	"TownSlimeGreen": {
		"chatter_count": 3,
		"sprite": "NPC_678", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeGreen.png", "name_key": "Town.SlimeNames_Green.Sylvester",
		"head": "NPC_Head_47.png", "chatter": "SlimeGreenChatter",
	},
	"TownSlimeOld": {
		"chatter_count": 3,
		"sprite": "NPC_679", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeOld.png", "name_key": "Town.SlimeNames_Old.Stooge",
		"head": "NPC_Head_48.png", "chatter": "SlimeOldChatter",
	},
	"TownSlimePurple": {
		"chatter_count": 3,
		"sprite": "NPC_680", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimePurple.png", "name_key": "Town.SlimeNames_Purple.Stewy",
		"head": "NPC_Head_49.png", "chatter": "SlimePurpleChatter",
	},
	"TownSlimeRainbow": {
		"chatter_count": 3,
		"sprite": "NPC_681", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeRainbow.png", "name_key": "Town.SlimeNames_Rainbow.Sylvia",
		"head": "NPC_Head_50.png", "chatter": "SlimeRainbowChatter",
	},
	"TownSlimeRed": {
		"chatter_count": 3,
		"sprite": "NPC_682", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeRed.png", "name_key": "Town.SlimeNames_Red.Sparky",
		"head": "NPC_Head_51.png", "chatter": "SlimeRedChatter",
	},
	"TownSlimeYellow": {
		"chatter_count": 3,
		"sprite": "NPC_683", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeYellow.png", "name_key": "Town.SlimeNames_Yellow.Sandy",
		"head": "NPC_Head_52.png", "chatter": "SlimeYellowChatter",
	},
	"TownSlimeCopper": {
		"chatter_count": 3,
		"sprite": "NPC_684", "frames": 14, "walk_frames": 7,
		"portrait": "Portrait_TownSlimeCopper.png", "name_key": "Town.SlimeNames_Copper.Solomon",
		"head": "NPC_Head_53.png", "chatter": "SlimeCopperChatter",
	},
}

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	return Helper.ensure_town_npc(get_tree(), type_id)

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func test_town_pets_and_slimes_sprites_portraits_names_dialogs_and_petting() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	var pet_label_expected := _tr("Main.Terraria3D.Town.PetTheAnimal")
	assert_bool(pet_label_expected != "" and pet_label_expected != "Main.Terraria3D.Town.PetTheAnimal").override_failure_message(
		"Main.Terraria3D.Town.PetTheAnimal is not localized").is_true()
	for type_id in TOWN_NPCS:
		var cfg: Dictionary = TOWN_NPCS[type_id]
		var npc := _find_npc(type_id)
		assert_object(npc).override_failure_message("Missing town pet/slime " + type_id).is_not_null()
		if npc == null:
			continue
		var expected_name := _tr(str(cfg["name_key"]))
		assert_bool(expected_name != "" and expected_name != str(cfg["name_key"])).override_failure_message(
			type_id + " name key missing: " + str(cfg["name_key"])).is_true()
		assert_str(str(npc.GivenName)).override_failure_message(
			type_id + " should use " + str(cfg["name_key"])).is_equal(expected_name)
		var sprite = npc.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).override_failure_message(type_id + " sprite mismatch").is_equal(str(cfg["sprite"]))
		assert_int(int(sprite.TotalFrames)).override_failure_message(type_id + " total frames mismatch").is_equal(int(cfg["frames"]))
		assert_int(int(sprite.WalkFrameCount)).override_failure_message(type_id + " walk frames mismatch").is_equal(int(cfg["walk_frames"]))
		assert_int(int(sprite.IdleFrame)).override_failure_message(type_id + " idle frame").is_equal(0)
		assert_int(int(sprite.WalkStartFrame)).override_failure_message(type_id + " walk start").is_equal(1)
		assert_bool(absf(float(sprite.PixelWorldSize) - 0.041) < 0.0001).override_failure_message(
			type_id + " pixel world size must preserve town NPC density").is_true()
		assert_bool(absf(float(sprite.BottomOffsetY) - (-0.95)) < 0.0001).override_failure_message(
			type_id + " bottom offset").is_true()
		for asset_path in [
			"res://resources/images/%s.png" % str(cfg["sprite"]),
			"res://resources/images/TownNPCs/Portraits/%s" % str(cfg["portrait"]),
			"res://resources/images/%s" % str(cfg["head"]),
		]:
			assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
		_park_all_npcs_far(player)
		await _close_ui(ui)
		var talked := await _talk_to(ui, player, type_id)
		assert_object(talked).override_failure_message("Could not talk to " + type_id).is_not_null()
		if talked == null:
			continue
		assert_bool(ui.IsTalking).is_true()
		assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
		var portrait = ui.find_child("Portrait", true, false)
		assert_object(portrait.texture).override_failure_message(type_id + " missing portrait").is_not_null()
		if portrait.texture != null:
			assert_str(portrait.texture.resource_path.get_file()).is_equal(str(cfg["portrait"]))
		var chatter_key := "Town.%s.Chatter_%d" % [str(cfg["chatter"]), 1]
		var expected_chatter := _tr(chatter_key)
		assert_bool(expected_chatter != "" and expected_chatter != chatter_key).override_failure_message(
			"Chatter key missing: " + chatter_key).is_true()
		assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
			type_id + " should start with Chatter_1").is_equal(expected_chatter)
		var shop_btn = ui.find_child("Shop", true, false)
		assert_bool(shop_btn == null or not shop_btn.is_visible_in_tree()).override_failure_message(
			type_id + " must not expose an invented Shop action").is_true()
		var pet_btn = ui.find_child("Pet", true, false)
		assert_object(pet_btn).override_failure_message(type_id + " missing Pet action").is_not_null()
		if pet_btn != null:
			assert_bool(pet_btn.is_visible_in_tree()).override_failure_message(type_id + " Pet not visible").is_true()
			assert_str(str(pet_btn.text)).override_failure_message(type_id + " Pet label").is_equal(pet_label_expected)
			var line_count := int(cfg["chatter_count"])
			var pet_index := 1
			for step in range(3):
				pet_index = (pet_index % line_count) + 1
				var expected_pet_line := _tr("Town.%s.Chatter_%d" % [str(cfg["chatter"]), pet_index])
				pet_btn.emit_signal("pressed")
				await get_tree().process_frame
				await get_tree().process_frame
				assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
					"%s Pet press %d should say Chatter_%d" % [type_id, step + 1, pet_index]).is_equal(expected_pet_line)
		# Vanilla ShopHelper.ProcessMood returns early for town pets/slimes: no Mood action.
		var mood_btn = ui.find_child("Mood", true, false)
		assert_bool(mood_btn == null or not mood_btn.is_visible_in_tree()).override_failure_message(
			type_id + " must not expose a Mood action").is_true()
	await Helper.dispose_world(self, world)

func test_town_pet_action_drives_petting_state() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	_park_all_npcs_far(player)
	var npc: Node = await _talk_to(ui, player, "TownCat")
	assert_object(npc).override_failure_message("Could not talk to TownCat").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	var pet_btn = ui.find_child("Pet", true, false)
	assert_object(pet_btn).override_failure_message("TownCat missing Pet action").is_not_null()
	if pet_btn == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.IsPettingAnimal).is_false()
	pet_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.IsPettingAnimal).override_failure_message(
		"Town pet Pet action should start petting state").is_true()
	assert_bool(player.IsPettingTownPet).is_true()
	assert_bool(player.IsPettingProjectile).is_false()
	assert_str(str(player.PettingTargetTypeId)).is_equal("TownCat")
	assert_bool(player.PettingTargetIsSmall).is_true()
	assert_float(float(player.PettingOffsetDistance)).is_equal_approx(28.0 * 0.03125, 0.001)
	assert_bool(player.IsPettingNode(npc)).is_true()
	# Second Pet action at the same anchor toggles petting off.
	pet_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(player.IsPettingAnimal).is_false()
	await Helper.dispose_world(self, world)

