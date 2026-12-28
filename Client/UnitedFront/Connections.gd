extends Node
var game
var dialog=AcceptDialog.new()
var mode=OptionButton.new()
var address=LineEdit.new()
var port=LineEdit.new()
var invite=LineEdit.new()
var status=Label.new()
var guidance=Label.new()
var request=HTTPRequest.new()
var candidate={}
var credential=""
var words={}
var language=OptionButton.new()
var labels={}
var cancel_button
var team_button
var squad=AcceptDialog.new()
var code=LineEdit.new()
var auto_follow=CheckBox.new()
var share=Button.new()
var join=Button.new()
var leave=Button.new()
var copy_code=Button.new()
var summary=Label.new()
var team_feedback=Label.new()
var status_key="savedLocally"

func setup(g):
	game=g
	add_child(request)
	request.max_redirects=0
	request.timeout=8
	request.body_size_limit=4000000
	request.request_completed.connect(done)
	add_child(dialog)
	dialog.dialog_hide_on_ok=false
	cancel_button=dialog.add_cancel_button("")
	team_button=dialog.add_button("",true,"team")
	dialog.custom_action.connect(open_team)
	dialog.confirmed.connect(test)
	add_child(squad)
	var stack=VBoxContainer.new()
	squad.add_child(stack)
	for control in [auto_follow,summary,share,code,copy_code,join,leave,team_feedback]:
		stack.add_child(control)
	for label in [summary,team_feedback]:
		label.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		label.custom_minimum_size=Vector2(285,62)
	auto_follow.button_pressed=game.lobby.automatic
	auto_follow.toggled.connect(game.lobby.set_auto)
	code.max_length=12
	copy_code.pressed.connect(func():
		if not game.team.is_empty(): DisplayServer.clipboard_set(game.team.code))
	share.pressed.connect(func(): team_action("share"))
	join.pressed.connect(func(): team_action("join"))
	leave.pressed.connect(func(): team_action("leave"))
	dialog.visibility_changed.connect(func():
		if not dialog.visible:
			request.cancel_request()
			dialog.get_ok_button().disabled=false
			invite.clear()
			credential=""
			candidate={})
	var box=VBoxContainer.new()
	dialog.add_child(box)
	mode.add_item("")
	mode.add_item("")
	for code in game.catalog.languages:
		language.add_item(game.catalog.languages[code].get("language",code))
	language.item_selected.connect(func(index): game.catalog.select(game.catalog.languages.keys()[index]))
	mode.add_item("")
	mode.item_selected.connect(change)
	invite.secret=true
	for pair in [[language,"uiLanguage"],[mode,"connection"],[address,"domain"],[port,"apiPort"],[invite,"invite"]]:
		var label=Label.new()
		labels[pair[1]]=label
		box.add_child(label)
		box.add_child(pair[0])
	status.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	status.custom_minimum_size=Vector2(280,42)
	guidance.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	guidance.custom_minimum_size=Vector2(280,88)
	box.add_child(guidance)
	box.add_child(status)
	game.catalog.language_changed.connect(refresh_language)
	refresh_language()

func refresh_language():
	words=game.catalog.languages.en.duplicate()
	words.merge(game.catalog.languages[game.catalog.lang],true)
	language.select(game.catalog.languages.keys().find(game.catalog.lang))
	dialog.title="UnitedFront  /  "+words.connection
	dialog.get_ok_button().text=words.connectNow
	cancel_button.text=words.closeConnection
	mode.set_item_text(0,words.localHost)
	mode.set_item_text(1,words.remoteHost)
	mode.set_item_text(2,words.guestHost)
	guidance.text=words.connectHelp
	team_button.text=words.team
	squad.title="UnitedFront  /  "+words.team
	auto_follow.text=words.autoFollow
	share.text=words.share
	join.text=words.join
	leave.text=words.leave
	copy_code.text=words.copyCode
	code.placeholder_text=words.code
	refresh_team()
	for key in labels: labels[key].text=words[key]
	show_status(status_key)
	if is_instance_valid(game.panel): game.panel.queue_redraw()

