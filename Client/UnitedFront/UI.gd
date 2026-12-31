extends CanvasLayer
# One input owner. Stay inert until UnitedFront has initialized successfully.
const BASE="res://scenes/chibi_lobby.tscn"
const MARKER="res://data/united_front/active.json"
var panel:Control
var viewer
var last_scene=0
var network_base=false
var opened_in=0

func enabled():
	var args=OS.get_cmdline_user_args()+OS.get_cmdline_args()
	var mods=get_node_or_null("/root/Mods")
	return mods!=null and mods.get("safe_mode")!=true and not "--no-mods" in args and not "--safe-mode" in args and FileAccess.file_exists(MARKER) and not FileAccess.file_exists("res://UnitedFront/OFF.txt")

func _ready():
	set_process(false)
	set_process_input(false)

func attach():
	layer=490
	process_mode=Node.PROCESS_MODE_ALWAYS
	panel=Control.new()
	panel.mouse_filter=Control.MOUSE_FILTER_STOP
	add_child(panel)
	panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	panel.hide()
	set_process(true)
	set_process_input(true)
	return panel

func permitted(path,campaign,replay,actor_ready,multiplayer_base,online,joined):
	if path!=BASE or campaign!=false or replay!=false or not actor_ready: return false
	return online and joined if multiplayer_base else not online

func allowed():
	var sc=get_tree().current_scene
	if not is_instance_valid(sc) or sc.scene_file_path!=BASE or not sc.is_node_ready(): return false
	var net=get_node_or_null("/root/Net")
	var pilots=get_node_or_null("/root/Pilots")
	if net==null or pilots==null or not net.has_method("online"): return false
	if last_scene!=sc.get_instance_id():
		last_scene=sc.get_instance_id()
		network_base=false
	var online=net.online()
	if online: network_base=true
	var actor=sc.get("her")
	var ready=actor is Node3D and is_instance_valid(actor) and actor.is_inside_tree() and actor.is_visible_in_tree()
	var roster=net.get("roster")
	var joined=roster is Dictionary and roster.has(net.get("my_slot"))
	return permitted(sc.scene_file_path,pilots.get("campaign"),pilots.get("campaign_replay"),ready,network_base,online,joined)

func _process(dt):
	# Remember a network lobby even when the map is closed. A disconnect
	# must not turn the same lobby into an offline Sorties session.
	var sc=get_tree().current_scene
	if not panel.visible and (not is_instance_valid(sc) or sc.scene_file_path!=BASE or (network_base and last_scene==sc.get_instance_id())): return
	var ok=allowed()
	if panel.visible and (not ok or opened_in!=last_scene): panel.hide()
	if panel.visible and viewer!=null and viewer.officer>=0:
		var frame=floori(viewer.briefing_time*40)
		viewer.briefing_time+=dt
		if floori(viewer.briefing_time*40)!=frame: panel.queue_redraw()

func _input(e):
	# Connections owns both shortcuts until a live board is available.
	if viewer==null or not viewer.g.online: return
	if panel.visible and viewer!=null and viewer.handle(e):
		get_viewport().set_input_as_handled()
		return
	if not e is InputEventKey or not e.pressed or e.echo: return
	if panel.visible and e.keycode in [KEY_ESCAPE,KEY_F9]:
		panel.hide()
	elif e.keycode==KEY_F9 and not (e.alt_pressed or e.ctrl_pressed or e.meta_pressed) and allowed():
		viewer.opened()
		opened_in=last_scene
		panel.show()
		panel.queue_redraw()
	else: return
	get_viewport().set_input_as_handled()
