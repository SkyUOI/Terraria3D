extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-SEASONAL-PICKUP-CANDIES:
# 01: Halloween season Heart/Star spawns become CandyApple / SoulCake; inventory + tooltip.
# 02: Christmas season Heart/Star spawns become CandyCane / SugarPlum; inventory + tooltip.
# 03: Both seasons active yields both variants across rolls; all four candies in inventory.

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

func _spawn_drop(item_id: String) -> String:
	var pos: Vector3 = player.global_position + Vector3(2.0, 1.0, 2.0)
	var drop = world.SpawnManager.SpawnDroppedItem(item_id, 1, pos)
	return str(drop.ItemId) if drop != null else "<null>"

func _clear_drops() -> void:
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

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
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	# Off-season: Heart/Star remain vanilla pickups.
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	await _clear_drops()
	var plain_heart: String = _spawn_drop("Heart")
	var plain_star: String = _spawn_drop("Star")
	var plain_ok: bool = plain_heart == "Heart" and plain_star == "Star"

	# Halloween: CandyApple + SoulCake.
	world.HalloweenSeasonOverrideForTest = 1
	world.XMasSeasonOverrideForTest = 0
	await _clear_drops()
	var halloween_heart: String = _spawn_drop("Heart")
	var halloween_star: String = _spawn_drop("Star")
	var halloween_ok: bool = halloween_heart == "CandyApple" and halloween_star == "SoulCake"

	# Christmas: CandyCane + SugarPlum.
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 1
	await _clear_drops()
	var xmas_heart: String = _spawn_drop("Heart")
	var xmas_star: String = _spawn_drop("Star")
	var xmas_ok: bool = xmas_heart == "CandyCane" and xmas_star == "SugarPlum"

	# Both seasons: both variants appear for Heart and Star.
	world.HalloweenSeasonOverrideForTest = 1
	world.XMasSeasonOverrideForTest = 1
	await _clear_drops()
	seed(20261224)
	var mixed_hearts := {}
	var mixed_stars := {}
	for _i in range(24):
		mixed_hearts[_spawn_drop("Heart")] = true
		mixed_stars[_spawn_drop("Star")] = true
		await _clear_drops()
	var mixed_ok: bool = mixed_hearts.has("CandyApple") and mixed_hearts.has("CandyCane") \
		and mixed_stars.has("SoulCake") and mixed_stars.has("SugarPlum")

	# Visuals: inventory shows the vanilla candies with localized names/tooltips.
	player.ClearMainInventory()
	for item_id in ["CandyApple", "SoulCake", "CandyCane", "SugarPlum"]:
		player.GiveItem(item_id, 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame

	world.HalloweenSeasonOverrideForTest = 1
	world.XMasSeasonOverrideForTest = 0
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("01_halloween_candy_pickups")

	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 1
	await _hover_control(ui.find_child("InvSlot_3", true, false))
	await shot("02_christmas_candy_pickups")

	world.HalloweenSeasonOverrideForTest = 1
	world.XMasSeasonOverrideForTest = 1
	await _hover_control(ui.find_child("InvSlot_2", true, false))
	await shot("03_both_seasons_candy_inventory")

	var tip = ui.find_child("Tooltip", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	print("Seasonal pickup candy showcase complete: plain=%s/%s halloween=%s/%s xmas=%s/%s mixed=%s tip=%s" % [
		plain_heart, plain_star, halloween_heart, halloween_star,
		xmas_heart, xmas_star, str(mixed_ok), str(tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if plain_ok and halloween_ok and xmas_ok and mixed_ok and tip_ok else 1)
