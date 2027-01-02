extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for PET-MISSING-VANITY-PETS.
# Vanilla Item.cs pet entries -> Projectile AI_026 followers with authentic sheets:
# Nectar (1170 -> 198 Baby Hornet, buff 51), ParrotCracker (1180 -> 208 Pet Parrot,
# buff 54), WispinaBottle (1183 -> 211 Wisp, buff 57, light pet), AmberMosquito
# (1242 -> 236 Baby Dinosaur, buff 61), EyeSpring (1311 -> 268 Eyeball Spring,
# buff 65), ToySled (1312 -> 269 Baby Snowman, buff 66), MagicalPumpkinSeed
# (1799 -> 314 Squashling, buff 82), UnluckyYarn (1810 -> 319 Black Cat, buff 84),
# DogWhistle (1927 -> 334 Puppy, buff 91), TartarSauce/Beguiling Lyre (2587 ->
# 398 Faun, buff 136), CompanionCube (3628 -> 653, buff 191), BedazzledNectar
# (4605 -> 817 Glittery Butterfly, buff 260).

const PET_CASES := {
	"Nectar": {"id": 1170, "sprite": "Projectile_198", "frames": 4, "mode": "Hover", "light": false},
	"ParrotCracker": {"id": 1180, "sprite": "Projectile_208", "frames": 5, "mode": "Hover", "light": false},
	"WispinaBottle": {"id": 1183, "sprite": "Projectile_211", "frames": 10, "mode": "Hover", "light": true},
	"AmberMosquito": {"id": 1242, "sprite": "Projectile_236", "frames": 13, "mode": "Ground", "light": false},
	"EyeSpring": {"id": 1311, "sprite": "Projectile_268", "frames": 8, "mode": "Ground", "light": false},
	"ToySled": {"id": 1312, "sprite": "Projectile_269", "frames": 7, "mode": "Ground", "light": false},
	"MagicalPumpkinSeed": {"id": 1799, "sprite": "Projectile_314", "frames": 13, "mode": "Ground", "light": false},
	"UnluckyYarn": {"id": 1810, "sprite": "Projectile_319", "frames": 11, "mode": "Ground", "light": false},
	"DogWhistle": {"id": 1927, "sprite": "Projectile_334", "frames": 11, "mode": "Ground", "light": false},
	"TartarSauce": {"id": 2587, "sprite": "Projectile_398", "frames": 11, "mode": "Ground", "light": false},
	"CompanionCube": {"id": 3628, "sprite": "Projectile_653", "frames": 1, "mode": "Hover", "light": false},
	"BedazzledNectar": {"id": 4605, "sprite": "Projectile_817", "frames": 18, "mode": "Hover", "light": false},
}

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.set_process(false)
	player.SpecialEquip.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func advance(spec, ticks: int) -> void:
	spec.AdvanceVanillaPetsForTest(ticks)

func test_all_vanity_pet_items_activate_authentic_sprites_light_and_hide() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_int(int(spec.VanillaPetCountForTest)).is_equal(31)
	for item_id in PET_CASES:
		var row: Dictionary = PET_CASES[item_id]
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % str(row["sprite"]))).override_failure_message(
			"Missing sprite for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.ClearEquippedGear()
		player.GiveItem(str(item_id), 1)
		advance(spec, 30)
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			"%s should activate pet" % str(item_id)).is_true()
		assert_str(str(spec.VanillaPetSpriteNameForTest(str(item_id)))).override_failure_message(
			str(item_id) + " sprite").is_equal(str(row["sprite"]))
		assert_int(int(spec.VanillaPetFrameCountForTest(str(item_id)))).override_failure_message(
			str(item_id) + " frame count").is_equal(int(row["frames"]))
		assert_str(str(spec.VanillaPetModeForTest(str(item_id)))).override_failure_message(
			str(item_id) + " mode").is_equal(str(row["mode"]))
		var distance: float = spec.VanillaPetPositionForTest(str(item_id)).distance_to(player.global_position)
		assert_bool(distance < 6.0).override_failure_message(
			"%s pet should follow near player, distance %.2f" % [str(item_id), distance]).is_true()
		if bool(row["light"]):
			assert_bool(bool(spec.VanillaPetHasLightForTest(str(item_id)))).is_true()
			assert_bool(bool(spec.VanillaPetLightVisibleForTest(str(item_id)))).is_true()
			assert_bool(float(spec.VanillaPetLightEnergyForTest(str(item_id))) > 1.0).is_true()
		else:
			assert_bool(bool(spec.VanillaPetHasLightForTest(str(item_id)))).is_false()
		# Removing the item hides the pet, resets frame, and disables light.
		player.ClearMainInventory()
		advance(spec, 2)
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			"%s should hide after removal" % str(item_id)).is_false()
		assert_int(int(spec.VanillaPetFrameForTest(str(item_id)))).is_equal(0)
		if bool(row["light"]):
			assert_bool(bool(spec.VanillaPetLightVisibleForTest(str(item_id)))).is_false()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_vanity_pets_animate_follow_wisp_light_and_wisp_accessory() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip

	# Every multi-frame pet cycles through its authentic sheet while active.
	for item_id in PET_CASES:
		var row: Dictionary = PET_CASES[item_id]
		if int(row["frames"]) <= 1:
			continue
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		advance(spec, 5)
		var start_frame := int(spec.VanillaPetFrameForTest(str(item_id)))
		var changed := false
		for _i in range(40):
			advance(spec, 1)
			if int(spec.VanillaPetFrameForTest(str(item_id))) != start_frame:
				changed = true
				break
		assert_bool(changed).override_failure_message(
			"%s should animate its %d-frame sheet" % [str(item_id), int(row["frames"])]).is_true()

	# Hover and ground followers trail a moved player.
	for item_id in ["Nectar", "ParrotCracker", "AmberMosquito", "DogWhistle", "CompanionCube", "BedazzledNectar"]:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		advance(spec, 30)
		var old_pos: Vector3 = spec.VanillaPetPositionForTest(str(item_id))
		player.global_position += Vector3(5.0, 0.0, 0.0)
		advance(spec, 90)
		var new_pos: Vector3 = spec.VanillaPetPositionForTest(str(item_id))
		assert_bool(new_pos.distance_to(old_pos) > 1.0).override_failure_message(
			str(item_id) + " should trail the moved player").is_true()
		assert_bool(new_pos.distance_to(player.global_position) < 4.5).override_failure_message(
			"%s should settle near moved player, distance %.2f" % [
				str(item_id), new_pos.distance_to(player.global_position)]).is_true()

	# Wisp in a Bottle also works from the accessory slot (project category Accessory).
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.GiveItem("WispinaBottle", 1)
	assert_bool(player.EquipAccessory("WispinaBottle")).override_failure_message(
		"WispinaBottle should equip as accessory").is_true()
	player.ClearMainInventory()
	advance(spec, 5)
	assert_bool(bool(spec.VanillaPetVisibleForTest("WispinaBottle"))).override_failure_message(
		"Equipped WispinaBottle should keep Projectile 211 active").is_true()
	assert_bool(bool(spec.VanillaPetLightVisibleForTest("WispinaBottle"))).is_true()
	player.ClearEquippedGear()
	advance(spec, 2)
	assert_bool(bool(spec.VanillaPetVisibleForTest("WispinaBottle"))).is_false()
	assert_bool(bool(spec.VanillaPetLightVisibleForTest("WispinaBottle"))).is_false()

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
