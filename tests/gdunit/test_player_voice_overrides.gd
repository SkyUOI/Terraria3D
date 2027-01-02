extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Player Voice Override accessories + Whoopie Cushion:
# 5484 Cowbell(5), 5485 Chicken(6), 5499 Frog(7), 5500 Goat(8), 5501 Retro(9),
# 5502 Cat(10), 5503 Dog(11), 5504 Turkey(12), 5505 Goblin(13), 5506 Crow(14),
# 5507 Balloon(15), 5508 Undead(16), 5509 Vampire(17), 5534 Fairy(18),
# 215 Whoopie Cushion(19).
# Hurt: PlayHurtSound switch (Chicken rare 1/5); death: Bell/Retro/Balloon overrides,
# others default Player_Killed; hotbar use: voice sound with useTime 17 (Whoopie 30 + Item_16).

const VOICE_ITEMS := {
	"WhoopieCushion": [19, "Item_16", "Player_Killed", "Item_16", 30],
	"PlayerVoiceCowbellItem": [5, "Item_35", "Item_35", "Item_35", 17],
	"PlayerVoiceChickenFeetItem": [6, "player_hit_chicken", "Player_Killed", "player_hit_chicken", 17],
	"PlayerVoiceFrogItem": [7, "player_hit_frog", "Player_Killed", "player_hit_frog", 17],
	"PlayerVoiceGoatItem": [8, "player_hit_goat", "Player_Killed", "player_hit_goat", 17],
	"PlayerVoiceRetroItem": [9, "player_hit_retro", "player_death_retro", "player_hit_retro", 17],
	"PlayerVoiceCatItem": [10, "player_hit_cat", "Player_Killed", "player_hit_cat", 17],
	"PlayerVoiceDogItem": [11, "player_hit_dog", "Player_Killed", "player_hit_dog", 17],
	"PlayerVoiceTurkeyItem": [12, "player_hit_turkey", "Player_Killed", "player_hit_turkey", 17],
	"PlayerVoiceGoblinItem": [13, "player_hit_goblin", "Player_Killed", "player_hit_goblin", 17],
	"PlayerVoiceCrowItem": [14, "player_hit_crow", "Player_Killed", "player_hit_crow", 17],
	"PlayerVoiceBalloonItem": [15, "player_hit_balloon", "player_hit_balloon", "player_hit_balloon", 17],
	"PlayerVoiceUndeadItem": [16, "player_hit_undead", "Player_Killed", "player_hit_undead", 17],
	"PlayerVoiceVampireItem": [17, "player_hit_vampire", "Player_Killed", "player_hit_vampire", 17],
	"PlayerVoiceFairyItem": [18, "player_hit_fairy", "Player_Killed", "player_hit_fairy", 17],
}

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetPlayerVoiceForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	return [world, player, sm]

func _hurt(player: CharacterBody3D) -> void:
	player.Health = 100000
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(1, Vector3.ZERO, 0.0, 0)

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_voice_items_register_and_hotbar_use_plays_voice_sound() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	for raw_id in VOICE_ITEMS.keys():
		var item_id := str(raw_id)
		var row: Array = VOICE_ITEMS[item_id]
		player.ClearEquippedGear()
		player.ClearMainInventory()
		player.ResetPlayerVoiceForTest()
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
		if item_id == "PlayerVoiceChickenFeetItem":
			player.ChickenRareRollForTest = 1
		player.ResetUseCooldownForTest()
		player.Health = 100000
		var uses_before := int(player.PlayerVoiceUsesForTest)
		var played_before := int(sm.PlayedCount)
		player.UseSelectedItem()
		assert_int(int(player.PlayerVoiceUsesForTest)).override_failure_message(
			item_id + " hotbar use should call voice override").is_equal(uses_before + 1)
		assert_int(int(sm.PlayedCount)).override_failure_message(
			item_id + " hotbar use should play a voice sound").is_greater(played_before)
		assert_str(str(sm.LastSpatialSound)).override_failure_message(
			item_id + " hotbar voice sound").is_equal(str(row[3]))
		_close(float(player.GetUseCooldownForTest()), float(int(row[4])) / 60.0,
			item_id + " hotbar use cooldown")
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " must not be consumed by hotbar use").is_equal(1)
		assert_int(int(player.Health)).is_equal(100000)
	# Chicken Charm normal vs 1/5 rare roll.
	player.ClearMainInventory()
	player.GiveItem("PlayerVoiceChickenFeetItem", 1)
	player.SelectItemById("PlayerVoiceChickenFeetItem")
	player.ChickenRareRollForTest = 0
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("player_hit_chicken_rare")
	player.ChickenRareRollForTest = 1
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("player_hit_chicken")
	await Helper.dispose_world(self, world)

