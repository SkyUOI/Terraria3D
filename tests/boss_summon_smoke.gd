extends SceneTree

# Verifies crafting SuspiciousLookingEye, summoning EyeOfCthulhu, phase 2 transition, and boss defeat.
var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func run_checks():
	# 1. Craft SuspiciousLookingEye from vanilla 6 Lens
	player.GiveItem("Lens", 6)
	if not player.CraftItem("SuspiciousLookingEye"):
		return fail("Failed to craft SuspiciousLookingEye from 6 Lens.")
	if player.CountInventoryItem("SuspiciousLookingEye") != 1:
		return fail("Expected 1 SuspiciousLookingEye in inventory.")

	# 2. Select slot 3 (first slot after 3 starter tools) and use it at night
	# (vanilla SuspiciousLookingEye is night-only) to summon EyeOfCthulhu.
	current_scene.DayCycleNode.TimeFrozen = true
	current_scene.DayCycleNode.SetMinutes(60.0)
	player.SelectHotbarSlot(3)
	player.UseSelectedItem()
	await process_frame

	if player.CountInventoryItem("SuspiciousLookingEye") != 0:
		return fail("SuspiciousLookingEye was not consumed on use.")

	var bosses := get_nodes_in_group("boss")
	if bosses.size() != 1:
		return fail("Expected 1 summoned boss, found %d." % bosses.size())

	var boss = bosses[0]
	if boss.TypeId != "EyeOfCthulhu":
		return fail("Expected EyeOfCthulhu, got %s." % boss.TypeId)

	# 3. Damage boss below 50% HP and verify Phase 2 transition
	boss.TakeDamage(1500, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	if boss.CurrentPhaseIndex != 1:
		return fail("Expected EyeOfCthulhu to enter phase 1 (Phase 2 - Enraged), got %d." % boss.CurrentPhaseIndex)

	# 4. Wait for invincibility frames to expire, then finish off boss and verify defeat
	await create_timer(0.75).timeout
	boss.TakeDamage(2000, Vector3.ZERO, 0.0, 0)
	await process_frame
	if is_instance_valid(boss) and not boss.IsDead:
		return fail("Expected EyeOfCthulhu to be dead or freed after lethal damage.")

	# 5. Verify LifeCrystal permanently increases MaxHealth (100 -> 120) and MagicMirror teleports home
	player.GiveItem("LifeCrystal", 1)
	if not player.SelectItemById("LifeCrystal"):
		return fail("LifeCrystal not found in hotbar.")
	player.UseSelectedItem()
	if player.HealthMax != 120:
		return fail("Expected HealthMax == 120 after LifeCrystal, got %d." % player.HealthMax)

	player.global_position += Vector3(25.0, 0.0, 25.0)
	player.GiveItem("MagicMirror", 1)
	if not player.SelectItemById("MagicMirror"):
		return fail("MagicMirror not found in hotbar.")
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.8)
	if player.global_position.distance_to(Vector3(0.25, 26.5, 0.25)) > 5.0:
		return fail("MagicMirror did not return player near world spawn.")

	print("Boss summon, 2-phase transition, defeat, LifeCrystal, and MagicMirror smoke test passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("BOSS_SMOKE_FAIL: " + reason)
	quit(1)
