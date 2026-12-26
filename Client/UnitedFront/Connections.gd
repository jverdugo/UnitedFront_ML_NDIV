extends Node
var game
var dialog=AcceptDialog.new()
var mode=OptionButton.new()
var address=LineEdit.new()
var port=LineEdit.new()
var invite=LineEdit.new()
var status=Label.new()
var request=HTTPRequest.new()
var candidate={}
var credential=""
var words={}
var language=OptionButton.new()
var labels={}
var cancel_button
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
	dialog.confirmed.connect(test)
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
	mode.item_selected.connect(change)
	invite.secret=true
	for pair in [[language,"uiLanguage"],[mode,"connection"],[address,"domain"],[port,"apiPort"],[invite,"invite"]]:
		var label=Label.new()
		labels[pair[1]]=label
		box.add_child(label)
		box.add_child(pair[0])
	status.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	status.custom_minimum_size=Vector2(280,52)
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
	for key in labels: labels[key].text=words[key]
	show_status(status_key)
	if is_instance_valid(game.panel): game.panel.queue_redraw()

func show_status(key):
	status_key=key
	status.text=words[key]

func change(index):
	address.editable=index==1
	invite.editable=index==1
	address.text="127.0.0.1" if index==0 else ""
	port.text="5088" if index==0 else "5443"
	invite.clear()

func allowed():
	var scene=get_tree().current_scene
	return is_instance_valid(scene) and (scene.scene_file_path=="res://menu.tscn" or game.probe.allowed()) and not game.in_battle and game.pending=="" and game.queue.is_empty() and game.trace.report.is_empty()

func _input(event):
	if not event is InputEventKey or event.keycode!=KEY_F7 or not event.pressed or event.echo or not allowed(): return
	get_viewport().set_input_as_handled()
	if game.panel!=null: game.panel.hide()
	var url=game.config.url
	mode.select(1 if url.begins_with("https://") else 0)
	change(mode.selected)
	var host=url.split("://")[1].split(":")
	address.text=host[0]
	port.text=host[1] if host.size()>1 else "443"
	show_status("savedLocally")
	dialog.popup_centered(Vector2i(440,495))

func test():
	var remote=mode.selected==1
	var host=address.text.strip_edges()
	var url=("https://" if remote else "http://")+host+":"+port.text.strip_edges()
	if not game.valid_url(url) or not port.text.is_valid_int() or port.text.strip_edges()=="":
		show_status("badConnection")
		return
	candidate={"url":url,"poll_seconds":game.config.get("poll_seconds",5)}
	if remote:
		credential=invite.text.strip_edges()
		if credential=="" and url==game.config.url: credential=game.config.get("invite","")
		candidate.invite=credential
	else:
		var path=OS.get_environment("LOCALAPPDATA").path_join("UnitedFront/solo.token")
		credential=FileAccess.get_file_as_string(path).strip_edges() if FileAccess.file_exists(path) else ""
	if credential=="" or credential.contains("\n") or credential.contains("\r"):
		show_status("badConnection")
		return
	if request.request(url+"/v1/board",["Authorization: Bearer "+credential])!=OK:
		show_status("badConnection")
		return
	dialog.get_ok_button().disabled=true
	show_status("testing")

func done(result,code,_headers,body):
	dialog.get_ok_button().disabled=false
	show_status("badConnection")
	if result!=HTTPRequest.RESULT_SUCCESS or code!=200 or not allowed(): return
	var data=JSON.parse_string(body.get_string_from_utf8())
	if not data is Dictionary or not data.has_all(["world","plans","spec","maps","rev","remaining","forecasts","busy"]): return
	if game.switch_host(candidate,credential,data):
		game.director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		dialog.hide()
