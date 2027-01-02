extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression suite for all 228 3D voxel hairstyles mounted on PlayerModel/Character_Root/HairMount:
# 1. All 228 GLB assets (hair_1.glb .. hair_228.glb) exist, load as PackedScene, instantiate as
#    valid Node3D with Mat_HAIR_* surface materials (for non-bald styles), and free cleanly.
# 2. Swapping across representative hairstyles from every archetype (including #1 default fast-path
#    and #16 bald fast-path, plus out-of-range clamping) updates HairMount and Head_Hair cleanly.
# 3. Custom 3D hairstyles keep 4-tone Mat_HAIR_* shading hierarchy, respond to TeamHairDye and
#    HairDyeRemover, receive Vortex stealth alpha/emission, and remain isolated across
#    RemotePlayerAvatar and Character Creation 3D preview.

const MIN_HAIR_ID := 1
const MAX_HAIR_ID := 228
const BALD_HAIR_ID := 16

const ARCHETYPE_HAIR_IDS := [1, 16, 97, 53, 190, 87, 49, 168, 24, 17, 178, 113, 209, 219, 228, 1]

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

func _collect_meshes(node: Node, out_meshes: Array[MeshInstance3D]) -> void:
	if node is MeshInstance3D:
		out_meshes.append(node)
	for child in node.get_children():
		_collect_meshes(child, out_meshes)

func _normalize_mat_name(raw: String) -> String:
	for base_name in ["Mat_HAIR_HIGHLIGHT", "Mat_HAIR_LIGHT", "Mat_HAIR_MID", "Mat_HAIR_DARK"]:
		if raw == base_name or raw.begins_with(base_name + ".") or raw.begins_with(base_name + "_"):
			return base_name
	return raw

func _collect_custom_hair_materials(custom_hair: Node3D) -> Dictionary:
	var result := {}
	var meshes: Array[MeshInstance3D] = []
	_collect_meshes(custom_hair, meshes)
	for mesh_inst in meshes:
		if mesh_inst.mesh == null:
			continue
		for surf_idx in range(mesh_inst.mesh.get_surface_count()):
			var mat := mesh_inst.get_surface_override_material(surf_idx) as StandardMaterial3D
			if mat == null:
				continue
			var raw_name := mat.resource_name
			if raw_name.is_empty() and mesh_inst.mesh is ArrayMesh:
				raw_name = (mesh_inst.mesh as ArrayMesh).surface_get_name(surf_idx)
			var base_name := _normalize_mat_name(raw_name)
			if not result.has(base_name):
				result[base_name] = mat
	return result