func _process(_dt):
	if not dialog.visible or words.is_empty(): return
	var phase=game.director.phase_text(game.world,words) if game.online else ""
	guidance.text=phase if phase!="" else words.connectHelp

func show_status(key):
	status_key=key
	status.text=words[key]

func change(index):
	address.editable=index!=0
	invite.editable=index==1
	if index==0: address.text="127.0.0.1"
	elif address.text=="127.0.0.1": address.clear()
	if index==0: port.text="5088"
	elif port.text=="" or port.text=="5088": port.text="5443"
	invite.clear()

func safe_scene():
	var scene=get_tree().current_scene
	return is_instance_valid(scene) and (scene.scene_file_path=="res://menu.tscn" or game.probe.allowed()) and not game.in_battle

func allowed():
	return safe_scene() and game.pending=="" and game.queue.is_empty() and game.trace.report.is_empty()

func _input(event):
	if not event is InputEventKey or not event.pressed or event.echo: return
	if event.keycode!=KEY_F7 and not (event.keycode==KEY_F9 and not game.online): return
	if not safe_scene(): return
	get_viewport().set_input_as_handled()
	open_connection()

func open_connection():
	if dialog.visible or not safe_scene(): return
	if squad.visible: squad.hide()
	if is_instance_valid(game.panel): game.panel.hide()
	var url=game.config.url
	mode.select(2 if game.config.get("guest",false) else 1 if url.begins_with("https://") else 0)
	change(mode.selected)
	var host=url.split("://")[1].split(":")
	address.text=host[0]
	port.text=host[1] if host.size()>1 else "443"
	var locked=not allowed()
	team_button.disabled=locked or not game.online
	dialog.get_ok_button().disabled=locked
	show_status("pendingSync" if locked else "savedLocally" if game.online else "directorOffline")
	dialog.popup_centered(Vector2i(475,570))

func availability_changed():
	if squad.visible and not game.online: squad.hide()
	if not dialog.visible or not candidate.is_empty(): return
	var locked=not allowed()
	team_button.disabled=locked or not game.online
	dialog.get_ok_button().disabled=locked
	if status_key in ["pendingSync","savedLocally","directorOffline"]:
		show_status("pendingSync" if locked else "savedLocally" if game.online else "directorOffline")

func connection_error(result,http_code,profile):
	if result==HTTPRequest.RESULT_CANT_RESOLVE: return "dnsError"
	if result==HTTPRequest.RESULT_TLS_HANDSHAKE_ERROR: return "secureError"
	if result!=HTTPRequest.RESULT_SUCCESS:
		if profile.url.begins_with("http://"): return "localOffline"
		if result==HTTPRequest.RESULT_TIMEOUT: return "connectTimeout"
		if result in [HTTPRequest.RESULT_CANT_CONNECT,HTTPRequest.RESULT_CONNECTION_ERROR]: return "unreachable"
		return "badReply"
	if http_code==429: return "slowDown"
	if http_code in [401,403]:
		if profile.url.begins_with("http://"): return "localOffline"
		return "guestDenied" if profile.get("guest",false) else "inviteDenied"
	if http_code>=500: return "serviceDown"
	return "badReply"

