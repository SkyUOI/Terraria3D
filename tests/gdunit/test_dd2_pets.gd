extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Old One's Army pet eggs (vanilla 1.4.6.2):
# - Item 3855 DD2PetGato -> Projectile 703 Gato (8 frames, 32x56), Buff 200.
# - Item 3856 DD2PetGhost -> Projectile 702 Creeper/Ghost (4 frames, 38x60), Buff 201,
#   vanilla AI_144 casts cyan light (Dust 135 trail; light envelope).
# - Item 3857 DD2PetDragon -> Projectile 701 Dragon (3 frames, 44x40), Buff 202.
# Project pet convention: carried in inventory / Pet slot activates the follower,
# removal hides/resets it; 3D Hover approximates AI_144 (spring chase + bob).

const PET_CASES := {
	"DD2PetGato": {"id": 3855, "sprite": "Projectile_703", "frames": 8, "height_px": 56, "mode": "Hover", "light": false},
	"DD2PetGhost": {"id": 3856, "sprite": "Projectile_702", "frames": 4, "height_px": 60, "mode": "Hover", "light": true},
	"DD2PetDragon": {"id": 3857, "sprite": "Projectile_701", "frames": 3, "height_px": 40, "mode": "Hover", "light": false},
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

func test_dd2_pet_items_activate_authentic_sprites_ghost_light_and_hide() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_int(int(spec.VanillaPetCountForTest)).is_equal(34)
	for item_id in PET_CASES:
		var row: Dictionary = PET_CASES[item_id]
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(row["id"]))).override_failure_message(
			"Missing item icon for " + str(item_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % str(row["sprite"]))).override_failure_message(
			"Missing pet sprite for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.ClearEquippedGear()
		player.GiveItem(str(item_id), 1)
		advance(spec, 30)
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			"%s should activate its pet" % str(item_id)).is_true()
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
			assert_bool(bool(spec.VanillaPetLightVisibleForTest(str(item_id)))).override_failure_message(
				str(item_id) + " light pet glow should be visible").is_true()
			assert_bool(float(spec.VanillaPetLightEnergyForTest(str(item_id))) > 1.0).is_true()
		else:
			assert_bool(bool(spec.VanillaPetHasLightForTest(str(item_id)))).is_false()
		player.ClearMainInventory()
		advance(spec, 2)
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			"%s should hide after removal" % str(item_id)).is_false()
		assert_int(int(spec.VanillaPetFrameForTest(str(item_id)))).is_equal(0)
		if bool(row["light"]):
			assert_bool(bool(spec.VanillaPetLightVisibleForTest(str(item_id)))).is_false()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_dd2_pets_animate_trail_movement_and_coexist() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip

	# All three eggs can be carried at once and show three distinct followers.
	player.ClearMainInventory()
	for item_id in PET_CASES:
		player.GiveItem(str(item_id), 1)
	advance(spec, 40)
	var seen_positions: Array = []
	for item_id in PET_CASES:
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			str(item_id) + " should be visible alongside other DD2 pets").is_true()
		seen_positions.append(spec.VanillaPetPositionForTest(str(item_id)))
	assert_bool(seen_positions[0].distance_to(seen_positions[1]) > 0.5).is_true()
	assert_bool(seen_positions[1].distance_to(seen_positions[2]) > 0.5).is_true()

	# Each sheet cycles its authentic frames and follows player translation.
	for item_id in PET_CASES:
		var row: Dictionary = PET_CASES[item_id]
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		advance(spec, 5)
		var start_frame := int(spec.VanillaPetFrameForTest(str(item_id)))
		var changed := false
		for _i in range(60):
			advance(spec, 1)
			if int(spec.VanillaPetFrameForTest(str(item_id))) != start_frame:
				changed = true
				break
		assert_bool(changed).override_failure_message(
			"%s should animate its %d-frame sheet" % [str(item_id), int(row["frames"])]).is_true()
		var old_pos: Vector3 = spec.VanillaPetPositionForTest(str(item_id))
		player.global_position += Vector3(4.0, 0.0, 0.0)
		advance(spec, 90)
		var new_pos: Vector3 = spec.VanillaPetPositionForTest(str(item_id))
		assert_bool(new_pos.distance_to(old_pos) > 1.0).override_failure_message(
			str(item_id) + " should trail the moved player").is_true()
		assert_bool(new_pos.distance_to(player.global_position) < 4.5).override_failure_message(
			"%s should settle near moved player, distance %.2f" % [
				str(item_id), new_pos.distance_to(player.global_position)]).is_true()

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
