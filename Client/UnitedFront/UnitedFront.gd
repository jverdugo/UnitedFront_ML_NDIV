extends Node
const DIR="res://UnitedFront/"
const OPS="user://operations/"
const INDEX="user://uf_board.json"
signal extension_board(id, snapshot)
var panel
var probe
var atlas
var catalog
var director
var rules
var trace
var world={}
var sectors={}
var plans={}
var team={}
var maps={}
var blocked={}
var notice="pending"
var online=false
var squadrons={}
var unit_message=""

func receive_units(value):
	squadrons={}
	if not value is Dictionary or not value.get("units") is Array or value.units.size()!=8: return
	if not value.get("nickname") is String or not value.has_all(["revision","squadron"]) or typeof(value.squadron) not in [TYPE_FLOAT,TYPE_INT] or typeof(value.revision) not in [TYPE_FLOAT,TYPE_INT]: return
	if value.squadron < -1 or value.squadron >= 8: return
	if not value.get("squadronless",[]) is Array: return
	for i in 8:
		var unit=value.units[i]
		if not unit is Dictionary or not unit.get("members") is Array or not unit.get("stats") is Dictionary or not unit.get("name") is String: return
		if typeof(unit.get("id")) not in [TYPE_FLOAT,TYPE_INT] or unit.id!=i or not unit.get("last_crew") is Array: return
		for pilot in unit.last_crew:
			if not pilot is String: return
		if typeof(unit.stats.get("kills")) not in [TYPE_FLOAT,TYPE_INT]: return
		var members=unit.members+value.get("squadronless",[]) if i==0 else unit.members
		for record in [unit.stats]+members:
			if not record is Dictionary or not record.get("node") is String: return
			for key in ["engagements","wins","pyrrhic","day"]:
				if typeof(record.get(key)) not in [TYPE_FLOAT,TYPE_INT]: return
		for member in members:
			if not member.get("nickname") is String: return
	squadrons=value

func edit_units(change):
	if not online or squadrons.is_empty() or not connections.allowed() or world.get("phase")!="active": return
	change.war=world.campaign
	unit_message="unitSaving"
	enqueue("squadron","/v1/squadron",HTTPClient.METHOD_POST,change)

func unit_feedback(key):
	unit_message=key
	connections.unit_feedback(key)
	if atlas!=null:
		atlas.build_rows()
		panel.queue_redraw()
var paused_by_user=false
var own_flight=""

func local_path():
	var custom=config.get("token_file","") if config.url.begins_with("http://127.0.0.1:") else ""
	if custom=="": custom=read_json(DIR+"connection.json").get("token_file","")
	if custom!="": return custom
	var root=OS.get_environment("UF_STATE")
	if root=="": root=OS.get_environment("LOCALAPPDATA").path_join("UnitedFront")
	return root.path_join("solo.token")

func pause_connection():
	if not connections.allowed(): return
	paused_by_user=true
	http.cancel_request()
	pulse.cancel_request()
	action=""
	online=false
	own_flight=""
	rev=""
	token=""
	team={}
	lobby.reset_session()
	sync_files({})
	if is_instance_valid(panel): panel.hide()
	connections.availability_changed()
	connections.show_status("disconnected")
var extensions=[]
var config={}
var pulse:HTTPRequest
var next_pulse=0
var failures=0
var retry_at=0
var traffic_rng=RandomNumberGenerator.new()

func hosted():
	return config.get("lan",false) or config.get("url","").begins_with("https://")

func poll_delay():
	if not hosted(): return clampf(config.get("poll_seconds",5),2,60)
	if not team.is_empty() or world.get("phase")=="final" or (is_instance_valid(panel) and panel.visible):
		return traffic_rng.randf_range(20,30)
	return traffic_rng.randf_range(60,90)

var token=""
var rev=""
var timer=0.0
var http:HTTPRequest
var action=""
var queue=[]
var in_battle=false
var flight_peers={}
var peer_check_at=0

