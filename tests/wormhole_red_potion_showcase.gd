extends SceneTree

# Rendered Vulkan showcase for COM-POTION-WORMHOLE-RED-BATCH:
# 01-02 inventory tooltips for Wormhole Potion / Red Potion.
# 03 Wormhole Potion used -> teleported to test teammate target.
# 04 Red Potion used -> 11 debuff HUD icons visible.
# 05 Hover first RedPotion debuff -> Poisoned tooltip.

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame

	var entries := [
		{"item": "WormholePotion", "key": "wormhole_potion", "tooltip": "Items.ItemTooltip.WormholePotion"},
		{"item": "RedPotion", "key": "red_potion", "tooltip": "Items.ItemTooltip.RedPotion"},
	]
	player.ClearMainInventory()
	for entry in entries:
		player.GiveItem(entry["item"], 3)
	player.SelectHotbarSlot(0)
	await process_frame

	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var ok_tips := true
	for i in range(entries.size()):
		var slot := ui.find_child("InvSlot_%d" % i, true, false) as Control
		if slot == null:
			ok_tips = false
			continue
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("%02d_%s_tooltip" % [i + 1, entries[i]["key"]])
		var tip := ui.find_child("Tooltip", true, false) as Control
		var text := str((ui.find_child("TooltipText", true, false) as Label).text)
		var ok_entry: bool = tip != null and tip.is_visible_in_tree() \
			and text.contains(_tr("Items.ItemName." + entries[i]["item"])) \
			and text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and text.contains(_tr(str(entries[i]["tooltip"])))
		ok_tips = ok_tips and ok_entry
		print("Wormhole/Red catalog %s tooltip=%s" % [entries[i]["item"], text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03 Wormhole Potion teleport.
	var target: Vector3 = player.global_position + Vector3(4.0, 0.0, 0.0)
	player.SetWormholeTargetForTest(target)
	player.SelectHotbarSlot(0)
	await process_frame
	player.UseSelectedItem()
	player.ClearWormholeTargetForTest()
	await process_frame
	await process_frame
	await shot("03_wormhole_potion_used")
	var ok_wormhole: bool = player.global_position.distance_to(target) < 0.2 \
		and int(player.WormholePotionUses) == 1 \
		and int(player.CountInventoryItem("WormholePotion")) == 2
	print("WormholePotion used=%d dest=%s target=%s count=%d" % [
		int(player.WormholePotionUses), str(player.global_position), str(target),
		int(player.CountInventoryItem("WormholePotion"))])

	# 04/05 Red Potion 11 debuffs HUD + Poisoned tooltip.
	player.SelectHotbarSlot(1)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await shot("04_red_potion_debuffs_hud")
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var icon_path := ""
	if icon != null:
		var tex := icon.find_child("Icon", true, false) as TextureRect
		if tex != null and tex.texture != null:
			icon_path = str(tex.texture.resource_path)
	var tip_ok := false
	var tip_text := ""
	if icon != null:
		_push_motion(icon.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("05_red_potion_poisoned_tooltip")
		var tip := ui.find_child("BuffTooltip", true, false) as Control
		tip_text = str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		tip_ok = tip != null and tip.is_visible_in_tree() \
			and tip_text.contains(_tr("Game.BuffName.Poisoned")) \
			and tip_text.contains(_tr("Game.BuffDescription.Poisoned"))
	var ok_red: bool = int(player.RedPotionUses) == 1 \
		and int(player.CountInventoryItem("RedPotion")) == 2 \
		and int(ui.VisibleBuffSlotCount) >= 11 \
		and icon_path.ends_with("Buff_20.png") \
		and bool(player.HasBuff("Poisoned")) and bool(player.HasBuff("Cursed")) \
		and bool(player.HasBuff("Suffocation"))
	print("RedPotion used=%d icons=%d first_icon=%s tooltip=%s" % [
		int(player.RedPotionUses), int(ui.VisibleBuffSlotCount), icon_path,
		tip_text.replace("\n", " | ")])

	print("Wormhole/Red potion showcase complete: tips=%s wormhole=%s red=%s tooltip=%s" % [
		str(ok_tips), str(ok_wormhole), str(ok_red), str(tip_ok)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if ok_tips and ok_wormhole and ok_red and tip_ok else 1)
