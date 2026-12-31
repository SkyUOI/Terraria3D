extends SceneTree

# Temporary rendered smoke for Round 4 chat parity: Scrying Orb message, /rps emote
# bubble, and golf cup scoring line with the placed GolfCup / GolfTee models.

var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.24).timeout
	await RenderingServer.frame_post_draw
	check(root.get_texture().get_image().save_png(output.path_join(file + ".png")) == OK, file)

func check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("Chat round4 smoke failed: " + message)

func _place_item(item_id: String, cell: Vector3i) -> bool:
	if player.CountInventoryItem(item_id) < 1:
		player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func _find_furniture(furniture_id: String) -> Node3D:
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == furniture_id:
			return node
	return null

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	ui = scene.get_node("MainGameUI")
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	await create_timer(0.35).timeout
	player.set_physics_process(false)
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.SetRain(false)

	# 1. Scrying Orb singleplayer message line.
	ui.ClearChatMonitor()
	player.ClearMainInventory()
	player.GiveItem("ScryingOrb", 1)
	check(player.SelectItemById("ScryingOrb"), "select ScryingOrb")
	player.ScryingOrbAnyoneOverrideForTest = 0
	player.ResetItemUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	await process_frame
	check(int(ui.StatusFeedCount) == 1, "Scrying Orb chat line")
	await shot("01_scrying_orb_line")

	# 2. /rps vanilla emote bubble (no chat line).
	ui.ClearChatMonitor()
	check(bool(ui.ExecuteCommand("/rps")), "/rps command")
	check(int(ui.StatusFeedCount) == 0, "/rps no chat line")
	var emote_id := int(ui.PlayerEmoteIdForTest)
	check(emote_id == 36 or emote_id == 37 or emote_id == 38, "/rps emote id")
	await create_timer(0.18).timeout
	await shot("02_rps_emote")

	# 2b. Vanilla /emoji command (localized EmojiName, no chat line).
	ui.ClearChatMonitor()
	var heart_name := str(TranslationServer.translate("Game.EmojiName.EmotionLove"))
	check(bool(ui.ExecuteCommand("/emoji %s" % heart_name)), "/emoji command")
	check(int(ui.PlayerEmoteIdForTest) == 0, "/emoji heart emote id")
	check(int(ui.ChatHistoryCount) == 0, "/emoji no chat line")
	await create_timer(0.18).timeout
	await shot("02b_emoji_command")

	# 3. Golf Cup hole-in-one scoring line + visible GolfCup/GolfBall.
	var terrain = scene.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = int(scene.GetBlockModel("Stone"))
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	for x in range(base.x - 6, base.x + 7):
		for z in range(base.z - 6, base.z + 7):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await create_timer(0.4).timeout
	await physics_frame
	await process_frame
	player.ClearMainInventory()
	check(_place_item("GolfCup", base + Vector3i(1, 1, 1)), "place GolfCup")
	check(_place_item("GolfTee", base + Vector3i(-1, 1, 0)), "place GolfTee")
	await process_frame
	await process_frame
	var cup := _find_furniture("GolfCup")
	check(cup != null, "GolfCup node")
	player.ResetItemUseCooldownForTest()
	player.GiveItem("GolfBall", 2)
	check(player.SelectItemById("GolfBall"), "select GolfBall")
	player.UseSelectedItem()
	var ball: Node = null
	for node in get_nodes_in_group("golf_ball_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			ball = node
			break
	check(ball != null, "golf ball projectile")
	if ball != null:
		check(bool(ball.OnTee), "ball on tee")
		player.ResetItemUseCooldownForTest()
		player.ClearMainInventory()
		player.GiveItem("GolfClubIron", 1)
		check(player.SelectItemById("GolfClubIron"), "select golf club")
		player.UseSelectedItem()
		ui.ClearChatMonitor()
		check(bool(ball.SinkIntoNearestCupForTest(scene)), "sink golf ball")
		await process_frame
		check(int(ui.StatusFeedCount) == 1, "golf cup chat line")
	if cup != null:
		var cam := root.get_camera_3d()
		if cam != null:
			cam.look_at(cup.global_position + Vector3(0.0, 0.25, 0.0))
	await create_timer(0.35).timeout
	await shot("03_golf_cup_chat")

	# 4. Vanilla /help list (12 ChatCommandDescription lines, newest 10 visible when closed).
	ui.ClearChatMonitor()
	check(bool(ui.ExecuteCommand("/help")), "/help command")
	check(int(ui.ChatHistoryCount) == 12, "/help 12 vanilla lines")
	await create_timer(0.25).timeout
	await shot("04_vanilla_help")

	if not failed:
		print("CHAT_ROUND4_SMOKE_PASSED")
	quit(1 if failed else 0)
