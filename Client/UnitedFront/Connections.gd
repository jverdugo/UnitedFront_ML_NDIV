extends Node
var game

const RELEASE="0.202.0"
const MIN_DIRECTOR=RELEASE
const VERSION_HEADER="X-UF-Client: "+RELEASE
var disconnect_button=Button.new()
var recover_button=Button.new()
var release_prompt=ConfirmationDialog.new()
var releasing=""
var report_button=Button.new()
var consent=ConfirmationDialog.new()
var preview=AcceptDialog.new()
var report=TextEdit.new()
var copy_report:Button
var compatibility=Label.new()
var automatic={}
var manual={}

func version_number(value):
	if value.length()>17 or not RegEx.create_from_string("^[0-9]{1,5}\\.[0-9]{1,5}\\.[0-9]{1,5}$").search(value): return -1
	var parts=value.split(".")
	return (int(parts[0])*100000+int(parts[1]))*100000+int(parts[2])

func outcome(result,http_code,headers,profile):
	var hosted=profile.url.begins_with("https://")
	var received=result==HTTPRequest.RESULT_SUCCESS and http_code>=100 and http_code<=599
	var info={"mode":"lan" if profile.get("lan",false) else "guest" if profile.get("guest",false) else "invite" if hosted else "local",
		"tls":"off" if profile.get("lan",false) else "local" if not hosted else "passed" if received else "failed" if result==HTTPRequest.RESULT_TLS_HANDSHAKE_ERROR else "unknown",
		"http":http_code if received else 0,"director":"?","minimum":"?","check":"unverified",
		"outcome":"connected" if received and http_code>=200 and http_code<300 else connection_error(result,http_code,profile)}
	if not received: return info
	for line in headers:
		var key=line.get_slice(":",0).to_lower()
		if key not in ["x-uf-director","x-uf-min-client"]: continue
		var value=line.substr(key.length()+1).strip_edges()
		if version_number(value)<0: continue
		if key=="x-uf-director": info.director=value
		else: info.minimum=value
	if http_code==409 or http_code==200:
		if version_number(info.director)>version_number(RELEASE) or version_number(info.minimum)>version_number(RELEASE):
			info.check="updateMod"
		elif info.director!=RELEASE or info.minimum!=RELEASE:
			info.check="updateDirector"
		elif http_code==200:
			info.check="compatible"
	if blocked(info): info.outcome=info.check
	return info

func blocked(info):
	return info.get("check","") in ["updateMod","updateDirector"]

func refresh_check():
	var info=manual if not manual.is_empty() else automatic
	report_button.disabled=info.is_empty() or not candidate.is_empty()
	compatibility.text="Mod "+RELEASE+"  /  Director ≥ "+MIN_DIRECTOR
	if not info.is_empty():
		compatibility.text=("F7  ·  " if not manual.is_empty() else "")+words[info.check]+"  ·  Mod "+RELEASE+" (≥ "+info.minimum+")  /  Director "+info.director+" (≥ "+MIN_DIRECTOR+")"

func generate_report():
	var info=manual if not manual.is_empty() else automatic
	if info.is_empty(): return
	var engine=Engine.get_version_info()
	report.text="UnitedFront / "+("F7" if not manual.is_empty() else "automatic")+" / UTC "+Time.get_datetime_string_from_system(true)+"Z"
	report.text+="\nOS: "+OS.get_name()+"  Godot: %d.%d.%d"%[engine.major,engine.minor,engine.patch]
	report.text+="\nMod: "+RELEASE+"  Minimum director: "+MIN_DIRECTOR
	for key in ["mode","tls","http","director","minimum","check","outcome"]:
		report.text+="\n"+key+": "+str(info[key])
	preview.popup_centered_clamped(Vector2i(465,365),0.94)

var dialog=AcceptDialog.new()
var directors=OptionButton.new()
var presets=[]
var mode=OptionButton.new()
var address=LineEdit.new()
var port=LineEdit.new()
var invite=LineEdit.new()
var auto_connect_option=CheckBox.new()
var practice_option=CheckBox.new()
var stock_option=Label.new()
var stock_help=Label.new()
var hp_toggle=CheckBox.new()
var hp_help=Label.new()
var nickname=LineEdit.new()
var nickname_edited=false
var joining_name=false

