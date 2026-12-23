extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-TOWN-NPC-DEATH-DROPS:
# Town NPC death drops from ItemDropDatabase.RegisterTownNPCDrops:
# Clothier -> RedHat and TravellingMerchant -> PeddlersHat guaranteed; PartyGirl ->
# PartyGirlGrenade 1/4 x30..60. Actual Npc.OnDeath must spawn DroppedItem nodes.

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
	return [world, player]

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _spawn_and_kill(world: Node, player: CharacterBody3D, type_id: String) -> bool:
	var npc := _find_npc(type_id)
	if npc == null:
		await get_tree().process_frame
		npc = world.SpawnManager.SpawnNpcAtPosition(type_id, player.global_position + Vector3(3.0, 0.0, 0.0))
		await get_tree().physics_frame
		await get_tree().physics_frame
	if npc == null:
		return false
	npc.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _count_drop(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func test_town_npc_death_spawns_vanilla_guaranteed_and_partygirl_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	await _clear_drops()
	assert_bool(await _spawn_and_kill(world, player, "Clothier")).override_failure_message(
		"Could not kill Clothier NPC").is_true()
	assert_int(_count_drop("RedHat")).override_failure_message(
		"Clothier death must drop RedHat x1").is_equal(1)

	await _clear_drops()
	assert_bool(await _spawn_and_kill(world, player, "TravellingMerchant")).override_failure_message(
		"Could not kill TravellingMerchant NPC").is_true()
	assert_int(_count_drop("PeddlersHat")).override_failure_message(
		"Travelling Merchant death must drop PeddlersHat x1").is_equal(1)

	# PartyGirlGrenade: 1/4 chance, x30..60 (loop up to 48 kills; fail chance (3/4)^48 ~ 1e-6).
	var saw_grenade := false
	for _attempt in range(48):
		await _clear_drops()
		if not await _spawn_and_kill(world, player, "PartyGirl"):
			break
		var dropped := _count_drop("PartyGirlGrenade")
		if dropped > 0:
			assert_int(dropped).override_failure_message(
				"PartyGirlGrenade amount must be 30..60").is_between(30, 60)
			saw_grenade = true
			break
	assert_bool(saw_grenade).override_failure_message(
		"PartyGirl never dropped PartyGirlGrenade in 48 deaths").is_true()
	await Helper.dispose_world(self, world)