func test_equipped_functional_and_vanity_voice_overrides_and_hidden_rule() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	# Baseline: no voice override uses the vanilla Player_Hit_* legacy set.
	_hurt(player)
	assert_bool(str(sm.LastSpatialSound).begins_with("Player_Hit_")).override_failure_message(
		"Default player hurt sound should use Player_Hit_N, got %s" % str(sm.LastSpatialSound)).is_true()
	assert_int(int(player.CurrentVoiceOverride)).is_equal(0)

	for raw_id in VOICE_ITEMS.keys():
		var item_id := str(raw_id)
		var row: Array = VOICE_ITEMS[item_id]
		player.ClearEquippedGear()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_bool(player.EquipAccessory(item_id)).override_failure_message(
			"Could not equip " + item_id).is_true()
		assert_int(int(player.CurrentVoiceOverride)).override_failure_message(
			item_id + " voice slot").is_equal(int(row[0]))
		if item_id == "PlayerVoiceChickenFeetItem":
			player.ChickenRareRollForTest = 1
		_hurt(player)
		assert_str(str(sm.LastSpatialSound)).override_failure_message(
			item_id + " hurt sound").is_equal(str(row[1]))
		if item_id == "PlayerVoiceChickenFeetItem":
			player.ChickenRareRollForTest = 0
			_hurt(player)
			assert_str(str(sm.LastSpatialSound)).is_equal("player_hit_chicken_rare")
			player.ChickenRareRollForTest = -1

	# Hidden functional accessory does not apply voiceOverride (vanilla !hideVisibleAccessory).
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("PlayerVoiceCowbellItem", 1)
	assert_bool(player.EquipAccessory("PlayerVoiceCowbellItem")).is_true()
	assert_bool(player.SetAccessoryHidden(0, true)).is_true()
	assert_int(int(player.CurrentVoiceOverride)).is_equal(0)
	_hurt(player)
	assert_bool(str(sm.LastSpatialSound).begins_with("Player_Hit_")).override_failure_message(
		"Hidden voice accessory should fall back to Player_Hit_N, got %s" % str(sm.LastSpatialSound)).is_true()
	assert_bool(player.SetAccessoryHidden(0, false)).is_true()
	assert_int(int(player.CurrentVoiceOverride)).is_equal(5)
	_hurt(player)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_35")

	# Vanity accessory slot applies voiceOverride after functional slots; last match wins.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("PlayerVoiceDogItem", 1)
	assert_bool(player.EquipAccessory("PlayerVoiceDogItem")).is_true()
	player.GiveItem("PlayerVoiceCatItem", 1)
	assert_bool(player.EquipVanityAccessory("PlayerVoiceCatItem")).is_true()
	assert_int(int(player.CurrentVoiceOverride)).override_failure_message(
		"Vanity accessory voice override should win over functional slot").is_equal(10)
	_hurt(player)
	assert_str(str(sm.LastSpatialSound)).is_equal("player_hit_cat")
	await Helper.dispose_world(self, world)

func test_equipped_voice_death_sounds_and_default_death_sound() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	# Default death sound is legacy Player_Killed when no voice override is equipped.
	player.ClearEquippedGear()
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(100000, Vector3.ZERO, 0.0, 0)
	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"Default player death sound should be Player_Killed").is_equal("Player_Killed")

	var death_cases := [
		["PlayerVoiceCowbellItem", "Item_35"],
		["PlayerVoiceRetroItem", "player_death_retro"],
		["PlayerVoiceBalloonItem", "player_hit_balloon"],
		["PlayerVoiceCatItem", "Player_Killed"],
		["WhoopieCushion", "Player_Killed"],
		["PlayerVoiceChickenFeetItem", "Player_Killed"],
	]
	for raw in death_cases:
		var item_id := str(raw[0])
		var expected := str(raw[1])
		player.ClearEquippedGear()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_bool(player.EquipAccessory(item_id)).override_failure_message(
			"Could not equip " + item_id).is_true()
		if item_id == "PlayerVoiceChickenFeetItem":
			player.ChickenRareRollForTest = 1
		player.Health = 1
		player.ResetDamageInvincibilityForTest()
		player.TakeDamage(100000, Vector3.ZERO, 0.0, 0)
		assert_str(str(sm.LastSpatialSound)).override_failure_message(
			item_id + " death sound").is_equal(expected)
	await Helper.dispose_world(self, world)
