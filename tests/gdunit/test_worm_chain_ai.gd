extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-WORM-CHAIN-SEGMENTS-AI:
# Vanilla AI_006_Worms multi-segment worm chains. Each head spawns its trailing
# body/tail sequence using NPC.cs spawn counts and link spacing, hunts the player
# through terrain, and propagates death across the whole chain with head-only credit.

const PIXEL := 0.03125

const FAMILIES := {
	"DevourerHead": {"body": "DevourerBody", "tail": "DevourerTail", "min_bodies": 8, "max_bodies": 12, "spacing": 22.0 * PIXEL},
	"GiantWormHead": {"body": "GiantWormBody", "tail": "GiantWormTail", "min_bodies": 4, "max_bodies": 6, "spacing": 14.0 * PIXEL},
	"BoneSerpentHead": {"body": "BoneSerpentBody", "tail": "BoneSerpentTail", "min_bodies": 14, "max_bodies": 22, "spacing": 22.0 * PIXEL},
	"DiggerHead": {"body": "DiggerBody", "tail": "DiggerTail", "min_bodies": 6, "max_bodies": 11, "spacing": 22.0 * PIXEL},
	"SeekerHead": {"body": "SeekerBody", "tail": "SeekerTail", "min_bodies": 20, "max_bodies": 25, "spacing": 22.0 * PIXEL},
	"LeechHead": {"body": "LeechBody", "tail": "LeechTail", "min_bodies": 3, "max_bodies": 5, "spacing": 14.0 * PIXEL},
	"DuneSplicerHead": {"body": "DuneSplicerBody", "tail": "DuneSplicerTail", "min_bodies": 12, "max_bodies": 20, "spacing": 34.0 * PIXEL},
	"TombCrawlerHead": {"body": "TombCrawlerBody", "tail": "TombCrawlerTail", "min_bodies": 6, "max_bodies": 9, "spacing": 16.0 * PIXEL},
}

const WYVERN_TYPE := "WyvernHead"
const WYVERN_SPACING := 42.0 * PIXEL
const WYVERN_COUNTS := {
	"WyvernBody": 9,
	"WyvernLegs": 2,
	"WyvernBody2": 1,
	"WyvernBody3": 1,
	"WyvernTail": 1,
}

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _family_enemies(head_type: String) -> Array:
	var result: Array = []
	var allowed := {}
	if head_type == WYVERN_TYPE:
		allowed["WyvernHead"] = true
		for key in WYVERN_COUNTS:
			allowed[key] = true
	else:
		var fam: Dictionary = FAMILIES[head_type]
		allowed[head_type] = true
		allowed[fam["body"]] = true
		allowed[fam["tail"]] = true
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and allowed.has(str(node.TypeId)):
			result.append(node)
	return result

func _spawn_chain(world: Node, player: CharacterBody3D, head_type: String, offset: Vector3) -> Node:
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion(head_type, player.global_position + offset)
	for _i in range(3):
		await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == head_type:
			return node
	return null

func _verify_chain_body(head: Node, head_type: String) -> void:
	var all := _family_enemies(head_type)
	assert_bool(bool(head.IsWormHead)).override_failure_message(head_type + " should be flagged IsWormHead").is_true()
	var segments: Array = []
	for node in all:
		if node != head and bool(node.IsWormSegment):
			segments.append(node)
	assert_int(segments.size()).override_failure_message(head_type + " segment count").is_equal(int(head.WormChainTotalSegments) - 1)

	if head_type == WYVERN_TYPE:
		assert_int(segments.size()).override_failure_message("Wyvern must have 14 trailing segments").is_equal(14)
		var counts := {}
		for seg in segments:
			counts[str(seg.TypeId)] = int(counts.get(str(seg.TypeId), 0)) + 1
		for key in WYVERN_COUNTS:
			assert_int(int(counts.get(key, 0))).override_failure_message(
				"Wyvern composition mismatch for " + str(key)).is_equal(int(WYVERN_COUNTS[key]))
	else:
		var fam: Dictionary = FAMILIES[head_type]
		var body_count := 0
		var tail_count := 0
		for seg in segments:
			if str(seg.TypeId) == str(fam["body"]):
				body_count += 1
			elif str(seg.TypeId) == str(fam["tail"]):
				tail_count += 1
			else:
				assert_bool(false).override_failure_message("Unexpected segment TypeId " + str(seg.TypeId) + " for " + head_type).is_true()
		assert_int(tail_count).override_failure_message(head_type + " must end with one tail").is_equal(1)
		assert_int(body_count).override_failure_message(head_type + " body count").is_between(int(fam["min_bodies"]), int(fam["max_bodies"]))

	var spacing := WYVERN_SPACING if head_type == WYVERN_TYPE else float(FAMILIES[head_type]["spacing"])
	for seg in segments:
		assert_bool(bool(seg.IsFlying)).override_failure_message(str(seg.TypeId) + " should fly").is_true()
		var parent = seg.WormParent
		assert_object(parent).override_failure_message(str(seg.TypeId) + " missing WormParent").is_not_null()
		if parent == null:
			continue
		var link_distance: float = seg.global_position.distance_to(parent.global_position)
		assert_float(link_distance).override_failure_message(
			"%s link distance to %s (expected %.4f)" % [str(seg.TypeId), str(parent.TypeId), spacing]
		).is_equal_approx(spacing, 0.03)
		# Every segment's parent chain must lead back to the head without cycles.
		var cursor = seg
		var steps := 0
		while cursor != null and cursor != head and steps < 40:
			cursor = cursor.WormParent
			steps += 1
		assert_bool(cursor == head).override_failure_message(
			str(seg.TypeId) + " worm parent chain does not reach head").is_true()

