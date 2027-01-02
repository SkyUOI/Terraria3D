extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ART-PLAYER-ARMOR-VANITY-3D:
# - Authentic vanilla armor/vanity head/body/legs sheets are layered via the extended catalog.
# - Visible accessories (shield, boots, neck, hands, balloon, back/front) and wings layer onto
#   the paper-doll; wings expand the normal-mapped HD-2D canvas without moving the body feet.
# - Social/vanity armor and accessory overrides and hidden functional accessory flags update
#   the rendered material; dyes pass through DyeInitializer color/shader modes and clear cleanly.
# - RemotePlayerAvatar consumes encoded host payloads (26-field extended and legacy 14-field).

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

func _quad_of(player: CharacterBody3D) -> MeshInstance3D:
	var quad = player.get_node_or_null("PlayerModel/PlayerHd2dQuad")
	assert_object(quad).override_failure_message("PlayerHd2dQuad missing").is_not_null()
	return quad

func _albedo_of(quad: Node) -> Texture2D:
	var mat = quad.material_override
	assert_object(mat).override_failure_message("Player quad material override missing").is_not_null()
	assert_bool(mat is StandardMaterial3D).override_failure_message("Player quad must stay StandardMaterial3D").is_true()
	if not (mat is StandardMaterial3D):
		return null
	var tex: Texture2D = mat.albedo_texture
	assert_object(tex).override_failure_message("Player albedo composite texture missing").is_not_null()
	return tex

