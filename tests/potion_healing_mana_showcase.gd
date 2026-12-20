extends SceneTree

# Rendered Vulkan showcase for COM-POTION-HEALING-MANA-FULL-BATCH:
# 01: Inventory grid of healing/mana potions + Restoration Potion tooltip
#     (Consumable, Restores 90 life, Reduced potion cooldown).
# 02: Use Healing Potion -> +100 life, Potion Sickness buff 21 with Buff_21 icon/timer.
# 03: Use Mana Potion -> +100 mana, Mana Sickness buff 94 with Buff_94 icon/timer/tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const SHOWCASE_POTIONS := [
	"LesserHealingPotion", "HealingPotion", "GreaterHealingPotion", "SuperHealingPotion",
	"BottledWater", "Mushroom", "RestorationPotion", "LifeFruitHealingPotion",
	"LesserManaPotion", "ManaPotion", "GreaterManaPotion", "SuperManaPotion",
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
	player.ManaMax = 1000
	player.Mana = 100
	player.set_physics_process(false)
	player.set_process(false)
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
	player.SelectHotbarSlot(1)
	await process_frame

	# 01: Inventory potion grid with Restoration Potion tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var restoration_slot := SHOWCASE_POTIONS.find("RestorationPotion")
	var slot := ui.find_child("InvSlot_%d" % restoration_slot, true, false) as Control
	var tooltip_visible := false
	var tooltip_text := ""
	var ok1 := slot != null
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_potion_inventory_restoration_tooltip")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tooltip_visible = tooltip != null and tooltip.is_visible_in_tree()
		tooltip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
	print("Potion catalog count=%d tooltip_visible=%s text=%s" % [
		SHOWCASE_POTIONS.size(), str(tooltip_visible), tooltip_text.replace("\n", " | ")])
	ok1 = ok1 and tooltip_visible \
		and tooltip_text.contains(_tr("Items.ItemName.RestorationPotion")) \
		and tooltip_text.contains(_tr("Legacy.LegacyTooltip.35")) \
		and tooltip_text.contains(_tr("Items.CommonItemTooltip.RestoresLife").replace("{0}", "90")) \
		and tooltip_text.contains(_tr("Items.ItemTooltip.RestorationPotion"))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Use Healing Potion -> +100 life and Potion Sickness Buff_21.
	var base_hp := int(player.EffectiveMaxHealth)
	player.Health = base_hp - 400
	player.RemoveBuff("PotionSickness")
	player.RemoveBuff("ManaSickness")
	var heal_slot := SHOWCASE_POTIONS.find("HealingPotion")
	player.SelectHotbarSlot(heal_slot)
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await process_frame
	var heal_remaining := float(player.GetBuffRemainingTime("PotionSickness"))
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var time_label: Label = icon.find_child("Time", true, false) as Label if icon != null else null
	var icon_path := ""
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		if icon_tex != null and icon_tex.texture != null:
			icon_path = str(icon_tex.texture.resource_path)
	await shot("02_healing_potion_potion_sickness")
	print("HealingPotion hp=%d->%d sickness=%.1f icon=%s timer=%s" % [
		base_hp - 400, int(player.Health), heal_remaining, icon_path,
		str(time_label.text if time_label != null else "")])
	var ok2 := int(player.Health) == base_hp - 300 \
		and absf(heal_remaining - 60.0) < 2.0 \
		and icon_path.ends_with("Buff_21.png") and int(ui.VisibleBuffSlotCount) == 1

	# 03: Use Mana Potion -> +100 mana and Mana Sickness Buff_94 with decaying % tooltip.
	player.RemoveBuff("PotionSickness")
	await process_frame
	var mana_slot := SHOWCASE_POTIONS.find("ManaPotion")
	player.Mana = 100
	player.SelectHotbarSlot(mana_slot)
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await process_frame
	var mana_remaining := float(player.GetBuffRemainingTime("ManaSickness"))
	icon = ui.find_child("BuffIcon_0", true, false) as Control
	time_label = icon.find_child("Time", true, false) as Label if icon != null else null
	icon_path = ""
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		if icon_tex != null and icon_tex.texture != null:
			icon_path = str(icon_tex.texture.resource_path)
	var ok3 := false
	if icon != null:
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		_push_motion(icon.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("03_mana_potion_mana_sickness")
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		print("ManaPotion mana=%d sickness=%.1f icon=%s timer=%s tooltip=%s" % [
			int(player.Mana), mana_remaining, icon_path,
			str(time_label.text if time_label != null else ""), buff_tip_text.replace("\n", " | ")])
		ok3 = int(player.Mana) == 200 and mana_remaining > 4.4 and mana_remaining <= 5.0 \
			and icon_path.ends_with("Buff_94.png") and int(ui.VisibleBuffSlotCount) == 1 \
			and buff_tip != null and buff_tip.is_visible_in_tree() \
			and buff_tip_text.contains(_tr("Game.BuffName.ManaSickness")) \
			and buff_tip_text.contains("%") \
			and float(player.MagicDamageMultiplier) < 0.8
	else:
		print("ManaPotion missing buff icon")
	player.RemoveBuff("ManaSickness")
	player.RemoveBuff("PotionSickness")
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	print("Potion healing and mana showcase complete: catalog=%s healing=%s mana=%s" % [
		str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
