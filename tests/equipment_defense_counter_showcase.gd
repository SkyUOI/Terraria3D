extends SceneTree

# Rendered Vulkan showcase for UI-EQUIPMENT-DEFENSE-COUNTER-VANILLA-PARITY:
# 01: Classic defense counter (Extra_58 column 0, no overlay, 7 defense).
# 02: Expert defense counter (column 1 + DiscoRGB overlay, 7 defense).
# 03: Master defense counter (column 2 + animated orange overlay).
# 04: Legendary defense counter (column 2 + LimeGreen overlay) with hover tooltip.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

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
	player.ClearMainInventory()
	for armor_id in ["IronHelmet", "IronChainmail", "IronGreaves"]:
		player.GiveItem(armor_id, 1)
		player.EquipSelectedArmor(armor_id)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.set_process(false)

	var badge = ui.find_child("DefenseBadge", true, false)
	var ok := badge != null and int(player.EffectiveDefense) == 9
	var states := [
		["01_classic_defense", "Classic"],
		["02_expert_defense_disco", "Expert"],
		["03_master_defense", "Master"],
		["04_legendary_defense_tooltip", "Legendary"],
	]
	for entry in states:
		world.SetWorldDifficulty(str(entry[1]))
		ui.SetDefenseCounterTimeForTest(0.75)
		if str(entry[1]) == "Legendary" and badge != null:
			ui.set_process(true)
			await process_frame
			badge.emit_signal("mouse_entered")
			var motion := InputEventMouseMotion.new()
			motion.position = badge.size * 0.5
			motion.global_position = badge.get_global_rect().get_center()
			badge.emit_signal("gui_input", motion)
			await process_frame
			await process_frame
			ui.set_process(false)
			ui.SetDefenseCounterTimeForTest(0.75)
		if badge != null:
			print("%s: col=%s overlay=%s reduction=%s tooltip=%s" % [
				str(entry[0]), str(badge.BaseColumn), str(badge.OverlayModulate),
				str(badge.DamageReduction), str(badge.DefenseTooltip)])
		await shot(str(entry[0]))
	print("Equipment defense counter showcase complete: ok=%s" % str(ok))
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
