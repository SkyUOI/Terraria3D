class_name TestLightPetDivingRainbow
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 parity batch:
# - Diving Helmet (268) is head armor (defense 2), grants accDivingHelm (breathCDMax 7*6=42
#   ticks) together with Diving Gear (394), Jellyfish Diving Gear (1860), Arctic Diving Gear (1861).
# - Suspicious Looking Tentacle (3577) Projectile 650 (AI_124): 4-frame Projectile_650
#   sheet, follows player + (30px, -20px), light color (0.5,0.9,1)*2, useTime 20 ticks.
# - Rainbow Cursor (5075): visible functional/vanity accessory sets hasRainbowCursor; cursor
#   fill = HSL(GlobalTimeWrappedHourly * 0.25 % 1, 1, 0.5).


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	ui.set_process(false)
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
	return [world, player, ui, world.FluidSystem]


func _close(actual: float, expected: float, message: String, eps: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.5f got %.5f" % [message, expected, actual]).is_true()


func _color_close(actual: Color, expected: Color, message: String, eps: float = 0.002) -> void:
	_close(actual.r, expected.r, message + " R", eps)
	_close(actual.g, expected.g, message + " G", eps)
	_close(actual.b, expected.b, message + " B", eps)
	_close(actual.a, expected.a, message + " A", eps)


func _equip_armor(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipSelectedArmor(item_id)).override_failure_message(
		"Cannot equip armor " + item_id).is_true()


func _equip_accessory(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Cannot equip accessory " + item_id).is_true()


func test_diving_helmet_armor_and_breath_intervals() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[3]
	var base_def := int(player.EffectiveDefense)

	# Diving Helmet is equippable head armor with 2 defense, not an accessory.
	player.ClearMainInventory()
	player.GiveItem("DivingHelmet", 1)
	assert_bool(player.EquipAccessory("DivingHelmet")).override_failure_message(
		"Diving Helmet must not equip as an accessory").is_false()
	_equip_armor(player, "DivingHelmet")
	assert_str(str(player.GetEquippedArmorId(0))).is_equal("DivingHelmet")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Diving Helmet defense 2").is_equal(base_def + 2)
	assert_bool(player.HasDivingHelmetEffect).is_true()
	assert_bool(player.HasEquippedAccessoryForTest("DivingHelmet")).is_false()

	var water_center := Vector3(200.0, 100.0, 200.0)
	fluids.AddFluidBox("LpWater", 1, water_center, Vector3(4.0, 4.0, 4.0))
	player.ClearAllBuffsForTest()
	player.global_position = water_center + Vector3(0.0, 0.5, 0.0)

	# Baseline: 7-tick breath interval -> 4 bubbles lost in 0.5s.
	player.ClearEquippedGear()
	player.Breath = 200.0
	fluids.ProcessPlayerFluid(player, 0.5)
	_close(float(player.Breath), 196.0, "base 7-tick breath interval (4 in 0.5s)", 0.02)

	# Diving Helmet: 42-tick interval -> no bubble at 0.5s, one at 0.75s cumulative.
	_equip_armor(player, "DivingHelmet")
	player.Breath = 200.0
	fluids.ProcessPlayerFluid(player, 0.5)
	_close(float(player.Breath), 200.0, "Diving Helmet 42-tick interval no drain at 0.5s", 0.02)
	fluids.ProcessPlayerFluid(player, 0.25)
	_close(float(player.Breath), 199.0, "Diving Helmet drains 1 bubble at 0.75s", 0.02)

	# Diving Gear / Jellyfish / Arctic accessories share accDivingHelm 42-tick interval.
	for accessory in ["DivingGear", "JellyfishDivingGear", "ArcticDivingGear"]:
		player.ClearEquippedGear()
		_equip_accessory(player, str(accessory))
		assert_bool(player.HasDivingHelmetEffect).override_failure_message(
			str(accessory) + " should grant accDivingHelm").is_true()
		player.Breath = 200.0
		fluids.ProcessPlayerFluid(player, 0.5)
		_close(float(player.Breath), 200.0, str(accessory) + " no drain at 0.5s", 0.02)
		fluids.ProcessPlayerFluid(player, 0.25)
		_close(float(player.Breath), 199.0, str(accessory) + " drains 1 bubble at 0.75s", 0.02)

	await Helper.dispose_world(self, world)


func test_suspicious_looking_tentacle_light_pet() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await get_tree().physics_frame
	assert_bool(player.IsTentacleLightPetVisible()).is_false()

	player.GiveItem("SuspiciousLookingTentacle", 1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(player.IsTentacleLightPetVisible()).override_failure_message(
		"Tentacle light pet should appear when item is in inventory").is_true()
	var special = player.SpecialEquip
	assert_str(str(special.TentacleLightPetSpriteName)).is_equal("Projectile_650")
	assert_int(int(special.TentacleLightPetFrameCount)).is_equal(4)
	var right := player.global_basis.x.normalized()
	var expected := player.global_position + right * 0.9375 + Vector3.UP * 0.625
	assert_bool(special.TentacleLightPetPosition.distance_to(expected) < 0.05).override_failure_message(
		"Tentacle stay target offset expected %s got %s" % [
			str(expected), str(special.TentacleLightPetPosition)]).is_true()

	# Moving the player pulls the pet smoothly; speed > 6 px/tick cycles the 4 frames.
	var start_frame := int(special.TentacleLightPetFrame)
	player.global_position = player.global_position + Vector3(3.0, 0.0, 0.0)
	for _i in range(24):
		await get_tree().physics_frame
	expected = player.global_position + player.global_basis.x.normalized() * 0.9375 + Vector3.UP * 0.625
	assert_bool(special.TentacleLightPetPosition.distance_to(expected) < 0.5).override_failure_message(
		"Tentacle should follow moving player; got %s expected %s" % [
			str(special.TentacleLightPetPosition), str(expected)]).is_true()
	assert_bool(int(special.TentacleLightPetFrame) != start_frame).override_failure_message(
		"Tentacle frames should advance while moving fast").is_true()

	# Held item is a usable tool (20 ticks), not equippable and not consumed.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("SuspiciousLookingTentacle", 1)
	player.GiveItem("SuspiciousLookingTentacle", 1)
	assert_bool(player.SelectItemById("SuspiciousLookingTentacle")).is_true()
	assert_bool(player.EquipAccessory("SuspiciousLookingTentacle")).override_failure_message(
		"Tentacle must not equip as an accessory").is_false()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	_close(float(player.UseCooldownRemaining), 20.0 / 60.0, "Tentacle use cooldown 20 ticks", 0.001)
	assert_int(int(player.CountInventoryItem("SuspiciousLookingTentacle"))).is_equal(2)

	# Removing the item hides the light pet.
	player.ClearMainInventory()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(player.IsTentacleLightPetVisible()).is_false()

	await Helper.dispose_world(self, world)


func test_rainbow_cursor_effective_color_and_slots() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	ui.ResetRainbowCursorForTest()
	var base_cursor_color: Color = ui.EffectiveCursorColorForTest

	assert_bool(player.HasRainbowCursorEffect).is_false()
	_color_close(ui.EffectiveCursorColorForTest, base_cursor_color,
		"no Rainbow Cursor keeps configured cursor color")
	assert_bool(ui.RainbowCursorShowingForTest).is_false()

	# Functional accessory slot: hue = 0.5 * 0.25 = 0.125 -> HSL(45 deg, 100%, 50%) = (1,0.75,0).
	_equip_accessory(player, "RainbowCursor")
	assert_bool(player.HasRainbowCursorEffect).is_true()
	ui.ResetRainbowCursorForTest()
	ui.AdvanceRainbowCursorForTest(0.5)
	assert_bool(ui.RainbowCursorShowingForTest).is_true()
	var first_expected := Color(1.0, 0.75, 0.0, 1.0)
	_color_close(ui.EffectiveCursorColorForTest, first_expected, "Rainbow Cursor t=0.5 color")
	_color_close(ui.LastAppliedCursorColorForTest, first_expected, "Rainbow Cursor applied OS cursor color")
	_close(float(ui.RainbowCursorHourlyForTest), 0.5, "Rainbow Cursor wrapped time")

	# Time advances -> hue cycles: t=1.0 -> HSL(90 deg, 100%, 50%) = (0.5,1,0).
	ui.AdvanceRainbowCursorForTest(0.5)
	_color_close(ui.EffectiveCursorColorForTest, Color(0.5, 1.0, 0.0, 1.0),
		"Rainbow Cursor t=1.0 color")
	_color_close(ui.LastAppliedCursorColorForTest, Color(0.5, 1.0, 0.0, 1.0),
		"Rainbow Cursor applied color advances")

	# Hidden functional accessory disables hasRainbowCursor until unhidden.
	player.SetAccessoryHiddenForTest(0, true)
	assert_bool(player.HasRainbowCursorEffect).is_false()
	player.SetAccessoryHiddenForTest(0, false)
	assert_bool(player.HasRainbowCursorEffect).is_true()

	# Vanity accessory slot also works.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("RainbowCursor", 1)
	assert_bool(player.EquipVanityAccessory("RainbowCursor")).is_true()
	assert_bool(player.HasRainbowCursorEffect).override_failure_message(
		"Rainbow Cursor in vanity slot should set hasRainbowCursor").is_true()

	# Removing it restores the configured cursor color.
	player.ClearEquippedGear()
	ui.AdvanceRainbowCursorForTest(0.1)
	assert_bool(player.HasRainbowCursorEffect).is_false()
	assert_bool(ui.RainbowCursorShowingForTest).is_false()
	_color_close(ui.EffectiveCursorColorForTest, base_cursor_color,
		"removing Rainbow Cursor restores configured color")

	await Helper.dispose_world(self, world)