func record_slots(net,now,results):
	if now<peer_check_at and not results: return
	peer_check_at=now+2000
	var live={}
	if net.has_method("slot_of_peer") and multiplayer.has_multiplayer_peer() and multiplayer.is_server():
		for peer in multiplayer.get_peers():
			var slot=net.slot_of_peer(peer)
			if not slot is int or slot<=0 or slot==net.get("my_slot"): continue
			if net.has_method("peer_of_slot") and net.peer_of_slot(slot)!=peer: continue
			live[slot]=0 if live.has(slot) else peer
	# A vacant or reassigned seat may have been filled by an NPC.
	for seat in flight_peers:
		if live.get(seat,0)!=flight_peers[seat]: flight_peers[seat]=0
	for seat in live:
		if not flight_peers.has(seat) and not results: flight_peers[seat]=live[seat]

var pending=""
var rejected=""
var last_clock=-1
var enabled=false
var lobby
var timeout_seconds=5400
var claim_limit=0
var board_limit=0
var next_sweep=0
var connections
const PROFILE="user://uf_connection.json"

func read_json(path):
	if not FileAccess.file_exists(path): return {}
	var value=JSON.parse_string(FileAccess.get_file_as_string(path))
	return value if value is Dictionary else {}

func _ready():
	traffic_rng.randomize()
	probe=get_node_or_null("/root/UnitedFrontUI")
	if probe==null or not probe.enabled() or DisplayServer.get_name()=="headless": return
	connect_service()

var mod_hp=false
var special_hp={}
var hp_candidates=[]
const SPECIAL_IDS=["aberrant_alpha","aberrant_brute","artillery","fort_laser","reaver","spitter","tunneler"]

func read_health(values):
	special_hp={}
	if not values is Dictionary: return
	for id in SPECIAL_IDS:
		var v=values.get(id)
		if typeof(v) not in [TYPE_INT,TYPE_FLOAT] or not is_finite(v) or v!=floor(v) or v<(100 if id=="tunneler" else 50) or v>20000: return
	special_hp=values.duplicate()

func apply_health(unit):
	if not is_instance_valid(unit) or unit.has_meta("uf_hp") or unit.get("puppet")==true or unit.get("dead")==true: return
	var kind=unit.get_script().resource_path.get_file().get_basename()
	var definition=unit.get("def")
	var id=definition.get("id","") if definition is Dictionary else ""
	if kind=="alpha_tank": id=unit.get("mod_id")
	if kind=="reaver": id="reaver"
	if not special_hp.has(id): return
	var field="body_hp" if id=="fort_laser" else "hp"
	var old=unit.get(field)
	if typeof(old) not in [TYPE_INT,TYPE_FLOAT] or old<=0: return
	var target=float(special_hp[id])
	unit.set_meta("uf_hp",true)
	unit.set(field,target)
	for key in ["hp_max","hp0","_hp_seen"]:
		if unit.get(key)==old: unit.set(key,target)
	if definition is Dictionary:
		var copy=definition.duplicate()
		copy.hp=target
		unit.set("def",copy)

func balance_spawns(scene,report,remote,net):
	if hp_candidates.is_empty(): return
	if mod_hp and not report.is_empty() and not report.watch and (not remote or (net.has_method("is_host") and net.is_host())):
		for ref in hp_candidates:
			var unit=ref.get_ref()
			if unit!=null and scene.is_ancestor_of(unit): apply_health(unit)
	hp_candidates.clear()

