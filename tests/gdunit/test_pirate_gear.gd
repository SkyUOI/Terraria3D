class_name TestPirateGear
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20D Pirate drop item mechanics (vanilla 1.4.8.5):
# - Coin Gun (905): AmmoID.Coin from coin slots; Projectile 158/159/160/161 with
#   25/50/100/200 damage and shootSpeed 10+1..4; no projectile with no coins.
# - Pirate Staff (2584): summons 15-frame Projectile 393/394/395 pirate minions (40 damage).
# - Cutlass (672): vanilla 16-tick use time / 53 damage broadsword.
# - Dead Cells Barrel Launcher (5460): Projectile 1023, 100 damage, 11 px/tick, 180-tick
#   lifetime, bouncing with 1.33x damage after bounce, 192px (6m diameter) explosion.
# - The Black Spot mount (4792): Extra_166 10-frame spritesheet, PirateShip mount 44 hover
#   flight (320-tick budget), no item consumption, toggle on/off.
# - Accessories: Lucky Coin 1/5 coin drop table (1-10 coins, 1/10 silver, 1/100 gold),
#   Discount Card 20% shop discount, Gold Ring +350px coin pickup range.

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _group_nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id and not node.is_queued_for_deletion():
			total += int(node.Amount)
	return total

func _find_projectile_named(node_name: String, group: String = "ranged_projectile") -> Node:
	for node in _group_nodes(group):
		if str(node.name) == node_name:
			return node
	return null

func _build_platform(world: Node, center_world: Vector3) -> Vector3:
	var terrain = world.Terrain
	var local = terrain.to_local(center_world)
	var center := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			tool.set_voxel(Vector3i(center.x + dx, center.y, center.z + dz), stone)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var top: Vector3 = terrain.to_global(Vector3(center.x + 0.5, center.y + 0.5, center.z + 0.5)) + Vector3.UP * 0.25
	return top

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if not is_instance_valid(npc):
			continue
		npc.global_position = far
		npc.HomePosition = far
		npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _emit_named(ui: Control, node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String) -> bool:
	await _close_ui(ui)
	_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	if not await _emit_named(ui, "Shop"):
		return false
	return bool(ui.ShopOpen)

