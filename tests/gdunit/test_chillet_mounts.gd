extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-CHILLET-MOUNT-SUPPORT:
# Vanilla Palworld Chillet mount items 5665/5666/6150/6151 map to MountID 62-65.
# Mount.SetAsChillet stats: run 3, dash 6.5 (Chillet/Ignis) or 9 (Trusty),
# acceleration 0.32, jump 8.01/8.1, fall 0.5; Mount.UpdateEffects grants +10%
# to all four damage classes. Activation plays SoundID.PalChillet (volume 0.35)
# and stationary right-click petting calls PetMount -> PalChilletJoy (0.35).

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	# Vanilla Player.PetMount special event 21 unlocks PET_THE_PET on first petting,
	# adding the tracked AchievementComplete cue. Warm it with a non-Chillet type 61
	# toggle so these tests measure only the PalChilletJoy mount-petting cue.
	player.PetMountForTest(61, false)
	player.PetMountForTest(61, false)
	sm.StopTrackedSounds()
	return [world, player, sm]

const CASES := [
	{"item": "PalworldPetChillet", "kind": "Chillet", "type": 62, "sprite": "Extra_301", "dash": 6.5, "jump": 8.01},
	{"item": "PalworldPetChilletIgnis", "kind": "ChilletIgnis", "type": 63, "sprite": "Extra_302", "dash": 6.5, "jump": 8.01},
	{"item": "PalworldMountTrustyChillet", "kind": "TrustyChillet", "type": 64, "sprite": "Extra_301", "dash": 9.0, "jump": 8.1},
	{"item": "PalworldMountTrustyChilletIgnis", "kind": "TrustyChilletIgnis", "type": 65, "sprite": "Extra_302", "dash": 9.0, "jump": 8.1},
]

func _mount_selected(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.ToggleMount()

func _assert_chillet_visible(spec, expected_sprite: String) -> void:
	var ignis := expected_sprite == "Extra_302"
	assert_bool(bool(spec.ChilletMountVisible)).override_failure_message(
		"ChilletMountVisible mismatch for " + expected_sprite).is_equal(not ignis)
	assert_bool(bool(spec.ChilletIgnisMountVisible)).override_failure_message(
		"ChilletIgnisMountVisible mismatch for " + expected_sprite).is_equal(ignis)
	assert_str(str(spec.ChilletMountSpriteName)).is_equal("Extra_301")
	assert_str(str(spec.ChilletIgnisMountSpriteName)).is_equal("Extra_302")
	assert_int(int(spec.ChilletMountFrameCount)).is_equal(13)
	assert_int(int(spec.ChilletIgnisMountFrameCount)).is_equal(13)
	var node_name := "ChilletIgnisMount" if ignis else "ChilletMount"
	var sprite = spec.get_node_or_null(node_name)
	assert_object(sprite).override_failure_message("Missing mount sprite node " + node_name).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal(expected_sprite)
		assert_int(int(sprite.TotalFrames)).is_equal(13)
		assert_int(int(sprite.SheetRows)).is_equal(13)
		assert_bool(bool(sprite.visible)).is_true()

func test_chillet_mounts_items_stats_sprites_audio_and_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var spec = player.SpecialEquip
	player.ClearMainInventory()
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_ranged := float(player.RangedDamageMultiplier)
	var base_magic := float(player.MagicDamageMultiplier)
	var base_summon := float(player.SummonDamageMultiplier)

	for sprite in ["Extra_301.png", "Extra_302.png"]:
		assert_bool(ResourceLoader.exists("res://resources/images/" + sprite)).override_failure_message(
			"Missing vanilla mount sprite " + sprite).is_true()
		assert_object(load("res://resources/images/" + sprite)).is_not_null()

	for case in CASES:
		var item_id: String = case["item"]
		var kind: String = case["kind"]
		var mount_type: int = case["type"]
		var sprite_name: String = case["sprite"]
		var dash: float = case["dash"]
		var jump: float = case["jump"]
		sm.StopTrackedSounds()
		var played_before := int(sm.PlayedCount)
		var player_pos: Vector3 = player.global_position
		assert_bool(spec.IsMountItemId(item_id)).override_failure_message(
			"%s must be a mount item" % item_id).is_true()
		assert_bool(_mount_selected(player, item_id)).override_failure_message(
			"Could not mount %s" % item_id).is_true()
		assert_str(str(spec.ActiveMountKind)).is_equal(kind)
		assert_int(int(spec.ActiveMountType)).is_equal(mount_type)
		assert_bool(bool(spec.IsChilletMount)).is_true()
		_assert_chillet_visible(spec, sprite_name)

		# Mount.SetAsChillet stats.
		var base_speed := float(player.EffectiveSpeed)
		assert_float(float(spec.MountRunSpeedMeters(false)) / base_speed).is_equal_approx(3.0 / 3.0, 0.001)
		assert_float(float(spec.MountDashSpeedMeters(false)) / base_speed).is_equal_approx(dash / 3.0, 0.001)
		assert_float(float(spec.MountAccelerationMetersPerSecond2)).is_equal_approx(0.32 * 60.0, 0.001)
		assert_float(float(spec.MountJumpScale)).is_equal_approx(jump / 5.01, 0.001)
		assert_float(float(spec.MountFallDamageMultiplier)).is_equal_approx(0.5, 0.001)
		assert_bool(bool(spec.IsFlyingMount)).is_false()

		# Vanilla Mount.UpdateEffects grants +10% all damage while mounted.
		assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.1, 0.0001)
		assert_float(float(player.MeleeDamageMultiplier)).is_equal_approx(base_melee + 0.1, 0.0001)
		assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(base_ranged + 0.1, 0.0001)
		assert_float(float(player.MagicDamageMultiplier)).is_equal_approx(base_magic + 0.1, 0.0001)
		assert_float(float(player.SummonDamageMultiplier)).is_equal_approx(base_summon + 0.1, 0.0001)

		# Mount activation plays PalChillet at volume 0.35 at the player center.
		assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("pal_chillet")
		assert_str(str(sm.LastSpatialBus)).is_equal("Effects")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.35), 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player_pos))).is_true()

		# Dismount hides sprites and removes the damage bonus.
		sm.StopTrackedSounds()
		assert_bool(player.ToggleMount()).is_false()
		assert_bool(bool(spec.IsMounted)).is_false()
		assert_int(int(spec.ActiveMountType)).is_equal(-1)
		assert_bool(bool(spec.IsChilletMount)).is_false()
		assert_bool(bool(spec.ChilletMountVisible)).is_false()
		assert_bool(bool(spec.ChilletIgnisMountVisible)).is_false()
		assert_float(float(player.MeleeDamageMultiplier)).is_equal_approx(base_melee, 0.0001)
		assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(base_ranged, 0.0001)
		assert_float(float(player.MagicDamageMultiplier)).is_equal_approx(base_magic, 0.0001)
		assert_float(float(player.SummonDamageMultiplier)).is_equal_approx(base_summon, 0.0001)
	await Helper.dispose_world(self, world)

