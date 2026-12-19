extends SceneTree

# Verifies full Terraria progression loop:
# Smelt IronOre -> IronBar -> Craft Iron Armor set + IronBroadsword ->
# Equip Iron Armor (defense = 7) -> QuickHeal potion -> DroppedItem pickup.

var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func run_checks():
	# 1. Smelt IronOre (204) -> 68 IronBars (enough for full Iron Armor 60 + IronBroadsword 8)
	player.GiveItem("IronOre", 204)
	for i in range(68):
		if not player.CraftItem("IronBar"):
			return fail("Failed to smelt IronBar #%d." % i)

	if player.CountInventoryItem("IronBar") != 68:
		return fail("Expected 68 IronBar after smelting.")

	# 2. Craft full Iron Armor set + IronBroadsword
	for item_id in ["IronHelmet", "IronChainmail", "IronGreaves", "IronBroadsword"]:
		if not player.CraftItem(item_id):
			return fail("Failed to craft %s." % item_id)

	# 3. Equip full Iron Armor set and verify vanilla defense = 2 + 3 + 2 + 2 (set bonus) = 9
	player.EquipSelectedArmor("IronHelmet")
	player.EquipSelectedArmor("IronChainmail")
	player.EquipSelectedArmor("IronGreaves")
	if player.EffectiveDefense != 9:
		return fail("Expected EffectiveDefense == 9 with full Iron Armor + set bonus, got %d." % player.EffectiveDefense)

	# 4. Craft LesserHealingPotion, take damage, and verify H-key QuickHeal
	player.GiveItem("Mushroom", 1)
	player.GiveItem("Gel", 2)
	player.GiveItem("Bottle", 2)
	if not player.CraftItem("LesserHealingPotion"):
		return fail("Failed to craft LesserHealingPotion.")

	player.TakeDamage(60, Vector3.ZERO, 0.0, 0)
	var hp_after_hit: int = player.Health
	if hp_after_hit >= 100:
		return fail("Expected player HP to drop after taking damage.")
	if not player.QuickHeal():
		return fail("QuickHeal failed despite having LesserHealingPotion.")
	if player.Health <= hp_after_hit:
		return fail("Expected player HP to increase after QuickHeal.")

	# 5. Spawn a DroppedItem with vanilla icon and verify pickup
	var drop_scene: PackedScene = load("res://src/items/dropped_item.tscn")
	var drop = drop_scene.instantiate()
	drop.ItemId = "GoldOre"
	drop.Amount = 5
	drop.PickupDelay = 0.0
	drop.Target = player
	drop.position = player.global_position + Vector3(0.4, 0.2, 0.0)
	current_scene.add_child(drop)
	await process_frame
	await process_frame
	if player.CountInventoryItem("GoldOre") < 5:
		return fail("Expected DroppedItem GoldOre x5 to be picked up by player.")

	# 6. Place a 3D Torch and verify PlacedTorch node exists
	player.GiveItem("Torch", 2)
	if not player.SelectItemById("Torch"):
		return fail("Could not find Torch in hotbar.")
	if not player.PlaceSelectedBlockAt(Vector3i(2, 51, -2)):
		return fail("PlaceSelectedBlockAt returned false for Torch.")
	if get_nodes_in_group("placed_torch").size() < 1:
		return fail("Expected PlacedTorch node in placed_torch group after placing Torch.")

	# 7. Craft vanilla GoldCrown then SlimeCrown and summon KingSlime Boss
	player.GiveItem("GoldBar", 5)
	player.GiveItem("Ruby", 1)
	if not player.CraftItem("GoldCrown"):
		return fail("Failed to craft GoldCrown from 5 GoldBar + Ruby.")
	player.GiveItem("Gel", 20)
	if not player.CraftItem("SlimeCrown"):
		return fail("Failed to craft SlimeCrown.")
	if not player.SelectItemById("SlimeCrown"):
		return fail("Could not find SlimeCrown in hotbar.")
	player.UseSelectedItem()
	await process_frame
	if get_nodes_in_group("boss").size() < 1:
		return fail("Failed to summon KingSlime using SlimeCrown.")

	# 8. Craft WoodenBow + WoodenArrow and fire a 3D parabolic arrow projectile
	player.GiveItem("Wood", 11)
	player.GiveItem("StoneBlock", 1)
	if not player.CraftItem("WoodenBow") or not player.CraftItem("WoodenArrow"):
		return fail("Failed to craft WoodenBow or WoodenArrow.")
	var arrows_before: int = player.CountInventoryItem("WoodenArrow")
	if not player.SelectItemById("WoodenBow"):
		return fail("WoodenBow not found in hotbar.")
	player.UseSelectedItem()
	await process_frame
	if player.CountInventoryItem("WoodenArrow") != arrows_before - 1:
		return fail("Expected 1 WoodenArrow consumed when firing WoodenBow.")
	if get_nodes_in_group("arrow_projectile").size() < 1:
		return fail("Expected ArrowProjectile node spawned on bow shot.")

	print("Progression loop (smelt, iron armor, defense, quick-heal, dropped item, 3D torch, King Slime, bow & arrow) passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(0)

func fail(reason: String):
	push_error("PROGRESSION_FAIL: " + reason)
	quit(1)
