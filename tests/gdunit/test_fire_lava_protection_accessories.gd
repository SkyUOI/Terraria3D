extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 fire/lava protection accessories:
# - fireWalk: Obsidian Skull 193, Obsidian Shield 397, Ankh Shield 1613, Molten Charm 4038,
#   Magma Skull 3999, Obsidian Skull Rose 4004, Molten Skull Rose 4003, Lava Waders 908,
#   Terraspark Boots 5000, Obsidian Water Walking Boots 907, Obsidian Horseshoe 396,
#   Silver Shield 6183, Obsidian Skin buff.
# - TouchDamageHot tiles 37/58/76/684/230 refresh Burning buff 67 (20 ticks, 30 HP/s, -50% speed).
# - Lava Charm 906 / Lava Waders 908 / Terraspark Boots 5000 / Lava Skull 3999 /
#   Molten Skull Rose 4003 / Molten Charm 4038: lavaMax += 420 each; lavaTime fills out of lava
#   and drains in lava; 40-tick Lava immunity cooldown after damage.
# - Obsidian Rose 1323 / Obsidian Skull Rose 4004 / Molten Skull Rose 4003 / Lava Waders 908 /
#   Terraspark Boots 5000: lavaRose -> damage 80->35, OnFire 420->210 ticks.
# - WaterWalkingBoots 863 / ObsidianWaterWalkingBoots 907: waterWalk2 (no lava);
#   LavaWaders / TerrasparkBoots: waterWalk (all liquids); Terraspark moveSpeed +0.08.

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
	player.HealthMax = 1000000
	player.Health = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetDamageInvincibilityForTest()
	player.ResetLavaProtectionForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("MainGameUI"), world.FluidSystem]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"Failed to equip " + str(item_id)).is_true()
	player.ResetDamageInvincibilityForTest()

