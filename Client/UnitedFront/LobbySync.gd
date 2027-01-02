extends Node
# Same path on each client. No credentials or operation bodies cross the lobby.
const PREF="user://uf_auto_follow.txt"
var game
var automatic=true
var peer
var leader=false
var proof=""
var accepted=""
var skipped=""
var challenge=""
var manual=""
var next_request=0
var waiting_until=0
var stopped_mission=""
var next_share=0
var next_display=0
var badge:Label
var layer:CanvasLayer

func setup(host):
	game=host
	if FileAccess.file_exists(PREF): automatic=FileAccess.get_file_as_string(PREF).strip_edges()!="0"

# Independent of Director teams and auto-follow. Only the opt-out bit crosses
# the lobby. Keep this handshake across F7 reconnects to the same NDIV wing.
enum Wing { CLEAR, CHECKING, MIXED }
var wing_state=Wing.CLEAR
var wing_peer
var wing_members=PackedInt32Array()
var modes={}
var opt_out_required=false
var last_mode=null
var next_mode=0
var last_reply=0

func wing_warning():
	if wing_state==Wing.MIXED: return "mixedWing"
	if wing_state==Wing.CHECKING: return "checkingWing"
	return ""

func set_wing_state(value):
	if wing_state==value: return
	wing_state=value
	hide_tracking()
	next_display=0
	game.wing_changed(wing_warning())

func resolve_modes(members):
	var practice=game.practice
	var war=not practice
	var waiting=false
	for id in members:
		if not modes.has(id):
			waiting=true
		elif modes[id]: practice=true
		else: war=true
	if practice and war: opt_out_required=true
	if not waiting and not war: opt_out_required=false
	if opt_out_required: return Wing.MIXED
	return Wing.CHECKING if waiting else Wing.CLEAR

func publish_modes(force=false):
	var state=resolve_modes(wing_members)
	if force or state!=wing_state:
		set_wing_state(state)
		wing_status.rpc(state,game.practice)

@rpc("any_peer","call_remote","reliable")
func pilot_mode(opted_out:bool):
	var id=multiplayer.get_remote_sender_id()
	if not multiplayer.is_server() or not multiplayer.get_peers().has(id): return
	if wing_peer!=multiplayer.multiplayer_peer or not wing_members.has(id): return
	var changed=modes.get(id)!=opted_out
	modes[id]=opted_out
	if changed: publish_modes(true)
	else: wing_status.rpc_id(id,wing_state,game.practice)

@rpc("authority","call_remote","reliable")
func wing_status(state:int,host_practice:bool):
	if multiplayer.get_remote_sender_id()!=1 or wing_peer!=multiplayer.multiplayer_peer: return
	if state not in [Wing.CLEAR,Wing.CHECKING,Wing.MIXED]: return
	last_reply=Time.get_ticks_msec()
	if state==Wing.CLEAR and host_practice!=game.practice: state=Wing.CHECKING
	set_wing_state(state)

func check_wing():
	var live=PackedInt32Array()
	var current=null
	if multiplayer.has_multiplayer_peer() and multiplayer.multiplayer_peer.get_connection_status()==MultiplayerPeer.CONNECTION_CONNECTED:
		current=multiplayer.multiplayer_peer
		live=multiplayer.get_peers()
		live.sort()
	if current!=wing_peer or live.is_empty():
		modes.clear()
		opt_out_required=false
		last_mode=null
		wing_peer=current
	if live.is_empty():
		wing_members=live
		set_wing_state(Wing.CLEAR)
		return
	var changed=live!=wing_members or last_mode!=game.practice
	last_mode=game.practice
	wing_members=live
	var now=Time.get_ticks_msec()
	if multiplayer.is_server():
		for id in modes.keys():
			if not live.has(id):
				modes.erase(id)
				opt_out_required=false
		publish_modes(changed)
	elif live.has(1):
		# A synchronous map load can exceed the lobby heartbeat timeout.
		# Keep the last verified decision on entry for the same peers and mode.
		# A new peer, changed mode or already blocked wing still requires a reply.
		var scene=get_tree().current_scene
		var entering=is_instance_valid(scene) and scene.has_method("my_tsf")
		if changed or (not entering and now-last_reply>6000):
			if wing_state!=Wing.MIXED: set_wing_state(Wing.CHECKING)
		if changed or now>=next_mode:
			next_mode=now+1500
			pilot_mode.rpc_id(1,game.practice)