func connect_service():
	mod_hp=read_json("user://uf_special_hp.json").get("enabled",false)==true
	config=read_json(DIR+"connection.json")
	var saved=read_json(PROFILE)
	# Preserve the existing director identity before F7 switches profiles.
	if saved.get("guest",false) and str(saved.get("url","")).begins_with("https://") and saved.get("invite","")!="":
		var path="user://uf_pilot_"+str(saved.url).sha256_text()+".json"
		if not FileAccess.file_exists(path):
			var stored=FileAccess.open(path,FileAccess.WRITE)
			if stored:
				stored.store_string(JSON.stringify({"token":saved.invite}))
				stored.close()
	if saved.has("url"): config=saved
	var url=config.get("url","")
	if not valid_url(url,config.get("lan",false)) or (config.get("lan",false) and (config.get("token_file","")!="" or not str(config.get("invite","")).begins_with("lan."))): config={"url":"http://127.0.0.1:5088"}
	process_mode=Node.PROCESS_MODE_ALWAYS
	director=load("res://UnitedFront/ViewModel.gd").new()
	rules=director
	trace=load("res://UnitedFront/Telemetry.gd").new()
	trace.auth=director
	OS.add_logger(trace)
	http=HTTPRequest.new()
	pulse=HTTPRequest.new()
	add_child(pulse)
	pulse.timeout=5
	pulse.max_redirects=0
	add_child(http)
	http.timeout=8
	http.max_redirects=0
	http.body_size_limit=4000000
	http.request_completed.connect(response)
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OPS))
	enabled=true
	sync_files({})
	catalog=load("res://UnitedFront/Catalog.gd").new()
	catalog.setup(self)
	lobby=load("res://UnitedFront/LobbySync.gd").new()
	lobby.name="LobbySync"
	add_child(lobby)
	lobby.setup(self)
	connections=load("res://UnitedFront/Connections.gd").new()
	add_child(connections)
	connections.setup(self)
	get_tree().node_added.connect(board_node_added)
	token=config.get("invite","")


# NDIV 0.8 mounts data/operations only at startup. Keep live user operations
# on the game's custom board and filter its own launch controls in place.
func native_option(key, fallback):
	var mods=get_node_or_null("/root/Mods")
	if mods==null or not mods.has_method("setting_saved"): return fallback
	for manifest in mods.active:
		if manifest.get("id")!="united_front": continue
		for option in manifest.get("settings",[]):
			if option.get("id")==key:
				if not option.get("on",false): return false
				return read_json("res://assets/united_front/"+key+".json").get(key,false)==true
	return fallback

func board_node_added(node):
	if mod_hp and not special_hp.is_empty() and node is Node3D and node.get_script()!=null:
		if node.get_script().resource_path.get_file().get_basename() in ["alpha_tank","reaver","big_artillery","big_fort_laser","big_tunneler","big_spitter"]:
			hp_candidates.append(weakref(node))
	if node is ScrollContainer and node.name=="custom_list":
		attach_orders.call_deferred(node)

func attach_orders(scroll):
	if not is_instance_valid(scroll) or not scroll.is_inside_tree(): return
	var rows=scroll.get_child(0) if scroll.get_child_count()>0 else null
	if not rows is VBoxContainer or rows.has_node("UnitedFrontFilter"): return
	if not rows.get_children().any(func(x): return x is Button and str(x.name).begins_with("custom_")): return
	if native_option("host_share",false):
		for item in rows.get_children():
			if item is Button and is_front_title(item.text) and str(item.name)=="custom_"+item.text:
				item.pressed.connect(lobby.native_selected.bind(item.text),CONNECT_DEFERRED)
	if not native_option("board_filter",true): return
	var bar=HBoxContainer.new()
	bar.name="UnitedFrontFilter"
	var all=Button.new()
	var front=Button.new()
	var group=ButtonGroup.new()
	for button in [all,front]:
		button.size_flags_horizontal=Control.SIZE_EXPAND_FILL
		button.toggle_mode=true
		button.button_group=group
		bar.add_child(button)
	all.button_pressed=true
	var note=Label.new()
	note.name="UnitedFrontNotice"
	note.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	note.hide()
	rows.add_child(bar)
	rows.move_child(bar,0)
	rows.add_child(note)
	rows.move_child(note,1)
	var update=func():
		var titles={}
		if online and Time.get_ticks_msec()<board_limit:
			for p in plans.values(): titles[p.title]=true
		var count=0
		for item in rows.get_children():
			if item==bar or item==note: continue
			var match_order=item is Button and titles.has(item.text) and str(item.name)=="custom_"+item.text
			if match_order: count+=1
			if front.button_pressed and not match_order:
				if item.visible:
					item.set_meta("uf_hidden",true)
					item.hide()
			elif item.has_meta("uf_hidden"):
				item.remove_meta("uf_hidden")
				item.show()
		all.text=catalog.text("allMissions")
		front.text="UnitedFront  (%d)"%count
		note.visible=front.button_pressed and (count==0 or count<titles.size())
		if note.visible:
			if count>0:
				note.text=catalog.text("partialOrders")%[count,titles.size()]
			else:
				note.text=catalog.text("refreshOrders" if online else "connectOrders")
	var select=func():
		scroll.scroll_vertical=0
		update.call()
	all.pressed.connect(select)
	front.pressed.connect(select)
	var refresh=Timer.new()
	refresh.wait_time=1.0
	refresh.timeout.connect(func():
		if scroll.is_visible_in_tree(): update.call())
	bar.add_child(refresh)
	refresh.start()
	update.call()

