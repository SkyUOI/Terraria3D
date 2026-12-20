extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-FLASK-IMBUE-BATCH (8 vanilla weapon-imbue flasks):
# - Items 1340/1353-1359 apply buffs 71/73-79 for 72000 ticks = 1200s, same WeaponImbue group.
# - StatusHud Buff_71/Buff_73..79 icon + localized tooltip; QuickBuff respects the imbue group.
# - Vanilla Player.StatusToNPC / Projectile.StatusNPC melee-and-whip imbue mapping:
#   Venom -> Acid Venom 5-9s + Potent Acid 1s (30 + 90 DPS), Cursed Flames -> Cursed Inferno 3-6s (24 DPS),
#   Fire -> On Fire! 3-6s (4 DPS), Gold -> Midas 2s, Ichor -> defense -15 for 10-19s,
#   Nanites -> Confused 1-3s + 5% direct melee damage, Party -> confetti, Poison -> Poisoned 5-9s (6 DPS).

const FLASKS := [
	{"item": "FlaskofVenom", "buff": "WeaponImbueVenom", "icon": "Buff_71.png", "name": "Game.BuffName.WeaponImbueVenom", "desc": "Game.BuffDescription.WeaponImbueVenom"},
	{"item": "FlaskofCursedFlames", "buff": "WeaponImbueCursedFlames", "icon": "Buff_73.png", "name": "Game.BuffName.WeaponImbueCursedFlames", "desc": "Game.BuffDescription.WeaponImbueCursedFlames"},
	{"item": "FlaskofFire", "buff": "WeaponImbueFire", "icon": "Buff_74.png", "name": "Game.BuffName.WeaponImbueFire", "desc": "Game.BuffDescription.WeaponImbueFire"},
	{"item": "FlaskofGold", "buff": "WeaponImbueGold", "icon": "Buff_75.png", "name": "Game.BuffName.WeaponImbueGold", "desc": "Game.BuffDescription.WeaponImbueGold"},
	{"item": "FlaskofIchor", "buff": "WeaponImbueIchor", "icon": "Buff_76.png", "name": "Game.BuffName.WeaponImbueIchor", "desc": "Game.BuffDescription.WeaponImbueIchor"},
	{"item": "FlaskofNanites", "buff": "WeaponImbueNanites", "icon": "Buff_77.png", "name": "Game.BuffName.WeaponImbueNanites", "desc": "Game.BuffDescription.WeaponImbueNanites"},
	{"item": "FlaskofParty", "buff": "WeaponImbueConfetti", "icon": "Buff_78.png", "name": "Game.BuffName.WeaponImbueConfetti", "desc": "Game.BuffDescription.WeaponImbueConfetti"},
	{"item": "FlaskofPoison", "buff": "WeaponImbuePoison", "icon": "Buff_79.png", "name": "Game.BuffName.WeaponImbuePoison", "desc": "Game.BuffDescription.WeaponImbuePoison"},
]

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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _use_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _assert_active_icon(ui: Control, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate(buff_key)))).override_failure_message(
			"Buff tooltip missing name %s: %s" % [buff_key, buff_tip_text]).is_true()
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate(desc_key)))).override_failure_message(
			"Buff tooltip missing description %s: %s" % [desc_key, buff_tip_text]).is_true()

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(3.0, 0.5, 0.0))
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func test_flask_consumables_buffs_icons_and_quickbuff_group() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	assert_bool(bool(player.HasWeaponImbueBuff)).is_false()
	assert_str(str(player.ActiveWeaponImbueId)).is_equal("")

	for entry in FLASKS:
		await _use_item(player, entry["item"])
		assert_int(int(player.CountInventoryItem(entry["item"]))).override_failure_message(
			"%s should be consumed" % entry["item"]).is_equal(0)
		assert_bool(player.HasBuff(entry["buff"])).override_failure_message(
			"%s should apply buff %s" % [entry["item"], entry["buff"]]).is_true()
		assert_bool(bool(player.HasWeaponImbueBuff)).is_true()
		assert_str(str(player.ActiveWeaponImbueId)).is_equal(entry["buff"])
		var remaining := float(player.GetBuffRemainingTime(entry["buff"]))
		assert_bool(remaining > 1198.0 and remaining <= 1200.0).override_failure_message(
			"%s duration expected ~1200s, got %.2f" % [entry["buff"], remaining]).is_true()
		await _assert_active_icon(ui, entry["icon"], entry["name"], entry["desc"])
		player.RemoveBuff(entry["buff"])
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(player.HasBuff(entry["buff"])).is_false()
		assert_bool(bool(player.HasWeaponImbueBuff)).is_false()
		assert_str(str(player.ActiveWeaponImbueId)).is_equal("")

	# Same WeaponImbue group replaces the previous flask buff (only one buff slot visible).
	player.ClearMainInventory()
	player.GiveItem("FlaskofFire", 1)
	player.GiveItem("FlaskofPoison", 1)
	assert_bool(player.SelectItemById("FlaskofFire")).is_true()
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("WeaponImbueFire")).is_true()
	assert_bool(player.SelectItemById("FlaskofPoison")).is_true()
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("WeaponImbuePoison")).is_true()
	assert_bool(player.HasBuff("WeaponImbueFire")).is_false()
	assert_str(str(player.ActiveWeaponImbueId)).is_equal("WeaponImbuePoison")
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	player.RemoveBuff("WeaponImbuePoison")
	await get_tree().process_frame
	await get_tree().process_frame

	# Quick Buff consumes one flask, then skips other flask buffs in the same active group.
	player.ClearMainInventory()
	player.GiveItem("FlaskofFire", 1)
	player.GiveItem("FlaskofVenom", 1)
	var quick := bool(player.QuickBuff())
	assert_bool(quick).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("WeaponImbueFire")).is_true()
	assert_bool(player.HasBuff("WeaponImbueVenom")).is_false()
	assert_int(int(player.CountInventoryItem("FlaskofFire"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("FlaskofVenom"))).is_equal(1)
	var quick2 := bool(player.QuickBuff())
	assert_bool(quick2).is_false()
	assert_int(int(player.CountInventoryItem("FlaskofVenom"))).is_equal(1)
	player.RemoveBuff("WeaponImbueFire")
	await get_tree().process_frame
	await get_tree().process_frame
	var quick3 := bool(player.QuickBuff())
	assert_bool(quick3).is_true()
	assert_bool(player.HasBuff("WeaponImbueVenom")).is_true()
	assert_int(int(player.CountInventoryItem("FlaskofVenom"))).is_equal(0)
	player.RemoveBuff("WeaponImbueVenom")

	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_flask_imbues_apply_vanilla_entity_debuffs_and_dot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()

	var enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(enemy).is_not_null()
	if enemy != null:
		var health = enemy.get_node("Health")
		health.MaxHealth = 100000
		health.CurrentHealth = 100000
		health.Defense = 0
		health.DefensePenalty = 0
		enemy.ClearEntityDebuffsForTest()

		# Poison -> Poisoned 5-9s, 12 lifeRegen loss => 6 DPS.
		player.ApplyBuff("WeaponImbuePoison", 1200.0)
		var base_result := int(player.ApplyFlaskImbueForTest(enemy, 100))
		assert_int(base_result).is_equal(100)
		assert_bool(enemy.HasDebuff("Poisoned")).is_true()
		var poison_time := float(enemy.GetDebuffRemaining("Poisoned"))
		assert_bool(poison_time >= 5.0 and poison_time <= 9.0).is_true()
		var hp_before := int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(1.0)
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Poisoned should deal 6 DPS").is_equal(hp_before - 6)
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbuePoison")

		# Fire -> On Fire! 3-6s, 8 lifeRegen loss => 4 DPS.
		player.ApplyBuff("WeaponImbueFire", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("OnFire")).is_true()
		var fire_time := float(enemy.GetDebuffRemaining("OnFire"))
		assert_bool(fire_time >= 3.0 and fire_time <= 6.0).is_true()
		hp_before = int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(1.0)
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"On Fire! should deal 4 DPS").is_equal(hp_before - 4)
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbueFire")

		# Cursed Flames -> Cursed Inferno 3-6s, 48 lifeRegen loss => 24 DPS.
		player.ApplyBuff("WeaponImbueCursedFlames", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("CursedInferno")).is_true()
		var cursed_time := float(enemy.GetDebuffRemaining("CursedInferno"))
		assert_bool(cursed_time >= 3.0 and cursed_time <= 6.0).is_true()
		hp_before = int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(1.0)
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Cursed Inferno should deal 24 DPS").is_equal(hp_before - 24)
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbueCursedFlames")

		# Venom -> Acid Venom 5-9s (60 => 30 DPS) + Potent Acid 60 ticks = 1s (180 => 90 DPS).
		player.ApplyBuff("WeaponImbueVenom", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("Venom")).is_true()
		assert_bool(enemy.HasDebuff("PotentAcid")).is_true()
		var venom_time := float(enemy.GetDebuffRemaining("Venom"))
		assert_bool(venom_time >= 5.0 and venom_time <= 9.0).is_true()
		assert_bool(absf(float(enemy.GetDebuffRemaining("PotentAcid")) - 1.0) < 0.001).is_true()
		hp_before = int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(0.5)
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Acid Venom + Potent Acid should deal 120 DPS for the first 0.5s").is_equal(hp_before - 60)
		enemy.AdvanceDebuffsForTest(0.5)
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"After Potent Acid expires Acid Venom alone should deal 30 DPS").is_equal(hp_before - 75)
		assert_bool(enemy.HasDebuff("PotentAcid")).is_false()
		assert_bool(enemy.HasDebuff("Venom")).is_true()
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbueVenom")

		# Gold -> Midas 120 ticks = 2s, no damage over time.
		player.ApplyBuff("WeaponImbueGold", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("Midas")).is_true()
		var midas_time := float(enemy.GetDebuffRemaining("Midas"))
		assert_bool(midas_time > 1.9 and midas_time <= 2.0).is_true()
		hp_before = int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(0.5)
		assert_int(int(health.CurrentHealth)).is_equal(hp_before)
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbueGold")

		# Ichor -> 10-19s defense -15 (vanilla armor penetration 15), no DoT.
		player.ApplyBuff("WeaponImbueIchor", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("Ichor")).is_true()
		var ichor_time := float(enemy.GetDebuffRemaining("Ichor"))
		assert_bool(ichor_time >= 10.0 and ichor_time <= 19.0).is_true()
		assert_int(int(health.DefensePenalty)).is_equal(15)
		enemy.AdvanceDebuffsForTest(0.1)
		assert_int(int(health.DefensePenalty)).is_equal(15)
		hp_before = int(health.CurrentHealth)
		enemy.AdvanceDebuffsForTest(1.0)
		assert_int(int(health.CurrentHealth)).is_equal(hp_before)
		enemy.ClearEntityDebuffsForTest()
		assert_int(int(health.DefensePenalty)).is_equal(0)
		player.RemoveBuff("WeaponImbueIchor")

		# Ichor raises incoming damage against a 40-defense target: 100 - 20 = 80 -> 100 - 12 = 87.
		health.Defense = 40
		health.CurrentHealth = 100000
		enemy.ClearEntityDebuffsForTest()
		await get_tree().create_timer(0.75).timeout
		hp_before = int(health.CurrentHealth)
		enemy.TakeDamage(100, Vector3.ZERO, 0.0, 0)
		var baseline_damage := hp_before - int(health.CurrentHealth)
		assert_int(baseline_damage).override_failure_message(
			"Baseline 40-defense hit should deal 80, got %d" % baseline_damage).is_equal(80)
		await get_tree().create_timer(0.75).timeout
		player.ApplyBuff("WeaponImbueIchor", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		hp_before = int(health.CurrentHealth)
		enemy.TakeDamage(100, Vector3.ZERO, 0.0, 0)
		var ichor_damage := hp_before - int(health.CurrentHealth)
		assert_int(ichor_damage).override_failure_message(
			"Ichor 40-defense hit should deal 87, got %d" % ichor_damage).is_equal(87)
		enemy.ClearEntityDebuffsForTest()
		player.RemoveBuff("WeaponImbueIchor")
		health.Defense = 0
		health.CurrentHealth = 100000

		# Nanites -> Confused 1-3s, direct melee damage x1.05, reverses MoveInDirection.
		player.ApplyBuff("WeaponImbueNanites", 1200.0)
		# Vanilla Player.cs GetNanoFlaskDamageBoost returns 1.05f and truncates (int)(100f * 1.05f) = 104.
		var nano_result := int(player.ApplyFlaskImbueForTest(enemy, 100))
		assert_int(nano_result).is_equal(104)
		assert_bool(enemy.HasDebuff("Confused")).is_true()
		var confused_time := float(enemy.GetDebuffRemaining("Confused"))
		assert_bool(confused_time >= 1.0 and confused_time <= 3.0).is_true()
		enemy.velocity = Vector3.ZERO
		enemy.MoveInDirection(Vector3.RIGHT, 0.0)
		assert_bool(float(enemy.velocity.x) < 0.0).override_failure_message(
			"Confused should reverse horizontal movement direction").is_true()
		enemy.ClearEntityDebuffsForTest()
		enemy.velocity = Vector3.ZERO
		enemy.MoveInDirection(Vector3.RIGHT, 0.0)
		assert_bool(float(enemy.velocity.x) > 0.0).is_true()
		player.RemoveBuff("WeaponImbueNanites")

		# Party -> no debuff, spawns colorful party confetti VFX on hit.
		var confetti_before := get_tree().get_nodes_in_group("party_flask_confetti").size()
		player.ApplyBuff("WeaponImbueConfetti", 1200.0)
		player.ApplyFlaskImbueForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("Poisoned")).is_false()
		assert_bool(enemy.HasDebuff("OnFire")).is_false()
		var confetti_after := get_tree().get_nodes_in_group("party_flask_confetti").size()
		assert_int(confetti_after).override_failure_message(
			"Flask of Party hit should spawn party_flask_confetti burst").is_greater(confetti_before)
		player.RemoveBuff("WeaponImbueConfetti")

		enemy.ClearEntityDebuffsForTest()
		enemy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	player.ClearMainInventory()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
