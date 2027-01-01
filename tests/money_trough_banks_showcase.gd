extends SceneTree

# Rendered Vulkan showcase for BANK-MONEYTROUGH-SHARED-BANKS:
# 01: Money Trough projectile (Projectile_525) floating over the four bank furniture pieces.
# 02: Piggy Bank shared 40-slot UI opened via Money Trough/bank view with coin stacks.
# 03: Void Vault shared bank UI showing a separate personal container/title.
# Run: bash scripts/capture-game.sh money-trough-banks tests/money_trough_banks_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.35) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func prepare_spot(base_x: int, base_y: int, base_z: int) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base_x - 2, base_x + 20):
		for y in range(base_y - 1, base_y + 7):
			for z in range(base_z - 1, base_z + 2):
				tool.set_voxel(Vector3i(x, y, z), stone if y == base_y - 1 else 0)

func place_item(item_id: String, anchor: Vector3i) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	player.SelectItemById(item_id)
	var ok: bool = player.PlaceSelectedBlockAt(anchor)
	if not ok:
		push_error("showcase placement failed: " + item_id)
		return null
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == item_id and node.VoxelPos == anchor:
			return node
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == item_id and node.VoxelPos == anchor:
			return node
	return null

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(600):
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
	player.set_physics_process(false)
	player.set_process(false)
	player.Health = 1000
	player.HealthMax = 1000
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetCoinPurseCopper(0)
	player.SetThirdPersonView(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(780.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui = world.get_node("MainGameUI")

	var base_local := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(2, 30, -2)
	prepare_spot(base_local.x, base_local.y, base_local.z)
	await process_frame
	var piggy = place_item("PiggyBank", base_local + Vector3i(1, 0, 0))
	var safe = place_item("Safe", base_local + Vector3i(5, 0, 0))
	var forge = place_item("DefendersForge", base_local + Vector3i(9, 0, 0))
	var vault = place_item("VoidVault", base_local + Vector3i(14, 0, 0))

	# Showcase camera framing the four shared-bank furniture pieces.
	var center: Vector3 = world.Terrain.to_global(Vector3(base_local.x + 7.5, base_local.y + 1.0, base_local.z + 0.5))
	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = world.Terrain.to_global(Vector3(base_local.x + 7.5, base_local.y + 4.0, base_local.z + 18.0))
	cam.look_at(center, Vector3.UP)
	cam.current = true
	await process_frame
	await process_frame

	# Money Trough projectile 525 floating above the bank row.
	var spec = player.SpecialEquip
	spec.set_physics_process(false)
	var trough_pos: Vector3 = world.Terrain.to_global(Vector3(base_local.x + 7.0, base_local.y + 2.15, base_local.z + 0.5))
	spec.SpawnMoneyTroughForTest(trough_pos, Vector3.ZERO, 10800)
	spec.AdvanceMoneyTroughTicksForTest(8)
	# Put items in the hotbar/inventory so the HUD reads as a real character.
	player.SetMainSlotForTest(0, "MoneyTrough", 1, 0)
	player.SetMainSlotForTest(1, "Torch", 42, 0)
	player.SetMainSlotForTest(2, "IronBar", 12, 0)
	player.SetMainSlotForTest(3, "GoldCoin", 30, 0)
	player.SelectItemById("MoneyTrough")
	ui.RefreshAllHud()
	await shot("01_money_trough_and_bank_furniture", 0.45)

	# Populate shared banks for UI screenshots.
	player.SetBankSlotForTest(-2, 0, "Torch", 64, 0)
	player.SetBankSlotForTest(-2, 1, "IronBar", 12, 0)
	player.SetBankSlotForTest(-2, 2, "GoldCoin", 37, 0)
	player.SetBankSlotForTest(-2, 3, "LesserHealingPotion", 9, 0)
	player.SetBankSlotForTest(-2, 4, "CopperPickaxe", 1, 0)
	player.SetBankSlotForTest(-2, 10, "WoodenArrow", 99, 0)
	player.SetBankSlotForTest(-2, 11, "Torch", 20, 0)
	player.SetBankSlotForTest(-5, 0, "VoidVault", 1, 0)
	player.SetBankSlotForTest(-5, 1, "Torch", 16, 0)
	player.SetBankSlotForTest(-5, 2, "PlatinumCoin", 5, 0)
	player.SetBankSlotForTest(-5, 3, "HealingPotion", 4, 0)
	ui.OpenBank(-2)
	await process_frame
	await process_frame
	await shot("02_piggy_bank_shared_ui", 0.35)
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	ui.OpenBank(-5)
	await process_frame
	await process_frame
	await shot("03_void_vault_shared_ui", 0.35)
	ui.SetPlayerInventoryOpen(false)
	print("Money Trough banks showcase complete: piggy=%s safe=%s forge=%s vault=%s" % [
		str(piggy != null), str(safe != null), str(forge != null), str(vault != null)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
