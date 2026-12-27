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
var extensions=[]
var config={}
var token=""
var rev=""
var timer=0.0
var http:HTTPRequest
var action=""
var queue=[]
var in_battle=false
var pending=""
var rejected=""
var last_clock=-1
var enabled=false
var lobby
var timeout_seconds=5400
var claim_limit=0
var board_limit=0
var connections
const PROFILE="user://uf_connection.json"

func read_json(path):
	if not FileAccess.file_exists(path): return {}
	var value=JSON.parse_string(FileAccess.get_file_as_string(path))
	return value if value is Dictionary else {}

func _ready():
	probe=get_node_or_null("/root/UnitedFrontUI")
	if probe==null or not probe.enabled() or DisplayServer.get_name()=="headless": return
	connect_service()

func connect_service():
	config=read_json(DIR+"connection.json")
	var saved=read_json(PROFILE)
	if saved.has("url"): config=saved
	var url=config.get("url","")
	if not valid_url(url): config={"url":"http://127.0.0.1:5088"}
	process_mode=Node.PROCESS_MODE_ALWAYS
	director=load(DIR+"ViewModel.gd").new()
	rules=director
	trace=load(DIR+"Telemetry.gd").new()
	trace.auth=director
	OS.add_logger(trace)
	http=HTTPRequest.new()
	add_child(http)
	http.timeout=8
	http.max_redirects=0
	http.body_size_limit=4000000
	http.request_completed.connect(response)
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OPS))
	enabled=true
	catalog=load(DIR+"Catalog.gd").new()
	catalog.setup(self)
	lobby=load(DIR+"LobbySync.gd").new()
	lobby.name="LobbySync"
	add_child(lobby)
	lobby.setup(self)
	connections=load(DIR+"Connections.gd").new()
	add_child(connections)
	connections.setup(self)
	token=config.get("invite","")

func valid_url(url):
	if not url is String: return false
	var re=RegEx.create_from_string("^https?://([a-zA-Z0-9.-]+):([0-9]{1,5})$")
	var m=re.search(url)
	if not m and url.begins_with("https://"): m=re.search(url+":443")
	return m!=null and (url.begins_with("https://") or m.get_string(1)=="127.0.0.1") and int(m.get_string(2))>=1 and int(m.get_string(2))<=65535

func switch_host(profile,credential,data):
	if in_battle or pending!="" or not queue.is_empty() or not trace.report.is_empty(): return false
	var f=FileAccess.open(PROFILE,FileAccess.WRITE)
	if not f: return false
	f.store_string(JSON.stringify(profile))
	f.close()
	http.cancel_request()
	lobby.reset_session()
	claim_limit=0
	action=""
	config=profile
	token=credential
	rev=""
	world={}
	sectors={}
	director.LINKS.clear()
	sync_files({})
	online=true
	timer=5
	apply_board(data)
	return true

func _exit_tree():
	if trace!=null: OS.remove_logger(trace)

func decode_board(body):
	# Proxies may return HTML or an empty response.
	var json=JSON.new()
	if json.parse(body.get_string_from_utf8())!=OK or not json.data is Dictionary: return {}
	return json.data

func valid_board(data):
	if not data.has_all(["world","plans","spec","maps","rev","remaining","forecasts","busy"]): return false
	if not data.world is Dictionary or not data.spec is Dictionary or not data.maps is Dictionary or not data.plans is Dictionary: return false
	if not data.forecasts is Array or not data.busy is Array or not data.rev is String or typeof(data.remaining) not in [TYPE_INT,TYPE_FLOAT]: return false
	if not data.world.has_all(["nodes","campaign","day","turn","stock","front","calendar","player_node","reports","history","held","totals","outcome","played","discarded"]): return false
	if not data.world.nodes is Dictionary or data.world.nodes.size()<2 or data.world.nodes.size()>24: return false
	if not data.spec.has_all(["extensions","base","beach","chart","hold","days","priorities"]): return false
	for k in data.plans:
		var p=data.plans[k]
		if not p is Dictionary or not p.has_all(["title","body","file_hash","mission_id","node","map_id"]): return false
		if not p.title is String or not p.body is String or not data.world.nodes.has(k): return false
		if not is_front_title(p.title) or not p.title.is_valid_filename() or p.body.sha256_text()!=p.file_hash: return false
		var op=decode_board(p.body.to_utf8_buffer())
		if op.get("title")!=p.title or not op.get("_uf") is Dictionary or op._uf.get("mission")!=p.mission_id or op._uf.get("campaign")!=data.world.campaign: return false
		p.op=op
	return true

func disconnected():
	online=false
	rev=""
	notice="offline"
	timer=4
	if connections==null: return
	connections.availability_changed()
	if is_instance_valid(panel) and panel.visible:
		panel.hide()
		connections.open_connection()

func send(kind,path,method,payload=""):
	action=kind
	if http.request(config.url+path,["Authorization: Bearer "+token,"Content-Type: application/json"],method,payload)!=OK:
		action=""
		disconnected()