func _close(actual: float, expected: float, context: String, eps: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f, got %.4f" % [context, expected, actual]).is_true()

func test_fire_walk_hot_blocks_burning_buff_and_hud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.HealthMax = 100000
	player.Health = 100000
	var tool = world.Terrain.get_voxel_tool()
	var local: Vector3 = world.Terrain.to_local(player.global_position)
	var cell := Vector3i(floori(local.x), floori(local.y), floori(local.z))
	tool.set_voxel(cell, world.GetBlockModel("HellstoneOre"))

	# No fireWalk: touching Hellstone refreshes Burning (20 ticks, 30 HP/s).
	_equip_list(player, [])
	player.AdvanceHotTileContactForTest(20)
	assert_int(int(player.HotBlockBurnRefreshCount)).override_failure_message(
		"Touching Hellstone without fireWalk should refresh Burning each tick").is_equal(20)
	assert_bool(player.HasBuff("Burning")).is_true()
	assert_int(int(player.Health)).override_failure_message(
		"Burning 30 HP/s for 20 ticks should deal 10 direct damage").is_equal(100000 - 10)
	assert_bool(player.HasBuff("Burning")).is_true()
	assert_bool(absf(float(player.StrongestMoveSpeedDebuff) - 0.5) < 0.001).override_failure_message(
		"Vanilla Burning sets strongestMoveSpeedDebuff to 0.5").is_true()

	# HUD Buff_67 icon + vanilla localization.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon0).is_not_null()
	if icon0 != null:
		var tex := icon0.find_child("Icon", true, false) as TextureRect
		assert_object(tex).is_not_null()
		if tex != null and tex.texture != null:
			assert_str(str(tex.texture.resource_path)).ends_with("Buff_67.png")
	for key in ["Game.BuffName.Burning", "Game.BuffDescription.Burning"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing translation for " + key).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Buff_67.png")).is_true()

	# Every vanilla fireWalk source suppresses hot-block Burning.
	var fire_walk_sources := ["ObsidianSkull", "ObsidianShield", "AnkhShield", "MoltenCharm",
		"LavaSkull", "ObsidianSkullRose", "MoltenSkullRose", "LavaWaders",
		"TerrasparkBoots", "ObsidianWaterWalkingBoots", "ObsidianHorseshoe", "SilverShield"]
	for item_id in fire_walk_sources:
		_equip_list(player, [item_id])
		player.Health = 100000
		var refreshes_before := int(player.HotBlockBurnRefreshCount)
		player.AdvanceHotTileContactForTest(3)
		assert_bool(player.FireWalkActive).override_failure_message(
			item_id + " must grant fireWalk").is_true()
		assert_bool(player.HasBuff("Burning")).override_failure_message(
			item_id + " fireWalk must prevent hot-tile Burning").is_false()
		assert_int(int(player.HotBlockBurnRefreshCount)).is_equal(refreshes_before)
		assert_int(int(player.Health)).is_equal(100000)
	_equip_list(player, [])
	player.ApplyBuff("ObsidianSkin", 60.0)
	assert_bool(player.FireWalkActive).is_true()
	player.AdvanceHotTileContactForTest(3)
	assert_bool(player.HasBuff("Burning")).is_false()
	player.RemoveBuff("ObsidianSkin")

	# Non-fireWalk accessory (Lava Charm) does not stop hot-block Burning.
	_equip_list(player, ["LavaCharm"])
	assert_bool(player.FireWalkActive).is_false()
	player.AdvanceHotTileContactForTest(2)
	assert_bool(player.HasBuff("Burning")).is_true()

	# Leaving hot tile lets Burning expire naturally after 20 ticks and stop damage.
	_equip_list(player, [])
	player.AdvanceHotTileContactForTest(5)
	assert_bool(player.HasBuff("Burning")).is_true()
	tool.set_voxel(cell, 0)
	player.Health = 100000
	player.AdvanceHotTileContactForTest(30)
	assert_bool(player.HasBuff("Burning")).override_failure_message(
		"Burning should expire 20 ticks after leaving hot block").is_false()
	assert_int(int(player.Health)).override_failure_message(
		"Burning keeps damaging for its remaining ~20 ticks after leaving hot block").is_equal(100000 - 10)
	var hp_after_expiry := int(player.Health)
	player.AdvanceHotTileContactForTest(30)
	assert_int(int(player.Health)).override_failure_message(
		"Expired Burning must stop damaging").is_equal(hp_after_expiry)
	await Helper.dispose_world(self, world)

