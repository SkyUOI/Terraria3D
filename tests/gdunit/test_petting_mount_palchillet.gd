extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-PETTING-MOUNT-PALCHILLET:
# Vanilla Player.PetMount toggles petting off when already petting; otherwise it
# enters mount petting and plays trackable SoundID.PalChilletJoy (volume 0.35)
# for mount types 62..65 at the player center. Mount petting has no anchor target
# in UpdatePettingAnimal and cancels on movement/jump/grapple or dismount.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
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

func test_pet_mount_chillet_types_play_palchillet_joy_and_toggle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	for mount_type in [62, 63, 64, 65]:
		sm.StopTrackedSounds()
		var played_before := int(sm.PlayedCount)
		var player_pos: Vector3 = player.global_position
		player.PetMountForTest(int(mount_type), false)
		assert_bool(player.IsPettingAnimal).is_true()
		assert_bool(player.IsPettingMount).override_failure_message(
			"Mount type %d should enter mount petting" % int(mount_type)).is_true()
		assert_int(int(player.PettingMountType)).is_equal(int(mount_type))
		assert_str(str(player.PettingTargetKindName)).is_equal("Mount")
		assert_bool(player.IsPettingTownPet).is_false()
		assert_bool(player.IsPettingProjectile).is_false()
		assert_bool(player.PettingTargetIsSmall).is_false()
		assert_float(float(player.PettingOffsetDistance)).is_zero()
		assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("pal_chillet_joy")
		assert_str(str(sm.LastSpatialBus)).is_equal("Effects")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.35), 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player_pos))).is_true()

		# Calling PetMount again toggles off without replaying the cue.
		player.PetMountForTest(int(mount_type), false)
		assert_bool(player.IsPettingAnimal).is_false()
		assert_bool(player.IsPettingMount).is_false()
		assert_int(int(player.PettingMountType)).is_equal(-1)
		assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	await Helper.dispose_world(self, world)

func test_non_chillet_mount_is_silent_and_update_rules_cancel_petting() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]

	# MountID 61 (Pixie) is outside vanilla 62..65: petting state works silently.
	sm.StopTrackedSounds()
	var played_before := int(sm.PlayedCount)
	var tracked_before := int(sm.TrackedSoundStartCount)
	player.PetMountForTest(61, false)
	assert_bool(player.IsPettingMount).is_true()
	assert_int(int(player.PettingMountType)).is_equal(61)
	assert_int(int(sm.PlayedCount)).is_equal(played_before)
	assert_int(int(sm.TrackedSoundStartCount)).is_equal(tracked_before)
	# Mount target is null in vanilla: UpdatePettingAnimal must not cancel just
	# because there is no world anchor.
	player.UpdatePettingAnimalForTest()
	assert_bool(player.IsPettingMount).is_true()
	Input.action_press("jump")
	player.UpdatePettingAnimalForTest()
	Input.action_release("jump")
	assert_bool(player.IsPettingAnimal).override_failure_message(
		"Jump input must cancel mount petting").is_false()

	# Movement input also cancels Chillet mount petting.
	sm.StopTrackedSounds()
	player.PetMountForTest(62, false)
	assert_bool(player.IsPettingMount).is_true()
	Input.action_press("move_left")
	player.UpdatePettingAnimalForTest()
	Input.action_release("move_left")
	assert_bool(player.IsPettingMount).override_failure_message(
		"Move input must cancel mount petting").is_false()
	await Helper.dispose_world(self, world)

func test_dismount_cancels_mount_petting() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	player.ClearMainInventory()
	player.GiveItem("SlimySaddle", 1)
	assert_bool(player.SelectItemById("SlimySaddle")).is_true()
	assert_bool(player.ToggleMount()).is_true()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_true()
	sm.StopTrackedSounds()
	player.PetMountForTest(64, false)
	assert_bool(player.IsPettingMount).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("pal_chillet_joy")
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_false()
	assert_bool(player.IsPettingMount).override_failure_message(
		"Dismount must stop mount petting like vanilla Mount.Dismount").is_false()
	await Helper.dispose_world(self, world)
