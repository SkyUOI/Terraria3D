extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(4, 26):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0:
			return cell
	return base + offset + Vector3i(0, 12, 0)


func test_meteor_gear_armor_tool_brick_recipes_and_icons() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla localization keys and imported icons for all new gear/brick items.
	for key in ["MeteorHelmet", "MeteorSuit", "MeteorLeggings", "MeteorHamaxe", "MeteoriteBrick"]:
		assert_str(str(TranslationServer.translate("Items.ItemName." + key))).override_failure_message(
			"Missing item name key " + key).is_not_equal("Items.ItemName." + key)
	assert_str(str(TranslationServer.translate("Items.ItemTooltip.MeteorSuit"))).override_failure_message(
		"MeteorSuit magic damage tooltip should resolve from vanilla locales").is_not_equal(
		"Items.ItemTooltip.MeteorSuit")
	for asset in ["Item_123", "Item_124", "Item_125", "Item_204", "Item_3100", "Tiles_370"]:
		assert_bool(ResourceLoader.exists("res://resources/images/" + asset + ".png")).override_failure_message(
			"Missing imported asset " + asset).is_true()

	# Vanilla recipes: armor/hamaxe at Iron Anvil, Meteorite Brick 5x at Furnace.
	for pair in [["MeteorHelmet", 10], ["MeteorSuit", 20], ["MeteorLeggings", 15], ["MeteorHamaxe", 20]]:
		var item_id := str(pair[0])
		var cost := int(pair[1])
		player.ClearMainInventory()
		player.GiveItem("MeteoriteBar", cost - 1)
		assert_bool(player.CraftItem(item_id)).override_failure_message(
			item_id + " must require " + str(cost) + " Meteorite Bar").is_false()
		player.GiveItem("MeteoriteBar", 1)
		assert_bool(player.CraftItem(item_id)).override_failure_message(
			item_id + " recipe should craft").is_true()
		assert_int(player.CountInventoryItem(item_id)).is_equal(1)
		assert_int(player.CountInventoryItem("MeteoriteBar")).is_equal(0)

	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 5)
	player.GiveItem("Meteorite", 1)
	assert_bool(player.CraftItem("MeteoriteBrick")).override_failure_message(
		"5 StoneBlock + 1 Meteorite should craft 5 Meteorite Brick").is_true()
	assert_int(player.CountInventoryItem("MeteoriteBrick")).is_equal(5)
	assert_int(player.CountInventoryItem("StoneBlock")).is_equal(0)
	assert_int(player.CountInventoryItem("Meteorite")).is_equal(0)

	# Meteor armor: Helmet 5 / Suit 6 / Leggings 5 defense and +9% magic damage each.
	var base_defense := int(player.EffectiveDefense)
	var base_magic := float(player.MagicDamageMultiplier)
	player.ClearMainInventory()
	var expected_defense := base_defense
	var expected_magic := base_magic
	for piece in [["MeteorHelmet", 5], ["MeteorSuit", 6], ["MeteorLeggings", 5]]:
		var armor_id := str(piece[0])
		player.GiveItem(armor_id, 1)
		assert_bool(player.EquipSelectedArmor(armor_id)).override_failure_message(
			"Equip failed for " + armor_id).is_true()
		expected_defense += int(piece[1])
		expected_magic += 0.09
		assert_int(int(player.EffectiveDefense)).override_failure_message(
			"Defense mismatch after " + armor_id).is_equal(expected_defense)
		assert_bool(absf(float(player.MagicDamageMultiplier) - expected_magic) < 0.001).override_failure_message(
			"Magic damage bonus mismatch after " + armor_id).is_true()

	# Meteor Hamaxe hammer mode (60) and axe mode (20) behavior.
	var tool = world.Terrain.get_voxel_tool()
	var platform_cell := _air_cell(world, player, Vector3i(4, 0, -4))
	tool.set_voxel(platform_cell, int(world.GetBlockModel("WoodPlatform")))
	player.ClearMainInventory()
	player.GiveItem("MeteorHamaxe", 1)
	assert_bool(player.SelectItemById("MeteorHamaxe")).is_true()
	assert_bool(player.HammerVoxelAt(platform_cell)).override_failure_message(
		"Meteor Hamaxe hammer power 60 should slope the platform").is_true()
	assert_int(int(world.GetVoxelShape(platform_cell))).is_not_equal(0)

	# Left click with MeteorHamaxe is treated as axe (id contains Axe): chop a placed trunk.
	var cam := player.get_node("FollowPlayer") as Camera3D
	var cam_local: Vector3 = world.Terrain.to_local(cam.global_position)
	var cam_fwd: Vector3 = (-cam.global_basis.z).normalized()
	var trunk_cell := Vector3i((cam_local + cam_fwd * 4.5).floor())
	tool.set_voxel(trunk_cell, int(world.GetBlockModel("Trunk")))
	player.ClearMainInventory()
	player.GiveItem("MeteorHamaxe", 1)
	assert_bool(player.SelectItemById("MeteorHamaxe")).is_true()
	var trunk_world: Vector3 = world.Terrain.to_global(Vector3(trunk_cell.x + 0.5, trunk_cell.y + 0.5, trunk_cell.z + 0.5))
	cam.look_at(trunk_world, Vector3.UP)
	await get_tree().physics_frame
	await get_tree().physics_frame
	# Meteor Hamaxe axe 20 deals int(20 * 1.2) = 24 per hit, so 5 hits chop the trunk.
	var trunk_broke := false
	for _i in range(5):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		await get_tree().process_frame
		if int(world.GetVoxelModel(trunk_cell)) == 0:
			trunk_broke = true
			break
	assert_bool(trunk_broke).override_failure_message(
		"MeteorHamaxe axe mode (24/hit) should chop the trunk in 5 hits").is_true()
	player.CollectAllWorldDropsForTest()
	assert_bool(int(player.CountInventoryItem("Wood")) > 0).is_true()

	# Meteorite Brick block metadata, placement, mining and drop.
	assert_int(world.GetBlockModel("MeteoriteBrick")).override_failure_message(
		"Meteorite Brick block model missing").is_greater(0)
	assert_str(str(world.GetBlockDropItemId("MeteoriteBrick"))).is_equal("MeteoriteBrick")
	var brick_cell := _air_cell(world, player, Vector3i(-4, 0, -4))
	player.ClearMainInventory()
	player.GiveItem("MeteoriteBrick", 1)
	assert_bool(player.SelectItemById("MeteoriteBrick")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(brick_cell)).override_failure_message(
		"Could not place MeteoriteBrick").is_true()
	assert_str(str(world.GetVoxelBlockId(brick_cell))).is_equal("MeteoriteBrick")
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(brick_cell, "GoldPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(brick_cell, "GoldPickaxe")).override_failure_message(
		"Second Gold Pickaxe hit should break Meteorite Brick (70 HP)").is_true()
	assert_int(world.GetVoxelModel(brick_cell)).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("MeteoriteBrick")).is_equal(1)

	await Helper.dispose_world(self, world)
