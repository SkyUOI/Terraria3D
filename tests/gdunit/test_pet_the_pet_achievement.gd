extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ACHIEVEMENT-PET-THE-PET:
# Vanilla PET_THE_PET (Feeling Petty, Challenger category, icon 100) unlocks
# through AchievementsHelper.HandleSpecialEvent(21) from both Player.PetMount
# and Player.PetAnimal.

func _seed_achievements(ids: Array = []) -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": ids}))

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_seed_achievements([])
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_pet_animal_unlocks_feeling_petty() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(player.IsAchievementUnlocked("PET_THE_PET")).is_false()
	var pet = player.get_node_or_null("RainbowBoulderPet")
	assert_object(pet).is_not_null()
	if pet != null:
		pet.set_process(false)
		player.ClearMainInventory()
		player.GiveItem("RainbowBoulderPet", 1)
		pet.AdvanceForTest(0.1)
		assert_bool(bool(pet.CompanionVisible)).is_true()
		var floor_pos: Vector3 = player.global_position - Vector3.UP * float(player.FeetOffsetY) + Vector3.UP * 0.5
		pet.global_position = floor_pos + Vector3(-1.2, 0.0, 0.0)
		pet.Velocity = Vector3.ZERO
		assert_bool(player.TryPetRainbowBoulderCompanion()).override_failure_message(
			"Companion within range should start PetAnimal").is_true()
		assert_bool(player.IsPettingAnimal).is_true()
		assert_bool(player.IsAchievementUnlocked("PET_THE_PET")).override_failure_message(
			"PetAnimal must unlock PET_THE_PET via special event 21").is_true()
	await Helper.dispose_world(self, world)

func test_pet_mount_unlocks_feeling_petty_and_localizes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(player.IsAchievementUnlocked("PET_THE_PET")).is_false()
	player.ClearMainInventory()
	player.GiveItem("PalworldPetChillet", 1)
	assert_bool(player.SelectItemById("PalworldPetChillet")).is_true()
	assert_bool(player.ToggleMount()).is_true()
	player.velocity = Vector3.ZERO
	assert_bool(player.TryPetMountedChillet()).is_true()
	assert_bool(player.IsAchievementUnlocked("PET_THE_PET")).override_failure_message(
		"PetMount must unlock PET_THE_PET via special event 21").is_true()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Main.Achievements.PET_THE_PET_Name",
			"Main.Achievements.PET_THE_PET_Description",
			"Main.Terraria3D.Achievement.PET_THE_PET.Name",
			"Main.Terraria3D.Achievement.PET_THE_PET.Description",
		]:
			assert_bool(str(TranslationServer.translate(key)) != key).override_failure_message(
				"Missing %s localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)
	await Helper.dispose_world(self, world)