func test():
	if not allowed() or dialog.get_ok_button().disabled: return
	var remote=mode.selected!=0
	var host=address.text.strip_edges()
	var number=port.text.strip_edges()
	if not number.is_valid_int() or number.length()>5 or int(number)<1 or int(number)>65535 or number.begins_with("+"):
		show_status("portError")
		return
	var url=("https://" if remote else "http://")+host+":"+str(int(number))
	var numeric=RegEx.create_from_string("^[0-9.]+$").search(host)!=null
	if not game.valid_url(url) or host.length()>253 or (numeric and not host.is_valid_ip_address()):
		show_status("addressError")
		return
	for part in host.split("."):
		if part.is_empty() or part.length()>63 or part.begins_with("-") or part.ends_with("-"):
			show_status("addressError")
			return
	var profile={"url":url,"poll_seconds":game.config.get("poll_seconds",5)}
	if remote:
		profile.guest=mode.selected==2
		credential=invite.text.strip_edges()
		if credential=="" and url==game.config.url and profile.guest==game.config.get("guest",false):
			credential=game.config.get("invite","")
		if profile.guest and credential=="": credential="guest."+Crypto.new().generate_random_bytes(32).hex_encode()
		profile.invite=credential
	else:
		var path=OS.get_environment("LOCALAPPDATA").path_join("UnitedFront/solo.token")
		credential=FileAccess.get_file_as_string(path).strip_edges() if FileAccess.file_exists(path) else ""
	if not remote and credential=="":
		show_status("localMissing")
		return
	if credential=="" or credential.contains("\n") or credential.contains("\r"):
		show_status("inviteDenied" if remote else "localMissing")
		return
	if request.request(url+"/v1/board",["Authorization: Bearer "+credential])!=OK:
		show_status("addressError")
		return
	candidate=profile
	team_button.disabled=true
	dialog.get_ok_button().disabled=true
	show_status("testing")

func done(result,code,_headers,body):
	if candidate.is_empty() or not dialog.visible: return
	var profile=candidate
	candidate={}
	availability_changed()
	if not allowed():
		show_status("pendingSync")
		return
	if result!=HTTPRequest.RESULT_SUCCESS or code!=200:
		show_status(connection_error(result,code,profile))
		return
	var data=game.decode_board(body)
	if not game.valid_board(data):
		show_status("badReply")
		return
	if game.switch_host(profile,credential,data):
		game.director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		dialog.hide()
	else:
		show_status("profileError")

func multiplayer_base():
	var net=get_node_or_null("/root/Net")
	return net!=null and net.has_method("online") and net.online() and game.probe.allowed()

func open_team(_action):
	if not game.online or not allowed(): return
	dialog.hide()
	code.clear()
	team_feedback.text=""
	refresh_team()
	squad.popup_centered(Vector2i(430,375))

func refresh_team():
	var selected=game.atlas.selected if game.atlas!=null else ""
	var active=not game.team.is_empty()
	var ready=game.lobby.ready_at_base()
	var host=game.lobby.leader
	share.disabled=not ready or not game.plans.has(selected) or active
	join.disabled=not ready or active
	leave.disabled=not active or not game.online or not allowed()
	copy_code.visible=active
	share.visible=not active and host
	join.visible=not active and not host
	code.visible=active or not host
	leave.visible=active
	if not active and not code.editable: code.clear()
	code.editable=not active
	if active:
		code.text=game.team.code
		var role=words.leader if game.team.leader else words.wing
		var p=game.plans.get(game.team.node,{})
		summary.text=role+"  /  "+str(int(game.team.members))+"\n"+p.get("title",words.missingMod)
	else:
		summary.text=words.teamHelp if ready else words.teamBase
		if ready and host and game.plans.has(selected): summary.text=game.plans[selected].title

func team_action(kind):
	if not allowed() or not game.online or (kind!="leave" and not multiplayer_base()): return
	if kind=="share":
		if game.atlas==null or not game.plans.has(game.atlas.selected): return
		if not game.lobby.share(game.plans[game.atlas.selected].mission_id): return
	elif kind=="join":
		var value=code.text.strip_edges().to_lower()
		if value.length()!=12 or not game.lobby.request_offer(value):
			team_result(false)
			return
	else: game.lobby.clear_team()
	refresh_team()
	team_feedback.text=words.testing

func team_result(ok):
	if not squad.visible: return
	if ok: code.clear()
	team_feedback.text=words.teamDone if ok else words.teamError
	refresh_team()
