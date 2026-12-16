extends SceneTree

func _initialize() -> void:
    run.call_deferred()

func run() -> void:
    var world = load("res://src/main.tscn").instantiate()
    root.add_child(world)
    current_scene = world
    var player = world.Player
    for i in 900:
        await physics_frame
        if player.is_on_floor():
            break
    var camera := Camera3D.new()
    world.add_child(camera)
    var center: Vector3 = player.global_position + Vector3(0, 0.9, -4)
    camera.global_position = center + Vector3(0,0.45,2.25)
    camera.look_at(center)
    camera.make_current()
    var light := OmniLight3D.new()
    world.add_child(light)
    light.global_position = center + Vector3(0,1,1)
    light.light_energy = 1.5
    var items := ["GoldCoin","Ruby","RedDye","RedPaint","Diamond","LifeHairDye"]
    var drops := []
    for i in items.size():
        var drop = load("res://src/items/dropped_item.tscn").instantiate()
        drop.ItemId = items[i]
        drop.freeze = true
        world.add_child(drop)
        drop.global_position = center + Vector3((i%3-1)*0.7,0.22-floor(i/3.0)*0.64,0)
        drops.append(drop)
    await create_timer(0.35).timeout
    await RenderingServer.frame_post_draw
    var output := OS.get_environment("SCREENSHOT_DIR")
    root.get_texture().get_image().save_png(output.path_join("drops.png"))
    for drop in drops:
        drop.queue_free()
    var before: int = player.CountInventoryItem("RedPaint")
    var pickup = world.SpawnManager.SpawnDroppedItem("RedPaint",3,player.global_position)
    if not pickup:
        push_error("RedPaint not registered")
        quit(1)
        return
    pickup.freeze = true
    await create_timer(1.15).timeout
    if is_instance_valid(pickup) or player.CountInventoryItem("RedPaint") != before+3:
        push_error("pickup failed")
        quit(1)
        return
    world.Network.ClientSpawnDrop(42, "RedPaint", 3, center)
    var proxy = world.get_node("NetDrop_42/DropVisual")
    if not (proxy.mesh is ArrayMesh and proxy.mesh.resource_name == "RedPaint"):
        push_error("wrong client mesh")
        quit(1)
        return
    world.Network.ClientRemoveDrop(42)
    for id in items:
        player.GiveItem(id, 1)
    world.get_node("MainGameUI").SetPlayerInventoryOpen(true)
    await create_timer(0.25).timeout
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(output.path_join("inventory.png"))
    print("drop pickup and client visual passed")
    world.queue_free()
    await create_timer(0.3).timeout
    quit()
