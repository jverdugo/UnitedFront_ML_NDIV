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

func setup(g):
	game=g
	var catalog=load(g.DIR+"Catalog.gd").new()
	catalog.setup(g)
	g.world.erase("calendar")
	words=catalog.languages.en.duplicate()
	words.merge(catalog.languages[catalog.lang],true)
	add_child(request)
	request.max_redirects=0
	request.timeout=8
	request.body_size_limit=4000000
	request.request_completed.connect(done)
	add_child(dialog)
	dialog.title="United Front  /  "+words.connection
	dialog.dialog_hide_on_ok=false
	dialog.get_ok_button().text=words.connectNow
	dialog.add_cancel_button(words.closeConnection)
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
	mode.add_item(words.localHost)
	mode.add_item(words.remoteHost)
	mode.item_selected.connect(change)
	invite.secret=true
	for pair in [[mode,words.connection],[address,words.domain],[port,words.apiPort],[invite,words.invite]]:
		var label=Label.new()
		label.text=pair[1]
		box.add_child(label)
		box.add_child(pair[0])
	status.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	status.custom_minimum_size=Vector2(280,52)
	box.add_child(status)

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
	if not event is InputEventKey or event.keycode!=KEY_F8 or not event.pressed or event.echo or not allowed(): return
	get_viewport().set_input_as_handled()
	if game.panel!=null: game.panel.hide()
	var url=game.config.url
	mode.select(1 if url.begins_with("https://") else 0)
	change(mode.selected)
	var host=url.split("://")[1].split(":")
	address.text=host[0]
	port.text=host[1] if host.size()>1 else "443"
	status.text=words.savedLocally
	dialog.popup_centered(Vector2i(440,410))

func test():
	var remote=mode.selected==1
	var host=address.text.strip_edges()
	var url=("https://" if remote else "http://")+host+":"+port.text.strip_edges()
	if not game.valid_url(url) or not port.text.is_valid_int() or port.text.strip_edges()=="":
		status.text=words.badConnection
		return
	candidate={"url":url,"poll_seconds":game.config.get("poll_seconds",5)}
	if remote:
		credential=invite.text.strip_edges()
		if credential=="" and url==game.config.url: credential=game.config.get("invite","")
		candidate.invite=credential
	else:
		var path=OS.get_environment("LOCALAPPDATA").path_join("UnifiedFront/solo.token")
		credential=FileAccess.get_file_as_string(path).strip_edges() if FileAccess.file_exists(path) else ""
	if credential=="" or credential.contains("\n") or credential.contains("\r"):
		status.text=words.badConnection
		return
	if request.request(url+"/v1/board",["Authorization: Bearer "+credential])!=OK:
		status.text=words.badConnection
		return
	dialog.get_ok_button().disabled=true
	status.text=words.testing

func done(result,code,_headers,body):
	dialog.get_ok_button().disabled=false
	status.text=words.badConnection
	if result!=HTTPRequest.RESULT_SUCCESS or code!=200 or not allowed(): return
	var data=JSON.parse_string(body.get_string_from_utf8())
	if not data is Dictionary or not data.has_all(["world","plans","spec","maps","rev","remaining","forecasts","busy"]): return
	if game.switch_host(candidate,credential,data):
		game.director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		dialog.hide()
