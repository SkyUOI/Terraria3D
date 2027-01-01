class_name TestBoneRattleEatersBonePets
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 boss pet batch:
# - Bone Rattle (Item 3060) -> Buff 154 BabyFaceMonster -> Projectile 499:
#   12-frame 50x50 sheet, aiStyle 26 ground follower, 0.4 px/update gravity,
#   6.5 px/update max pace, frames 0 idle / 1 airborne / 2..7 walking.
# - Eater's Bone (Item 994) -> Buff 45 BabyEater -> Projectile 175:
#   2-frame 34x56 sheet, aiStyle 26 floating follower, 7 px/update cap,
#   0.1/0.2/0.01 px/update acceleration, 150/300 px thresholds, 7-update frame cycle.
# Both pet items are Material (pet items, not weapon/accessory) and grant permanent
# non-cancelable buffs displayed in the HUD with vanilla Buff_45/Buff_154 icons.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _buff_icon_paths(ui: Control) -> Array:
	var paths: Array = []
	for i in range(12):
		var root := ui.find_child("BuffIcon_%d" % i, true, false) as Control
		if root == null or not root.visible:
			continue
		var icon := root.find_child("Icon", true, false) as TextureRect
		if icon != null and icon.texture != null:
			paths.append(str(icon.texture.resource_path))
	return paths

func test_items_buffs_assets_localization_and_activation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var spec = player.SpecialEquip
	assert_object(spec).override_failure_message("Missing SpecialEquipmentController").is_not_null()
	if spec == null:
		await Helper.dispose_world(self, world)
		return
	spec.set_physics_process(false)

	# Vanilla assets and sheet dimensions.
	for path in [
		"res://resources/images/Projectile_175.png",
		"res://resources/images/Projectile_499.png",
		"res://resources/images/Buff_45.png",
		"res://resources/images/Buff_154.png",
		"res://resources/images/Item_994.png",
		"res://resources/images/Item_3060.png",
	]:
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
	var sheet175: Texture2D = load("res://resources/images/Projectile_175.png")
	var sheet499: Texture2D = load("res://resources/images/Projectile_499.png")
	assert_int(sheet175.get_width()).is_equal(34)
	assert_int(sheet175.get_height()).is_equal(112)
	assert_int(sheet499.get_width()).is_equal(50)
	assert_int(sheet499.get_height()).is_equal(600)

	# Item categories: pet items are Material, not Weapon/Accessory.
	player.GiveItem("BoneRattle", 1)
	assert_bool(player.SelectItemById("BoneRattle")).is_true()
	assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
		"BoneRattle must be ItemCategory.Material (0)").is_equal(0)
	player.GiveItem("EatersBone", 1)
	assert_bool(player.SelectItemById("EatersBone")).is_true()
	assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
		"EatersBone must be ItemCategory.Material (0)").is_equal(0)
	player.ClearMainInventory()
	spec.AdvanceBossPetsForTest(0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.BabyEaterPetVisible)).is_false()
	assert_bool(bool(spec.BabyFaceMonsterPetVisible)).is_false()
	assert_bool(player.HasBuff("BabyEater")).is_false()
	assert_bool(player.HasBuff("BabyFaceMonster")).is_false()

	# Localization keys exist in both bundled locales.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.BoneRattle", "Items.ItemTooltip.BoneRattle",
			"Items.ItemName.EatersBone", "Items.ItemTooltip.EatersBone",
			"Game.BuffName.BabyEater", "Game.BuffDescription.BabyEater",
			"Game.BuffName.BabyFaceMonster", "Game.BuffDescription.BabyFaceMonster",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Eater's Bone activates Projectile 175 / permanent Buff 45.
	player.GiveItem("EatersBone", 1)
	spec.AdvanceBossPetsForTest(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(spec.BabyEaterPetVisible)).override_failure_message(
		"Eater's Bone should activate Baby Eater pet").is_true()
	assert_str(str(spec.BabyEaterPetSpriteName)).is_equal("Projectile_175")
	assert_int(int(spec.BabyEaterPetFrameCount)).is_equal(2)
	assert_int(int(spec.BabyEaterPetFrame)).is_equal(0)
	assert_bool(player.HasBuff("BabyEater")).override_failure_message(
		"Eater's Bone should grant permanent Buff 45 BabyEater").is_true()
	assert_bool(is_inf(float(player.GetBuffRemainingTime("BabyEater")))).is_true()
	var icons := _buff_icon_paths(ui)
	assert_bool(icons.has("res://resources/images/Buff_45.png")).override_failure_message(
		"Buff 45 icon missing, got %s" % str(icons)).is_true()

	# Bone Rattle activates Projectile 499 / permanent Buff 154.
	player.GiveItem("BoneRattle", 1)
	spec.AdvanceBossPetsForTest(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(spec.BabyFaceMonsterPetVisible)).override_failure_message(
		"Bone Rattle should activate Baby Face Monster pet").is_true()
	assert_str(str(spec.BabyFaceMonsterPetSpriteName)).is_equal("Projectile_499")
	assert_int(int(spec.BabyFaceMonsterPetFrameCount)).is_equal(12)
	assert_int(int(spec.BabyFaceMonsterPetFrame)).is_equal(0)
	assert_bool(player.HasBuff("BabyFaceMonster")).override_failure_message(
		"Bone Rattle should grant permanent Buff 154 BabyFaceMonster").is_true()
	assert_bool(is_inf(float(player.GetBuffRemainingTime("BabyFaceMonster")))).is_true()
	icons = _buff_icon_paths(ui)
	assert_bool(icons.has("res://resources/images/Buff_154.png")).override_failure_message(
		"Buff 154 icon missing, got %s" % str(icons)).is_true()

	# Removing the items hides pets, clears buffs and resets pet state.
	player.ClearMainInventory()
	spec.AdvanceBossPetsForTest(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(spec.BabyEaterPetVisible)).is_false()
	assert_bool(bool(spec.BabyFaceMonsterPetVisible)).is_false()
	assert_bool(player.HasBuff("BabyEater")).is_false()
	assert_bool(player.HasBuff("BabyFaceMonster")).is_false()
	assert_int(int(spec.BabyEaterPetFrame)).is_equal(0)
	assert_int(int(spec.BabyFaceMonsterPetFrame)).is_equal(0)
	assert_bool(float(spec.BabyEaterPetVelocityPx.length()) < 0.001).is_true()
	assert_bool(float(spec.BabyFaceMonsterPetVelocityPx.length()) < 0.001).is_true()
	await Helper.dispose_world(self, world)

