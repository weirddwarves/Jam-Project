extends Node
# PSX Skyboxes demo: a small low-poly scene rendered at 640x360 and upscaled with nearest filtering.
# Keys: Left/Right or Q/E = previous/next sky, A = animated sky on/off, Space = auto-cycle, mouse drag or Z/X = turn.
const PACK := "res://psx_skyboxes"
var ids: Array = []
var meta := {}
var idx := 0
var animated := false
var vp: SubViewport
var cam: Camera3D
var holder: Node3D
var label: Label
var world_env: WorldEnvironment
var sun: DirectionalLight3D
var auto := false
var timer := 0.0
var shot_list: Array = []
var container: SubViewportContainer
var props: Node3D
var pivot: Node3D
var ground_mi: MeshInstance3D

func _ready() -> void:
	var m = JSON.parse_string(FileAccess.get_file_as_string(PACK + "/manifest.json"))
	for s in m["skies"]:
		ids.append(s["id"]); meta[s["id"]] = s
	_build_ui()
	_build_world()
	var args := OS.get_cmdline_user_args()
	var i := args.find("--shots")
	if i >= 0:
		shot_list = JSON.parse_string(FileAccess.get_file_as_string(args[i + 1]))
		_run_shots(args[i + 2], args[i + 3] if args.size() > i + 3 else "4")
		return
	_view(0.0, 6.0)
	_set_sky(0)

func _build_ui() -> void:
	var c := SubViewportContainer.new()
	c.stretch = true
	container = c
	c.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	c.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(c)
	vp = SubViewport.new()
	vp.size = Vector2i(640, 360)
	vp.msaa_3d = Viewport.MSAA_DISABLED
	c.add_child(vp)
	label = Label.new()
	label.position = Vector2(12, 8)
	label.add_theme_color_override("font_color", Color.WHITE)
	label.add_theme_color_override("font_shadow_color", Color.BLACK)
	label.add_theme_constant_override("shadow_offset_x", 1)
	label.add_theme_constant_override("shadow_offset_y", 1)
	add_child(label)

var _mats := {}
const TEX := "res://psx_textures/"
# PSX material: nearest filter, per-vertex lighting, object-space triplanar so any box or prism tiles without UV work.
func _tm(tex: String, tile_m := 2.0, tint := Color.WHITE, alpha := false) -> StandardMaterial3D:
	var key := "%s|%s|%s|%s" % [tex, tile_m, tint, alpha]
	if _mats.has(key): return _mats[key]
	var m := StandardMaterial3D.new()
	m.albedo_texture = load(TEX + tex + "_128.png")
	m.albedo_color = tint
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS
	m.shading_mode = BaseMaterial3D.SHADING_MODE_PER_VERTEX
	m.roughness = 1.0
	if alpha:
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		m.alpha_scissor_threshold = 0.5
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
	else:
		m.uv1_triplanar = true
		m.uv1_scale = Vector3.ONE / tile_m
	_mats[key] = m
	return m