func refresh_pilot():
	var guest=mode.selected==2
	var connected=not practice_option.button_pressed and game.online and not game.squadrons.is_empty()
	var scheme="http://" if mode.selected in [0,3] else "https://"
	var same_host=connected and game.config.url==scheme+address.text.strip_edges()+":"+port.text.strip_edges()
	var same_pilot=same_host and guest==game.config.get("guest",false) and (mode.selected==3)==game.config.get("lan",false)
	pilot_fields.visible=not practice_option.button_pressed
	save_name.visible=same_pilot
	if not nickname_edited:
		var current=game.squadrons.get("nickname","") if same_pilot else ""
		if nickname.text!=current: nickname.text=current
	var title=words.guestHost
	if guest and not practice_option.button_pressed and nickname.text.strip_edges()!="": title+=" · "+nickname.text.strip_edges()
	if mode.get_item_text(2)!=title: mode.set_item_text(2,title)
var pilot_fields=VBoxContainer.new()
var save_name=Button.new()
var name_help=Label.new()

func unit_feedback(key):
	var close_after_save=joining_name and key=="unitSaved"
	joining_name=false
	if not dialog.visible: return
	if key=="unitSaved":
		nickname_edited=false
		nickname.text=game.squadrons.nickname
		if close_after_save: dialog.hide()
	name_help.text=words[key]+"  "+words.callSignHelp
	show_status(key)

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

func settings_column(grid, key):
	var column=VBoxContainer.new()
	column.size_flags_horizontal=Control.SIZE_EXPAND_FILL
	column.custom_minimum_size.x=280
	column.add_theme_constant_override("separation",6)
	grid.add_child(column)
	var heading=Label.new()
	labels[key]=heading
	heading.add_theme_font_size_override("font_size",18)
	heading.add_theme_color_override("font_color",Color("#a9d6ed"))
	column.add_child(heading)
	column.add_child(HSeparator.new())
	return column