func lan_ip(host):
	if not host.is_valid_ip_address(): return false
	var fields=host.split(".")
	if fields.size()!=4: return false
	for part in fields:
		if str(int(part))!=part: return false
	var a=int(fields[0])
	var b=int(fields[1])
	return a==10 or a==26 or (a==192 and b==168) or (a==172 and b>=16 and b<=31) or (a==100 and b>=64 and b<=127)

func valid_url(url,lan=false):
	if not url is String: return false
	var re=RegEx.create_from_string("^https?://([a-zA-Z0-9.-]+):([0-9]{1,5})$")
	var m=re.search(url)
	if not m and url.begins_with("https://"): m=re.search(url+":443")
	if lan: return m!=null and url.begins_with("http://") and lan_ip(m.get_string(1)) and int(m.get_string(2))>=1024 and int(m.get_string(2))<=65535 and int(m.get_string(2))!=5090
	return m!=null and (url.begins_with("https://") or m.get_string(1)=="127.0.0.1") and int(m.get_string(2))>=1 and int(m.get_string(2))<=65535

func switch_host(profile,credential,data):
	if in_battle or pending!="" or not queue.is_empty() or not trace.report.is_empty(): return false
	var f=FileAccess.open(PROFILE,FileAccess.WRITE)
	if not f: return false
	f.store_string(JSON.stringify(profile))
	f.close()
	http.cancel_request()
	pulse.cancel_request()
	failures=0
	retry_at=0
	lobby.reset_session()
	claim_limit=0
	action=""
	paused_by_user=false
	config=profile
	token=credential
	rev=""
	world={}
	sectors={}
	director.LINKS.clear()
	sync_files({})
	online=true
	apply_board(data)
	timer=poll_delay()
	return true

func _exit_tree():
	if enabled and not in_battle and not plans.is_empty(): sync_files({})
	if trace!=null: OS.remove_logger(trace)

func decode_board(body):
	# Proxies may return HTML or an empty response.
	var json=JSON.new()
	if json.parse(body.get_string_from_utf8())!=OK or not json.data is Dictionary: return {}
	return json.data