func set_auto(value):
	automatic=value
	var file=FileAccess.open(PREF,FileAccess.WRITE)
	if file: file.store_string("1" if value else "0")
	challenge=""
	manual=""
	skipped=""
	next_request=0

func hide_tracking():
	if is_instance_valid(badge): badge.hide()

func show_tracking(now):
	if now<next_display: return
	next_display=now+250
	if wing_state==Wing.CLEAR and (game.practice or not leader or not game.online or game.world.get("mode")!="multiplayer" or game.accepted_title()==""):
		hide_tracking()
		return
	if not is_instance_valid(badge):
		layer=CanvasLayer.new()
		layer.layer=25
		add_child(layer)
		badge=Label.new()
		layer.add_child(badge)
		badge.mouse_filter=Control.MOUSE_FILTER_IGNORE
		badge.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
		badge.grow_horizontal=Control.GROW_DIRECTION_BOTH
		badge.position.y=12
		badge.add_theme_font_size_override("font_size",16)
		var bg=StyleBoxFlat.new()
		bg.bg_color=Color("101d2df2")
		bg.set_corner_radius_all(5)
		bg.content_margin_left=14
		bg.content_margin_right=14
		bg.content_margin_top=6
		bg.content_margin_bottom=6
		badge.add_theme_stylebox_override("normal",bg)
	if wing_state!=Wing.CLEAR:
		badge.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER
		badge.text=game.catalog.text(wing_warning())
		badge.reset_size()
		badge.add_theme_color_override("font_color",Color("ffcd78"))
		badge.show()
		return
	var live=multiplayer.get_peers()
	var total=live.size()+1
	var count=1
	var shared=game.team.get("leader",false) and game.team.get("code")==accepted
	if shared:
		# Older Directors return a registration count without live peer IDs.
		count=int(game.team.members)
		if game.team.get("tracked_peers") is Array:
			count=1
			for id in game.team.tracked_peers:
				if live.has(int(id)): count+=1
	var ready=shared and count==total and total<=8
	var status="Tracked pilots  %d/%d" % [count,total]
	if not shared: status+="   ·   F7 Team" if stopped_mission!="" else "   ·   Waiting for share"
	elif not ready: status+="   ·   Check F7 Team"
	badge.text=status
	badge.reset_size()
	badge.add_theme_color_override("font_color",Color("88f3c3") if ready else Color("ffcd78"))
	badge.show()
	if shared and not ready and game.queue.is_empty(): game.timer=minf(game.timer,3.0)

func reset_session():
	hide_tracking()
	stopped_mission=""
	next_share=0
	peer=null
	leader=false
	proof=""
	accepted=""
	skipped=""
	challenge=""
	manual=""
	next_request=0
	waiting_until=0

func connected():
	var net=get_node_or_null("/root/Net")
	if net==null or not net.has_method("is_host") or not net.has_method("online") or not net.online(): return false
	if not multiplayer.has_multiplayer_peer(): return false
	var current=multiplayer.multiplayer_peer
	if current is OfflineMultiplayerPeer or current.get_connection_status()!=MultiplayerPeer.CONNECTION_CONNECTED: return false
	if multiplayer.is_server()!=bool(net.is_host()): return false
	if peer!=current or leader!=multiplayer.is_server():
		reset_session()
		peer=current
		leader=multiplayer.is_server()
	return true

func ready_at_base():
	return wing_state==Wing.CLEAR and not game.practice and connected() and game.online and game.connections.multiplayer_base() and (game.connections.allowed() or
		(leader and game.primed_at_base() and game.queue.is_empty()))