func test_bone_pet_movement_animation_and_despawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_object(spec).override_failure_message("Missing SpecialEquipmentController").is_not_null()
	if spec == null:
		await Helper.dispose_world(self, world)
		return
	spec.set_physics_process(false)
	var spawn_pos: Vector3 = player.global_position

	# ── Eater's Bone / Projectile 175 ────────────────────────────────
	player.GiveItem("EatersBone", 1)
	spec.AdvanceBossPetsForTest(0)
	assert_bool(bool(spec.BabyEaterPetVisible)).is_true()
	var start_dist: float = spec.BabyEaterPetPosition.distance_to(player.global_position)
	assert_bool(start_dist < 3.5).override_failure_message(
		"Baby Eater should spawn near player, distance %.2f" % start_dist).is_true()

	# 2-frame cycle advances every 7 updates (frameCounter > 6).
	assert_int(int(spec.BabyEaterPetFrame)).is_equal(0)
	spec.AdvanceBossPetsForTest(7)
	assert_int(int(spec.BabyEaterPetFrame)).override_failure_message(
		"Projectile 175 should advance to frame 1 after 7 updates").is_equal(1)
	spec.AdvanceBossPetsForTest(7)
	assert_int(int(spec.BabyEaterPetFrame)).override_failure_message(
		"Projectile 175 should wrap frame 1 -> 0 after 7 updates").is_equal(0)

	# Move the player far away; floating follow accelerates and closes distance.
	var old_pos: Vector3 = spec.BabyEaterPetPosition
	player.global_position += Vector3(12.0, 0.0, 0.0)
	var before_dist: float = spec.BabyEaterPetPosition.distance_to(player.global_position)
	spec.AdvanceBossPetsForTest(40)
	var mid_vel: Vector3 = spec.BabyEaterPetVelocityPx
	var mid_pos: Vector3 = spec.BabyEaterPetPosition
	var mid_dist: float = mid_pos.distance_to(player.global_position)
	assert_bool(mid_dist < before_dist).override_failure_message(
		"Baby Eater should chase moved player: %.2f -> %.2f" % [before_dist, mid_dist]).is_true()
	assert_bool(mid_vel.length() > 1.0).override_failure_message(
		"Projectile 175 should accelerate toward distant owner").is_true()
	assert_bool(mid_pos.x > old_pos.x + 0.1).is_true()
	assert_int(int(spec.BabyEaterPetFacing)).is_equal(1)
	assert_bool(float(spec.BabyEaterPetRotation) != 0.0).is_true()
	spec.AdvanceBossPetsForTest(140)
	var after_dist: float = spec.BabyEaterPetPosition.distance_to(player.global_position)
	assert_bool(after_dist < 5.0).override_failure_message(
		"Baby Eater should catch up and hover near moved player, distance %.2f" % after_dist).is_true()
	var eaten_frame := int(spec.BabyEaterPetFrame)
	assert_bool(eaten_frame >= 0 and eaten_frame <= 1).is_true()

	# Removing Eater's Bone hides/reset the pet and clears Buff 45.
	player.ClearMainInventory()
	spec.AdvanceBossPetsForTest(0)
	assert_bool(bool(spec.BabyEaterPetVisible)).is_false()
	assert_bool(player.HasBuff("BabyEater")).is_false()
	assert_int(int(spec.BabyEaterPetFrame)).is_equal(0)
	assert_bool(float(spec.BabyEaterPetVelocityPx.length()) < 0.001).is_true()

	# ── Bone Rattle / Projectile 499 ─────────────────────────────────
	player.global_position = spawn_pos
	player.ClearAllBuffsForTest()
	player.GiveItem("BoneRattle", 1)
	spec.AdvanceBossPetsForTest(0)
	assert_bool(bool(spec.BabyFaceMonsterPetVisible)).is_true()
	spec.AdvanceBossPetsForTest(5)
	assert_bool(bool(spec.BabyFaceMonsterPetGrounded)).override_failure_message(
		"Baby Face Monster should settle on voxel ground").is_true()
	assert_bool(int(spec.BabyFaceMonsterPetGroundedTicks) > 0).is_true()
	assert_int(int(spec.BabyFaceMonsterPetFrame)).is_equal(0)
	var face_start: Vector3 = spec.BabyFaceMonsterPetPosition
	var face_dist_start: float = face_start.distance_to(player.global_position)
	assert_bool(face_dist_start < 3.5).is_true()

	# Player moves 4 blocks right: pet walks with frames 2..7, then catches up.
	player.global_position += Vector3(4.0, 0.0, 0.0)
	spec.AdvanceBossPetsForTest(30)
	var face_walk: Vector3 = spec.BabyFaceMonsterPetPosition
	var face_vel: Vector3 = spec.BabyFaceMonsterPetVelocityPx
	var face_frame := int(spec.BabyFaceMonsterPetFrame)
	assert_bool(face_walk.x > face_start.x + 0.2).override_failure_message(
		"Baby Face Monster should walk toward moved player").is_true()
	assert_bool(Vector2(face_vel.x, face_vel.z).length() > 0.8).is_true()
	assert_bool(face_frame >= 2 and face_frame <= 7).override_failure_message(
		"Walking Projectile 499 should use frames 2..7, got %d" % face_frame).is_true()
	assert_bool(bool(spec.BabyFaceMonsterPetGrounded)).is_true()
	spec.AdvanceBossPetsForTest(180)
	var face_after_dist: float = spec.BabyFaceMonsterPetPosition.distance_to(player.global_position)
	assert_bool(face_after_dist < face_dist_start * 0.75 + 0.5).override_failure_message(
		"Baby Face Monster should follow player, distance %.2f (start %.2f)" % [
			face_after_dist, face_dist_start]).is_true()
	var face_after_frame := int(spec.BabyFaceMonsterPetFrame)
	assert_bool(face_after_frame >= 0 and face_after_frame <= 7).is_true()

	# Removing Bone Rattle hides the pet, clears Buff 154 and resets state.
	player.ClearMainInventory()
	spec.AdvanceBossPetsForTest(0)
	assert_bool(bool(spec.BabyFaceMonsterPetVisible)).is_false()
	assert_bool(player.HasBuff("BabyFaceMonster")).is_false()
	assert_int(int(spec.BabyFaceMonsterPetFrame)).is_equal(0)
	assert_bool(float(spec.BabyFaceMonsterPetVelocityPx.length()) < 0.001).is_true()
	await Helper.dispose_world(self, world)