func _wait_until_gone(head_type: String) -> int:
	for _i in range(5):
		await get_tree().process_frame
	return _family_enemies(head_type).size()

func test_all_worm_families_spawn_follow_chase_and_die_as_chain() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var all_heads := ["GiantWormHead", WYVERN_TYPE]
	for head_type in FAMILIES:
		if not all_heads.has(head_type):
			all_heads.append(head_type)

	for head_type in all_heads:
		var head: Node = await _spawn_chain(world, player, head_type, Vector3(12.0, 2.0, 0.0))
		assert_object(head).override_failure_message("Head failed to spawn: " + str(head_type)).is_not_null()
		if head == null:
			continue
		await _verify_chain_body(head, head_type)

		# Head chases the player (3D steering, terrain ignored like vanilla noTileCollide).
		var distance_before: float = head.global_position.distance_to(player.global_position)
		for _i in range(45):
			await get_tree().physics_frame
		var distance_after: float = head.global_position.distance_to(player.global_position)
		assert_float(distance_after).override_failure_message(
			"%s head should close distance toward player (%.3f -> %.3f)" % [str(head_type), distance_before, distance_after]
		).is_less(distance_before - 0.05)

		# Killing the head propagates death to every trailing segment.
		head.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		var remaining := await _wait_until_gone(head_type)
		assert_int(remaining).override_failure_message(
			"All segments must die with the %s head, remaining=%d" % [str(head_type), remaining]).is_equal(0)

	await Helper.dispose_world(self, world)

func test_segment_death_kills_head_with_bestiary_banner_and_no_body_duplicate_credit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Seeker has 20-25 bodies, so 26+ enemies total proves segments do not consume spawn cap.
	var head: Node = await _spawn_chain(world, player, "SeekerHead", Vector3(12.0, 2.0, 0.0))
	assert_object(head).is_not_null()
	if head == null:
		await Helper.dispose_world(self, world)
		return
	world.SpawnManager.MaxSpawns = 1
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(-6.0, 1.0, -6.0))
	await get_tree().process_frame
	var slime_found := false
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			slime_found = true
			break
	assert_bool(slime_found).override_failure_message(
		"Worm segments must not consume spawn cap (dontCountMe)").is_true()

	var seeker_head_before := int(world.WorldEvents.GetBestiaryKillCount("SeekerHead"))
	var seeker_body_before := int(world.WorldEvents.GetBestiaryKillCount("SeekerBody"))
	var banner_before := int(player.BannerKills("WorldFeederBanner"))
	var body_seg: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and bool(node.IsWormSegment) and str(node.TypeId) == "SeekerBody":
			body_seg = node
			break
	assert_object(body_seg).override_failure_message("SeekerBody segment missing").is_not_null()
	if body_seg == null:
		await Helper.dispose_world(self, world)
		return

	# Killing only a body segment must kill the head and credit the head's Bestiary/Banner,
	# never the hidden body segment.
	body_seg.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	var remaining := await _wait_until_gone("SeekerHead")
	assert_int(remaining).override_failure_message("Body death must kill entire worm chain").is_equal(0)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("SeekerHead"))).override_failure_message(
		"Body death should record SeekerHead bestiary kill").is_equal(seeker_head_before + 1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("SeekerBody"))).override_failure_message(
		"Hidden body segment must not record its own bestiary kill").is_equal(seeker_body_before)
	assert_int(int(player.BannerKills("WorldFeederBanner"))).override_failure_message(
		"Body death should credit the World Feeder banner via the head").is_equal(banner_before + 1)

	await Helper.dispose_world(self, world)

func test_worm_heads_reachable_in_natural_spawn_pools() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var spawner = world.SpawnManager
	var cases := [
		["Forest", false, 1, false, "GiantWormHead"],
		["Forest", true, 2, false, "GiantWormHead"],
		["Corruption", false, 0, false, "DevourerHead"],
		["Corruption", false, 2, true, "DiggerHead"],
		["Corruption", true, 2, true, "SeekerHead"],
		["Underworld", false, 3, false, "BoneSerpentHead"],
		["Desert", false, 2, false, "TombCrawlerHead"],
		["Desert", true, 2, true, "DuneSplicerHead"],
	]
	for entry in cases:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForMode(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		assert_bool(ids.has(str(entry[4]))).override_failure_message(
			"Pool %s night=%s depth=%s hardmode=%s missing %s" % [str(entry[0]), str(entry[1]), str(entry[2]), str(entry[3]), str(entry[4])]).is_true()
	# Wyverns belong to the sky layer (not implemented as a surface spawn); Leech is not a
	# natural Underworld ambient pool entry.
	for night in [false, true]:
		assert_bool(Array(spawner.GetSpawnPoolEntityIdsForMode("Hallow", night, 0, true)).has("WyvernHead")).is_false()
		assert_bool(Array(spawner.GetSpawnPoolEntityIdsForMode("Underworld", night, 3, false)).has("LeechHead")).is_false()
	await Helper.dispose_world(self, world)
