extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Seedling (Item 1182 / Projectile 210 / 12 frames) and missing
# master-mode boss pets:
# 4797..4811 -> Projectiles 881..895, 4815 -> 899, 4816 -> 900, 4960 -> 934.
# Authentic sprite sheets and Main.projFrames counts are rendered as 3D followers:
# Ground AI_026, Hover AI_124, or multisegment AI_174 (one sprite per segment frame).

const GROUND_PETS := {
	"Seedling": 1182,
	"KingSlimePetItem": 4797,
	"GolemPetItem": 4807,
	"MartianPetItem": 4815,
	"DD2OgrePetItem": 4816,
	"QueenSlimePetItem": 4960,
}
const HOVER_PETS := {
	"EyeOfCthulhuPetItem": 4798,
	"BrainOfCthulhuPetItem": 4800,
	"SkeletronPetItem": 4801,
	"QueenBeePetItem": 4802,
	"SkeletronPrimePetItem": 4805,
	"PlanteraPetItem": 4806,
	"DukeFishronPetItem": 4808,
	"MoonLordPetItem": 4810,
	"FairyQueenPetItem": 4811,
	"TwinsPetItem": 4804,
}
const SEGMENT_PETS := {
	"EaterOfWorldsPetItem": 4799,
	"DestroyerPetItem": 4803,
	"LunaticCultistPetItem": 4809,
}

const PET_CASES := {
	"Seedling": {"id": 1182, "sprite": "Projectile_210", "frames": 12, "mode": "Ground", "segments": 1},
	"KingSlimePetItem": {"id": 4797, "sprite": "Projectile_881", "frames": 12, "mode": "Ground", "segments": 1},
	"EyeOfCthulhuPetItem": {"id": 4798, "sprite": "Projectile_882", "frames": 20, "mode": "Hover", "segments": 1},
	"EaterOfWorldsPetItem": {"id": 4799, "sprite": "Projectile_883", "frames": 3, "mode": "Segment", "segments": 3},
	"BrainOfCthulhuPetItem": {"id": 4800, "sprite": "Projectile_884", "frames": 14, "mode": "Hover", "segments": 1},
	"SkeletronPetItem": {"id": 4801, "sprite": "Projectile_885", "frames": 10, "mode": "Hover", "segments": 1},
	"QueenBeePetItem": {"id": 4802, "sprite": "Projectile_886", "frames": 8, "mode": "Hover", "segments": 1},
	"DestroyerPetItem": {"id": 4803, "sprite": "Projectile_887", "frames": 3, "mode": "Segment", "segments": 3},
	"TwinsPetItem": {"id": 4804, "sprite": "Projectile_888", "frames": 36, "mode": "Hover", "segments": 1},
	"SkeletronPrimePetItem": {"id": 4805, "sprite": "Projectile_889", "frames": 11, "mode": "Hover", "segments": 1},
	"PlanteraPetItem": {"id": 4806, "sprite": "Projectile_890", "frames": 12, "mode": "Hover", "segments": 1},
	"GolemPetItem": {"id": 4807, "sprite": "Projectile_891", "frames": 15, "mode": "Ground", "segments": 1},
	"DukeFishronPetItem": {"id": 4808, "sprite": "Projectile_892", "frames": 6, "mode": "Hover", "segments": 1},
	"LunaticCultistPetItem": {"id": 4809, "sprite": "Projectile_893", "frames": 4, "mode": "Segment", "segments": 4},
	"MoonLordPetItem": {"id": 4810, "sprite": "Projectile_894", "frames": 8, "mode": "Hover", "segments": 1},
	"FairyQueenPetItem": {"id": 4811, "sprite": "Projectile_895", "frames": 6, "mode": "Hover", "segments": 1},
	"MartianPetItem": {"id": 4815, "sprite": "Projectile_899", "frames": 14, "mode": "Ground", "segments": 1},
	"DD2OgrePetItem": {"id": 4816, "sprite": "Projectile_900", "frames": 14, "mode": "Ground", "segments": 1},
	"QueenSlimePetItem": {"id": 4960, "sprite": "Projectile_934", "frames": 12, "mode": "Ground", "segments": 1},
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

func test_all_missing_pet_items_activate_authentic_sprites_and_hide() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_int(int(spec.VanillaPetCountForTest)).is_equal(34)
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
		assert_int(int(spec.VanillaPetSegmentCountForTest(str(item_id)))).override_failure_message(
			str(item_id) + " segments").is_equal(int(row["segments"]))
		var distance: float = spec.VanillaPetPositionForTest(str(item_id)).distance_to(player.global_position)
		assert_bool(distance < 6.0).override_failure_message(
			"%s pet should follow near player, distance %.2f" % [str(item_id), distance]).is_true()
		# Removing the item hides the pet and resets its frame.
		player.ClearMainInventory()
		advance(spec, 2)
		assert_bool(bool(spec.VanillaPetVisibleForTest(str(item_id)))).override_failure_message(
			"%s should hide after removal" % str(item_id)).is_false()
		assert_int(int(spec.VanillaPetFrameForTest(str(item_id)))).is_equal(0)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_seedling_equips_as_accessory_and_pet_animation_follow_movement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip

	# Seedling is Accessory-category in project data; equipping it must still summon 210.
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.GiveItem("Seedling", 1)
	assert_bool(player.EquipAccessory("Seedling")).override_failure_message(
		"Seedling should equip as accessory").is_true()
	advance(spec, 5)
	assert_bool(bool(spec.VanillaPetVisibleForTest("Seedling"))).override_failure_message(
		"Equipped Seedling accessory should activate Projectile 210 pet").is_true()
	assert_str(str(spec.VanillaPetSpriteNameForTest("Seedling"))).is_equal("Projectile_210")
	assert_int(int(spec.VanillaPetFrameCountForTest("Seedling"))).is_equal(12)

	# Hover pet animation advances across authentic frame range and follows moved player.
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.GiveItem("EyeOfCthulhuPetItem", 1)
	advance(spec, 5)
	var start_frame: int = int(spec.VanillaPetFrameForTest("EyeOfCthulhuPetItem"))
	var changed := false
	for _i in range(30):
		advance(spec, 1)
		if int(spec.VanillaPetFrameForTest("EyeOfCthulhuPetItem")) != start_frame:
			changed = true
			break
	assert_bool(changed).override_failure_message(
		"EyeOfCthulhu pet should animate its 20-frame sheet").is_true()
	var old_pos: Vector3 = spec.VanillaPetPositionForTest("EyeOfCthulhuPetItem")
	player.global_position += Vector3(5.0, 0.0, 0.0)
	advance(spec, 90)
	var new_pos: Vector3 = spec.VanillaPetPositionForTest("EyeOfCthulhuPetItem")
	assert_bool(new_pos.distance_to(old_pos) > 1.0).override_failure_message(
		"Master pet should trail the moved player").is_true()
	assert_bool(new_pos.distance_to(player.global_position) < 4.5).override_failure_message(
		"Master pet should settle near moved player, distance %.2f" % new_pos.distance_to(player.global_position)).is_true()

	# Multisegment pet exposes one sprite per authentic segment frame.
	player.ClearMainInventory()
	player.GiveItem("LunaticCultistPetItem", 1)
	advance(spec, 45)
	assert_bool(bool(spec.VanillaPetVisibleForTest("LunaticCultistPetItem"))).is_true()
	assert_int(int(spec.VanillaPetSegmentCountForTest("LunaticCultistPetItem"))).is_equal(4)
	assert_str(str(spec.VanillaPetModeForTest("LunaticCultistPetItem"))).is_equal("Segment")

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