func test_chillet_mount_petting_interaction_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var spec = player.SpecialEquip
	player.ClearMainInventory()
	for case in CASES:
		var item_id: String = case["item"]
		var mount_type: int = case["type"]
		assert_bool(_mount_selected(player, item_id)).is_true()
		sm.StopTrackedSounds()
		player.velocity = Vector3.ZERO
		var played_before := int(sm.PlayedCount)
		var player_pos: Vector3 = player.global_position
		assert_bool(player.TryPetMountedChillet()).override_failure_message(
			"Stationary %s should be pettable" % item_id).is_true()
		assert_bool(player.IsPettingMount).is_true()
		assert_bool(player.IsPettingChilletMount).is_true()
		assert_int(int(player.PettingMountType)).is_equal(mount_type)
		assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("pal_chillet_joy")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player_pos))).is_true()
		# PetMount toggles off when called again; no second cue.
		assert_bool(player.TryPetMountedChillet()).is_true()
		assert_bool(player.IsPettingMount).is_false()
		assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)

		# Vanilla speed gate: |velocity.X| >= 1 px/tick blocks petting.
		player.velocity = Vector3(3.0, 0.0, 0.0)
		var fast_played := int(sm.PlayedCount)
		assert_bool(player.TryPetMountedChillet()).is_false()
		assert_bool(player.IsPettingMount).is_false()
		assert_int(int(sm.PlayedCount)).is_equal(fast_played)
		player.velocity = Vector3.ZERO

		# Dismount cancels an active mount petting state.
		assert_bool(player.TryPetMountedChillet()).is_true()
		assert_bool(player.IsPettingChilletMount).is_true()
		assert_bool(player.ToggleMount()).is_false()
		assert_bool(player.IsPettingMount).override_failure_message(
			"Dismount must stop Chillet mount petting").is_false()
		assert_bool(player.TryPetMountedChillet()).is_false()
	await Helper.dispose_world(self, world)