func clear_team():
	if leader: stopped_mission=game.team.get("mission_id","")
	skipped=game.team.get("code","")
	challenge=""
	manual=""
	proof=""
	accepted=""
	game.enqueue("team","/v1/team",HTTPClient.METHOD_POST,{"action":"leave"})

func share(mission):
	if not ready_at_base() or not leader: return false
	stopped_mission=""
	next_share=Time.get_ticks_msec()+10000
	proof=Crypto.new().generate_random_bytes(32).hex_encode()
	game.enqueue("team","/v1/team",HTTPClient.METHOD_POST,{"action":"share","mission_id":mission,"proof":proof})
	return true

# Share only the Director-issued, accepted file in this multiplayer lobby.
# The native board can select the file programmatically without a button press.
func auto_share(now):
	if now<next_share or game.action!="" or game.accepted_title()=="" or game.world.get("mode")!="multiplayer": return
	next_share=now+2000
	var plan=game.plans.values().front()
	if plan.mission_id==stopped_mission or not game.native_option("host_share",true): return
	if game.director.verify(plan): share(plan.mission_id)

func request_offer(code=""):
	if not ready_at_base() or leader or not multiplayer.get_peers().has(1): return false
	manual=code
	challenge=Crypto.new().generate_random_bytes(16).hex_encode()
	next_request=Time.get_ticks_msec()+5000
	waiting_until=Time.get_ticks_msec()+4500
	ask.rpc_id(1,challenge,game.world.get("campaign",""))
	return true

@rpc("any_peer","call_remote","reliable")
func ask(nonce:String,campaign:String):
	var sender=multiplayer.get_remote_sender_id()
	if nonce.length()!=32 or campaign!=game.world.get("campaign",""): return
	if not ready_at_base() or not leader or not multiplayer.get_peers().has(sender): return
	if not game.team.get("leader",false) or proof.is_empty(): return
	reply.rpc_id(sender,nonce,game.team.code,proof,game.team.mission_id)

@rpc("authority","call_remote","reliable")
func reply(nonce:String,code:String,key:String,mission:String):
	if multiplayer.get_remote_sender_id()!=1 or not ready_at_base() or leader: return
	if challenge=="" or nonce!=challenge or Time.get_ticks_msec()>waiting_until or not game.team.is_empty(): return
	challenge=""
	if manual!="" and manual!=code:
		manual=""
		game.connections.team_result(false)
		return
	if manual=="" and (not automatic or skipped==code): return
	manual=""
	if code.length()!=12 or key.length()!=64 or mission.length()!=32: return
	accepted=code
	proof=key
	game.enqueue("team","/v1/team",HTTPClient.METHOD_POST,{"action":"join","peer":multiplayer.get_unique_id(),"code":code,"proof":key,"mission_id":mission})

func observe_board():
	if game.team.is_empty():
		if accepted!="": proof=""
		accepted=""
	elif game.team.leader and leader and proof!="":
		accepted=game.team.code

func update():
	if game.in_battle or (not game.trace.report.is_empty() and not game.primed_at_base()):
		hide_tracking()
		return
	var scene=get_tree().current_scene
	if not is_instance_valid(scene): return
	if scene.scene_file_path=="res://menu.tscn" or not connected():
		reset_session()
	var now=Time.get_ticks_msec()
	show_tracking(now)
	if game.practice or not game.online or not game.queue.is_empty(): return
	if wing_state!=Wing.CLEAR:
		if wing_state==Wing.MIXED and not game.team.is_empty() and game.action=="": clear_team()
		return
	if not game.team.is_empty():
		if peer==null or accepted!=game.team.code or leader!=game.team.leader:
			clear_team()
		return
	if peer==null: return
	if leader:
		auto_share(now)
		return
	if manual!="" and now>waiting_until:
		manual=""
		challenge=""
		game.connections.team_result(false)
	if automatic and now>=next_request and game.action=="" and game.connections.multiplayer_base():
		request_offer()
