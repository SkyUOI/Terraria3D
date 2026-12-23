extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-PINKY-PINKGEL-DROP:
# 01: Pink Gel in inventory with item tooltip.
# 02: Slime Staff rare Pinky drop in inventory with tooltip.
# 03: Pinky spawn/stats/tint/scale and 25-50 Pink Gel drop validation inventory.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _find_enemy(type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	# Natural BlueSlime -> Pinky replacement.
	player.PinkySpawnRollOverrideForTest = 1
	var no_replace: String = str(world.SpawnManager.ResolveNaturalSpawnTypeForTest("BlueSlime"))
	player.PinkySpawnRollOverrideForTest = 0
	var replaced: String = str(world.SpawnManager.ResolveNaturalSpawnTypeForTest("BlueSlime"))
	player.PinkySpawnRollOverrideForTest = -1
	var spawn_ok: bool = no_replace == "BlueSlime" and replaced == "Pinky"

	# Spawn Pinky, check stats/tint/scale, then kill and read actual drops.
	var spawn_pos: Vector3 = player.global_position + Vector3(2.2, 0.8, 1.8)
	world.SpawnManager.SpawnMinion("Pinky", spawn_pos)
	await process_frame
	await physics_frame
	var enemy = _find_enemy("Pinky")
	var entity_ok := false
	if enemy != null:
		enemy.set_physics_process(false)
		var body = enemy.BodyMesh
		var tint_ok := false
		var scale_ok := false
		if body != null and body.material_override is StandardMaterial3D:
			var c: Color = body.material_override.albedo_color
			tint_ok = c.r > 0.85 and c.g < 0.25 and c.b > 0.25 and c.b < 0.55
		var model = enemy.get_node_or_null("SlimeModel")
		if model != null:
			scale_ok = absf(float(model.scale.x) - 0.6) < 0.01
		entity_ok = int(enemy.Health.MaxHealth) == 150 and int(enemy.Health.Defense) == 5 \
			and int(enemy.ContactDamage) == 5 and tint_ok and scale_ok
		enemy.Health.Kill()
	await physics_frame
	await process_frame
	await physics_frame
	var pink_gel_drop := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == "PinkGel":
			pink_gel_drop = int(node.Amount)
			node.queue_free()
	var drops_ok: bool = pink_gel_drop >= 25 and pink_gel_drop <= 50

	# 01: Pink Gel pickup in inventory.
	player.ClearMainInventory()
	player.GiveItem("PinkGel", pink_gel_drop if pink_gel_drop > 0 else 37)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("01_pink_gel_inventory")
	var tip = ui.find_child("Tooltip", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree()

	# 02: Slime Staff (Pinky rare NormalvsExpert pool item).
	player.ClearMainInventory()
	player.GiveItem("SlimeStaff", 1)
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("02_slime_staff_inventory")

	# 03: Deposited Pink Gel amount from the defeated Pinky with Blowpipe-style context inventory.
	player.ClearMainInventory()
	player.GiveItem("PinkGel", pink_gel_drop if pink_gel_drop > 0 else 25)
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("03_pinky_drop_inventory")

	print("Pinky PinkGel showcase complete: spawn_ok=%s entity_ok=%s drop=%d drops_ok=%s tip=%s" % [
		str(spawn_ok), str(entity_ok), pink_gel_drop, str(drops_ok), str(tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if spawn_ok and entity_ok and drops_ok and tip_ok else 1)