func valid_board(data):
	if not data.get("server_id") is String or data.server_id.length()!=32 or typeof(data.get("offer_seconds")) not in [TYPE_FLOAT,TYPE_INT]: return false
	if not data.has_all(["world","plans","spec","maps","rev","remaining","forecasts","busy"]): return false
	if not data.world is Dictionary or not data.spec is Dictionary or not data.maps is Dictionary or not data.plans is Dictionary: return false
	if not data.forecasts is Array or not data.busy is Array or not data.rev is String or typeof(data.remaining) not in [TYPE_INT,TYPE_FLOAT]: return false
	if not data.world.has_all(["nodes","campaign","day","turn","stock","front","calendar","player_node","reports","history","held","totals","outcome","played","discarded"]): return false
	if not data.world.nodes is Dictionary or data.world.nodes.size()<2 or data.world.nodes.size()>40: return false
	if not data.spec.has_all(["extensions","base","beach","chart","hold","days","priorities"]): return false
	if data.get("war_id")!=data.world.campaign or not data.world.campaign is String or data.world.campaign.is_empty(): return false
	if data.world.outcome!="" and not data.plans.is_empty(): return false
	for k in data.plans:
		var p=data.plans[k]
		if not p is Dictionary or not p.has_all(["title","body","file_hash","mission_id","node","map_id"]): return false
		if not p.title is String or not p.body is String or not data.world.nodes.has(k): return false
		if not is_front_title(p.title) or not p.title.is_valid_filename() or p.body.sha256_text()!=p.file_hash: return false
		var op=decode_board(p.body.to_utf8_buffer())
		if op.get("title")!=p.title or not op.get("_uf") is Dictionary or op._uf.get("mission")!=p.mission_id or op._uf.get("campaign")!=data.world.campaign: return false
		if op._uf.get("issuer")!="united-front-service" or op._uf.get("server_id")!=data.server_id or op._uf.get("war_id")!=data.war_id: return false
		if op._uf.get("node")!=k or p.node!=k or op._uf.get("day")!=data.get("offer_day",data.world.day) or typeof(op._uf.get("expires_at")) not in [TYPE_INT,TYPE_FLOAT]: return false
		if op._uf.expires_at!=data.get("offer_deadline") or op.get("format")!="ndiv.variant.1": return false
		p.op=op
	return true

func disconnected():
	var dropped=online
	own_flight=""
	online=false
	rev=""
	notice="offline"
	timer=4
	if hosted():
		failures=mini(failures+1,6)
		timer=minf(120.0,5.0*pow(2,failures-1))*traffic_rng.randf_range(1,1.25)
		retry_at=Time.get_ticks_msec()+int(timer*1000)
	if connections==null: return
	connections.availability_changed()
	if dropped and connections.safe_scene() and not connections.blocked(connections.automatic):
		connections.open_connection()
		if connections.candidate.is_empty(): connections.show_status("connectionLost")
	elif is_instance_valid(panel) and panel.visible:
		panel.hide()
		connections.open_connection()

func send(kind,path,method,payload=""):
	action=kind
	if http.request(config.url+path,[connections.VERSION_HEADER,"Authorization: Bearer "+token,"Content-Type: application/json"],method,payload)!=OK:
		action=""
		disconnected()

func response(result,code,_headers,body):
	var kind=action
	action=""
	var info=connections.outcome(result,code,_headers,config)
	if kind=="board" or connections.blocked(info):
		connections.automatic=info
		if connections.dialog.visible: connections.refresh_check()
	if connections.blocked(info):
		if not in_battle and pending=="" and trace.report.is_empty(): sync_files({})
		disconnected()
		retry_at=Time.get_ticks_msec()+120000
		timer=120
		return
	if result!=HTTPRequest.RESULT_SUCCESS or code>=500 or code==429:
		disconnected()
		if hosted() and code==429:
			retry_at=maxi(retry_at,Time.get_ticks_msec()+traffic_rng.randi_range(61000,75000))
		return
	if code>=200 and code<300:
		failures=0
		retry_at=0
	if kind!="board": queue.pop_front()
	if kind=="squadron":
		if code==200:
			receive_units(decode_board(body))
			unit_feedback("unitSaved" if not squadrons.is_empty() else "unitFailed")
			timer=poll_delay()
			connections.availability_changed()
			return
		var reason=decode_board(body).get("error","")
		unit_feedback(reason if reason in ["nickname_invalid","nickname_taken","flight_active","war_closed","roster_full"] else "unitFailed")
	if code<200 or code>=300:
		notice="blocked"
		if kind=="claim":
			rejected=pending
			if not queue.is_empty() and queue[0][0] in ["cancel","result"]: queue.pop_front()
			claim_limit=0
		if kind in ["result","cancel"]: claim_limit=0
		if kind=="team": connections.team_result(false)
		if code==401: token=""
		if kind=="board" or code==401 or code==403: disconnected()
		connections.availability_changed()
		rev=""
		timer=3
		return
	if kind in ["board","team"]:
		if in_battle or not trace.report.is_empty(): return
		var data=decode_board(body)
		var unchanged=kind=="board" and online and atlas!=null and rev!="" and data.get("rev")==rev and not data.has("world") and typeof(data.get("remaining")) in [TYPE_INT,TYPE_FLOAT]
		if unchanged and (data.get("server_id")!=director.server_id or data.get("war_id")!=director.campaign or typeof(data.get("offer_seconds")) not in [TYPE_INT,TYPE_FLOAT]):
			info.outcome="badReply"
			disconnected()
			return
		if not unchanged and not valid_board(data):
			info.outcome="badReply"
			disconnected()
			return
		director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		board_limit=Time.get_ticks_msec()+int(data.offer_seconds*1000)
		online=true
		if not unchanged: apply_board(data)
		elif data.has("squadrons"):
			receive_units(data.squadrons)
			atlas.build_rows()
			panel.queue_redraw()
		if hosted() and queue.is_empty():
			timer=poll_delay()
			if data.remaining>0 and world.get("phase") in ["reset","final"]:
				timer=minf(timer,data.remaining+traffic_rng.randf_range(0.5,4))
		if kind=="team": connections.team_result(true)
	else:
		rev=""
		timer=0
		if kind in ["result","cancel"]: claim_limit=0
		notice="update" if kind=="result" else "pending"
	connections.availability_changed()

