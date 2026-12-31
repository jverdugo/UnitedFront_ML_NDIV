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

func setup(host):
	game=host
	if FileAccess.file_exists(PREF): automatic=FileAccess.get_file_as_string(PREF).strip_edges()!="0"

func set_auto(value):
	automatic=value
	var file=FileAccess.open(PREF,FileAccess.WRITE)
	if file: file.store_string("1" if value else "0")
	challenge=""
	manual=""
	skipped=""
	next_request=0

func reset_session():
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
	return connected() and game.online and game.connections.multiplayer_base() and game.connections.allowed()

func clear_team():
	skipped=game.team.get("code","")
	challenge=""
	manual=""
	proof=""
	accepted=""
	game.enqueue("team","/v1/team",HTTPClient.METHOD_POST,{"action":"leave"})

func share(mission):
	if not ready_at_base() or not leader: return false
	proof=Crypto.new().generate_random_bytes(32).hex_encode()
	game.enqueue("team","/v1/team",HTTPClient.METHOD_POST,{"action":"share","mission_id":mission,"proof":proof})
	return true

# Opt-in only. NDIV delivers the playable mission. The director still binds
# campaign credit to a verified plan and same-lobby proof before takeoff.
func native_selected(title):
	if not ready_at_base() or not leader or not game.team.is_empty(): return
	if game.world.get("mode")!="multiplayer" or Time.get_ticks_msec()>=game.board_limit: return
	var board=get_tree().current_scene.get("board")
	if board==null or not board.has_method("custom_doc"): return
	var doc=board.custom_doc()
	if not doc is Dictionary or doc.get("title")!=title: return
	for plan in game.plans.values():
		if plan.title!=title: continue
		if doc.get("_uf")!=plan.op.get("_uf") or doc.get("changes")!=plan.op.changes: return
		if doc.get("base")!=plan.op.base or doc.get("zone")!=plan.op.zone or doc.get("seed")!=plan.seed or doc.get("grade")!=plan.op.grade: return
		if game.director.verify(plan): share(plan.mission_id)
		return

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
	if game.in_battle or not game.trace.report.is_empty(): return
	var scene=get_tree().current_scene
	if not is_instance_valid(scene): return
	var had_peer=peer!=null
	if scene.scene_file_path=="res://menu.tscn" or not connected():
		if had_peer and game.draft_model!="": game.cancel_loadout()
		reset_session()
	if not game.online or not game.queue.is_empty(): return
	if not game.team.is_empty():
		if peer==null or accepted!=game.team.code or leader!=game.team.leader:
			clear_team()
		return
	if peer==null or leader: return
	var now=Time.get_ticks_msec()
	if manual!="" and now>waiting_until:
		manual=""
		challenge=""
		game.connections.team_result(false)
	if automatic and now>=next_request and game.action=="" and game.connections.multiplayer_base():
		request_offer()