func response(result,code,_headers,body):
	var kind=action
	action=""
	if result!=HTTPRequest.RESULT_SUCCESS or code>=500 or code==429:
		disconnected()
		return
	if kind!="board": queue.pop_front()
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
		if not unchanged and not valid_board(data):
			disconnected()
			return
		director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		board_limit=director.end_ms
		online=true
		if not unchanged: apply_board(data)
		if kind=="team": connections.team_result(true)
	else:
		rev=""
		timer=0
		if kind in ["result","cancel"]: claim_limit=0
		notice="update" if kind=="result" else "pending"
	connections.availability_changed()

func apply_board(data):
	var offers=data.plans.duplicate()
	timeout_seconds=clampi(int(data.get("timeout_seconds",5400)),60,86400)
	board_limit=Time.get_ticks_msec()+int(data.remaining*1000)
	team=data.team if data.get("team") is Dictionary else {}
	lobby.observe_board()
	var fresh=world.get("campaign")!=data.world.campaign
	world=data.world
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
		sectors[k]={"letter":"ABCDEFGHIJKLMNOPQRSTUVWXYZ"[i]}
	sync_files(offers)
	for k in data.busy:
		if not plans.has(k): blocked[k]="busy"
	notice="missingMod" if missing else "pending" if plans.size()>0 else "nooffers"
	rev=data.rev
	if fresh:
		if atlas!=null:
			panel.draw.disconnect(atlas.render)
			atlas.sheet.queue_free()
		else: panel=probe.attach()
		catalog.update_calendar(self)
		atlas=load(DIR+"Atlas.gd").new()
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
	for name in old:
		if keep.has(name) or not name.is_valid_filename() or not is_front_title(name) or not name.ends_with(".json") or dir.is_link(name): continue
		var path=OPS+name
		if not FileAccess.file_exists(path) or FileAccess.get_sha256(path)!=old[name]: continue
		var op=read_json(path)
		if op.get("title","")+".json"!=name or op.get("_uf",{}).get("issuer")!="united-front-service": continue
		if dir.remove(name)!=OK: keep[name]=old[name]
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
	if not enabled: return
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
	if not combat: lobby.update()
	if combat:
		in_battle=true
		var net=get_node_or_null("/root/Net")
		var remote=net!=null and net.has_method("online") and net.online()
		var can_claim=team.get("leader",true) and (not remote or (net.has_method("is_host") and net.is_host()))
		if not r.is_empty() and not r.watch and pending=="" and can_claim:
			claim_limit=now+timeout_seconds*1000
			pending=r.sortie_id
			enqueue("claim","/v1/claim",HTTPClient.METHOD_POST,{"mission_id":r.mission_id,"file_hash":r.operation_hash,"sortie_id":pending,"extensions":extensions})
		var hud=sc.get("hud")
		if is_instance_valid(hud) and net!=null: trace.read_rows(hud.get("results"),hud.get("grade"),net.get("my_slot"))
	elif in_battle and is_instance_valid(sc) and sc.scene_file_path in ["res://menu.tscn","res://scenes/chibi_lobby.tscn"]:
		in_battle=false
		var p=plans.get(r.get("node",""))
		if pending!="" and pending!=rejected:
			if p!=null and not r.watch and pending==r.sortie_id and trace.authorized(p) and director.verify(p):
				enqueue("result","/v1/result",HTTPClient.METHOD_POST,{"mission_id":p.mission_id,"file_hash":p.file_hash,"sortie_id":pending,"win":r.win,"beta":r.beta,"mbt":r.mbt,"mlrs":r.get("mlrs",0),"flight_kills":r.flight_kills,"pyrrhic":r.pyrrhic,"bonus":r.get("bonus",false),"setback":r.get("setback",false)})
			else: enqueue("cancel","/v1/claim/"+pending,HTTPClient.METHOD_DELETE,null)
		pending=""
		trace.reset()
	if not in_battle and not online and board_limit>0 and now>=board_limit and claim_limit==0 and not plans.is_empty():
		sync_files({})
		rev=""
	if panel!=null and panel.visible and last_clock!=int(Time.get_ticks_msec()/1000):
		last_clock=int(Time.get_ticks_msec()/1000)
		panel.queue_redraw()
	if action!="" or timer>0: return
	if token=="":
		token=config.get("invite","")
		var path=config.get("token_file","")
		if path=="" and config.url.begins_with("http://127.0.0.1:"): path=OS.get_environment("LOCALAPPDATA").path_join("UnitedFront/solo.token")
		if path!="" and FileAccess.file_exists(path): token=FileAccess.get_file_as_string(path).strip_edges()
		if token=="":
			disconnected()
			timer=3
			return
	if not queue.is_empty():
		var job=queue[0]
		send(job[0],job[1],job[2],job[3])
	elif not in_battle and trace.report.is_empty():
		timer=clampf(config.get("poll_seconds",5),2,60)
		send("board","/v1/board?known="+rev,HTTPClient.METHOD_GET)


func available_tsf():
	var amount=0
	for n in world.nodes.values(): amount+=int(n.tsf)
	return amount