func apply_board(data):
	read_health(data.get("specialHp"))
	receive_units(data.get("squadrons"))
	var mine=data.get("mine",[])
	own_flight=mine[0] if mine is Array and mine.size()==1 and mine[0] is String and mine[0].length()==32 and mine[0].is_valid_hex_number(false) else ""
	var offers=data.plans.duplicate()
	timeout_seconds=clampi(int(data.get("timeout_seconds",5400)),60,86400)
	board_limit=Time.get_ticks_msec()+int(data.offer_seconds*1000)
	if data.offer_seconds<=0: offers.clear()
	var fresh=world.get("campaign")!=data.world.campaign or director.server_id!=data.server_id
	if fresh:
		unit_message=""
		if is_instance_valid(connections): connections.nickname.clear()
		if not world.is_empty(): lobby.reset_session()
	director.server_id=data.server_id
	team=data.team if data.get("team") is Dictionary else {}
	lobby.observe_board()
	world=data.world
	world["mode"]=data.get("mode","singleplayer")
	if world.front==null: world.front={}
	maps=data.maps
	director.campaign=world.campaign
	director.spec=data.spec
	director.forecasts=data.forecasts
	director.KEYS=world.nodes.keys()
	director.LINKS.clear()
	sectors.clear()
	extensions=[]
	var missing=false
	for id in data.spec.extensions:
		var policy=data.spec.extensions[id]
		if not policy.enabled: continue
		if policy.marker.begins_with("res://data/") and not policy.marker.contains("..") and FileAccess.file_exists(policy.marker):
			extensions.append(id)
		elif policy.required: missing=true
	if missing: offers.clear()
	for i in director.KEYS.size():
		var k=director.KEYS[i]
		director.LINKS[k]=world.nodes[k].links
		sectors[k]={"letter":("ABCDEFGHIJKLMNOPQRSTUVWXYZ"[i] if i<26 else "A"+"ABCDEFGHIJKLMNOPQRSTUVWXYZ"[i-26])}
	sync_files(offers)
	for k in data.busy:
		if not plans.has(k): blocked[k]="busy"
	notice="missingMod" if missing else "pending" if plans.size()>0 else "recoverHint" if own_flight!="" else "nooffers"
	rev=data.rev
	if fresh:
		if atlas!=null:
			panel.draw.disconnect(atlas.render)
			atlas.sheet.queue_free()
		else: panel=probe.attach()
		catalog.update_calendar(self)
		atlas=load("res://UnitedFront/Atlas.gd").new()
		atlas.setup(self)
		probe.viewer=atlas
		panel.draw.connect(atlas.render)
	atlas.refresh_nodes()
	atlas.opened()
	if not team.is_empty() and world.nodes.has(team.node):
		atlas.selected=team.node
		atlas.build_rows()
	if connections.squad.visible: connections.refresh_team()
	panel.queue_redraw()
	for id in extensions: extension_board.emit(id,world.duplicate(true))