func setup(g):
	game=g
	add_child(request)
	request.max_redirects=0
	request.timeout=8
	request.body_size_limit=4000000
	request.request_completed.connect(done)
	add_child(dialog)
	dialog.add_child(consent)
	dialog.add_child(preview)
	report.editable=false
	report.wrap_mode=TextEdit.LINE_WRAPPING_BOUNDARY
	preview.add_child(report)
	preview.visibility_changed.connect(func():
		if not preview.visible: report.clear())
	copy_report=preview.add_button("",true,"copy")
	preview.custom_action.connect(func(_id): DisplayServer.clipboard_set(report.text))
	consent.confirmed.connect(generate_report)
	report_button.pressed.connect(func():
		consent.popup_centered_clamped(Vector2i(440,310),0.94)
		consent.get_cancel_button().grab_focus())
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
			joining_name=false
			request.cancel_request()
			dialog.get_ok_button().disabled=false
			invite.clear()
			credential=""
			candidate={})
	var box=VBoxContainer.new()
	var scroll=ScrollContainer.new()
	scroll.horizontal_scroll_mode=ScrollContainer.SCROLL_MODE_AUTO
	dialog.add_child(scroll)
	box.size_flags_horizontal=Control.SIZE_EXPAND_FILL
	scroll.add_child(box)
	var grid=GridContainer.new()
	grid.add_theme_constant_override("h_separation",20)
	grid.add_theme_constant_override("v_separation",16)
	box.add_child(grid)
	var server=settings_column(grid,"directorSettings")
	var pilot=settings_column(grid,"pilotSettings")
	var campaign=settings_column(grid,"campaignSettings")
	scroll.resized.connect(func():
		grid.columns=3 if scroll.size.x>=940 else 2 if scroll.size.x>=620 else 1)
	directors.fit_to_longest_item=false
	directors.clip_text=true
	mode.add_item("")
	mode.add_item("")
	mode.add_item("")
	for code in game.catalog.languages:
		language.add_item(game.catalog.languages[code].get("language",code))
	language.item_selected.connect(func(index): game.catalog.select(game.catalog.languages.keys()[index]))
	mode.add_item("")
	mode.item_selected.connect(change)
	invite.secret=true
	server.add_child(directors)
	directors.item_selected.connect(select_director)

	name_help.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	name_help.custom_minimum_size=Vector2(280,42)

	var profile_row=HBoxContainer.new()
	pilot_fields.add_child(profile_row)
	nickname.max_length=20
	nickname.text_changed.connect(func(_value):
		nickname_edited=true)
	mode.fit_to_longest_item=false
	mode.clip_text=true
	nickname.size_flags_horizontal=Control.SIZE_EXPAND_FILL
	profile_row.add_child(nickname)
	profile_row.add_child(save_name)
	pilot_fields.add_child(name_help)
	save_name.pressed.connect(func():
		var call_sign=nickname.text.strip_edges()
		if call_sign.length()==1:
			show_status("nickname_invalid")
			return
		game.edit_units({"nickname":call_sign})
		show_status("unitSaving"))
	for pair in [[language,"uiLanguage"],[mode,"connection"],[address,"domain"],[port,"apiPort"],[invite,"invite"]]:
		var label=Label.new()
		labels[pair[1]]=label
		var target=pilot if pair[0]==language else server
		label.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		target.add_child(label)
		target.add_child(pair[0])
	pilot.add_child(pilot_fields)
	status.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	status.custom_minimum_size=Vector2(280,0)
	guidance.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	guidance.custom_minimum_size=Vector2(280,0)
	stock_option.name="UFDirectorStock"
	stock_option.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	stock_option.custom_minimum_size=Vector2(280,36)
	stock_help.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	stock_help.custom_minimum_size=Vector2(280,62)
	auto_connect_option.name="UFAutoConnect"
	auto_connect_option.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	auto_connect_option.custom_minimum_size=Vector2(280,40)
	auto_connect_option.set_pressed_no_signal(game.auto_connect)
	auto_connect_option.toggled.connect(func(on):
		game.set_auto_connect(on)
		auto_connect_option.set_pressed_no_signal(game.auto_connect))
	server.add_child(auto_connect_option)
	practice_option.name="UFPractice"
	practice_option.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	practice_option.custom_minimum_size=Vector2(280,40)
	practice_option.toggled.connect(func(_on): update_stock_option())
	campaign.add_child(practice_option)
	campaign.add_child(stock_option)
	campaign.add_child(stock_help)
	campaign.add_child(HSeparator.new())
	campaign.add_child(hp_toggle)
	hp_toggle.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	hp_toggle.custom_minimum_size=Vector2(280,40)
	hp_toggle.button_pressed=game.mod_hp
	hp_toggle.toggled.connect(func(on):
		game.mod_hp=on
		var pref=FileAccess.open("user://uf_special_hp.json",FileAccess.WRITE)
		if pref: pref.store_string(JSON.stringify({"enabled":on}))
		update_health_help())
	hp_help.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	hp_help.custom_minimum_size=Vector2(280,42)
	campaign.add_child(hp_help)
	pilot.add_child(guidance)
	box.add_child(HSeparator.new())
	box.add_child(status)
	compatibility.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	box.add_child(compatibility)
	pilot.add_child(disconnect_button)
	pilot.add_child(recover_button)
	dialog.add_child(release_prompt)
	disconnect_button.pressed.connect(game.pause_connection)
	recover_button.pressed.connect(func():
		releasing=game.own_flight
		release_prompt.popup_centered_clamped(Vector2i(450,220),0.94)
		release_prompt.get_cancel_button().grab_focus())
	release_prompt.confirmed.connect(func():
		if allowed() and game.online and candidate.is_empty() and releasing!="" and releasing==game.own_flight:
			game.enqueue("cancel","/v1/claim/"+releasing,HTTPClient.METHOD_DELETE,null)
			game.own_flight=""
			availability_changed())
	pilot.add_child(report_button)
	game.catalog.language_changed.connect(refresh_language)
	refresh_language()

func update_health_help():
	hp_toggle.text=words.specialHp
	hp_help.text=words.specialHelp
	if game.mod_hp and (not game.online or game.special_hp.is_empty()):
		hp_help.text+=" "+words.specialMissing

func update_stock_option():
	auto_connect_option.text=words.autoConnectDirector
	practice_option.text=words.practiceMode
	practice_option.tooltip_text=words.practiceHelp
	hp_toggle.visible=not practice_option.button_pressed
	hp_help.visible=not practice_option.button_pressed
	team_button.visible=not practice_option.button_pressed
	stock_option.visible=not practice_option.button_pressed
	if practice_option.button_pressed:
		stock_help.text=words.practiceHelp
		return
	stock_option.text=words.directorStock
	stock_help.text=words.stockLocked
	if game.online and not game.practice:
		stock_help.text=(words.stockCredit+" "+words.stockFit) if game.supply_enabled else words.stockPersonal

