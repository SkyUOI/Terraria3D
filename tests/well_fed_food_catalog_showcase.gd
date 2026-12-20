extends SceneTree

# Rendered Vulkan showcase for COM-FOOD-WELLFED-FULL-AND-FOOD-CATALOG-BATCH:
# 01: Inventory grid of new vanilla Well Fed foods with cropped 3-frame food icons + Golden Delight tooltip.
# 02: BBQRibs eaten -> WellFed3 (Buff_207.png) active with timer/stat changes.
# 03: WellFed3 buff icon hover tooltip (Exquisitely Stuffed / Major improvements to all stats).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const SHOWCASE_FOODS := [
	"CookedFish", "CookedShrimp", "BowlofSoup", "PumpkinPie", "GoldenDelight",
	"BBQRibs", "GingerbreadCookie", "IceCream", "Steak", "ChristmasPudding",
	"SugarCookie", "Bacon", "Burger", "Pizza", "Spaghetti",
	"Apple", "Banana", "Mango", "Peach", "Pineapple",
	"Starfruit", "FruitSalad", "Grapes", "Dragonfruit", "Pomegranate",
	"ApplePie", "SugarCookie", "Fries", "Nachos", "Hotdog",
	"ChickenNugget", "SeafoodDinner", "LobsterTail", "ShuckedOyster", "GrubSoup",
	"CoffeeCup", "MilkCarton", "AppleJuice", "GrapeJuice", "Lemonade",
	"MonsterLasagna", "PrismaticPunch", "RoastedBird", "RoastedDuck", "FriedEgg",
	"Teacup", "CookedMarshmallow", "RockCandy", "BlackenedFish", "SpicyPepper",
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
	var unique_foods: Array = []
	for id in SHOWCASE_FOODS:
		if not unique_foods.has(id):
			unique_foods.append(id)
	for id in unique_foods:
		player.GiveItem(str(id), 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01: Inventory grid with cropped food icons and Golden Delight tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var golden_slot_index := unique_foods.find("GoldenDelight")
	var slot := ui.find_child("InvSlot_%d" % golden_slot_index, true, false) as Control
	var tooltip_visible := false
	var tooltip_text := ""
	var setup_ok := slot != null
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_well_fed_food_catalog")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tooltip_visible = tooltip != null and tooltip.is_visible_in_tree()
		tooltip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
	print("Food catalog count=%d tooltip_visible=%s text=%s" % [
		unique_foods.size(), str(tooltip_visible), tooltip_text.replace("\n", " | ")])
	var ok1 := setup_ok and tooltip_visible \
		and tooltip_text.contains(_tr("Items.ItemName.GoldenDelight")) \
		and tooltip_text.contains(_tr("Items.CommonItemTooltip.MajorStats"))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Eat BBQRibs -> WellFed3 Exquisitely Stuffed full attributes and Buff_207 HUD icon.
	var base_def := int(player.EffectiveDefense)
	var base_speed := float(player.EffectiveSpeed)
	var base_move := float(player.Speed)
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_ranged := float(player.RangedDamageMultiplier)
	var base_magic := float(player.MagicDamageMultiplier)
	var base_summon := float(player.SummonDamageMultiplier)
	var base_melee_crit := int(player.MeleeCritChance)
	var base_ranged_crit := int(player.RangedCritChance)
	var base_magic_crit := int(player.MagicCritChance)
	var base_melee_speed := float(player.MeleeSpeedMultiplier)
	var bbq_slot := unique_foods.find("BBQRibs")
	# Move BBQRibs to slot 0 for easy hotbar selection.
	player.ClearMainInventory()
	for i in range(unique_foods.size()):
		player.GiveItem(str(unique_foods[i]), 3)
	# Directly select its hotbar slot if in first row; otherwise swap via inventory API.
	if bbq_slot >= 10:
		player.Inventory.SwapSlots(bbq_slot, 0)
		bbq_slot = 0
	player.SelectHotbarSlot(bbq_slot)
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await process_frame
	var remaining := float(player.GetBuffRemainingTime("WellFed3"))
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var time_label: Label = icon.find_child("Time", true, false) as Label if icon != null else null
	var icon_path := ""
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		if icon_tex != null and icon_tex.texture != null:
			icon_path = str(icon_tex.texture.resource_path)
	await shot("02_well_fed3_buff_active")
	print("WellFed3 active=%s remaining=%.1f defense=%d->%d speed_ok=%s dmg=(%.3f,%.3f,%.3f,%.3f) crit=(%d,%d,%d) melee_spd=%.3f minion_kb=%.2f pick=%.2f icon=%s timer=%s" % [
		str(player.HasBuff("WellFed3")), remaining, base_def, int(player.EffectiveDefense),
		str(absf((float(player.EffectiveSpeed) - base_speed) - base_move * 0.40) < 0.01),
		float(player.MeleeDamageMultiplier), float(player.RangedDamageMultiplier),
		float(player.MagicDamageMultiplier), float(player.SummonDamageMultiplier),
		int(player.MeleeCritChance), int(player.RangedCritChance), int(player.MagicCritChance),
		float(player.MeleeSpeedMultiplier), float(player.MinionKnockbackBonus), float(player.PickSpeedMultiplier),
		icon_path, str(time_label.text if time_label != null else "")])
	var ok2 := bool(player.HasBuff("WellFed3")) and remaining > 1430.0 \
		and int(player.EffectiveDefense) == base_def + 4 \
		and absf((float(player.EffectiveSpeed) - base_speed) - base_move * 0.40) < 0.01 \
		and absf(float(player.MeleeDamageMultiplier) - (base_melee + 0.10)) < 0.0001 \
		and absf(float(player.RangedDamageMultiplier) - (base_ranged + 0.10)) < 0.0001 \
		and absf(float(player.MagicDamageMultiplier) - (base_magic + 0.10)) < 0.0001 \
		and absf(float(player.SummonDamageMultiplier) - (base_summon + 0.10)) < 0.0001 \
		and int(player.MeleeCritChance) == base_melee_crit + 4 \
		and int(player.RangedCritChance) == base_ranged_crit + 4 \
		and int(player.MagicCritChance) == base_magic_crit + 4 \
		and absf(float(player.MeleeSpeedMultiplier) - (base_melee_speed + 0.10)) < 0.0001 \
		and absf(float(player.MinionKnockbackBonus) - 1.0) < 0.0001 \
		and absf(float(player.PickSpeedMultiplier) - 0.85) < 0.0001 \
		and icon_path.ends_with("Buff_207.png") and int(ui.VisibleBuffSlotCount) == 1

	# 03: WellFed3 buff hover tooltip.
	var ok3 := false
	if icon != null:
		_push_motion(icon.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("03_well_fed3_buff_tooltip")
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		print("WellFed3 tooltip visible=%s text=%s" % [
			str(buff_tip != null and buff_tip.is_visible_in_tree()), buff_tip_text.replace("\n", " | ")])
		ok3 = buff_tip != null and buff_tip.is_visible_in_tree() \
			and buff_tip_text.contains(_tr("Game.BuffName.WellFed3")) \
			and buff_tip_text.contains(_tr("Game.BuffDescription.WellFed3"))

	player.RemoveBuff("WellFed3")
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	print("Well Fed food catalog showcase complete: catalog=%s wellfed3=%s tooltip=%s" % [str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
