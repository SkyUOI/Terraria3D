extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for character.blend 3D voxel player model:
# - PlayerModel exposes Character_Root with Head_Face, HairMount/Head_Hair, Torso_Shirt,
#   Arm_L, Arm_R, Leg_L/Boot_L, Leg_R/Boot_R, rotated 180 deg around Y (front faces -Z)
#   and anchored at FeetBaselineY (-0.725).
# - All 7 CharacterStyle channels dye the matching voxel materials with Light > Mid > Dark
#   shading hierarchy; eye white and gold buckle stay un-dyed.
# - TeamHairDye overrides hair color; RedDye / HallowBossDye tint clothing/gear while
#   leaving skin/eyes natural; ClearAppliedDye restores exact undyed colors.
# - Sitting rotates Leg_L / Leg_R forward; walking swings limbs symmetrically in opposition.
# - RemotePlayerAvatar and character creation 3D SubViewport preview clone independent materials.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	await Helper.wait_for_player_floor(self, player)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.SetThirdPersonView(true)
	player.ClearEquippedGear()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_third_person_voxel_model_hierarchy_scale_and_facing() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_bool(bool(player.UsesVoxelModel)).override_failure_message(
		"Player should use the 3D voxel model from character.blend").is_true()
	var root := player.get_node_or_null("PlayerModel/Character_Root") as Node3D
	assert_object(root).override_failure_message("Missing PlayerModel/Character_Root").is_not_null()
	if root == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(root.visible).is_true()
	var legacy_quad := player.get_node_or_null("PlayerModel/PlayerHd2dQuad") as Node3D
	if legacy_quad != null:
		assert_bool(legacy_quad.visible).override_failure_message(
			"Legacy PlayerHd2dQuad must stay hidden when voxel model is active").is_false()

	var required_paths := [
		"Head_Face",
		"HairMount",
		"HairMount/Head_Hair",
		"Torso_Shirt",
		"Arm_L",
		"Arm_R",
		"Leg_L",
		"Leg_R",
		"Leg_L/Boot_L",
		"Leg_R/Boot_R",
	]
	for p in required_paths:
		var child := root.get_node_or_null(p)
		assert_object(child).override_failure_message("Missing voxel node: " + p).is_not_null()

	assert_float(root.position.y).override_failure_message(
		"Character_Root feet baseline should match -FeetOffsetY").is_equal_approx(-float(player.FeetOffsetY), 0.01)
	assert_float(absf(root.rotation_degrees.y)).override_failure_message(
		"Character_Root should be rotated 180 deg around Y so front faces Godot -Z").is_equal_approx(180.0, 1.0)
	assert_float(root.scale.y).is_equal_approx(0.90, 0.01)

	# Arms should hang straight down by default (not A-posed +/-33.5 deg).
	var arm_l := root.get_node("Arm_L") as Node3D
	var arm_r := root.get_node("Arm_R") as Node3D
	assert_float(arm_l.rotation_degrees.length()).override_failure_message(
		"Arm_L rest rotation should be ~0 deg (hanging down), got %s" % str(arm_l.rotation_degrees)).is_less(1.0)
	assert_float(arm_r.rotation_degrees.length()).override_failure_message(
		"Arm_R rest rotation should be ~0 deg (hanging down), got %s" % str(arm_r.rotation_degrees)).is_less(1.0)

	await Helper.dispose_world(self, world)

