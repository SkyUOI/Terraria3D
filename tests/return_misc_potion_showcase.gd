extends SceneTree

# Rendered Vulkan showcase for COM-POTION-RETURN-MISC-BATCH:
# 01-04: inventory tooltips for Teleportation Potion / Potion of Return / Gender Change Potion / Lesser Restoration Potion.
# 05: Teleportation Potion used -> destination moved, item count decremented.
# 06: Potion of Return -> recalled home with visible blue home portal ring.
# 07: Gender Change Potion -> sparkle VFX + gender flag toggled.
# 08: Lesser Restoration Potion -> heal + Potion Sickness Buff_21 HUD icon.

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
		{"item": "TeleportationPotion", "key": "teleportation_potion", "tooltip": "Items.ItemTooltip.TeleportationPotion"},
		{"item": "PotionOfReturn", "key": "potion_of_return", "tooltip": "Items.ItemTooltip.PotionOfReturn"},
		{"item": "GenderChangePotion", "key": "gender_change_potion", "tooltip": ""},
		{"item": "LesserRestorationPotion", "key": "lesser_restoration_potion", "tooltip": ""},
	]
	player.ClearMainInventory()
	for entry in entries:
		player.GiveItem(entry["item"], 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01-04 inventory tooltips.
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
		var ok_item: bool = tip != null and tip.is_visible_in_tree() \
			and text.contains(_tr("Items.ItemName." + entries[i]["item"])) \
			and text.contains(_tr("Legacy.LegacyTooltip.35"))
		if str(entries[i]["tooltip"]) != "":
			ok_item = ok_item and text.contains(_tr(str(entries[i]["tooltip"])))
		ok_tips = ok_tips and ok_item
		print("Return/misc catalog %s tooltip=%s" % [entries[i]["item"], text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 05 Teleportation Potion.
	var target: Vector3 = player.global_position + Vector3(4.0, 0.0, 0.0)
	player.SetTeleportationTargetForTest(target)
	player.SelectHotbarSlot(0)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await shot("05_teleportation_potion_used")
	var ok_teleport: bool = player.global_position.distance_to(target) < 0.2 \
		and int(player.TeleportationPotionUses) == 1 \
		and int(player.CountInventoryItem("TeleportationPotion")) == 2
	player.ClearTeleportationTargetForTest()
	print("TeleportationPotion used=%d dest=%s target=%s count=%d" % [
		int(player.TeleportationPotionUses), str(player.global_position), str(target),
		int(player.CountInventoryItem("TeleportationPotion"))])

	# 06 Potion of Return home portal.
	var original: Vector3 = player.global_position
	player.SelectHotbarSlot(1)
	await process_frame
	player.UseSelectedItem()
	player.AdvancePotionUseForTest(0.2)
	await process_frame
	await process_frame
	var home_portal := world.get_node_or_null("PotionOfReturnHomePortal")
	await shot("06_potion_of_return_home_portal")
	var ok_return: bool = bool(player.PotionOfReturnActive) \
		and int(player.PotionOfReturnPortalCount) == 2 \
		and original.distance_to(player.global_position) > 2.0 \
		and home_portal != null \
		and int(player.CountInventoryItem("PotionOfReturn")) == 2
	print("PotionOfReturn uses=%d portals=%d original=%s home=%s count=%d" % [
		int(player.PotionOfReturnUses), int(player.PotionOfReturnPortalCount), str(original),
		str(player.global_position), int(player.CountInventoryItem("PotionOfReturn"))])
	var returned: bool = bool(player.TryUsePotionOfReturnPortal())
	await process_frame
	await process_frame
	ok_return = ok_return and returned and not bool(player.PotionOfReturnActive) \
		and int(player.PotionOfReturnReturns) == 1 and player.global_position.distance_to(original) < 0.2

	# 07 Gender Change Potion.
	var male_before := bool(player.IsMale)
	player.SelectHotbarSlot(2)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await shot("07_gender_change_potion_used")
	var ok_gender: bool = bool(player.IsMale) != male_before \
		and int(player.GenderChangeUses) == 1 \
		and int(player.CountInventoryItem("GenderChangePotion")) == 2
	print("GenderChangePotion male_before=%s male_after=%s uses=%d count=%d" % [
		str(male_before), str(bool(player.IsMale)), int(player.GenderChangeUses),
		int(player.CountInventoryItem("GenderChangePotion"))])

	# 08 Lesser Restoration Potion.
	player.Health = 99900
	player.SelectHotbarSlot(3)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var icon_path := ""
	if icon != null:
		var tex := icon.find_child("Icon", true, false) as TextureRect
		if tex != null and tex.texture != null:
			icon_path = str(tex.texture.resource_path)
	await shot("08_lesser_restoration_used")
	var ok_restore: bool = int(player.Health) == 99990 and bool(player.HasBuff("PotionSickness")) \
		and int(player.CountInventoryItem("LesserRestorationPotion")) == 2 \
		and icon_path.ends_with("Buff_21.png")
	print("LesserRestoration health=%d sickness=%s icon=%s count=%d" % [
		int(player.Health), str(bool(player.HasBuff("PotionSickness"))), icon_path,
		int(player.CountInventoryItem("LesserRestorationPotion"))])

	print("Return/misc potion showcase complete: tips=%s teleport=%s return=%s gender=%s restore=%s" % [
		str(ok_tips), str(ok_teleport), str(ok_return), str(ok_gender), str(ok_restore)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if ok_tips and ok_teleport and ok_return and ok_gender and ok_restore else 1)
