extends SceneTree

# Rendered Vulkan showcase for COM-POTION-STEALTH-LUCK-UTILITY-BATCH:
# 01: Inventory grid of 9 stealth/light/luck/torch/strange-brew potions + Greater Luck Potion tooltip.
# 02: Featherfall + Shine + Greater Luck active -> Buff_8/Buff_11/Buff_257 HUD icons and timers.
# 03: Featherfall buff hover tooltip (Featherfall / Press UP or DOWN...).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const SHOWCASE_POTIONS := [
	"FeatherfallPotion", "InvisibilityPotion", "ShinePotion", "NightOwlPotion",
	"StrangeBrew", "TorchGodPotion", "LuckPotionLesser", "LuckPotion", "LuckPotionGreater",
]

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

	player.ClearMainInventory()
	for id in SHOWCASE_POTIONS:
		player.GiveItem(str(id), 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01: Inventory grid with nine potions and Greater Luck Potion tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var luck_slot := SHOWCASE_POTIONS.find("LuckPotionGreater")
	var slot := ui.find_child("InvSlot_%d" % luck_slot, true, false) as Control
	var tooltip_visible := false
	var tooltip_text := ""
	var ok1 := slot != null
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_stealth_utility_potions_catalog")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tooltip_visible = tooltip != null and tooltip.is_visible_in_tree()
		tooltip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
	print("Stealth buff catalog count=%d tooltip_visible=%s text=%s" % [
		SHOWCASE_POTIONS.size(), str(tooltip_visible), tooltip_text.replace("\n", " | ")])
	ok1 = ok1 and tooltip_visible \
		and tooltip_text.contains(_tr("Items.ItemName.LuckPotionGreater")) \
		and tooltip_text.contains(_tr("Legacy.LegacyTooltip.35")) \
		and tooltip_text.contains(_tr("Items.ItemTooltip.LuckPotionGreater"))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Use Featherfall + Shine + Greater Luck -> three active HUD buff icons.
	for id in ["FeatherfallPotion", "ShinePotion", "LuckPotionGreater"]:
		var idx := SHOWCASE_POTIONS.find(str(id))
		player.SelectHotbarSlot(idx)
		player.UseSelectedItem()
		await process_frame
	await process_frame
	await process_frame
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	var icon1 := ui.find_child("BuffIcon_1", true, false) as Control
	var icon2 := ui.find_child("BuffIcon_2", true, false) as Control
	var icon_paths: Array = []
	for icon in [icon0, icon1, icon2]:
		if icon != null:
			var tex := icon.find_child("Icon", true, false) as TextureRect
			if tex != null and tex.texture != null:
				icon_paths.append(str(tex.texture.resource_path))
	var luck_value: float = float(player.Luck)
	await shot("02_stealth_buffs_active_hud")
	print("Stealth buffs active=%d icons=%s cap_no_hold=%.2f cap_hold=%.2f buff_light=%s range=%.1f luck_bonus=%.2f" % [
		int(ui.VisibleBuffSlotCount), str(icon_paths),
		float(player.FeatherfallVelocityCap(false)), float(player.FeatherfallVelocityCap(true)),
		str(bool(player.BuffLightActive)), float(player.BuffLightRange), float(player.LuckPotionBonus)])
	var ok2 := bool(player.HasBuff("Featherfall")) and bool(player.HasBuff("Shine")) \
		and bool(player.HasBuff("GreaterLucky")) and bool(player.HasFeatherfallBuff) \
		and absf(float(player.FeatherfallVelocityCap(false)) + 6.25625) < 0.001 \
		and absf(float(player.FeatherfallVelocityCap(true)) + 1.876875) < 0.001 \
		and bool(player.BuffLightActive) and absf(float(player.BuffLightRange) - 9.0) < 0.001 \
		and absf(float(player.LuckPotionBonus) - 0.3) < 0.001 \
		and int(ui.VisibleBuffSlotCount) == 3 \
		and icon_paths.has("res://resources/images/Buff_8.png") \
		and icon_paths.has("res://resources/images/Buff_11.png") \
		and icon_paths.has("res://resources/images/Buff_257.png")

	# 03: Hover Featherfall buff icon -> tooltip.
	var ok3 := false
	if icon0 != null:
		_push_motion(icon0.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("03_stealth_buff_tooltip")
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		print("Stealth buff tooltip visible=%s text=%s" % [
			str(buff_tip != null and buff_tip.is_visible_in_tree()), buff_tip_text.replace("\n", " | ")])
		ok3 = buff_tip != null and buff_tip.is_visible_in_tree() \
			and buff_tip_text.contains(_tr("Game.BuffName.Featherfall")) \
			and buff_tip_text.contains(_tr("Game.BuffDescription.Featherfall"))
	player.RemoveBuff("Featherfall")
	player.RemoveBuff("Shine")
	player.RemoveBuff("GreaterLucky")
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	print("Potion stealth utility showcase complete: catalog=%s active=%s tooltip=%s" % [
		str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