func is_front_title(title):
	# Accept operations issued before the display name changed.
	return title.begins_with("UnitedFront ") or title.begins_with("United Front ")

func sync_files(offers):
	var old=read_json(INDEX)
	var keep={}
	plans={}
	blocked={}
	for k in offers:
		var p=offers[k]
		var name=p.title+".json"
		var path=OPS+name
		if not FileAccess.file_exists(path):
			var f=FileAccess.open(path+".uf_tmp",FileAccess.WRITE)
			if f:
				f.store_string(p.body)
				f.close()
				if FileAccess.get_sha256(path+".uf_tmp")==p.file_hash and not FileAccess.file_exists(path):
					DirAccess.rename_absolute(ProjectSettings.globalize_path(path+".uf_tmp"),ProjectSettings.globalize_path(path))
		if director.verify(p):
			keep[name]=p.file_hash
			plans[k]=p
		else: blocked[k]="File conflict"
	var dir=DirAccess.open(OPS)
	if dir==null: return
	next_sweep=Time.get_ticks_msec()+30000
	for name in dir.get_files():
		if keep.has(name) or not name.is_valid_filename() or not is_front_title(name) or not name.ends_with(".json") or dir.is_link(name): continue
		var path=OPS+name
		var op=decode_board(FileAccess.get_file_as_bytes(path))
		var meta=op.get("_uf")
		if not meta is Dictionary or meta.get("issuer")!="united-front-service" or op.get("title")!=name.trim_suffix(".json"): continue
		if not meta.get("mission") is String or meta.mission.length()!=32 or not meta.get("campaign") is String: continue
		var hash=FileAccess.get_sha256(path)
		if hash!="" and old.get(name)==hash:
			if dir.remove(name)!=OK: keep[name]=hash
		elif hash!="":
			# A lost index or local edit is not proof of ownership. Preserve the file outside NDIV's board.
			var folder="user://uf_review/"
			if DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(folder))==OK:
				var dst=folder+hash+".json"
				if not FileAccess.file_exists(dst):
					DirAccess.rename_absolute(ProjectSettings.globalize_path(path),ProjectSettings.globalize_path(dst))
				elif FileAccess.get_sha256(dst)==hash: dir.remove(name)
	if keep!=old:
		var f=FileAccess.open(INDEX+".tmp",FileAccess.WRITE)
		if f:
			f.store_string(JSON.stringify(keep))
			f.close()
			DirAccess.rename_absolute(ProjectSettings.globalize_path(INDEX+".tmp"),ProjectSettings.globalize_path(INDEX))

func enqueue(kind,path,method,data):
	queue.append([kind,path,method,JSON.stringify(data) if data!=null else ""])
	timer=0