func test_coin_gun_coin_ammo_projectiles_and_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("ranged_projectile")
	await _clear_group("dropped_item")
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.set_physics_process(false)
	# Before equipping Lucky Coin, coin drops are unavailable.
	assert_bool(player.DropLuckyCoinForTest(player.global_position, false, false, 5)).is_false()
	player.GiveItem("CoinGun", 1)
	assert_bool(player.SelectItemById("CoinGun")).override_failure_message("CoinGun missing").is_true()
	assert_int(int(player.TotalCopperCoins)).is_equal(0)

	# No coin ammo -> no projectile (Coin Gun never falls back to melee).
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(_group_nodes("ranged_projectile").size()).override_failure_message(
		"Coin Gun without coins should not fire").is_equal(0)

	# Vanilla coin ammo: 25/50/100/200 damage, Projectile_158..161, speed 10+1..4 px/tick.
	var tiers := [
		[1, "Projectile_158", 25, 1.0],
		[100, "Projectile_159", 50, 2.0],
		[10000, "Projectile_160", 100,3.0],
		[1000000, "Projectile_161", 200, 4.0],
	]
	for tier in tiers:
		player.SetCoinPurseCopper(int(tier[0]))
		assert_int(int(player.TotalCopperCoins)).is_equal(int(tier[0]))
		player.SelectItemById("CoinGun")
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.TotalCopperCoins)).override_failure_message(
			"Coin Gun should consume one coin for %s" % str(tier[1])).is_equal(0)
		var proj = _find_projectile_named("CoinGunShot")
		assert_object(proj).override_failure_message(
			"Coin Gun did not spawn projectile for %s" % str(tier[1])).is_not_null()
		if proj != null:
			assert_str(str(proj.SpriteName)).override_failure_message(
				"Coin Gun projectile sprite mismatch").is_equal(str(tier[1]))
			assert_int(int(proj.Damage)).override_failure_message(
				"Coin Gun damage mismatch for %s" % str(tier[1])).is_equal(int(tier[2]))
			var expected_speed: float = (10.0 + float(tier[3])) / 16.0 * 0.5 * 60.0
			assert_bool(absf(proj.Velocity.length() - expected_speed) < 0.25).override_failure_message(
				"Coin Gun speed mismatch for %s (got %.2f expected %.2f)" % [
					str(tier[1]), proj.Velocity.length(), expected_speed]).is_true()
			assert_bool(absf(float(proj.Knockback) - 2.0) < 0.001).is_true()
			proj.queue_free()
		await get_tree().process_frame

	# Actual projectile hit: a Gold Coin shot (100 damage) hits a defense-0 Pirate Deckhand.
	player.global_position += Vector3(0.0, 10.0, 0.0)
	await get_tree().physics_frame
	var cam := get_tree().root.get_camera_3d()
	var forward: Vector3 = -cam.global_basis.z.normalized()
	var enemy_pos: Vector3 = cam.global_position + forward * 4.5 - Vector3.UP * 0.7
	var enemy = world.WorldEvents.SpawnPirateEnemyForTest(212, enemy_pos)
	assert_object(enemy).override_failure_message("Could not spawn Deckhand target").is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = enemy_pos
		enemy.Health.MaxHealth = 5000
		enemy.Health.CurrentHealth = 5000
		enemy.Health.Defense = 0
		var before: int = int(enemy.Health.CurrentHealth)
		player.ClearMainInventory()
		player.GiveItem("CoinGun", 1)
		player.SelectItemById("CoinGun")
		player.SetCoinPurseCopper(10000) # one Gold Coin -> 100 damage
		player.UseSelectedItem()
		var deadline := Engine.get_physics_frames() + 180
		while Engine.get_physics_frames() < deadline and int(enemy.Health.CurrentHealth) >= before:
			await get_tree().physics_frame
		assert_int(before - int(enemy.Health.CurrentHealth)).override_failure_message(
			"Gold Coin shot should deal 100 damage to defense-0 target").is_equal(100)
	await Helper.dispose_world(self, world)

