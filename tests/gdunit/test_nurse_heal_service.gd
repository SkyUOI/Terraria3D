extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-NURSE-HEAL-COST-SERVICE-BATCH:
# - Vanilla GetNurseHealCost missing-health + 100/debuff surcharge, progression multipliers,
#   Expert doubling and PriceAdjustment; Heal button label + greeting.
# - Vanilla NPCChatText_DoNurseHeal outcomes: insufficient funds dialogs 52..54 unchanged,
#   zero-cost dialogs 55..57 no charge, success dialogs 227..230 by pre-heal health fraction,
#   full heal, removable debuff cleanup (PotionSickness preserved) and exact coin deduction.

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
	player.Health = 100
	player.HealthMax = 100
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

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _dialog_line(id: int) -> String:
	return _tr("Legacy.LegacyDialog.%d" % id)

func _press_button(ui: Control, name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _say_in(ui: Control, ids: Array) -> bool:
	var text := str(ui.find_child("Speech", true, false).text)
	for id in ids:
		if text == _dialog_line(int(id)):
			return true
	return false

func test_nurse_cost_progression_dialogs_debuff_removal_and_coin_spend() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.Health = 90
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "Nurse")
	assert_object(talked).override_failure_message("Could not talk to Nurse").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	var heal_btn = ui.find_child("Heal", true, false)
	assert_object(heal_btn).override_failure_message("Nurse missing Heal action").is_not_null()
	var base_cost := int(ui.NurseHealCostForTest)
	assert_bool(base_cost > 0).is_true()
	if heal_btn != null:
		assert_str(str(heal_btn.text).substr(0, _tr("Legacy.LegacyInterface.54").length())).is_equal(_tr("Legacy.LegacyInterface.54"))
		assert_bool(str(heal_btn.text).length() > _tr("Legacy.LegacyInterface.54").length()).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_dialog_line(42))

	# Insufficient copper: dialogs 52..54, health/coins untouched.
	assert_bool(await _press_button(ui, "Heal")).is_true()
	assert_bool(_say_in(ui, [52, 53, 54])).override_failure_message(
		"Unexpected no-money Nurse dialogue").is_true()
	assert_int(int(player.Health)).is_equal(90)
	assert_int(int(player.HealthMax)).is_equal(100)
	assert_int(int(player.TotalCopperCoins)).is_equal(0)

	# Blocked PotionSickness does not add the +100 copper surcharge; OnFire does.
	player.ApplyBuff("PotionSickness", 60.0)
	assert_int(int(ui.NurseHealCostForTest)).override_failure_message(
		"NurseCannotRemoveDebuff buff must not add a surcharge").is_equal(base_cost)
	player.ApplyBuff("OnFire", 5.0)
	var surcharge_cost := int(ui.NurseHealCostForTest)
	assert_bool(surcharge_cost > base_cost).override_failure_message(
		"Removable debuff should increase Nurse cost").is_true()
	assert_bool(await _press_button(ui, "Heal")).is_true()
	assert_int(int(player.Health)).is_equal(90)

	player.SetCoinPurseCopper(surcharge_cost + 123)
	assert_bool(await _press_button(ui, "Heal")).is_true()
	assert_bool(_say_in(ui, [230])).override_failure_message(
		"90/100 health heal should use LegacyDialog 230").is_true()
	assert_int(int(player.Health)).is_equal(100)
	assert_int(int(player.TotalCopperCoins)).is_equal(123)
	assert_bool(player.HasBuff("OnFire")).is_false()
	assert_bool(player.HasBuff("PotionSickness")).is_true()

	# Zero-cost heal at full health: dialog 55..57, no charge.
	await _close_ui(ui)
	player.RemoveBuff("PotionSickness")
	talked = await _talk_to(ui, player, "Nurse")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(ui.NurseHealCostForTest)).is_equal(0)
	if heal_btn != null:
		var heal_label = ui.find_child("Heal", true, false)
		assert_str(str(heal_label.text)).is_equal(_tr("Legacy.LegacyInterface.54"))
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_dialog_line(25))
	assert_bool(await _press_button(ui, "Heal")).is_true()
	assert_bool(_say_in(ui, [55, 56, 57])).override_failure_message(
		"Unexpected zero-cost Nurse dialogue").is_true()
	assert_int(int(player.TotalCopperCoins)).is_equal(123)

	# Success dialogue thresholds 227/228/229 by pre-heal health fraction.
	player.SetCoinPurseCopper(1000000)
	for entry in [[10, 227], [40, 228], [70, 229]]:
		player.Health = int(entry[0])
		var coins_before := int(player.TotalCopperCoins)
		var cost_before := int(ui.NurseHealCostForTest)
		assert_bool(await _press_button(ui, "Heal")).is_true()
		assert_bool(_say_in(ui, [int(entry[1])])).override_failure_message(
			"Health %d should use LegacyDialog %d" % [int(entry[0]), int(entry[1])]).is_true()
		assert_int(int(player.Health)).is_equal(100)
		assert_bool(coins_before - int(player.TotalCopperCoins) > 0).is_true()
		if int(entry[0]) == 10:
			assert_bool(cost_before > 0).is_true()

	# Expert doubles the cost for the same missing health / debuffs / price adjustment.
	player.Health = 50
	var classic_cost := int(ui.NurseHealCostForTest)
	world.SetWorldDifficulty("Expert")
	var expert_cost := int(ui.NurseHealCostForTest)
	assert_int(expert_cost).override_failure_message(
		"Expert difficulty should double Nurse heal cost").is_equal(classic_cost * 2)
	world.SetWorldDifficulty("Classic")

	# First progression tier (Eye of Cthulhu) triples cost.
	player.Health = 50
	var pre_boss_cost := int(ui.NurseHealCostForTest)
	world.MarkBossDefeated("EyeOfCthulhu")
	var eye_cost := int(ui.NurseHealCostForTest)
	assert_int(eye_cost).override_failure_message(
		"Eye of Cthulhu defeat should triple Nurse heal cost").is_equal(pre_boss_cost * 3)

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