func _equip_armor(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipSelectedArmor(item_id)

func test_all_228_hair_glbs_load_with_valid_materials_and_zero_leaks() -> void:
	for hair_id in range(MIN_HAIR_ID, MAX_HAIR_ID + 1):
		var path := "res://resources/model/hair/hair_%d.glb" % hair_id
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing hairstyle GLB: " + path).is_true()
		if not ResourceLoader.exists(path):
			continue
		var packed := ResourceLoader.load(path) as PackedScene
		assert_object(packed).override_failure_message(
			"Failed to load PackedScene for " + path).is_not_null()
		if packed == null:
			continue
		var inst := packed.instantiate()
		assert_bool(inst is Node3D).override_failure_message(
			"Root of %s must be Node3D" % path).is_true()
		var meshes: Array[MeshInstance3D] = []
		_collect_meshes(inst, meshes)
		var surface_count := 0
		for mesh_inst in meshes:
			if mesh_inst.mesh == null:
				continue
			for surf_idx in range(mesh_inst.mesh.get_surface_count()):
				surface_count += 1
				var mat := mesh_inst.get_surface_override_material(surf_idx)
				if mat == null:
					mat = mesh_inst.mesh.surface_get_material(surf_idx)
				assert_object(mat).override_failure_message(
					"%s surface %d has null material" % [path, surf_idx]).is_not_null()
				if mat != null:
					var raw_name := mat.resource_name
					if raw_name.is_empty() and mesh_inst.mesh is ArrayMesh:
						raw_name = (mesh_inst.mesh as ArrayMesh).surface_get_name(surf_idx)
					assert_bool(raw_name.begins_with("Mat_HAIR_")).override_failure_message(
						"%s surface %d has invalid material name '%s' (expected Mat_HAIR_*)" % [path, surf_idx, raw_name]).is_true()
		if hair_id != BALD_HAIR_ID:
			assert_bool(meshes.size() >= 1 and surface_count >= 1).override_failure_message(
				"%s (non-bald) must contain at least 1 MeshInstance3D with >=1 surface" % path).is_true()
		inst.free()

func test_archetype_hairstyle_swapping_and_fast_paths() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_bool(bool(player.UsesVoxelModel)).is_true()
	var hair_mount := player.get_node_or_null("PlayerModel/Character_Root/HairMount") as Node3D
	var default_hair := player.get_node_or_null("PlayerModel/Character_Root/HairMount/Head_Hair") as Node3D
	assert_object(hair_mount).override_failure_message("Missing HairMount node").is_not_null()
	assert_object(default_hair).override_failure_message("Missing Head_Hair node").is_not_null()
	if hair_mount == null or default_hair == null:
		await Helper.dispose_world(self, world)
		return

	for hair_id in ARCHETYPE_HAIR_IDS:
		player.SetHairStyleForTest(hair_id)
		await get_tree().process_frame
		assert_int(int(player.LoadedHairStyleIdForTest)).override_failure_message(
			"LoadedHairStyleIdForTest mismatch for hair #%d" % hair_id).is_equal(hair_id)
		var custom_node := hair_mount.get_node_or_null("CustomHairMesh") as Node3D
		if hair_id == BALD_HAIR_ID:
			assert_bool(bool(player.IsDefaultHairVisibleForTest)).override_failure_message(
				"Bald #16 must hide Head_Hair").is_false()
			assert_bool(default_hair.visible).is_false()
			assert_bool(bool(player.HasCustomHairForTest)).override_failure_message(
				"Bald #16 must not mount CustomHairMesh").is_false()
			assert_object(custom_node).is_null()
		elif hair_id == MIN_HAIR_ID:
			assert_bool(bool(player.IsDefaultHairVisibleForTest)).override_failure_message(
				"Default #1 must show embedded Head_Hair").is_true()
			assert_bool(default_hair.visible).is_true()
			assert_bool(bool(player.HasCustomHairForTest)).override_failure_message(
				"Default #1 fast-path must not mount CustomHairMesh").is_false()
			assert_object(custom_node).is_null()
		else:
			assert_bool(bool(player.IsDefaultHairVisibleForTest)).override_failure_message(
				"Custom hair #%d must hide Head_Hair" % hair_id).is_false()
			assert_bool(default_hair.visible).is_false()
			assert_bool(bool(player.HasCustomHairForTest)).override_failure_message(
				"Custom hair #%d must mount CustomHairMesh" % hair_id).is_true()
			assert_object(custom_node).override_failure_message(
				"Missing HairMount/CustomHairMesh for hair #%d" % hair_id).is_not_null()

	# Out-of-range hairstyle IDs clamp cleanly to [1, 228].
	player.SetHairStyleForTest(0)
	await get_tree().process_frame
	assert_int(int(player.LoadedHairStyleIdForTest)).is_equal(MIN_HAIR_ID)
	assert_bool(bool(player.IsDefaultHairVisibleForTest)).is_true()

	player.SetHairStyleForTest(999)
	await get_tree().process_frame
	assert_int(int(player.LoadedHairStyleIdForTest)).is_equal(MAX_HAIR_ID)
	assert_bool(bool(player.HasCustomHairForTest)).is_true()

	player.SetHairStyleForTest(MIN_HAIR_ID)
	await get_tree().process_frame
	assert_int(int(player.LoadedHairStyleIdForTest)).is_equal(MIN_HAIR_ID)
	assert_bool(bool(player.IsDefaultHairVisibleForTest)).is_true()
	assert_bool(bool(player.HasCustomHairForTest)).is_false()

	await Helper.dispose_world(self, world)

func test_custom_hair_shading_dyes_stealth_and_isolation() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]
	var hair_mount := player.get_node("PlayerModel/Character_Root/HairMount") as Node3D

	# 1. Verify 4-tone luminance order on custom hairstyles (#87, #168, #209) immediately upon swap.
	player.SetCharacterStyleColorsForTest(
		"d93838", "22aaee", "c88a64", "e0b830", "405070", "6e36a8", "2d9c5a")
	for style_id in [87, 168, 209]:
		player.SetHairStyleForTest(style_id)
		await get_tree().process_frame
		assert_bool(bool(player.HasCustomHairForTest)).override_failure_message(
			"Expected CustomHairMesh mounted for style #%d" % style_id).is_true()
		var custom_node := hair_mount.get_node_or_null("CustomHairMesh") as Node3D
		assert_object(custom_node).is_not_null()
		if custom_node == null:
			continue
		var mats := _collect_custom_hair_materials(custom_node)
		assert_bool(mats.size() >= 1).override_failure_message(
			"Custom hair #%d should have cloned StandardMaterial3D overrides" % style_id).is_true()

		var tone_order := ["Mat_HAIR_HIGHLIGHT", "Mat_HAIR_LIGHT", "Mat_HAIR_MID", "Mat_HAIR_DARK"]
		var prev_lum := 999.0
		var prev_name := ""
		for tone_name in tone_order:
			var col: Color = player.GetVoxelMaterialColorForTest(tone_name)
			if mats.has(tone_name):
				var direct_col: Color = (mats[tone_name] as StandardMaterial3D).albedo_color
				assert_bool(direct_col.is_equal_approx(col)).override_failure_message(
					"Custom hair #%d %s override (%s) must match rig color (%s)" % [style_id, tone_name, direct_col, col]).is_true()
			var lum := col.get_luminance()
			if not prev_name.is_empty():
				assert_bool(prev_lum > lum).override_failure_message(
					"Hair #%d ramp must keep %s (%.4f) > %s (%.4f)" % [style_id, prev_name, prev_lum, tone_name, lum]).is_true()
			prev_lum = lum
			prev_name = tone_name
		var mid_col: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
		assert_float(mid_col.r).override_failure_message(
			"Hair #%d Mat_HAIR_MID should be dyed vivid red immediately" % style_id).is_greater(mid_col.g * 2.0)

	# 2. TeamHairDye overrides custom hair color and HairDyeRemover restores it.
	player.SetHairStyleForTest(87)
	await get_tree().process_frame
	var red_mid_before: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	player.Team = 3
	player.ClearMainInventory()
	player.GiveItem("TeamHairDye", 1)
	assert_bool(player.SelectItemById("TeamHairDye")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var team_mid: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_float(team_mid.b).override_failure_message(
		"TeamHairDye (Blue team) should turn custom hair #87 blue").is_greater(team_mid.r * 1.5)
	var custom_87 := hair_mount.get_node("CustomHairMesh") as Node3D
	var mats_87 := _collect_custom_hair_materials(custom_87)
	if mats_87.has("Mat_HAIR_MID"):
		var direct_team: Color = (mats_87["Mat_HAIR_MID"] as StandardMaterial3D).albedo_color
		assert_float(direct_team.b).is_greater(direct_team.r * 1.5)

	player.ClearMainInventory()
	player.GiveItem("HairDyeRemover", 1)
	assert_bool(player.SelectItemById("HairDyeRemover")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var restored_mid: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_bool(restored_mid.is_equal_approx(red_mid_before)).override_failure_message(
		"HairDyeRemover should restore exact profile hair color on custom hair #87").is_true()

	# 3. Vortex stealth applies alpha transparency & cyan emission to custom hair (and across swaps).
	player.SetHairStyleForTest(168)
	for piece in ["VortexHelmet", "VortexBreastplate", "VortexLeggings"]:
		assert_bool(_equip_armor(player, piece)).override_failure_message("Failed to equip " + piece).is_true()
	player.ToggleVortexStealth()
	assert_bool(bool(player.VortexStealthActive)).is_true()
	player.SetStealthForTest(0.2)
	player.RefreshAppearance()
	await get_tree().process_frame

	for stealth_style in [168, 209]:
		player.SetHairStyleForTest(stealth_style)
		await get_tree().process_frame
		var stealth_hair := hair_mount.get_node_or_null("CustomHairMesh") as Node3D
		assert_object(stealth_hair).is_not_null()
		var stealth_mats := _collect_custom_hair_materials(stealth_hair)
		assert_bool(stealth_mats.size() >= 1).is_true()
		for mat_name in stealth_mats.keys():
			var mat := stealth_mats[mat_name] as StandardMaterial3D
			assert_int(mat.transparency).override_failure_message(
				"Vortex stealth must set Alpha transparency on custom hair #%d %s" % [stealth_style, mat_name]).is_equal(BaseMaterial3D.TRANSPARENCY_ALPHA)
			assert_float(mat.albedo_color.a).override_failure_message(
				"Vortex stealth must lower alpha on custom hair #%d %s" % [stealth_style, mat_name]).is_less(0.8)
			assert_bool(mat.emission_enabled).override_failure_message(
				"Vortex stealth must enable emission on custom hair #%d %s" % [stealth_style, mat_name]).is_true()
			assert_float(mat.emission_energy_multiplier).is_greater(0.1)

	# Clear stealth and verify custom hair returns to opaque without emission.
	player.ToggleVortexStealth()
	player.SetStealthForTest(1.0)
	player.ClearEquippedGear()
	player.RefreshAppearance()
	await get_tree().process_frame
	var unstealthed_mats := _collect_custom_hair_materials(hair_mount.get_node("CustomHairMesh") as Node3D)
	for mat_name in unstealthed_mats.keys():
		var mat := unstealthed_mats[mat_name] as StandardMaterial3D
		assert_int(mat.transparency).is_equal(BaseMaterial3D.TRANSPARENCY_DISABLED)
		assert_bool(mat.emission_enabled).is_false()

	# 4. RemotePlayerAvatar isolation across custom hairstyles & colors.
	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.name = "TestRemoteHairAvatar"
	avatar.PeerId = 99
	world.add_child(avatar)
	await get_tree().process_frame
	assert_bool(bool(avatar.UsesVoxelModel)).is_true()

	var payload_parts := [
		"", "", "",
		"", "", "",
		"87", "2266ee", "2e5c9e", "fac79e", "3366dd", "806b57", "3d5ca3", "5c3824",
	]
	avatar.ApplyAppearancePayload("|".join(payload_parts))
	await get_tree().process_frame
	var remote_custom := avatar.get_node_or_null("RemoteModel/Character_Root/HairMount/CustomHairMesh") as Node3D
	assert_object(remote_custom).override_failure_message(
		"RemotePlayerAvatar should mount CustomHairMesh for hair #87").is_not_null()
	var remote_hair_before: Color = avatar.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_float(remote_hair_before.b).is_greater(remote_hair_before.r * 2.0)

	# Mutating local player hairstyle and color must never mutate RemotePlayerAvatar.
	player.SetHairStyleForTest(209)
	player.SetCharacterStyleColorsForTest(
		"22dd44", "2e5c9e", "fac79e", "ee2222", "806b57", "3d5ca3", "5c3824")
	await get_tree().process_frame
	var local_hair_after: Color = player.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	var remote_hair_after: Color = avatar.GetVoxelMaterialColorForTest("Mat_HAIR_MID")
	assert_float(local_hair_after.g).is_greater(local_hair_after.b * 2.0)
	assert_bool(remote_hair_after.is_equal_approx(remote_hair_before)).override_failure_message(
		"Changing local player hair must not mutate RemotePlayerAvatar hair color").is_true()
	assert_object(avatar.get_node_or_null("RemoteModel/Character_Root/HairMount/CustomHairMesh")).is_not_null()

	avatar.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

	# 5. Character Creation PlayerChoose 3D SubViewport preview mounts/swaps hairstyles in isolation.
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
	var hair_tab := choose.find_child("CharTab_2", true, false) as Button
	assert_object(hair_tab).is_not_null()
	hair_tab.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame

	var preview_model: Node3D = choose.PreviewModelForTest
	assert_object(preview_model).is_not_null()
	var preview_mount := preview_model.get_node_or_null("Character_Root/HairMount") as Node3D
	var preview_default := preview_model.get_node_or_null("Character_Root/HairMount/Head_Hair") as Node3D
	assert_object(preview_mount).is_not_null()
	assert_object(preview_default).is_not_null()

	# Select #168 -> mounts CustomHairMesh and hides Head_Hair.
	var btn_168 := choose.find_child("Hair_168", true, false) as Button
	assert_object(btn_168).is_not_null()
	btn_168.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(168)
	assert_object(preview_mount.get_node_or_null("CustomHairMesh")).override_failure_message(
		"Character creation preview should mount CustomHairMesh for #168").is_not_null()
	assert_bool(preview_default.visible).is_false()

	# Select #16 (bald) -> removes CustomHairMesh and keeps Head_Hair hidden.
	var btn_16 := choose.find_child("Hair_16", true, false) as Button
	assert_object(btn_16).is_not_null()
	btn_16.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(16)
	assert_object(preview_mount.get_node_or_null("CustomHairMesh")).is_null()
	assert_bool(preview_default.visible).is_false()

	# Select #87 -> mounts CustomHairMesh again.
	var btn_87 := choose.find_child("Hair_87", true, false) as Button
	assert_object(btn_87).is_not_null()
	btn_87.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(87)
	assert_object(preview_mount.get_node_or_null("CustomHairMesh")).is_not_null()
	assert_bool(preview_default.visible).is_false()

	# Select #1 -> returns to embedded Head_Hair fast path.
	var btn_1 := choose.find_child("Hair_1", true, false) as Button
	assert_object(btn_1).is_not_null()
	btn_1.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(1)
	assert_object(preview_mount.get_node_or_null("CustomHairMesh")).is_null()
	assert_bool(preview_default.visible).is_true()

	menu.queue_free()
	await get_tree().process_frame