func refresh_language():
	words=game.catalog.languages.en.duplicate()
	words.merge(game.catalog.languages[game.catalog.lang],true)
	update_stock_option()
	language.select(game.catalog.languages.keys().find(game.catalog.lang))
	dialog.title="UnitedFront  /  "+words.connection
	dialog.get_ok_button().text=words.connectNow
	cancel_button.text=words.closeConnection
	mode.set_item_text(0,words.localHost)
	mode.set_item_text(1,words.remoteHost)
	mode.set_item_text(2,words.guestHost)
	mode.set_item_text(3,words.lanHost)
	guidance.text=words.connectHelp
	disconnect_button.text=words.disconnectButton
	recover_button.text=words.recoverFlight
	release_prompt.title=words.recoverFlight
	release_prompt.dialog_text=words.releaseWarning
	nickname.placeholder_text=words.callSign
	save_name.text=words.saveCallSign
	update_health_help()
	name_help.text=words.callSignHelp
	report_button.text=words.reportButton
	consent.title=words.reportButton
	consent.dialog_text=words.reportConsent
	consent.dialog_autowrap=true
	consent.get_ok_button().text=words.generate
	consent.get_cancel_button().text=words.cancelReport
	preview.title=words.reportButton
	copy_report.text=words.copyReport
	refresh_check()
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
	refresh_pilot()
	directors.disabled=not candidate.is_empty() or joining_name
	mode.disabled=directors.selected>0 or not candidate.is_empty() or joining_name
	practice_option.disabled=not candidate.is_empty() or not game.team.is_empty() or game.own_flight!="" or not allowed()
	nickname.editable=candidate.is_empty() and not joining_name
	save_name.disabled=not allowed() or not candidate.is_empty() or game.world.get("phase")!="active" or game.own_flight!=""
	disconnect_button.visible=not game.paused_by_user
	recover_button.visible=game.online and game.own_flight!=""
	disconnect_button.disabled=not allowed() or not candidate.is_empty()
	recover_button.disabled=disconnect_button.disabled
	var phase=game.director.phase_text(game.world,words) if game.online else ""
	if game.wing_blocked:
		guidance.text=words[game.lobby.wing_warning()]
	else:
		guidance.text=phase if phase!="" else words.lanHelp if mode.selected==3 else words.connectHelp

func show_status(key):
	status_key=key
	status.text=words[automatic.check] if key=="directorOffline" and blocked(automatic) else words[key]
	refresh_check()

func change(index):
	nickname_edited=false
	nickname.text=game.squadrons.get("nickname","")
	address.editable=index!=0
	invite.editable=index==1
	if index==0: address.text="127.0.0.1"
	elif address.text=="127.0.0.1": address.clear()
	if index==0: port.text="5088"
	elif index==3: port.text="5089"
	elif port.text in ["","5088","5089"]: port.text="5443"
	invite.clear()
	refresh_pilot()

func safe_scene():
	var scene=get_tree().current_scene
	return is_instance_valid(scene) and (scene.scene_file_path=="res://menu.tscn" or game.probe.allowed()) and not game.in_battle

func allowed():
	return safe_scene() and game.pending=="" and game.queue.is_empty() and game.trace.report.is_empty()

func _input(event):
	if not event is InputEventKey or not event.pressed or event.echo: return
	if event.alt_pressed or event.ctrl_pressed or event.meta_pressed: return
	if event.keycode!=KEY_F7 and not (event.keycode==KEY_F9 and not game.online): return
	if not safe_scene(): return
	get_viewport().set_input_as_handled()
	open_connection()

func select_director(index):
	var named=index>0
	mode.disabled=named
	port.editable=not named
	if not named:
		change(mode.selected)
		return
	var url=presets[index-1].url
	mode.select(1 if url.begins_with("https://") else 0)
	change(mode.selected)
	var parts=url.split("://")[1].split(":")
	address.text=parts[0]
	port.text=parts[1] if parts.size()>1 else "443"
	address.editable=false
	invite.editable=false