func test_custom_colors_multi_tone_ramps_and_dyes() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]

	player.SetCharacterStyleColorsForTest(
		"d93838", "22aaee", "c88a64", "e0b830", "405070", "6e36a8", "2d9c5a")
	await get_tree().process_frame

	var hair_hi: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_HIGHLIGHT")
	var hair_li: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_LIGHT")
	var hair_mid: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	var hair_dk: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_DARK")
	assert_bool(hair_hi.get_luminance() > hair_li.get_luminance() and hair_li.get_luminance() > hair_mid.get_luminance() and hair_mid.get_luminance() > hair_dk.get_luminance()).override_failure_message(
		"Hair ramp must keep Highlight > Light > Mid > Dark (%s > %s > %s > %s)" % [hair_hi, hair_li, hair_mid, hair_dk]).is_true()
	assert_float(hair_mid.r).is_greater(hair_mid.g * 2.0)

	var skin_base: Color = player.GetVoxelMaterialColorForTest("Mat_SKIN_BASE")
	var skin_shade: Color = player.GetVoxelMaterialColorForTest("Mat_SKIN_SHADE")
	var skin_deep: Color = player.GetVoxelMaterialColorForTest("Mat_SKIN_DEEP")
	assert_bool(skin_base.get_luminance() > skin_shade.get_luminance() and skin_shade.get_luminance() > skin_deep.get_luminance()).override_failure_message(
		"Skin ramp must keep Base > Shade > Deep").is_true()

	var shirt_li: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_LIGHT")
	var shirt_mid: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	var shirt_sh: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_SHADE")
	assert_bool(shirt_li.get_luminance() > shirt_mid.get_luminance() and shirt_mid.get_luminance() > shirt_sh.get_luminance()).override_failure_message(
		"Shirt ramp must keep Light > Mid > Shade").is_true()

	var pant_li: Color = player.GetVoxelMaterialColorForTest("Mat_PANT_LIGHT")
	var pant_mid: Color = player.GetVoxelMaterialColorForTest("Mat_PANT_MID")
	var pant_dk: Color = player.GetVoxelMaterialColorForTest("Mat_PANT_DARK")
	assert_bool(pant_li.get_luminance() > pant_mid.get_luminance() and pant_mid.get_luminance() > pant_dk.get_luminance()).override_failure_message(
		"Pants ramp must keep Light > Mid > Dark").is_true()

	var boot_li: Color = player.GetVoxelMaterialColorForTest("Mat_BOOT_LIGHT")
	var boot_mid: Color = player.GetVoxelMaterialColorForTest("Mat_BOOT_MID")
	var boot_dk: Color = player.GetVoxelMaterialColorForTest("Mat_BOOT_DARK")
	var boot_sole: Color = player.GetVoxelMaterialColorForTest("Mat_BOOT_SOLE")
	assert_bool(boot_li.get_luminance() > boot_mid.get_luminance() and boot_mid.get_luminance() > boot_dk.get_luminance() and boot_dk.get_luminance() > boot_sole.get_luminance()).override_failure_message(
		"Boots ramp must keep Light > Mid > Dark > Sole").is_true()

	var eye_pupil: Color = player.GetVoxelMaterialColorForTest("Mat_EYE_PUPIL")
	var eye_white: Color = player.GetVoxelMaterialColorForTest("Mat_EYE_WHITE")
	var buckle: Color = player.GetVoxelMaterialColorForTest("Mat_BUCKLE_GOLD")
	assert_float(eye_pupil.b).is_greater(eye_pupil.r * 2.0)
	assert_bool(eye_white.is_equal_approx(Color("#ecece8"))).override_failure_message(
		"Mat_EYE_WHITE must remain un-dyed off-white").is_true()
	assert_bool(buckle.is_equal_approx(Color("#a87850"))).override_failure_message(
		"Mat_BUCKLE_GOLD must remain gold").is_true()

	# TeamHairDye overrides Hair_MID; HairDyeRemover restores Profile.HairColorHex.
	player.Team = 3
	player.ClearMainInventory()
	player.GiveItem("TeamHairDye", 1)
	assert_bool(player.SelectItemById("TeamHairDye")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var team_hair: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_float(team_hair.b).is_greater(team_hair.r * 1.5)
	player.ClearMainInventory()
	player.GiveItem("HairDyeRemover", 1)
	assert_bool(player.SelectItemById("HairDyeRemover")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var restored_hair: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_bool(restored_hair.is_equal_approx(hair_mid)).override_failure_message(
		"HairDyeRemover should restore profile hair color").is_true()

	# Equipment dyes (RedDye / HallowBossDye) tint clothing/boots but leave skin and eyes untouched.
	player.ClearMainInventory()
	player.GiveItem("RedDye", 1)
	assert_bool(player.SelectItemById("RedDye")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var red_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not red_shirt.is_equal_approx(shirt_mid)).is_true()
	assert_float(red_shirt.r).is_greater(red_shirt.b * 2.0)
	assert_bool(player.GetVoxelMaterialColorForTest("Mat_SKIN_BASE").is_equal_approx(skin_base)).is_true()
	assert_bool(player.GetVoxelMaterialColorForTest("Mat_EYE_PUPIL").is_equal_approx(eye_pupil)).is_true()

	player.ClearMainInventory()
	player.GiveItem("HallowBossDye", 1)
	assert_bool(player.SelectItemById("HallowBossDye")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var prismatic_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not prismatic_shirt.is_equal_approx(red_shirt)).is_true()

	player.ClearAppliedDye()
	await get_tree().process_frame
	assert_bool(player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID").is_equal_approx(shirt_mid)).override_failure_message(
		"ClearAppliedDye should restore exact undyed shirt color").is_true()

	await Helper.dispose_world(self, world)

func test_voxel_sitting_pose_and_walk_animation() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]
	var root := player.get_node("PlayerModel/Character_Root") as Node3D
	var leg_l := root.get_node("Leg_L") as Node3D
	var leg_r := root.get_node("Leg_R") as Node3D
	var arm_l := root.get_node("Arm_L") as Node3D
	var arm_r := root.get_node("Arm_R") as Node3D

	# Sitting bends both legs forward (~ -75 deg local X).
	player.ApplyVoxelPoseForTest(0.0, false, true)
	assert_bool(absf(leg_l.rotation_degrees.x) > 45.0).is_true()
	assert_bool(absf(leg_r.rotation_degrees.x) > 45.0).is_true()

	# Walking swings arms & legs symmetrically in opposition.
	player.ApplyVoxelPoseForTest(PI * 0.5, true, false)
	assert_bool(leg_l.rotation_degrees.x > 15.0).is_true()
	assert_bool(leg_r.rotation_degrees.x < -15.0).is_true()
	assert_bool(arm_l.rotation_degrees.x < -10.0).is_true()
	assert_bool(arm_r.rotation_degrees.x > 10.0).is_true()

	# Idle resets cleanly to rest angles.
	player.ApplyVoxelPoseForTest(0.0, false, false)
	assert_float(absf(leg_l.rotation_degrees.x)).is_less(1.0)
	assert_float(absf(leg_r.rotation_degrees.x)).is_less(1.0)
	assert_float(absf(arm_l.rotation_degrees.x)).is_less(1.0)
	assert_float(absf(arm_r.rotation_degrees.x)).is_less(1.0)

	await Helper.dispose_world(self, world)

func test_remote_avatar_and_creation_preview_material_isolation() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]

	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.name = "TestRemoteVoxelAvatar"
	avatar.PeerId = 88
	world.add_child(avatar)
	await get_tree().process_frame
	assert_bool(bool(avatar.UsesVoxelModel)).is_true()

	var payload_parts := [
		"", "", "",
		"", "", "",
		"1", "8f4d29", "2e5c9e", "fac79e", "3366dd", "806b57", "3d5ca3", "5c3824",
	]
	avatar.ApplyAppearancePayload("|".join(payload_parts))
	await get_tree().process_frame
	var remote_shirt_before: Color = avatar.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")

	# Changing local player shirt color must never mutate remote avatar's cloned materials.
	player.SetCharacterStyleColorsForTest(
		"8f4d29", "2e5c9e", "fac79e", "ee2222", "806b57", "3d5ca3", "5c3824")
	await get_tree().process_frame
	var local_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	var remote_shirt_after: Color = avatar.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not local_shirt.is_equal_approx(remote_shirt_after)).is_true()
	assert_bool(remote_shirt_after.is_equal_approx(remote_shirt_before)).is_true()

	avatar.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

	# Character creation live 3D SubViewport preview check.
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await get_tree().process_frame
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await get_tree().process_frame
	var choose = menu.get_node("PlayerChoose")
	var new_btn := choose.find_child("NewButton", true, false) as Button
	new_btn.emit_signal("pressed")
	await get_tree().process_frame
	var preview_rect := choose.find_child("StandingCharacterPreview", true, false) as TextureRect
	assert_object(preview_rect).is_not_null()
	assert_bool(preview_rect.texture is ViewportTexture).override_failure_message(
		"StandingCharacterPreview should bind the live 3D SubViewport texture").is_true()
	var preview_model: Node3D = choose.PreviewModelForTest
	assert_object(preview_model).is_not_null()
	assert_object(preview_model.get_node_or_null("Character_Root")).is_not_null()
	choose.SetPreviewColorsForTest(Color("22dd44"))
	await get_tree().process_frame
	var torso := preview_model.get_node("Character_Root/Torso_Shirt") as MeshInstance3D
	var found_green := false
	for i in range(torso.mesh.get_surface_count()):
		var mat := torso.get_surface_override_material(i) as StandardMaterial3D
		if mat != null and mat.resource_name.begins_with("Mat_SHIRT_MID"):
			found_green = mat.albedo_color.g > mat.albedo_color.r * 2.0
	assert_bool(found_green).override_failure_message(
		"Character creation 3D preview shirt material should update to custom green").is_true()
	menu.queue_free()
	await get_tree().process_frame