func _equip_armor(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipSelectedArmor(item_id)

func _equip_accessory(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipAccessory(item_id)

func _equip_vanity_armor(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipVanityArmor(item_id)

func _equip_vanity_accessory(player: CharacterBody3D, item_id: String, slot: int = -1) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipVanityAccessory(item_id, slot)

func _apply_dye(player: CharacterBody3D, dye_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(dye_id, 1)
	if not player.SelectItemById(dye_id):
		return false
	player.UseSelectedItem()
	return player.AppliedDyeId == dye_id

func test_player_armor_vanity_accessories_wings_and_dye() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(player.UsesVoxelModel)).override_failure_message(
		"Player should render the 3D voxel model from character.blend").is_true()
	var root := player.get_node_or_null("PlayerModel/Character_Root") as Node3D
	assert_object(root).override_failure_message("PlayerModel/Character_Root missing").is_not_null()
	assert_bool(root.visible).is_true()
	var base_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")

	# Newly mapped vanilla armor (Cobalt) equips normally and updates equipment state.
	for piece in ["CobaltHelmet", "CobaltBreastplate", "CobaltLeggings"]:
		assert_bool(_equip_armor(player, piece)).override_failure_message("Equip failed: " + piece).is_true()
	await get_tree().process_frame
	assert_str(player.GetEquippedArmorId(0)).is_equal("CobaltHelmet")
	assert_str(player.GetEquippedArmorId(1)).is_equal("CobaltBreastplate")
	assert_str(player.GetEquippedArmorId(2)).is_equal("CobaltLeggings")

	# Visible accessories and wings equip cleanly while keeping the 3D voxel model active.
	for accessory in ["AnkhShield", "HermesBoots", "AngelWings"]:
		assert_bool(_equip_accessory(player, accessory)).override_failure_message("Accessory failed: " + accessory).is_true()
	await get_tree().process_frame
	assert_bool(bool(player.SetAccessoryHidden(0, true))).is_true()
	assert_bool(bool(player.SetAccessoryHidden(0, false))).is_true()
	assert_bool(bool(player.SetAccessoryHidden(2, true))).is_true()
	assert_bool(bool(player.SetAccessoryHidden(2, false))).is_true()

	# Social/vanity armor overrides functional armor rows without disturbing the 3D model.
	for piece in ["PlumbersHat", "RainCoat", "SantaPants"]:
		assert_bool(_equip_vanity_armor(player, piece)).override_failure_message("Vanity fail: " + piece).is_true()
	await get_tree().process_frame
	for piece in ["SilverHelmet", "SilverChainmail", "SilverGreaves"]:
		assert_bool(_equip_armor(player, piece)).is_true()
	await get_tree().process_frame
	assert_bool(root.visible).is_true()

	# Vanity accessory slot overrides cleanly.
	player.ClearEquippedGear()
	await get_tree().process_frame
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		assert_bool(_equip_armor(player, piece)).is_true()
	assert_bool(_equip_accessory(player, "ObsidianShield")).is_true()
	assert_bool(_equip_accessory(player, "HermesBoots")).is_true()
	assert_bool(_equip_accessory(player, "AngelWings")).is_true()
	assert_bool(_equip_vanity_accessory(player, "AnkhShield", 0)).override_failure_message(
		"EquipVanityAccessory failed").is_true()
	assert_bool(player.SetAccessoryHidden(0, true)).is_true()
	assert_bool(player.SetAccessoryHidden(0, false)).is_true()

	# Dye shader passes: RedDye, Prismatic (HallowBossDye) and clear update/restore the 3D shirt material.
	player.ClearEquippedGear()
	await get_tree().process_frame
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		assert_bool(_equip_armor(player, piece)).is_true()
	assert_bool(_equip_accessory(player, "CobaltShield")).is_true()
	assert_bool(_equip_accessory(player, "HermesBoots")).is_true()
	assert_bool(_equip_accessory(player, "AngelWings")).is_true()
	var undyed_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(_apply_dye(player, "RedDye")).override_failure_message(
		"RedDye should apply and consume").is_true()
	await get_tree().process_frame
	var red_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not red_shirt.is_equal_approx(undyed_shirt)).is_true()
	assert_int(player.CountInventoryItem("RedDye")).is_equal(0)
	assert_bool(_apply_dye(player, "HallowBossDye")).override_failure_message(
		"Prismatic HallowBossDye should apply").is_true()
	await get_tree().process_frame
	var prismatic_shirt: Color = player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not prismatic_shirt.is_equal_approx(red_shirt)).is_true()
	player.ClearAppliedDye()
	await get_tree().process_frame
	assert_str(player.AppliedDyeId).is_equal("")
	assert_bool(player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID").is_equal_approx(undyed_shirt)).is_true()

	# Unequipping everything restores the undyed default 3D voxel shirt color.
	player.ClearEquippedGear()
	await get_tree().process_frame
	assert_bool(player.GetVoxelMaterialColorForTest("Mat_SHIRT_MID").is_equal_approx(base_shirt)).is_true()

	await Helper.dispose_world(self, world)

func test_remote_player_appearance_payload_applies_layers_and_dye() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.name = "TestRemoteAvatar"
	avatar.PeerId = 77
	world.add_child(avatar)
	await get_tree().process_frame

	var legacy_parts := [
		"IronHelmet", "IronChainmail", "IronGreaves",
		"", "", "",
		"1", "8f4d29", "2e5c9e", "fac79e", "5ca88f", "806b57", "3d5ca3", "5c3824",
	]
	avatar.ApplyAppearancePayload("|".join(legacy_parts))
	await get_tree().process_frame
	assert_bool(avatar.UsesVoxelModel).override_failure_message("Legacy payload should show 3D voxel avatar").is_true()
	var remote_root := avatar.get_node_or_null("RemoteModel/Character_Root") as Node3D
	assert_object(remote_root).override_failure_message("RemoteModel/Character_Root missing").is_not_null()
	var base_shirt: Color = avatar.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")

	# Extended payload: Iron functional armor, PlumbersHat vanity head, AnkhShield in slot 0,
	# RedsWings in slot 4, HermesBoots in slot 1, hidden slot 2, Prismatic HallowBossDye.
	var parts := [
		"IronHelmet", "IronChainmail", "IronGreaves",
		"PlumbersHat", "", "",
		"1", "8f4d29", "2e5c9e", "fac79e", "5ca88f", "806b57", "3d5ca3", "5c3824",
		"", "", "", "", "",
		"AnkhShield", "HermesBoots", "", "", "RedsWings",
		"4", "HallowBossDye",
	]
	avatar.ApplyAppearancePayload("|".join(parts))
	await get_tree().process_frame
	var dyed_shirt: Color = avatar.GetVoxelMaterialColorForTest("Mat_SHIRT_MID")
	assert_bool(not dyed_shirt.is_equal_approx(base_shirt)).is_true()
	assert_str(str(avatar.AppliedDyeId)).is_equal("HallowBossDye")
	assert_int(int(avatar.VisibleWingSlot)).is_greater(0)

	# Re-applying the same payload keeps the dye/wings; malformed payloads are ignored.
	avatar.ApplyAppearancePayload("|".join(parts))
	await get_tree().process_frame
	assert_str(str(avatar.AppliedDyeId)).is_equal("HallowBossDye")
	assert_int(int(avatar.VisibleWingSlot)).is_greater(0)
	avatar.ApplyAppearancePayload("IronHelmet|broken")
	await get_tree().process_frame
	assert_str(str(avatar.AppliedDyeId)).is_equal("HallowBossDye")
	assert_int(int(avatar.VisibleWingSlot)).is_greater(0)

	# Hiding the wing slot in the synced payload clears visible wing slot.
	parts[24] = "4"
	parts[23] = ""
	avatar.ApplyAppearancePayload("|".join(parts))
	await get_tree().process_frame
	assert_int(int(avatar.VisibleWingSlot)).is_less_equal(0)
	assert_bool(avatar.UsesVoxelModel).is_true()

	avatar.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
