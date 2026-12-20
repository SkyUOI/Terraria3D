extends SceneTree

# Rendered Vulkan showcase for COM-POTION-FLASK-BATCH:
# 01: Flask of Venom tooltip in inventory.
# 02: Weapon Imbue: Potent Venom buff active -> Buff_71 icon + 20分 timer.
# 03: Weapon Imbue buff hover tooltip (武器灌注：酸性毒液 / 近战攻击会对你的目标施放酸性毒液).
# 04: All 8 vanilla flask item icons in inventory.

const FLASKS := [
	"FlaskofVenom", "FlaskofCursedFlames", "FlaskofFire", "FlaskofGold",
	"FlaskofIchor", "FlaskofNanites", "FlaskofParty", "FlaskofPoison",
]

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

	player.ClearMainInventory()
	player.GiveItem("FlaskofVenom", 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01: Inventory tooltip for Flask of Venom.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	var tooltip_visible := false
	var tooltip_text := ""
	var ok1 := slot != null
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_flask_of_venom_tooltip")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tooltip_visible = tooltip != null and tooltip.is_visible_in_tree()
		tooltip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
	print("Flask catalog tooltip_visible=%s text=%s" % [
		str(tooltip_visible), tooltip_text.replace("\n", " | ")])
	ok1 = ok1 and tooltip_visible \
		and tooltip_text.contains(_tr("Items.ItemName.FlaskofVenom")) \
		and tooltip_text.contains(_tr("Legacy.LegacyTooltip.35")) \
		and tooltip_text.contains(_tr("Items.ItemTooltip.FlaskofVenom"))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Use Flask of Venom -> active Buff_71 icon with 20分 timer.
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await process_frame
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	var icon_path := ""
	if icon0 != null:
		var tex := icon0.find_child("Icon", true, false) as TextureRect
		if tex != null and tex.texture != null:
			icon_path = str(tex.texture.resource_path)
	await shot("02_weapon_imbue_buff_active_hud")
	print("Flask active=%d icon=%s venom=%s imbue=%s remaining=%.1f" % [
		int(ui.VisibleBuffSlotCount), icon_path, str(bool(player.HasBuff("WeaponImbueVenom"))),
		str(player.ActiveWeaponImbueId), float(player.GetBuffRemainingTime("WeaponImbueVenom"))])
	var ok2: bool = bool(player.HasBuff("WeaponImbueVenom")) and bool(player.HasWeaponImbueBuff) \
		and str(player.ActiveWeaponImbueId) == "WeaponImbueVenom" \
		and int(ui.VisibleBuffSlotCount) == 1 \
		and icon_path.ends_with("Buff_71.png")

	# 03: Hover imbue buff icon -> tooltip.
	var ok3 := false
	if icon0 != null:
		_push_motion(icon0.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("03_weapon_imbue_buff_tooltip")
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		print("Flask buff tooltip visible=%s text=%s" % [
			str(buff_tip != null and buff_tip.is_visible_in_tree()), buff_tip_text.replace("\n", " | ")])
		ok3 = buff_tip != null and buff_tip.is_visible_in_tree() \
			and buff_tip_text.contains(_tr("Game.BuffName.WeaponImbueVenom")) \
			and buff_tip_text.contains(_tr("Game.BuffDescription.WeaponImbueVenom"))
	player.RemoveBuff("WeaponImbueVenom")
	await process_frame
	await process_frame

	# 04: All 8 vanilla flask icons in the inventory grid.
	player.ClearMainInventory()
	for flask in FLASKS:
		player.GiveItem(flask, 3)
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	_push_motion(Vector2(8, 8))
	await process_frame
	await shot("04_all_flasks_inventory")
	var ok4 := true
	var counts := []
	for i in range(FLASKS.size()):
		var count := int(player.CountInventoryItem(FLASKS[i]))
		counts.append(count)
		if count != 3:
			ok4 = false
	print("Flask inventory icons counts=%s" % [str(counts)])
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	print("Flask potion showcase complete: catalog=%s active=%s tooltip=%s icons=%s" % [
		str(ok1), str(ok2), str(ok3), str(ok4)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 and ok4 else 1)