func _add(mesh: Mesh, mat: Material, pos: Vector3, rot_y := 0.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	mi.rotation_degrees.y = rot_y
	props.add_child(mi)
	return mi

func _box(size: Vector3, mat: Material, pos: Vector3, rot_y := 0.0) -> MeshInstance3D:
	var b := BoxMesh.new(); b.size = size
	return _add(b, mat, pos + Vector3(0, size.y / 2, 0), rot_y)

func _bar(a: Vector3, b: Vector3, t: float, mat: Material) -> void:
	var bm := BoxMesh.new(); bm.size = Vector3(t, t, a.distance_to(b))
	var mi := MeshInstance3D.new(); mi.mesh = bm; mi.material_override = mat
	props.add_child(mi)
	var up := Vector3.UP if abs((b - a).normalized().y) < 0.95 else Vector3.RIGHT
	mi.look_at_from_position((a + b) / 2, b, up)

func _quad(w: float, h: float, mat: Material, pos: Vector3, rot_y: float) -> void:
	var q := QuadMesh.new(); q.size = Vector2(w, h)
	_add(q, mat, pos, rot_y)

func _house(pos: Vector3, size: Vector3, wall: String, roof: String, face: int, door: String, win: String, rot := 0.0) -> void:
	var x := size.x / 2.0 * face
	_box(size, _tm(wall, 2.0), pos, rot)
	var pr := PrismMesh.new(); pr.size = Vector3(size.x + 0.7, size.x * 0.34, size.z + 0.7)
	_add(pr, _tm(roof, 1.6), pos + Vector3(0, size.y + pr.size.y / 2, 0), rot)
	var basis := Basis(Vector3.UP, deg_to_rad(rot))
	var yaw := (-90.0 if face > 0 else 90.0) + rot
	var dm := _tm(door, 1.0, Color.WHITE, true); dm.cull_mode = BaseMaterial3D.CULL_BACK
	var wm := _tm(win, 1.0, Color.WHITE, true); wm.cull_mode = BaseMaterial3D.CULL_BACK
	_quad(1.4, 2.4, dm, pos + basis * Vector3(x + 0.03 * face, 1.2, -size.z * 0.18), yaw)
	_quad(1.5, 1.4, wm, pos + basis * Vector3(x + 0.03 * face, size.y * 0.6, size.z * 0.25), yaw)
	_quad(1.5, 1.4, wm, pos + basis * Vector3(x + 0.03 * face, size.y * 0.6, -size.z * 0.34), yaw)

func _pine(pos: Vector3, h: float) -> void:
	var tr := CylinderMesh.new(); tr.top_radius = 0.1; tr.bottom_radius = 0.3; tr.height = h * 0.8; tr.radial_segments = 5
	_add(tr, _tm("Bark_Pine", 1.5), pos + Vector3(0, h * 0.4, 0))
	var card := _tm("Pine_Branch", 1.0, Color(0.8, 0.9, 0.8), true)
	for t in 6:
		var f := float(t) / 5.0
		var w := h * (0.62 - 0.4 * f)
		for k in 3:
			_quad(w, w, card, pos + Vector3(0, h * (0.22 + 0.7 * f), 0), k * 60.0 + t * 23.0)

func _leafy(pos: Vector3, h: float, tex: String) -> void:
	var tr := CylinderMesh.new(); tr.top_radius = 0.16; tr.bottom_radius = 0.34; tr.height = h * 0.62; tr.radial_segments = 5
	_add(tr, _tm("Bark_Pine", 1.5), pos + Vector3(0, h * 0.31, 0))
	var card := _tm(tex, 1.0, Color.WHITE, true)
	for t in 7:
		var a := t * 2.4
		_quad(h * 0.7, h * 0.7, card, pos + Vector3(cos(a) * h * 0.14, h * (0.62 + 0.1 * (t % 3)), sin(a) * h * 0.14), t * 47.0)

func _lamp(pos: Vector3) -> void:
	var m := _tm("Brushed_Steel", 1.5)
	var l := CylinderMesh.new(); l.top_radius = 0.06; l.bottom_radius = 0.1; l.height = 4.2; l.radial_segments = 4
	_add(l, m, pos + Vector3(0, 2.1, 0))
	var s := SphereMesh.new(); s.radius = 0.28; s.height = 0.56; s.radial_segments = 6; s.rings = 3
	var em := StandardMaterial3D.new(); em.albedo_color = Color(1, 0.9, 0.6); em.emission_enabled = true; em.emission = Color(1, 0.85, 0.5); em.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_add(s, em, pos + Vector3(0, 4.3, 0))

func _pylon(pos: Vector3, h: float) -> void:
	var m := _tm("Brushed_Steel", 1.5)
	var legs := [Vector2(1, 1), Vector2(-1, 1), Vector2(-1, -1), Vector2(1, -1)]
	for i in 4:
		var c: Vector2 = legs[i]
		_bar(pos + Vector3(c.x * 1.6, 0, c.y * 1.6), pos + Vector3(c.x * 0.35, h, c.y * 0.35), 0.22, m)
		var n: Vector2 = legs[(i + 1) % 4]
		for lv in 4:
			var y0 := h * lv / 4.0; var y1 := h * (lv + 1) / 4.0
			var k0 := 1.6 - 1.25 * lv / 4.0; var k1 := 1.6 - 1.25 * (lv + 1) / 4.0
			_bar(pos + Vector3(c.x * k0, y0, c.y * k0), pos + Vector3(n.x * k1, y1, n.y * k1), 0.1, m)
			_bar(pos + Vector3(c.x * k0, y0, c.y * k0), pos + Vector3(n.x * k0, y0, n.y * k0), 0.1, m)
	for ay in [h * 0.9, h * 0.72]:
		_bar(pos + Vector3(-4.2, ay, 0), pos + Vector3(4.2, ay, 0), 0.18, m)
		for sx in [-4.0, 0.0, 4.0]:
			_bar(pos + Vector3(sx, ay, 0), pos + Vector3(sx, ay - 1.0, 0), 0.12, _tm("Rust_Dark", 1.0))

func _fence(x: float, z0: float, z1: float) -> void:
	var m := _tm("Fence_Planks", 1.2)
	var z := z0
	while z > z1:
		_box(Vector3(0.12, 1.3, 3.0), m, Vector3(x, 0, z - 1.5))
		_box(Vector3(0.22, 1.6, 0.22), _tm("Bark_Pine", 1.0), Vector3(x, 0, z))
		z -= 3.0

func _build_world() -> void:
	var root := Node3D.new()
	vp.add_child(root)
	# props are turned with the camera so every sky gets the same composition
	pivot = Node3D.new()
	root.add_child(pivot)
	props = Node3D.new()
	props.position = Vector3(0, 0, -3)
	pivot.add_child(props)
	ground_mi = _add(_plane(240, 240), _tm("Grass_Green", 3.0), Vector3(0, -0.02, 0))
	_add(_plane(6.2, 240), _tm("Asphalt_Road", 2.0), Vector3(0, 0.0, -100))
	_add(_plane(1.6, 240), _tm("Gravel_Grey", 1.5), Vector3(-3.9, 0.0, -100))
	_add(_plane(1.6, 240), _tm("Gravel_Grey", 1.5), Vector3(3.9, 0.0, -100))
	_house(Vector3(-11, 0, -13), Vector3(7, 4.2, 8), "Brick_Red", "Shingle_Brown", 1, "Door_Wood_Brown", "Window_White_4Pane")
	_house(Vector3(-14, 0, -30), Vector3(8, 4.6, 7), "Plaster_Peach", "Terracotta_Tiles", 1, "Door_Green_Painted", "Window_Wood_6Pane")
	_house(Vector3(-10, 0, -49), Vector3(6, 3.8, 7), "Log_Wall", "Shingle_Black_Worn", 1, "Door_Wood_Brown", "Window_White_4Pane")
	_house(Vector3(14, 0, -22), Vector3(7, 4.4, 9), "Brick_Yellow", "Tin_Roof_Red", -1, "Door_Green_Painted", "Window_White_4Pane")
	_box(Vector3(12, 6.5, 16), _tm("Corrugated_Green", 2.0), Vector3(19, 0, -46))
	_box(Vector3(12.6, 0.6, 16.6), _tm("Tin_Roof_Grey", 1.5), Vector3(19, 6.5, -46))
	_fence(5.6, -3, -19)
	_fence(-6.0, -3, -9)
	for p in [Vector3(7.4, 0, -4.5), Vector3(8.5, 0, -5.6), Vector3(7.8, 0, -5.0)]:
		_box(Vector3(1.1, 1.1, 1.1), _tm("Crate_Wood", 1.0), p + (Vector3(0, 1.1, 0) if p.x == 7.8 else Vector3.ZERO), p.x * 13.0)
	_pylon(Vector3(26, 0, -70), 22.0)
	_pylon(Vector3(-27, 0, -95), 22.0)
	_pylon(Vector3(30, 0, -125), 22.0)
	for i in 8:
		_lamp(Vector3(4.6 * (1 if i % 2 == 0 else -1), 0, -5 - i * 12.0))
	var rng := RandomNumberGenerator.new(); rng.seed = 11
	for i in 34:
		var z := -6.0 - rng.randf() * 120.0
		var side := 1.0 if rng.randf() < 0.5 else -1.0
		var x := side * (9.0 + rng.randf() * 30.0)
		if absf(x) < 9.0 or (absf(x + 12) < 10 and z > -55 and z < -6) or (x > 8 and x < 22 and z > -30 and z < -14): continue
		if rng.randf() < 0.6: _pine(Vector3(x, 0, z), 7.0 + rng.randf() * 5.0)
		else: _leafy(Vector3(x, 0, z), 6.0 + rng.randf() * 3.0, "Leaves_Green_Cluster" if rng.randf() < 0.7 else "Leaves_Autumn_Cluster")
	for i in 40:
		var gx := (rng.randf() - 0.5) * 36.0
		if absf(gx) < 6.0: continue
		_quad(1.6, 1.0, _tm("Grass_Blades_Green", 1.0, Color.WHITE, true), Vector3(gx, 0.5, -4.0 - rng.randf() * 40.0), rng.randf() * 180.0)
	cam = Camera3D.new()
	cam.position = Vector3(0, 1.7, 0)
	cam.fov = 72
	cam.far = 500
	root.add_child(cam)
	world_env = WorldEnvironment.new()
	root.add_child(world_env)
	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 90.0
	root.add_child(sun)

func _plane(w: float, d: float) -> PlaneMesh:
	var p := PlaneMesh.new(); p.size = Vector2(w, d)
	return p

func _view(az_deg: float, pitch_deg: float) -> void:
	var a := deg_to_rad(-az_deg)
	cam.rotation = Vector3(deg_to_rad(pitch_deg), a, 0)
	pivot.rotation.y = a

func _set_sky(i: int) -> void:
	idx = (i + ids.size()) % ids.size()
	var id: String = ids[idx]
	var env: Environment = load("%s/skies/%s/%s%s.tres" % [PACK, id, id, "_animated" if animated else ""])
	world_env.environment = env
	var pre: Node = (load("%s/skies/%s/%s_preset.tscn" % [PACK, id, id]) as PackedScene).instantiate()
	var l: DirectionalLight3D = pre.get_node_or_null("SunLight")
	if l == null: l = pre.get_node("MoonLight")
	sun.transform = l.transform
	sun.light_color = l.light_color
	sun.light_energy = l.light_energy
	pre.free()
	label.text = "%s  [%s]  %d/%d%s" % [id, meta[id]["category"], idx + 1, ids.size(), "  animated" if animated else ""]

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed:
		match e.keycode:
			KEY_RIGHT, KEY_E: _set_sky(idx + 1)
			KEY_LEFT, KEY_Q: _set_sky(idx - 1)
			KEY_A: animated = not animated; _set_sky(idx)
			KEY_SPACE: auto = not auto
			KEY_Z: _view(-rad_to_deg(cam.rotation.y) - 9.0, rad_to_deg(cam.rotation.x))
			KEY_X: _view(-rad_to_deg(cam.rotation.y) + 9.0, rad_to_deg(cam.rotation.x))
	elif e is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
		_view(-rad_to_deg(cam.rotation.y - e.relative.x * 0.004), rad_to_deg(clampf(cam.rotation.x - e.relative.y * 0.004, -0.8, 0.8)))

func _process(dt: float) -> void:
	if auto:
		timer += dt
		if timer > 4.0: timer = 0.0; _set_sky(idx + 1)

func _run_shots(out_dir: String, scale: String) -> void:
	DirAccess.make_dir_recursive_absolute(out_dir)
	for s in shot_list:
		animated = s.get("animated", false)
		_set_sky(ids.find(s["id"]))
		container.stretch = false
		var sz: Array = s.get("size", [640, 360]); vp.size = Vector2i(int(sz[0]), int(sz[1]))
		var gtex: String = s.get("ground", "Grass_Green"); ground_mi.material_override = _tm(gtex, 3.0, Color(s.get("ground_tint", [1, 1, 1])[0], s.get("ground_tint", [1, 1, 1])[1], s.get("ground_tint", [1, 1, 1])[2]))
		_view(float(s.get("az", meta[s["id"]]["light"]["az"])) + float(s.get("yaw", 0.0)), float(s.get("pitch", 6.0)))
		label.visible = false
		if s.has("t"): await get_tree().create_timer(float(s["t"])).timeout
		for k in 4: await get_tree().process_frame
		RenderingServer.force_draw()
		var img := vp.get_texture().get_image()
		img.resize(img.get_width() * int(scale), img.get_height() * int(scale), Image.INTERPOLATE_NEAREST)
		img.save_png("%s/%s.png" % [out_dir, s["name"]])
	get_tree().quit()
