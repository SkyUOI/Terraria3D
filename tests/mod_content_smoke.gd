extends SceneTree

# Regression for the modular built-in mod content pipeline: representative items from
# every item module, block metadata, buffs and mod-registered crafting recipes must
# survive splitting TerrariaMod into focused content modules.

var scene: Node
var player: CharacterBody3D
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 30000:
		fail("Timed out waiting for player settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("MOD_CONTENT_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("MOD_CONTENT_FAIL: " + reason)
	quit(1)

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)

	# Core materials/blocks/stations, equipment, starter, town and boss item modules.
	var item_ids := [
		"Gel", "MythrilOre", "WorkBench", "GoldBar",
		"VortexBreastplate", "CopperHelmet", "GoldBow", "MoltenPickaxe", "Meowmere",
		"Torch", "SuspiciousLookingEye", "WoodenSword", "LesserHealingPotion", "WoodenArrow", "MagicMirror",
		"Bomb", "RedDye", "TeleportationPylonPurity",
		"BloodySpine", "CelestialSigil", "LunarBar", "LunarCraftingStation",
		"MoonLordBossBag", "MoonLordMasterTrophy", "MoonLordPetItem",
	]
	for item_id in item_ids:
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		check(player.CountInventoryItem(item_id) == 1, "Item module did not register " + item_id)

	# Block metadata module.
	for block_id in ["Stone", "MythrilOre", "TitaniumOre", "WoodPlatform", "ShimmerBlock"]:
		check(scene.GetBlockModel(block_id) > 0, "Block metadata missing for " + block_id)

	# Buff definitions module.
	player.ApplyBuff("Regeneration", 60.0)
	check(player.HasBuff("Regeneration"), "Buff module did not register Regeneration")
	player.RemoveBuff("Regeneration")
	player.ApplyBuff("Poisoned", 10.0)
	check(player.HasBuff("Poisoned"), "Buff module did not register Poisoned")
	player.RemoveBuff("Poisoned")

	# Recipes are registered through Mod.AddRecipe and resolved by CraftingSystem.
	player.ClearMainInventory()
	player.GiveItem("Wood", 1)
	player.GiveItem("Gel", 1)
	check(player.CraftItem("Torch"), "Mod-registered recipe failed: Torch")
	check(player.CountInventoryItem("Torch") == 3, "Torch recipe output mismatch")
	player.ClearMainInventory()
	player.GiveItem("FragmentVortex", 10)
	player.GiveItem("LunarBar", 8)
	check(player.CraftItem("VortexHelmet"), "Mod-registered recipe failed: VortexHelmet")
	check(player.CountInventoryItem("VortexHelmet") == 1, "VortexHelmet recipe output mismatch")

	if not failed:
		print("Modular built-in mod content modules, blocks, buffs and recipes passed!")
	if scene != null:
		scene.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