func _process(dt):
	if not enabled or paused_by_user: return
	timer-=dt
	trace.drain(plans)
	if trace.rejection!="":
		notice="Blocked: "+trace.rejection
		trace.rejection=""
	var sc=get_tree().current_scene
	var combat=is_instance_valid(sc) and sc.has_method("my_tsf")
	var r=trace.report
	var now=Time.get_ticks_msec()
	if claim_limit>0 and now>=claim_limit:
		if action in ["claim","cancel","result"]:
			http.cancel_request()
			action=""
		queue=queue.filter(func(job): return not job[0] in ["claim","cancel","result"])
		rejected=pending
		claim_limit=0
		rev=""
		timer=0
		notice="expired"
	if not combat:
		if is_instance_valid(sc) and sc.scene_file_path in ["res://menu.tscn","res://scenes/chibi_lobby.tscn"]: hp_candidates.clear()
		lobby.update()
	if combat:
		if not in_battle and hosted(): next_pulse=now+traffic_rng.randi_range(60000,75000)
		in_battle=true
		var deployed=(pending!="" and pending!=rejected) or (not team.is_empty() and not team.leader)
		if deployed and now>=retry_at and now>=next_pulse and token!="" and world.get("mode","")=="multiplayer":
			next_pulse=now+(traffic_rng.randi_range(60000,75000) if hosted() else 30000)
			pulse.request(config.url+"/v1/presence",[connections.VERSION_HEADER,"Authorization: Bearer "+token],HTTPClient.METHOD_POST)
		var net=get_node_or_null("/root/Net")
		var remote=net!=null and net.has_method("online") and net.online()
		balance_spawns(sc,r,remote,net)
		var can_claim=team.get("leader",true) and (not remote or (net.has_method("is_host") and net.is_host()))
		if not r.is_empty() and not r.watch and pending=="" and can_claim:
			claim_limit=now+timeout_seconds*1000
			pending=r.sortie_id
			enqueue("claim","/v1/claim",HTTPClient.METHOD_POST,{"mission_id":r.mission_id,"file_hash":r.operation_hash,"sortie_id":pending,"extensions":extensions})
		var hud=sc.get("hud")
		# A guest can leave while the host is reading the debrief. Keep the verified
		# seat map once results have been captured, never bind new seats at debrief.
		if not trace.confirmed and pending!="" and net!=null and (not flight_peers.is_empty() or (remote and not team.is_empty())):
			var rows=hud.get("results") if is_instance_valid(hud) else null
			record_slots(net,now,rows is Array and not rows.is_empty())
		if is_instance_valid(hud) and net!=null: trace.read_rows(hud.get("results"),hud.get("grade"),net.get("my_slot"),flight_peers)
	elif in_battle and is_instance_valid(sc) and sc.scene_file_path in ["res://menu.tscn","res://scenes/chibi_lobby.tscn"]:
		in_battle=false
		if not team.is_empty() and not team.get("leader",true):
			timer=traffic_rng.randf_range(2,5)
		flight_peers.clear()
		peer_check_at=0
		var p=plans.get(r.get("node",""))
		if pending!="" and pending!=rejected:
			if p!=null and not r.watch and pending==r.sortie_id and trace.authorized(p) and director.verify(p):
				enqueue("result","/v1/result",HTTPClient.METHOD_POST,{"mission_id":p.mission_id,"file_hash":p.file_hash,"sortie_id":pending,"win":r.win,"beta":r.beta,"mbt":r.mbt,"mlrs":r.get("mlrs",0),"flight_kills":r.flight_kills,"pilot_rows":r.get("pilot_rows",[]),"pyrrhic":r.pyrrhic,"bonus":r.get("bonus",false),"setback":r.get("setback",false)})
			else: enqueue("cancel","/v1/claim/"+pending,HTTPClient.METHOD_DELETE,null)
		pending=""
		trace.reset()
	if not in_battle and trace.report.is_empty():
		if not plans.is_empty() and (not online or now>=board_limit):
			sync_files({})
			rev=""
			if online and queue.is_empty(): timer=traffic_rng.randf_range(0.5,6) if hosted() else 0
			if atlas!=null: atlas.build_rows()
		elif now>=next_sweep:
			sync_files(plans.duplicate())
	if hosted() and panel!=null and panel.visible and timer>30 and online: timer=poll_delay()
	if panel!=null and panel.visible and last_clock!=int(Time.get_ticks_msec()/1000):
		last_clock=int(Time.get_ticks_msec()/1000)
		panel.queue_redraw()
	if action!="" or timer>0 or now<retry_at: return
	if token=="":
		token=config.get("invite","")
		var path=config.get("token_file","")
		if path=="" and config.url.begins_with("http://127.0.0.1:"): path=local_path()
		if path!="" and FileAccess.file_exists(path): token=FileAccess.get_file_as_string(path).strip_edges()
		if token=="":
			disconnected()
			timer=3
			return
	if not queue.is_empty():
		var job=queue[0]
		send(job[0],job[1],job[2],job[3])
	elif not in_battle and trace.report.is_empty():
		timer=poll_delay()
		send("board","/v1/board?known="+rev+"&roster="+str(int(squadrons.get("revision",-1))),HTTPClient.METHOD_GET)


func available_tsf():
	var amount=0
	for n in world.nodes.values(): amount+=int(n.tsf)
	return amount
