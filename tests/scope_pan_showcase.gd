extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-SCOPE-PAN-PARITY:
# 01: Hotbar with Binoculars / Rifle Scope / Sniper Scope / Recon Scope.
# 02: Baseline Sniper Rifle + Rifle Scope camera (no pan).
# 03: Same held items with scope pan right/down (smoothed CurrentPan).
# 04: Held Binoculars panning left/up without right mouse + expanded spawn range.
# Run: bash scripts/capture-game.sh scope-pan tests/scope_pan_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _equip_accessory(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	if not player.EquipAccessory(item_id):
		push_error("Equip failed: " + item_id)

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(900.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame
	await create_timer(2.0).timeout

	# 01: Scope / Binoculars icons in the hotbar.
	player.ClearMainInventory()
	for item_id in ["Binoculars", "RifleScope", "SniperScope", "ReconScope", "SniperRifle", "Minishark"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("Binoculars")
	await shot("01_scope_items_hotbar")

	# 02: Baseline Sniper Rifle + Rifle Scope (no pan).
	player.ClearEquippedGear()
	player.ClearMainInventory()
	_equip_accessory(player, "RifleScope")
	player.GiveItem("SniperRifle", 1)
	player.SelectItemById("SniperRifle")
	player.ApplyZoom()
	player.ClearScopePanTestInput()
	await process_frame
	player.AdvanceScopePanForTest(Vector2.ZERO, true, 1.0 / 60.0)
	await shot("02_sniper_rifle_scope_baseline")

	# 03: Scope pan right/down (needs right mouse; 0.8 panFactor for Sniper Rifle + scope).
	player.AdvanceScopePanForTest(Vector2(1.0, 0.5), true, 1.5)
	var pan_target: Vector2 = player.ScopePanTargetPixelsForTest
	var pan_current: Vector2 = player.ScopePanCurrentPixelsForTest
	var pan_yaw: float = player.ScopePanYawRightRadiansForTest
	var pan_pitch: float = player.ScopePanPitchDownRadiansForTest
	await shot("03_sniper_rifle_scope_panned_right_down")

	# 04: Binoculars pan left/up without right mouse and expanded spawn area.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("Binoculars", 1)
	player.SelectItemById("Binoculars")
	player.ClearScopePanTestInput()
	player.AdvanceScopePanForTest(Vector2(-1.0, -0.5), false, 1.5)
	var spawner = world.SpawnManager
	var binoculars_range: float = spawner.EffectiveSpawnHorizontalRange
	var binoculars_safe: float = spawner.EffectiveSafeZoneRadius
	await shot("04_binoculars_panned_left_up")

	print("Scope pan showcase complete: pan_target=%s pan_current=%s yaw=%.4f pitch=%.4f binoc_range=%.1f binoc_safe=%.1f" % [
		str(pan_target), str(pan_current), pan_yaw, pan_pitch, binoculars_range, binoculars_safe])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