func test_lava_time_protection_rose_damage_and_stacking() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[3]
	var lava_center := Vector3(240.0, 100.0, 200.0)
	fluids.AddFluidBox("FireLavaTest", 2, lava_center, Vector3(4.0, 4.0, 4.0))
	player.global_position = lava_center

	# No charm: lavaMax 0; 80 damage, OnFire 7s, 40-tick Lava cooldown.
	_equip_list(player, [])
	player.ResetLavaProtectionForTest()
	player.Health = 1000000
	assert_int(int(player.LavaMaxTicks)).is_equal(0)
	var events: int = int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))
	assert_int(events).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 80)
	assert_float(float(player.GetBuffRemainingTime("OnFire"))).is_between(6.9, 7.0)
	assert_int(int(player.AdvanceLavaContactForTest(true, 0.5))).override_failure_message(
		"Lava must not damage during 40-tick Lava immunity cooldown").is_equal(0)
	assert_int(int(player.AdvanceLavaContactForTest(true, 0.2))).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 160)

	# FluidSystem integration uses Player.ProcessLavaContact.
	_equip_list(player, [])
	player.ResetLavaProtectionForTest()
	player.Health = 1000000
	var fluid_events_before := int(fluids.LavaDamageEvents)
	fluids.ProcessPlayerFluid(player, 0.1)
	assert_int(int(fluids.LavaDamageEvents)).is_equal(fluid_events_before + 1)
	assert_int(int(player.Health)).is_equal(1000000 - 80)

	# Lava Charm: lavaMax 420; full charge absorbs exactly 7s, then damage resumes.
	_equip_list(player, ["LavaCharm"])
	assert_int(int(player.LavaMaxTicks)).is_equal(420)
	player.ResetLavaProtectionForTest()
	assert_int(int(player.LavaTimeTicks)).is_equal(420)
	player.Health = 1000000
	player.RemoveBuff("OnFire")
	assert_int(int(player.AdvanceLavaContactForTest(true, 7.0))).override_failure_message(
		"Lava Charm should absorb 420 ticks in lava").is_equal(0)
	assert_int(int(player.LavaTimeTicks)).is_equal(0)
	assert_int(int(player.Health)).is_equal(1000000)
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 80)
	assert_float(float(player.GetBuffRemainingTime("OnFire"))).is_between(6.9, 7.0)
	# Leave lava: charge fills 1 tick/tick up to lavaMax.
	assert_int(int(player.AdvanceLavaContactForTest(false, 3.0))).is_equal(0)
	assert_int(int(player.LavaTimeTicks)).is_equal(180)
	assert_int(int(player.AdvanceLavaContactForTest(false, 5.0))).is_equal(0)
	assert_int(int(player.LavaTimeTicks)).is_equal(420)

	# Obsidian Rose: lavaMax 0, damage 35, OnFire 210 ticks (3.5s).
	_equip_list(player, ["ObsidianRose"])
	assert_int(int(player.LavaMaxTicks)).is_equal(0)
	assert_bool(player.LavaRoseActive).is_true()
	player.ResetLavaProtectionForTest()
	player.Health = 1000000
	player.RemoveBuff("OnFire")
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 35)
	assert_float(float(player.GetBuffRemainingTime("OnFire"))).is_between(3.4, 3.5)

	# Lava Waders: lavaMax 420 + lavaRose + fireWalk + all-liquid water walking.
	_equip_list(player, ["LavaWaders"])
	assert_bool(player.LavaRoseActive).is_true()
	assert_bool(player.FireWalkActive).is_true()
	assert_bool(player.SupportsLavaWalkingSurface).is_true()
	player.ResetLavaProtectionForTest()
	player.Health = 1000000
	player.RemoveBuff("OnFire")
	assert_int(int(player.AdvanceLavaContactForTest(true, 7.0))).is_equal(0)
	assert_int(int(player.Health)).is_equal(1000000)
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 35)
	assert_float(float(player.GetBuffRemainingTime("OnFire"))).is_between(3.4, 3.5)

	# Molten Charm: Lava Charm + Obsidian Skull (420 charge + fireWalk, no lavaRose).
	_equip_list(player, ["MoltenCharm"])
	assert_int(int(player.LavaMaxTicks)).is_equal(420)
	assert_bool(player.FireWalkActive).is_true()
	assert_bool(player.LavaRoseActive).is_false()
	player.ResetLavaProtectionForTest()
	player.Health = 1000000
	player.RemoveBuff("OnFire")
	player.AdvanceLavaContactForTest(true, 7.0)
	assert_int(int(player.Health)).is_equal(1000000)
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	assert_int(int(player.Health)).is_equal(1000000 - 80)

	# Magma Skull 3999: 420 charge + fireWalk.
	_equip_list(player, ["LavaSkull"])
	assert_int(int(player.LavaMaxTicks)).is_equal(420)
	assert_bool(player.FireWalkActive).is_true()
	assert_bool(player.LavaRoseActive).is_false()

	# Molten Skull Rose / Obsidian Skull Rose: fireWalk + lavaRose (+420 for Molten).
	_equip_list(player, ["ObsidianSkullRose"])
	assert_bool(player.FireWalkActive).is_true()
	assert_bool(player.LavaRoseActive).is_true()
	assert_int(int(player.LavaMaxTicks)).is_equal(0)
	_equip_list(player, ["MoltenSkullRose"])
	assert_bool(player.FireWalkActive).is_true()
	assert_bool(player.LavaRoseActive).is_true()
	assert_int(int(player.LavaMaxTicks)).is_equal(420)

	# Multiple lavaMax sources stack additively like Player.UpdateEquips.
	_equip_list(player, ["LavaCharm", "LavaWaders"])
	assert_int(int(player.LavaMaxTicks)).is_equal(840)

	await Helper.dispose_world(self, world)