func open_connection():
	if dialog.visible or not safe_scene(): return
	practice_option.set_pressed_no_signal(game.practice)
	update_health_help()
	update_stock_option()
	if squad.visible: squad.hide()
	if is_instance_valid(game.panel): game.panel.hide()
	nickname.text=game.squadrons.get("nickname","")
	pilot_fields.visible=game.online and not game.squadrons.is_empty()
	directors.clear()
	directors.add_item("Manual")
	presets.clear()
	var entries=game.read_json(game.DIR+"connection.json").get("directors",{})
	if entries is Dictionary:
		for title in entries:
			var entry=entries[title]
			if not entry is Dictionary or not game.valid_url(entry.get("url","")): continue
			if not entry.get("token_file","") is String or entry.get("token_file","")=="" or title.strip_edges()=="": continue
			presets.append(entry)
			directors.add_item(title)
	directors.visible=not presets.is_empty()
	directors.select(0)
	port.editable=true
	var url=game.config.url
	mode.select(3 if game.config.get("lan",false) else 2 if game.config.get("guest",false) else 1 if url.begins_with("https://") else 0)
	change(mode.selected)
	var host=url.split("://")[1].split(":")
	address.text=host[0]
	port.text=host[1] if host.size()>1 else "443"
	for index in range(1,directors.item_count):
		if directors.get_item_text(index)==game.config.get("director_name","") and presets[index-1].url==url:
			directors.select(index)
			select_director(index)
	refresh_pilot()
	var locked=not allowed()
	team_button.disabled=locked or not game.online or game.practice
	dialog.get_ok_button().disabled=locked
	show_status("disconnected" if game.paused_by_user else "pendingSync" if locked else "savedLocally" if game.online else "directorOffline")
	dialog.popup_centered_clamped(Vector2i(1180,556),0.94)

func availability_changed():
	if not words.is_empty():
		update_health_help()
		update_stock_option()
	if squad.visible and not game.online: squad.hide()
	if not dialog.visible or not candidate.is_empty(): return
	var locked=not allowed()
	team_button.disabled=locked or not game.online or game.practice
	dialog.get_ok_button().disabled=locked
	if game.paused_by_user or status_key=="connectionLost" and not game.online: return
	if status_key in ["pendingSync","savedLocally","directorOffline","connectionLost","disconnected"]:
		show_status("pendingSync" if locked else "savedLocally" if game.online else "directorOffline")

func connection_error(result,http_code,profile):
	if result==HTTPRequest.RESULT_CANT_RESOLVE: return "dnsError"
	if result==HTTPRequest.RESULT_TLS_HANDSHAKE_ERROR: return "secureError"
	if result!=HTTPRequest.RESULT_SUCCESS:
		if profile.url.begins_with("http://127.0.0.1:"): return "localOffline"
		if result==HTTPRequest.RESULT_TIMEOUT: return "connectTimeout"
		if result in [HTTPRequest.RESULT_CANT_CONNECT,HTTPRequest.RESULT_CONNECTION_ERROR]: return "unreachable"
		return "badReply"
	if http_code==404 and profile.get("practice",false): return "practiceUnsupported"
	if http_code==429: return "slowDown"
	if http_code in [401,403]:
		if profile.get("lan",false): return "lanDenied"
		if profile.url.begins_with("http://127.0.0.1:"): return "localDenied"
		return "guestDenied" if profile.get("guest",false) else "inviteDenied"
	if http_code>=500: return "serviceDown"
	return "badReply"

func test():
	if not allowed() or dialog.get_ok_button().disabled: return
	if practice_option.button_pressed and (not game.team.is_empty() or game.own_flight!=""):
		show_status("flight_active")
		return
	if not practice_option.button_pressed and nickname_edited and nickname.text.strip_edges().length()==1:
		show_status("nickname_invalid")
		return
	manual={}
	var remote=mode.selected!=0
	var host=address.text.strip_edges()
	var number=port.text.strip_edges()
	if not number.is_valid_int() or number.length()>5 or int(number)<1 or int(number)>65535 or number.begins_with("+"):
		show_status("portError")
		return
	var lan=mode.selected==3
	var url=("https://" if remote and not lan else "http://")+host+":"+str(int(number))
	var numeric=RegEx.create_from_string("^[0-9.]+$").search(host)!=null
	if not game.valid_url(url,lan) or host.length()>253 or (numeric and not host.is_valid_ip_address()):
		show_status("addressError")
		return
	for part in host.split("."):
		if part.is_empty() or part.length()>63 or part.begins_with("-") or part.ends_with("-"):
			show_status("addressError")
			return
	var profile={"practice":practice_option.button_pressed,"url":url,"poll_seconds":game.config.get("poll_seconds",5)}
	if directors.selected>0:
		var entry=presets[directors.selected-1]
		if url!=entry.url:
			show_status("addressError")
			return
		profile.director_name=directors.get_item_text(directors.selected)
		profile.token_file=entry.token_file
		credential=FileAccess.get_file_as_string(entry.token_file).strip_edges() if FileAccess.file_exists(entry.token_file) else ""
	elif lan:
		profile.lan=true
		credential=game.config.get("invite","") if game.config.get("lan",false) and url==game.config.url else ""
		if not credential.begins_with("lan."): credential="lan."+Crypto.new().generate_random_bytes(32).hex_encode()
		profile.invite=credential
	elif remote:
		profile.guest=mode.selected==2
		credential=invite.text.strip_edges()
		if credential=="" and not game.config.has("director_name") and url==game.config.url and profile.guest==game.config.get("guest",false):
			credential=game.config.get("invite","")
		if profile.guest and credential=="":
			credential=game.read_json("user://uf_pilot_"+url.sha256_text()+".json").get("token","guest.register")
		profile.invite=credential
	else:
		var path=game.local_path(url)
		if not game.config.has("director_name") and url==game.config.url and game.config.get("token_file","")!="": profile.token_file=game.config.token_file
		credential=FileAccess.get_file_as_string(path).strip_edges() if FileAccess.file_exists(path) else ""
	if not remote and credential=="":
		automatic={}
		show_status("localMissing")
		return
	if credential=="" or credential.contains("\n") or credential.contains("\r"):
		show_status("inviteDenied" if remote else "localMissing")
		return
	var headers=[VERSION_HEADER,"Authorization: Bearer "+credential]
	if profile.get("guest",false): headers.append("X-UF-Register: 2")
	if profile.practice: headers.append("X-UF-Mode: practice")
	if request.request(url+(game.PRACTICE_BOARD if profile.practice else "/v1/board"),headers)!=OK:
		show_status("addressError")
		return
	candidate=profile
	team_button.disabled=true
	dialog.get_ok_button().disabled=true
	show_status("testing")