func test_pirate_staff_minions_and_cutlass_use_time() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("summon_minion")
	player.ClearMainInventory()
	player.GiveItem("PirateStaff", 1)
	assert_bool(player.SelectItemById("PirateStaff")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var minions := _group_nodes("summon_minion")
	assert_int(minions.size()).is_equal(1)
	if minions.size() == 1:
		var m = minions[0]
		assert_str(str(m.MinionKind)).is_equal("Pirate")
		assert_str(str(m.ActiveSpriteName)).override_failure_message(
			"First pirate minion should use Projectile_393").is_equal("Projectile_393")
		assert_int(int(m.BaseDamage)).override_failure_message(
			"Pirate Staff minion damage should be 40").is_equal(40)
		var sprite = m.get_node_or_null("PirateMinionSprite")
		assert_object(sprite).override_failure_message("Missing PirateMinionSprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_393")
			assert_int(int(sprite.TotalFrames)).is_equal(15)
			assert_int(int(sprite.SheetRows)).is_equal(15)
			assert_bool(bool(sprite.AlwaysAnimate)).is_true()
	assert_bool(float(player.UseCooldownRemaining) > 0.5).override_failure_message(
		"Pirate Staff should use vanilla 36-tick (0.6s) use time").is_true()

	# Three casts produce the three vanilla Projectile 393/394/395 variants; cap stays 3.
	player.UseSelectedItem()
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	minions = _group_nodes("summon_minion")
	assert_int(minions.size()).is_equal(3)
	var variants := {}
	for m in minions:
		variants[str(m.ActiveSpriteName)] = true
	for sprite_name in ["Projectile_393", "Projectile_394", "Projectile_395"]:
		assert_bool(variants.has(sprite_name)).override_failure_message(
			"Pirate Staff missing minion variant " + sprite_name).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(_group_nodes("summon_minion").size()).is_equal(3)

	# Cutlass: 53 damage, 16-tick (0.2667s) use time.
	player.ClearMainInventory()
	player.GiveItem("Cutlass", 1)
	player.SelectItemById("Cutlass")
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(53)
	player.UseSelectedItem()
	assert_bool(absf(float(player.UseCooldownRemaining) - 16.0 / 60.0) < 0.03).override_failure_message(
		"Cutlass cooldown should be 16 ticks, got %.3f" % float(player.UseCooldownRemaining)).is_true()
	await Helper.dispose_world(self, world)

func test_dead_cells_barrel_launcher_bounce_and_explosion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_group("ranged_projectile")
	await _clear_group("dead_cells_barrel")
	player.set_physics_process(false)

	player.ClearMainInventory()
	player.GiveItem("DeadCellsBarrelLauncher", 1)
	assert_bool(player.SelectItemById("DeadCellsBarrelLauncher")).is_true()
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(100)
	player.UseSelectedItem()
	await get_tree().process_frame
	var shot = _find_projectile_named("BarrelLauncherShot", "dead_cells_barrel")
	assert_object(shot).override_failure_message(
		"Dead Cells Barrel Launcher did not fire Projectile 1023").is_not_null()
	if shot != null:
		assert_str(str(shot.SpriteName)).is_equal("Projectile_1023")
		assert_int(int(shot.Damage)).is_equal(100)
		assert_bool(bool(shot.Bounced)).is_false()
		assert_int(int(shot.EffectiveDamage)).is_equal(100)
		assert_bool(absf(shot.Velocity.length() - 20.625) < 0.25).override_failure_message(
			"Barrel launch speed should be 11 px/tick = 20.625 units/s, got %.2f" % shot.Velocity.length()).is_true()
		shot.queue_free()
	await get_tree().process_frame

	# Fall onto a stone platform: barrel bounces, 1.33x damage becomes 133, then explodes.
	var platform_top: Vector3 = await _build_platform(world, player.global_position + Vector3(0.0, 2.0, 0.0))
	var barrel = load("res://src/items/BarrelProjectile.cs").new()
	barrel.OwnerPlayer = player
	barrel.Damage = 100
	barrel.Knockback = 8.0
	barrel.Velocity = Vector3(0.0, -12.0, 0.0)
	world.add_child(barrel)
	barrel.global_position = platform_top + Vector3(0.0, 1.2, 0.0)
	var bounce_deadline := Engine.get_physics_frames() + 150
	while Engine.get_physics_frames() < bounce_deadline and not bool(barrel.Bounced):
		await get_tree().physics_frame
	assert_bool(bool(barrel.Bounced)).override_failure_message(
		"Projectile 1023 barrel should bounce off terrain").is_true()
	assert_int(int(barrel.BounceCount)).is_greater_equal(1)
	assert_int(int(barrel.EffectiveDamage)).override_failure_message(
		"Bounced barrel damage should be 100 * 1.33 = 133").is_equal(133)
	assert_float(float(barrel.RemainingLifetimeTicks)).is_greater(0.0)

	var enemy_pos: Vector3 = barrel.global_position + Vector3(0.5, 0.0, 0.0)
	var enemy = world.WorldEvents.SpawnPirateEnemyForTest(212, enemy_pos)
	assert_object(enemy).is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = enemy_pos
		enemy.Health.MaxHealth = 5000
		enemy.Health.CurrentHealth = 5000
		enemy.Health.Defense = 0
		var before: int = int(enemy.Health.CurrentHealth)
		barrel.Detonate()
		await get_tree().process_frame
		assert_bool(bool(barrel.HasExploded)).is_true()
		assert_bool(bool(barrel.HasExplosionVisual)).is_true()
		assert_int(int(barrel.HitCount)).is_greater_equal(1)
		assert_int(before - int(enemy.Health.CurrentHealth)).override_failure_message(
			"Bounced barrel explosion should deal 133 ranged damage").is_equal(133)
		# Fresh un-bounced barrel explosion deals the base 100 damage to a fresh target.
		enemy.queue_free()
		await get_tree().process_frame
		var enemy2 = world.WorldEvents.SpawnPirateEnemyForTest(212, enemy_pos)
		assert_object(enemy2).is_not_null()
		if enemy2 != null:
			enemy2.set_physics_process(false)
			enemy2.global_position = enemy_pos
			enemy2.Health.MaxHealth = 5000
			enemy2.Health.CurrentHealth = 5000
			enemy2.Health.Defense = 0
			var before2: int = int(enemy2.Health.CurrentHealth)
			var barrel2 = load("res://src/items/BarrelProjectile.cs").new()
			barrel2.OwnerPlayer = player
			barrel2.Damage = 100
			barrel2.Knockback = 8.0
			world.add_child(barrel2)
			barrel2.global_position = enemy2.global_position + Vector3(0.4, 0.4, 0.0)
			await get_tree().process_frame
			assert_bool(bool(barrel2.Bounced)).is_false()
			barrel2.Detonate()
			await get_tree().process_frame
			assert_int(before2 - int(enemy2.Health.CurrentHealth)).override_failure_message(
				"Un-bounced barrel explosion should deal 100 ranged damage").is_equal(100)
			barrel2.queue_free()
	await Helper.dispose_world(self, world)

func test_the_black_spot_mount_sprite_and_hover_flight() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	player.ClearMainInventory()
	player.GiveItem("PirateShipMountItem", 1)
	assert_bool(player.SelectItemById("PirateShipMountItem")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_int(player.CountInventoryItem("PirateShipMountItem")).override_failure_message(
		"Mount items are not consumed").is_equal(1)
	assert_bool(bool(player.SpecialEquip.IsMounted)).override_failure_message(
		"Using The Black Spot should mount the Pirate Ship").is_true()
	assert_str(str(player.SpecialEquip.ActiveMountKind)).is_equal("PirateShip")
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_true()
	assert_bool(bool(player.SpecialEquip.PirateShipMountVisible)).override_failure_message(
		"Pirate Ship mount sprite should be visible while mounted").is_true()
	assert_str(str(player.SpecialEquip.PirateShipMountSpriteName)).override_failure_message(
		"The Black Spot should use vanilla Extra_166 sheet").is_equal("Extra_166")
	assert_int(int(player.SpecialEquip.PirateShipMountFrameCount)).is_equal(10)
	assert_bool(absf(float(player.SpecialEquip.PirateShipFlightTicks) - 320.0) < 0.01).is_true()
	var sprite = player.SpecialEquip.get_node_or_null("PirateShipMount")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Extra_166")
		assert_int(int(sprite.TotalFrames)).is_equal(10)
		assert_bool(bool(sprite.AlwaysAnimate)).is_true()

	# Mount 44 hover flight: holding jump consumes fuel and thrusts; ground refills it.
	assert_bool(player.SpecialEquip.UpdatePirateShipFlight(1.0 / 60.0, false, true)).is_true()
	assert_bool(bool(player.SpecialEquip.PirateShipThrusting)).is_true()
	assert_bool(absf(float(player.SpecialEquip.PirateShipFlightTicks) - 319.0) < 0.01).is_true()
	assert_bool(player.SpecialEquip.UpdatePirateShipFlight(1.0 / 60.0, false, false)).is_false()
	assert_bool(bool(player.SpecialEquip.PirateShipThrusting)).is_false()
	assert_bool(absf(float(player.SpecialEquip.PirateShipFlightTicks) - 319.0) < 0.01).is_true()
	assert_bool(player.SpecialEquip.UpdatePirateShipFlight(1.0 / 60.0, true, false)).is_false()
	assert_bool(absf(float(player.SpecialEquip.PirateShipFlightTicks) - 320.0) < 0.01).is_true()
	for _i in range(320):
		player.SpecialEquip.UpdatePirateShipFlight(1.0 / 60.0, false, true)
	assert_bool(float(player.SpecialEquip.PirateShipFlightTicks) <= 0.01).is_true()
	assert_bool(player.SpecialEquip.UpdatePirateShipFlight(1.0 / 60.0, false, true)).override_failure_message(
		"Exhausted Pirate Ship flight should stop thrusting").is_false()

	# Dismount hides the sprite and clears the flying mount state.
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_false()
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_false()
	assert_bool(bool(player.SpecialEquip.PirateShipMountVisible)).is_false()
	await Helper.dispose_world(self, world)

func test_lucky_coin_discount_card_and_gold_ring_accessories() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _clear_group("dropped_item")

	# Baseline coin pickup radius without Gold Ring is 1.5 m.
	var baseline_coin = world.SpawnManager.SpawnDroppedItem("CopperCoin", 5, player.global_position + Vector3(2.0, 1.0, 0.0))
	assert_object(baseline_coin).is_not_null()
	if baseline_coin != null:
		assert_bool(absf(float(baseline_coin.PickupRadius) - 1.5) < 0.01).is_true()
		baseline_coin.queue_free()
	await _clear_group("dropped_item")

	# Lucky Coin (855): extra coin drop table.
	player.GiveItem("LuckyCoin", 1)
	assert_bool(player.EquipAccessory("LuckyCoin")).is_true()
	assert_bool(bool(player.HasLuckyCoinEquipped)).is_true()
	assert_bool(player.DropLuckyCoinForTest(player.global_position, false, false, 5)).is_true()
	assert_int(_count_dropped("CopperCoin")).is_equal(5)
	await _clear_group("dropped_item")
	assert_bool(player.DropLuckyCoinForTest(player.global_position, true, false, 3)).is_true()
	assert_int(_count_dropped("SilverCoin")).is_equal(3)
	await _clear_group("dropped_item")
	assert_bool(player.DropLuckyCoinForTest(player.global_position, false, true, 99)).is_true()
	assert_int(_count_dropped("GoldCoin")).override_failure_message(
		"Lucky Coin stack should clamp to vanilla 1-10").is_equal(10)
	await _clear_group("dropped_item")

	# Gold Ring (3033): +350 px (10.9375 m) coin grab range; non-coin drops unchanged.
	player.GiveItem("GoldRing", 1)
	assert_bool(player.EquipAccessory("GoldRing")).is_true()
	assert_bool(bool(player.HasGoldRingEquipped)).is_true()
	var ring_coin = world.SpawnManager.SpawnDroppedItem("CopperCoin", 1, player.global_position + Vector3(2.0, 1.0, 0.0))
	var non_coin = world.SpawnManager.SpawnDroppedItem("Torch", 1, player.global_position + Vector3(2.0, 1.0, 0.0))
	assert_object(ring_coin).is_not_null()
	assert_object(non_coin).is_not_null()
	if ring_coin != null:
		assert_bool(absf(float(ring_coin.PickupRadius) - (1.5 + 350.0 * 0.03125)) < 0.01).override_failure_message(
			"Gold Ring should add vanilla 350px coin grab range, got %.3f" % float(ring_coin.PickupRadius)).is_true()
		ring_coin.queue_free()
	if non_coin != null:
		assert_bool(absf(float(non_coin.PickupRadius) - 1.5) < 0.01).is_true()
		non_coin.queue_free()
	await _clear_group("dropped_item")

	# Discount Card (854): shop buying prices * 0.8.
	var opened: bool = await _open_shop(ui, player, "Merchant")
	assert_bool(opened).override_failure_message("Could not open Merchant shop").is_true()
	if opened:
		var base_price: int = int(ui.ShopPriceAt(3))
		assert_int(base_price).is_greater(0)
		await _close_ui(ui)
		player.GiveItem("DiscountCard", 1)
		assert_bool(player.EquipAccessory("DiscountCard")).is_true()
		assert_bool(bool(player.HasDiscountCardEquipped)).is_true()
		opened = await _open_shop(ui, player, "Merchant")
		assert_bool(opened).is_true()
		if opened:
			var discounted: int = int(ui.ShopPriceAt(3))
			var expected: int = maxi(1, roundi(base_price * 0.8))
			assert_int(discounted).override_failure_message(
				"Discount Card should apply 20%% discount (%d -> %d expected %d)" % [
					base_price, discounted, expected]).is_equal(expected)
	await Helper.dispose_world(self, world)