func test_water_walking_boots_lava_vs_water_and_terraspark_speed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[3]
	var lava_center := Vector3(240.0, 100.0, 200.0)
	var water_center := Vector3(200.0, 100.0, 200.0)
	fluids.AddFluidBox("BootTestLava", 2, lava_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("BootTestWater", 1, water_center, Vector3(4.0, 4.0, 4.0))

	# No accessories: no surface support.
	_equip_list(player, [])
	assert_bool(player.WaterWalkingActive).is_false()
	assert_bool(player.SupportsLavaWalkingSurface).is_false()

	# Water Walking Boots / Obsidian Water Walking Boots: water/honey only (vanilla waterWalk2,
	# lavaWalk=false), but Obsidian variant has fireWalk.
	for entry in [["WaterWalkingBoots", false], ["ObsidianWaterWalkingBoots", true]]:
		var item_id := str(entry[0])
		_equip_list(player, [item_id])
		assert_bool(player.WaterWalkingActive).override_failure_message(
			item_id + " should enable water walking").is_true()
		assert_bool(player.SupportsWaterWalkingSurface).is_true()
		assert_bool(player.SupportsLavaWalkingSurface).override_failure_message(
			item_id + " must not allow walking on lava").is_false()
		assert_bool(player.FireWalkActive).is_equal(bool(entry[1]))
		var water_top := water_center.y + 2.0
		var water_type := int(fluids.WaterWalkingSurfaceTypeForTest(
			water_center, water_top + 0.02, water_top - 0.02, 0.4, false))
		assert_int(water_type).is_equal(1)
		var lava_top := lava_center.y + 2.0
		var lava_type := int(fluids.WaterWalkingSurfaceTypeForTest(
			lava_center, lava_top + 0.02, lava_top - 0.02, 0.4, false))
		assert_int(lava_type).override_failure_message(
			item_id + " water walking boots must ignore lava when allowLava=false").is_equal(0)

	# Lava Waders / Terraspark Boots: waterWalk all liquids + lavaMax + lavaRose + fireWalk.
	for item_id in ["LavaWaders", "TerrasparkBoots"]:
		_equip_list(player, [item_id])
		assert_bool(player.SupportsLavaWalkingSurface).override_failure_message(
			item_id + " should support lava walking surface").is_true()
		assert_bool(player.WaterWalkingActive).is_true()
		assert_bool(player.FireWalkActive).is_true()
		assert_int(int(player.LavaMaxTicks)).is_equal(420)
		assert_bool(player.LavaRoseActive).is_true()
		var lava_top := lava_center.y + 2.0
		var lava_type := int(fluids.WaterWalkingSurfaceTypeForTest(
			lava_center, lava_top + 0.02, lava_top - 0.02, 0.4, true))
		assert_int(lava_type).override_failure_message(
			item_id + " should snap to lava surface").is_equal(2)

	# Terraspark Boots also grants vanilla moveSpeed +0.08.
	_equip_list(player, [])
	var base_speed := float(player.EffectiveSpeed)
	_equip_list(player, ["TerrasparkBoots"])
	_close(float(player.EffectiveSpeed) / base_speed, 1.08, "Terraspark Boots speed bonus")

	# Water Walking Potion buff (buff 15 waterWalk=true) supports lava surface too.
	_equip_list(player, [])
	player.ApplyBuff("WaterWalking", 60.0)
	assert_bool(player.SupportsLavaWalkingSurface).is_true()
	assert_bool(player.WaterWalkingActive).is_true()

	await Helper.dispose_world(self, world)