func done(result,code,_headers,body):
	if candidate.is_empty() or not dialog.visible: return
	var profile=candidate
	manual=outcome(result,code,_headers,profile)
	candidate={}
	availability_changed()
	if not allowed():
		show_status("pendingSync")
		return
	if blocked(manual):
		show_status(manual.check)
		return
	if code==401 and profile.get("guest",false) and credential!="guest.register":
		credential="guest.register"
		profile.invite=credential
		var headers=[VERSION_HEADER,"X-UF-Register: 2","Authorization: Bearer "+credential]
		if profile.practice: headers.append("X-UF-Mode: practice")
		if request.request(profile.url+(game.PRACTICE_BOARD if profile.practice else "/v1/board"),headers)==OK:
			candidate=profile
			dialog.get_ok_button().disabled=true
			return
	if result!=HTTPRequest.RESULT_SUCCESS or code!=200:
		show_status(connection_error(result,code,profile))
		return
	var data=game.decode_board(body)
	if not game.valid_board(data,profile.practice):
		manual.outcome="badReply"
		show_status("badReply")
		return
	if profile.get("guest",false):
		if not credential.begins_with("pilot2."):
			credential=""
			for header in _headers:
				if header.to_lower().begins_with("x-uf-pilot:"):
					credential=header.get_slice(":",1).strip_edges()
			if not RegEx.create_from_string("^pilot2[.][a-f0-9]{32}[.][a-f0-9]{64}[.][a-f0-9]{64}$").search(credential):
				show_status("badReply")
				return
			profile.invite=credential
		var vault=FileAccess.open("user://uf_pilot_"+profile.url.sha256_text()+".json",FileAccess.WRITE)
		if not vault:
			show_status("profileError")
			return
		vault.store_string(JSON.stringify({"token":credential}))
		vault.close()
	var submit_name=nickname_edited and not profile.practice
	var desired=nickname.text.strip_edges()
	if game.switch_host(profile,credential,data):
		automatic=manual.duplicate()
		manual={}
		refresh_check()
		game.director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		if submit_name and desired!=game.squadrons.get("nickname",""):
			nickname.text=desired
			if game.squadrons.is_empty() or game.world.get("phase")!="active" or game.own_flight!="" or not allowed():
				show_status("flight_active" if game.own_flight!="" else "unitFailed")
				return
			joining_name=true
			game.edit_units({"nickname":desired})
			show_status("unitSaving")
			return
		dialog.hide()
	else:
		show_status("profileError")

func multiplayer_base():
	var net=get_node_or_null("/root/Net")
	return net!=null and net.has_method("online") and net.online() and game.probe.allowed()

func open_team(_action):
	if game.practice or not game.online or not allowed(): return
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

	if game.world.get("supply") is Dictionary:
		var stock=game.world.supply
		summary.text+="\n"+words.stockSplit % [int(stock.percent),int(stock.get("order_percent",stock.percent))]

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
