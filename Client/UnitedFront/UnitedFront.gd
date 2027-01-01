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
var supply_enabled=false
const SUPPLY_PREF="user://uf_tsf_supply.json"

func load_supply_preference():
	# The test launcher supplies an initial default, never overrides a saved opt-out.
	supply_enabled=read_json(SUPPLY_PREF).get("enabled",OS.get_environment("UF_STOCK_TEST")=="1")==true

func can_change_supply():
	return not online and action=="" and connections.candidate.is_empty() and not in_battle and not confirming and pending=="" and trace.report.is_empty()

func set_supply_enabled(on):
	if on==supply_enabled or not can_change_supply(): return
	var pref=FileAccess.open(SUPPLY_PREF,FileAccess.WRITE)
	if pref==null: return
	pref.store_string(JSON.stringify({"enabled":on}))
	pref.flush()
	var saved=pref.get_error()==OK
	pref.close()
	if not saved: return
	supply_enabled=on
	timer=0.0
	if not on:
		cancel_loadout()
		hold_status="holdPersonal"
		hangar_status()
	else:
		bridge_checked=false
		refresh_supply()

var stock_bridge
var release_after_battle=false
var bridge_checked=false

func supply_adapter():
	if stock_bridge!=null and is_instance_valid(stock_bridge.host): return stock_bridge
	if not supply_enabled or bridge_checked: return null
	var pilot=get_node_or_null("/root/Xinba/XinbaResearch")
	if pilot==null: pilot=get_node_or_null("/root/XinbaResearch")
	if pilot==null or not pilot.get("started"): return null
	bridge_checked=true
	if pilot.account==null or pilot.account.get_script().resource_path!="res://scripts/xinba/research/Account.gd": return null
	var view=load(DIR+"SupplyAccount.gd")
	var bridge=load(DIR+"SupplyBridge.gd")
	if view==null or bridge==null or not view.can_instantiate() or not bridge.can_instantiate(): return null
	var instance=bridge.new()
	if instance.attach(pilot,view): stock_bridge=instance
	return stock_bridge

var draft_model=""
var hold_id=""
var held_guns=[]
var held_model=""
var hangar_open=false
var was_at_menu=false
var hold_status=""
var renew_at=0
var hold_deadline=0
var confirming=false
var cancel_pending=false
var hangar_controls

# The editor and Nina's supply dialog share one confirmed loadout and one heartbeat.
func hangar_style(fill,edge):
	var style=StyleBoxFlat.new()
	style.bg_color=Color(fill)
	style.border_color=Color(edge)
	style.set_border_width_all(1)
	return style

func hangar_buttons():
	var bar=Panel.new()
	bar.name="UFHangarHold"
	bar.add_theme_stylebox_override("panel",hangar_style("040b10fa","305462"))
	for key in ["Title","State"]:
		var label=Label.new()
		label.name=key
		label.mouse_filter=Control.MOUSE_FILTER_IGNORE
		label.add_theme_font_size_override("font_size",14 if key=="Title" else 15)
		label.add_theme_color_override("font_color",Color("ffb332") if key=="Title" else Color("d5ecf6"))
		label.vertical_alignment=VERTICAL_ALIGNMENT_CENTER
		if key=="State": label.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		bar.add_child(label)
	for key in ["Confirm","Release"]:
		var button=Button.new()
		button.name=key
		var main=key=="Confirm"
		button.add_theme_font_size_override("font_size",15)
		button.add_theme_stylebox_override("normal",hangar_style("ffb331","ffb331") if main else hangar_style("08151c","41677a"))
		button.add_theme_stylebox_override("hover",hangar_style("ffd180","ffdc83") if main else hangar_style("123340","75d6eb"))
		button.add_theme_stylebox_override("pressed",hangar_style("e79b26","ffcb57") if main else hangar_style("235567","75d6eb"))
		button.add_theme_stylebox_override("disabled",hangar_style("101d23","233943"))
		for state in ["font_color","font_hover_color","font_pressed_color","font_focus_color"]:
			button.add_theme_color_override(state,Color("081016") if main else Color("b9ddeb"))
		button.pressed.connect(submit_supply if main else cancel_loadout)
		bar.add_child(button)
	return bar

func hold_text():
	if hold_status=="" or catalog==null: return ""
	if hold_status=="holdHeld": return catalog.text(hold_status)%held_guns.size()
	return catalog.text(hold_status)

func hangar_status():
	var bar=hangar_controls
	if not is_instance_valid(bar): return
	var held=hold_id!=""
	var state=bar.get_node("State")
	state.text=hold_text()
	state.add_theme_color_override("font_color",Color("79ecbc") if held else Color("d5ecf6"))
	var confirm=bar.get_node("Confirm")
	var release=bar.get_node("Release")
	bar.get_node("Title").text=catalog.text("hangarStock") if catalog!=null else "UNITEDFRONT  /  STOCK"
	confirm.text=catalog.text("hangarConfirm") if catalog!=null else "CONFIRM"
	release.text=catalog.text("hangarRelease" if held else "hangarCancel") if catalog!=null else "CANCEL"
	confirm.visible=not held
	confirm.disabled=not online or draft_model=="" or confirming or in_battle or held
	release.disabled=draft_model=="" or cancel_pending or in_battle
	release.position=Vector2(12 if held else 176,78)
	release.size=Vector2(276 if held else 112,38)

# NDIV centers a fixed-width tab strip even when the title and Done need
# more room. Keep its buttons and hit regions together at narrow aspects.
func fit_hangar_tabs(tabs):
	if not is_instance_valid(tabs) or tabs.size.x<=0: return
	var width=tabs.get_parent().size.x
	if width<=0: return
	var span=tabs.get_combined_minimum_size().x
	if span<=0: return
	var left=maxf(230,(width-span)*0.5)
	tabs.scale.x=clampf((width-left-140)/span,0.5,1.0)
	tabs.size.x=span
	tabs.position.x=left

func fit_hangar():
	var ed=stock_bridge.editor()
	if ed!=null and is_instance_valid(ed.get("_tabs_box")):
		var tabs=ed._tabs_box
		var layout=fit_hangar_tabs.bind(tabs)
		if not tabs.get_parent().resized.is_connected(layout):
			tabs.get_parent().resized.connect(layout,CONNECT_DEFERRED)
		fit_hangar_tabs(tabs)
	if ed==null or ed.get("tab")!="loadout" or ed.get("_open")!="" or not is_instance_valid(ed.get("_right")):
		if is_instance_valid(hangar_controls): hangar_controls.hide()
		return
	if not is_instance_valid(hangar_controls) or hangar_controls.get_parent()!=ed:
		if is_instance_valid(hangar_controls): hangar_controls.hide()
		hangar_controls=ed.get_node_or_null("UFHangarHold")
		if hangar_controls==null:
			hangar_controls=hangar_buttons()
			ed.add_child(hangar_controls)
			hangar_controls.size=Vector2(300,128)
			hangar_controls.get_node("Title").position=Vector2(12,6)
			hangar_controls.get_node("State").position=Vector2(12,26)
			hangar_controls.get_node("State").size=Vector2(276,46)
			hangar_controls.get_node("Confirm").position=Vector2(12,78)
			hangar_controls.get_node("Confirm").size=Vector2(156,38)
		hangar_status()
	# The hangar scales its own 720-unit canvas independently of the window.
	# Stay under the equipment stack and above the native summary and shortcuts.
	var bar=hangar_controls
	var column=ed._right.get_global_rect()
	var scale_ui=column.size.x/300.0
	if scale_ui<=0 or not ed._right.is_visible_in_tree():
		bar.hide()
		return
	var bottom=ed.get_global_rect().end.y-84*scale_ui
	var top=column.end.y+10*scale_ui
	var factor=minf(scale_ui,(bottom-top)/128.0)
	if factor<scale_ui*0.8:
		# Extra equipment rows can leave too little room in the side column.
		factor=scale_ui
		column.position.x=ed.get_global_rect().get_center().x-150*factor
	bar.scale=Vector2.ONE*factor
	bar.global_position=Vector2(column.position.x,bottom-128*factor)
	bar.show()

# Only the editor gets a virtual loan. Campaign inventory stays at zero.
func supply_models(stock):
	if not stock is Dictionary: return {}
	if not stock.get("emergency") is String: return stock.available
	var loan={}
	loan[stock.emergency]=1
	return loan

func supply_choices():
	var choices={}
	var models=supply_models(world.get("supply"))
	var adapter=supply_adapter()
	for model in models:
		if int(models[model])>0 and (adapter==null or adapter.usable(model)):
			choices[model]=int(models[model])
	return choices

func preview_supply(model):
	if not supply_enabled or confirming or in_battle or model==draft_model: return
	if supply_adapter()==null or not supply_choices().has(model): return
	draft_model=model
	loadout_changed()
	refresh_supply()

func loadout_changed():
	if hold_id!="": release_hold()
	hold_status="holdDraft"
	hangar_status()

func submit_supply():
	if not supply_enabled or confirming or hold_id!="" or not online or in_battle or stock_bridge==null or not stock_bridge.active(): return
	if not stock_bridge.check_editor():
		hold_status="holdMismatch"
		hangar_status()
		return
	var choice={"model":str(stock_bridge.host.models.style_default),"wings":stock_bridge.uf_supply_wings(),"guns":stock_bridge.uf_supply_guns()}
	if choice.model!=draft_model or stock_bridge.overlay.locked(choice.model):
		hold_status="holdUnavailable"
		hangar_status()
		return
	choice.emergency=stock_bridge.emergency
	if choice.emergency and choice.guns!=["type87v3"]:
		hold_status="holdFitLoan"
		hangar_status()
		return
	draft_model=choice.model
	stock_bridge.last_fit=choice.guns.duplicate()
	stock_bridge.selected=choice.model
	stock_bridge.corrected=false
	confirming=true
	hold_status="holdReserving"
	hangar_status()
	enqueue("supply","/v1/team",HTTPClient.METHOD_POST,{"action":"supply","supply":choice})

func clear_local_hold():
	hold_id=""
	held_guns=[]
	held_model=""
	renew_at=0
	hold_deadline=0

func reservation_ended():
	# Launch transfers all pilots' holds to the sortie. A guest may still be in the lobby.
	clear_local_hold()
	hold_status="holdClosed"
	hangar_status()
	rev=""
	timer=0

func release_hold():
	var id=hold_id
	clear_local_hold()
	# A late release must never clear a newer hold or a sortie in progress.
	if id=="" or not id.is_valid_hex_number(false) or token=="" or in_battle or not is_inside_tree(): return
	var req=HTTPRequest.new()
	req.timeout=4
	add_child(req)
	req.request_completed.connect(func(_result,_code,_headers,_body): req.queue_free())
	if req.request(config.url+"/v1/hangar/"+id,[connections.VERSION_HEADER,"Authorization: Bearer "+token],HTTPClient.METHOD_DELETE)!=OK:
		req.queue_free()
	rev=""
	timer=0

func cancel_loadout():
	if in_battle: return
	if confirming:
		if action=="supply":
			# Wait for the exact hold ID. An unscoped release could cancel a newer choice.
			cancel_pending=true
			hold_status="holdCancelling"
			hangar_status()
			return
		queue=queue.filter(func(job):return job[0]!="supply")
		confirming=false
	cancel_pending=false
	release_hold()
	draft_model=""
	hold_status="holdPersonalTree"
	if world.get("supply") is Dictionary: world.supply.model=null
	if is_instance_valid(hangar_controls): hangar_controls.hide()
	refresh_supply()

func forget_loadout():
	cancel_pending=false
	release_hold()
	draft_model=""
	confirming=false
	hold_status=""
	queue=queue.filter(func(job):return not job[0] in ["supply","renew"])
	if is_instance_valid(hangar_controls): hangar_controls.hide()

func accept_hold(data,confirmed):
	var supply=data.world.get("supply")
	var id=supply.get("hold") if supply is Dictionary else null
	if confirmed:
		confirming=false
	if id==null:
		if hold_id!="" or confirmed:
			reservation_ended()
		return
	if not id is String or not id.is_valid_hex_number(false): return
	if not confirmed and hold_id!=id:
		# Ignore a board fetched just before the user released the old hold.
		return
	hold_id=id
	draft_model=supply.model
	var fit=supply.loadout.get("guns")
	held_guns=fit.duplicate() if fit is Array else []
	held_model=draft_model
	hold_status="holdHeld"
	# Ordinary board updates do not extend the director's 45-second lease.
	if confirmed:
		renew_at=Time.get_ticks_msec()+12000
		hold_deadline=Time.get_ticks_msec()+int(supply.hold_seconds)*1000
	if not supply_enabled or supply_adapter()==null:
		release_hold()
		draft_model=""

# The stock report also runs without the optional Tech Tree account.
const SUPPLY_NAMES={
	"f4":"F-4J Gekishin", "f4usa":"F-4 Phantom II", "f4jusa":"F-4J Phantom II (USA)",
	"bmpt":"BMPT Terminator 2", "f47":"F-47", "j36":"J-36", "pod16":"Type 92 16-cell",
	"aim54cpp":"AIM-54CPP Quad", "phenix":"Phenix Triple", "r376m":"R-376M", "mltms18":"MLTMS-18",
	"f5":"F-5 Freedom Fighter", "f14":"F-14 Tomcat", "f15":"F-15J Kagerou",
	"f15us":"F-15 Eagle", "f15e":"F-15E Strike Eagle", "f15actv":"F-15 ACTV",
	"f16w":"F-16 Fighting Falcon", "f18e":"F-18E Super Hornet", "f22a":"F-22A Raptor",
	"a10k":"A-10 Thunderbolt II", "a10c":"A-10C Thunderbolt II", "yf23":"YF-23 Black Widow II",
	"j8":"J-8", "j8f":"J-8F", "j9":"J-9", "j10":"J-10", "j10b":"J-10B",
	"j16od":"J-16", "fc31":"FC-31", "j20":"J-20", "m78":"M78",
	"j10x":"J-10X", "j11":"J-11", "jf17":"JF-17", "fck1":"F-CK-1", "lavi":"Lavi",
	"mig21":"MiG-21", "mig23":"MiG-23", "mig29":"MiG-29", "mig29ovt":"MiG-29OVT",
	"su27":"Su-27", "su37m2":"Su-37M2", "su37ub":"Su-37UB", "su47e":"Su-47E Berkut",
	"su30t4":"Project 100", "su57_022":"T50-1", "ef2000":"EF-2000 Typhoon", "rafale":"Rafale",
	"t94":"Type 94 Shiranui", "t941c":"94-1C Shiranui", "t94p3":"Type 94 Shiranui Phase 3",
	"t97":"Type 97 Fubuki", "type00a":"Type 00A Takemikazuchi", "type00f":"Type 00F Takemikazuchi",
	"xfj01":"XFJ-01 Shiranui Second",
	"type87v3":"Type 87", "t87s":"Type 87 Support", "ws16c":"WS-16C",
	"amws21":"AMWS-21", "type82":"Type 82", "gws9":"GWS-9", "j11ac":"J-11 AC",
	"a97":"A-97", "yf23ac":"XAMWS-24", "amws120":"AMWS-21/120 Support",
	"j36ac":"J-36 AC", "amws21s":"AMWS-21 Support", "mk57":"Mk.57", "jf120":"JF-120",
	"j36l":"J-36L", "oth1200":"1200 mm OTH", "rail99":"Type 99 EM", "a97m2b":"97M2B",
	"xb_rack_pod16":"Type 92 16-cell launcher", "tsf_armor":"TSF armor", "gun_damage":"Gun damage",
	"tsf_turn":"TSF turning", "gun_accuracy":"Gun accuracy", "tsf_endurance":"TSF endurance",
	"gun_cadence":"Gun fire rate", "tsf_speed":"TSF speed"
}

const TRAIT_MODELS={"j20_blades":"j20","t50_foil":"su57_022","cocoon_su37ub":"su37ub","cocoon_su47e":"su47e"}

func supply_name(id):
	if TRAIT_MODELS.has(id):
		var trait_name=catalog.text("stock_"+id) if catalog!=null else id.capitalize()
		return supply_name(TRAIT_MODELS[id])+" · "+trait_name
	var key="stock_"+str(id)
	if catalog!=null and catalog.languages.en.has(key): return catalog.text(key)
	return SUPPLY_NAMES.get(id,str(id).capitalize())

func stock_gun_name(id):
	var title=supply_name(id)
	if supply_enabled and stock_bridge!=null and is_instance_valid(stock_bridge.host) and not stock_bridge.installed_gun(id):
		return title+" · "+(catalog.text("ninaMissingGun") if catalog!=null else "missing locally (check Xinba)")
	return title

func upgrade_names(ids):
	var names=[]
	for id in ids: names.append(supply_name(id))
	return ", ".join(names) if not names.is_empty() else catalog.text("ninaNone")

func research_vote(id):
	if not online or in_battle or world.get("phase")!="active": return
	enqueue("vote","/v1/team",HTTPClient.METHOD_POST,{"action":"vote","campaign":world.campaign,"research":id})

func order_label(job):
	var kind=job.get("kind","delivery")
	if kind=="upgrade":
		if TRAIT_MODELS.has(job.get("reward",job.get("id",""))): return catalog.text("ninaTrait")
		return catalog.text("ninaFleet" if str(job.get("reward",job.get("id",""))).begins_with("tsf_") else "ninaRefit")
	return {"research":catalog.text("ninaGunResearch"),"supply":catalog.text("ninaGunSupply"),"aircraft":catalog.text("ninaTSFResearch"),"resupply":catalog.text("ninaTSFSupply")}.get(kind,catalog.text("ninaDelivery"))

var supply_revision=0

func refresh_supply():
	supply_revision+=1
	var supply=world.get("supply")
	var adapter=supply_adapter()
	var models=supply_models(supply)
	if adapter!=null:
		if supply_enabled and supply is Dictionary and draft_model!="":
			release_after_battle=false
			var loan=supply.get("emergency") is String
			adapter.uf_supply_set(draft_model,models,[] if loan else supply.upgrades,{"type87v3":1} if loan else supply.get("guns",{}),loan)
			if not adapter.active() and not adapter.host.combat:
				release_hold()
				draft_model=""
				hold_status="holdUnavailable"
		else:
			if adapter.host.combat: release_after_battle=true
			else: adapter.uf_supply_clear()
	if is_instance_valid(hangar_controls) and draft_model=="": hangar_controls.hide()
	hangar_status()

# Reading the report never starts a draft or changes a reservation.
func supply_report(supply):
	var models=supply_models(supply)
	var nina=int(supply.get("order_percent",supply.percent))
	var lines=[catalog.text("stockSplit") % [int(supply.percent),nina],
		catalog.text("stockCredit"),catalog.text("stockTiers"),catalog.text("stockHumans"),""]
	var jobs=supply.get("orders",[])
	if not supply.has("orders") and supply.get("order") is Dictionary: jobs=[supply.order]
	lines.append(catalog.text("ninaOrders")%[jobs.size(),int(supply.get("capacity",1)),int(supply.get("allied",0))])
	if supply.get("capacity",1)==0: lines.append(catalog.text("ninaPaused"))
	for job in jobs:
		var reward=supply_name(job.reward)
		if job.quantity>0: reward="%d × %s" % [int(job.quantity),reward]
		lines.append("%s    %s    %s+    %s" % [job.node,order_label(job),job.get("grade","C"),reward])
		var progress=float(job.get("step",25))*float(nina)/100.0
		lines.append(catalog.text("ninaProgressRow") % [job.success/100.0,job.failure/100.0,progress])
	if supply.previous is Dictionary:
		lines.append(catalog.text("ninaLast") % [supply_name(supply.previous.reward),catalog.text("ninaDelivered" if supply.previous.success==10000 else "ninaFailed")])
	if supply.get("emergency") is String:
		lines.append(catalog.text("ninaLoanDetails"))
	else:
		lines.append(catalog.text("ninaUpgrades")+upgrade_names(supply.upgrades))
	var items=[]
	for model in models:
		var count=int(models[model])
		items.append(catalog.text("ninaLoanLabel") if supply.get("emergency") is String else "%s × %d" % [supply_name(model),count])
	lines.append(catalog.text("ninaAircraftList")+", ".join(items))
	var guns=supply.get("guns",{})
	if not guns.is_empty() and not (supply.get("emergency") is String):
		var arms=[]
		for gun in guns:
			arms.append("%s × %d" % [stock_gun_name(gun),int(guns[gun])])
		lines.append(catalog.text("ninaGunList")+", ".join(arms))
		lines.append(catalog.text("ninaGunUsage"))
		lines.append(catalog.text("ninaShared"))
	return lines

var sectors={}
var plans={}
var briefings={}
var dispatch_note=""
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
const AUTO_CONNECT_PREF="user://uf_auto_connect.json"
var auto_connect=false
var paused_by_user=true

func set_auto_connect(on):
	if on==auto_connect: return
	var pref=FileAccess.open(AUTO_CONNECT_PREF,FileAccess.WRITE)
	if pref==null: return
	pref.store_string(JSON.stringify({"enabled":on}))
	pref.flush()
	var saved=pref.get_error()==OK
	pref.close()
	if not saved: return
	auto_connect=on
	if not online and not on and action=="" and queue.is_empty():
		paused_by_user=true

var own_flight=""

func local_path(target_url):
	if not target_url.begins_with("http://127.0.0.1:"): return ""
	if config.has("director_name") and target_url==config.url: return config.get("token_file","")
	var port=target_url.get_slice(":",2).trim_suffix("/")
	var defaults=read_json(DIR+"connection.json")
	var files=defaults.get("token_files",{})
	if files is Dictionary and files.get(port,"") is String and files.get(port,"")!="":
		return files[port]
	var custom=config.get("token_file","") if target_url==config.url and not config.has("director_name") else ""
	if custom=="" and target_url==defaults.get("url","http://127.0.0.1:5088"):
		custom=defaults.get("token_file","")
	if custom!="": return custom
	var root=OS.get_environment("UF_STATE")
	if root=="": root=OS.get_environment("LOCALAPPDATA").path_join("UnitedFront")
	var scoped=root.path_join("solo-"+port+".token")
	if FileAccess.file_exists(scoped): return scoped
	return root.path_join("solo.token")

func pause_connection():
	if not connections.allowed(): return
	paused_by_user=true
	forget_loadout()
	if stock_bridge!=null: stock_bridge.uf_supply_clear()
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
var stock_revision_only=false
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

var field_clear=null
var pending=""
var debrief_receipt=""
var debrief_since=0
var debrief_queued=false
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
	load_supply_preference()
	connect_service()

var mod_hp=false
var special_hp={}
# Observe only native deaths on the host. A despawn or a scene exit is not a kill.
var specialist_watch={}
const SPECIAL_ACTORS={"big_tunneler":"tunneler","big_artillery":"artillery","big_fort_laser":"fort_laser","reaver":"reaver","big_spitter":"spitter","alpha_tank":"alpha"}

func observe_specialists(scene,r):
	if r.is_empty() or trace.confirmed or r.watch: return
	for id in specialist_watch.keys():
		var pair=specialist_watch[id]
		var unit=pair[0].get_ref()
		if unit==null or not scene.is_ancestor_of(unit) or unit.get("puppet")==true:
			specialist_watch.erase(id)
			continue
		if unit.get("dead")!=true: continue
		specialist_watch.erase(id)
		var species=unit.get("mod_id") if pair[1]=="alpha" else pair[1]
		if species not in SPECIAL_IDS: continue
		if not r.has("special"): r["special"]={}
		r.special[species]=int(r.special.get(species,0))+1

var hp_candidates=[]
var stock_bounties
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
	if report.is_empty(): return
	if not report.watch and (not remote or (net.has_method("is_host") and net.is_host())):
		for ref in hp_candidates:
			var unit=ref.get_ref()
			if unit==null or unit.get_script()==null or not scene.is_ancestor_of(unit): continue
			if mod_hp: apply_health(unit)
			if unit.get_script().resource_path.get_file().get_basename()=="big_tunneler" and unit.get("puppet")!=true and unit.get("dead")!=true:
				var definition=unit.get("def")
				if definition is Dictionary and definition.get("id")=="tunneler":
					# Keep the native batch cadence, live limit and death handling.
					# Never change the shared definition or spawn on a guest.
					var local=definition.duplicate()
					local.total=1000000
					unit.set("def",local)
	hp_candidates.clear()

func connect_service():
	mod_hp=read_json("user://uf_special_hp.json").get("enabled",false)==true
	config=read_json(DIR+"connection.json")
	var saved=read_json(PROFILE)
	auto_connect=read_json(AUTO_CONNECT_PREF).get("enabled",false)==true
	# Preserve the existing director identity before F7 switches profiles.
	if saved.get("guest",false) and str(saved.get("url","")).begins_with("https://") and saved.get("invite","")!="":
		var path="user://uf_pilot_"+str(saved.url).sha256_text()+".json"
		if not FileAccess.file_exists(path):
			var stored=FileAccess.open(path,FileAccess.WRITE)
			if stored:
				stored.store_string(JSON.stringify({"token":saved.invite}))
				stored.close()
	if OS.get_environment("UF_STOCK_TEST")=="1" and config.get("directors",{}).get("StockTest") is Dictionary:
		config=config.directors.StockTest.duplicate(true)
		config.director_name="StockTest"
		auto_connect=true
	elif saved.has("url"): config=saved
	if config.has("director_name"):
		var entries=read_json(DIR+"connection.json").get("directors",{})
		var entry=entries.get(config.director_name,{}) if entries is Dictionary else {}
		config.token_file=""
		config.erase("invite")
		if entry is Dictionary and entry.get("url","")==config.url and entry.get("token_file","") is String:
			config.token_file=entry.get("token_file","")
	var url=config.get("url","")
	if not valid_url(url,config.get("lan",false)) or (config.get("lan",false) and (config.get("token_file","")!="" or not str(config.get("invite","")).begins_with("lan."))):
		config={"url":"http://127.0.0.1:5088"}
		paused_by_user=true
	else:
		paused_by_user=not auto_connect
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
	if not ResourceLoader.exists("res://scripts/xinba/research/Bounties.gd"):
		stock_bounties=load(DIR+"StockBounties.gd").new()
		stock_bounties.setup(self)
	token=config.get("invite","")


# NDIV 0.8 mounts data/operations only at startup. Keep live user operations
# in the native loader. Only the United Front tab exposes managed orders.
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

func start_stock_draft():
	if not online or not supply_enabled or draft_model!="" or confirming or in_battle: return
	var supply=world.get("supply")
	if not supply is Dictionary or supply_adapter()==null or stock_bridge.host.combat: return
	var current=str(stock_bridge.host.models.style_default)
	if supply.get("emergency") is String: draft_model=supply.emergency
	elif int(supply.available.get(current,0))>0 and stock_bridge.usable(current): draft_model=current
	else:
		for model in supply.available:
			if int(supply.available[model])>0 and stock_bridge.usable(model):
				draft_model=model
				break
	if draft_model!="":
		loadout_changed()
		refresh_supply()

func board_node_added(node):
	# Pilots supplies the aircraft loadout before the first combat frame.
	if supply_enabled and online and node.has_method("my_tsf") and node.get_parent()==get_tree().root:
		start_stock_draft()
		if stock_bridge!=null and stock_bridge.active():
			stock_bridge.check_launch(held_guns if hold_id!="" else null)
	if stock_bounties!=null and (supply_enabled or not team.is_empty()) and node.get_script()!=null:
		stock_bounties.watch(node)
	if node is Node3D and node.get_script()!=null:
		var actor=node.get_script().resource_path.get_file().get_basename()
		if actor in SPECIAL_ACTORS: specialist_watch[node.get_instance_id()]=[weakref(node),SPECIAL_ACTORS[actor]]
		if actor=="big_tunneler" or (mod_hp and not special_hp.is_empty() and actor in ["alpha_tank","reaver","big_artillery","big_fort_laser","big_spitter"]):
			hp_candidates.append(weakref(node))
	if node is Button and node.name=="tab_custom" and native_option("board_filter",true):
		add_front_tab.call_deferred(node)
	if node is ScrollContainer and node.name=="custom_list":
		attach_orders.call_deferred(node)

# The native board decorates the selected caption with "> ". Its node ID
# stays stable. Use the native loader and launch handler for both views.
var front_view=false

func current_board():
	if not is_inside_tree(): return null
	var scene=get_tree().current_scene
	return scene.get("board") if is_instance_valid(scene) and scene.scene_file_path=="res://scenes/chibi_lobby.tscn" else null

func accepted_title():
	if not online or plans.is_empty() or Time.get_ticks_msec()>=board_limit: return ""
	return plans.values().front().title

func open_front_orders():
	var board=current_board()
	if board==null or not is_instance_valid(board.panel) or not board.panel.is_visible_in_tree(): return
	if not native_option("board_filter",true): return
	var title=accepted_title()
	if title=="":
		front_view=false
		board.set_tab("custom")
		return
	front_view=true
	board.custom_pick(OPS+title+".json")

func add_front_tab(native):
	if not is_instance_valid(native) or not native.is_inside_tree(): return
	var board=current_board()
	if board==null or not is_instance_valid(board.panel) or not board.panel.is_ancestor_of(native): return
	var bar=native.get_parent()
	if not bar is HBoxContainer or bar.has_node("tab_united_front"): return
	if board.tab!="custom" or accepted_title()=="": front_view=false
	var tab=native.duplicate(0)
	tab.button_group=null
	tab.name="tab_united_front"
	tab.text=("> " if front_view else "")+"UNITED FRONT (%d)"%int(accepted_title()!="")
	tab.disabled=accepted_title()==""
	tab.tooltip_text="F9 → Rei → Accept mission. Only your accepted mission appears here."
	tab.pressed.connect(open_front_orders)
	native.pressed.connect(func(): front_view=false)
	native.text=("> " if board.tab=="custom" and not front_view else "")+"CUSTOM"
	bar.add_child(tab)
	bar.move_child(tab,native.get_index()+1)
	for entry in bar.get_children():
		if entry is Button:
			entry.clip_text=false
			entry.add_theme_font_size_override("font_size",11)
			entry.size_flags_horizontal=Control.SIZE_EXPAND_FILL

func is_managed_order(id):
	if not is_front_title(id) or not id.is_valid_filename(): return false
	var path=OPS+id+".json"
	if not FileAccess.file_exists(path): return false
	var op=decode_board(FileAccess.get_file_as_bytes(path))
	var mark=op.get("_uf")
	return mark is Dictionary and mark.get("issuer")=="united-front-service" and op.get("title")==id

func attach_orders(scroll):
	if not is_instance_valid(scroll) or not scroll.is_inside_tree(): return
	var rows=scroll.get_child(0) if scroll.get_child_count()>0 else null
	if not rows is VBoxContainer or rows.has_node("UnitedFrontNotice"): return
	var native_filter=native_option("board_filter",true)
	var title=accepted_title()
	var match_row=null
	var alternative=""
	for item in rows.get_children():
		if not item is Button:
			if native_filter and front_view: item.hide()
			continue
		var id=str(item.name).trim_prefix("custom_")
		if (title!="" and id==title) or is_managed_order(id):
			if native_filter: item.visible=front_view and id==title
			if id==title:
				match_row=item
				if native_option("host_share",false):
					item.pressed.connect(lobby.native_selected.bind(id),CONNECT_DEFERRED)
		elif native_filter:
			if front_view: item.hide()
			if alternative=="" and not item.disabled:
				for connection in item.pressed.get_connections():
					var callback=connection.callable
					if callback.get_method()==&"custom_pick" and callback.get_bound_arguments_count()==1:
						alternative=callback.get_bound_arguments()[0]
	if not native_filter: return
	var board=current_board()
	if board==null or not is_instance_valid(board.panel) or not board.panel.is_ancestor_of(scroll): return
	var selected=board.custom_doc()
	var current=selected.get("title","") if selected is Dictionary else ""
	if front_view and (match_row==null or title==""):
		# Never leave an unrelated operation primed behind an empty Front tab.
		front_view=false
		board.set_tab("custom")
		return
	if front_view and current!=title:
		board.custom_pick(OPS+title+".json")
		return
	if not front_view and alternative!="" and ((title!="" and current==title) or is_managed_order(current)):
		board.custom_pick(alternative)
		return
	var folder=scroll.get_parent().get_node_or_null("custom_folder")
	if folder: folder.visible=not front_view
	var note=Label.new()
	note.name="UnitedFrontNotice"
	note.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	rows.add_child(note)
	rows.move_child(note,0)
	if front_view:
		note.text="Rei accepted this mission. Select Prime Mission to prepare your flight."
	elif not online:
		note.text=catalog.text("connectOrders")
	elif title=="":
		note.text="For United Front: close the board, press F9, choose Rei and accept a mission."
	else:
		note.text="Your accepted mission is under United Front (1)."

func refresh_front_board():
	var board=current_board()
	if board==null or not is_instance_valid(board.panel) or not board.panel.is_visible_in_tree(): return
	if not native_option("board_filter",true): return
	if board.tab=="custom":
		if front_view or not plans.is_empty(): open_front_orders()
		else: board.set_tab("custom")
	else:
		var tab=board.panel.find_child("tab_united_front",true,false)
		if tab:
			tab.disabled=accepted_title()==""
			tab.text="UNITED FRONT (%d)"%int(not tab.disabled)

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
	forget_loadout()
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
	refresh_supply()
	sectors={}
	director.LINKS.clear()
	sync_files({})
	online=true
	apply_board(data)
	timer=poll_delay()
	return true

func _exit_tree():
	# A closed SceneTree cannot finish HTTP requests. Stop renewals and let the lease lapse.
	hold_id=""
	forget_loadout()
	var adapter=stock_bridge
	if adapter!=null: adapter.uf_supply_clear()
	if enabled and not in_battle and not plans.is_empty(): sync_files({})
	if trace!=null: OS.remove_logger(trace)

func decode_board(body):
	# Proxies may return HTML or an empty response.
	var json=JSON.new()
	if json.parse(body.get_string_from_utf8())!=OK or not json.data is Dictionary: return {}
	return json.data

func whole_number(value):
	return typeof(value) in [TYPE_INT,TYPE_FLOAT] and is_finite(value) and value==floor(value)

func verify_support(changes,intel):
	var place=changes.get("place")
	if not place is Dictionary or not place.get("add") is Dictionary: return false
	var totals={"npc":0,"mbt":0,"guns":0,"reserve_tanks":0}
	for unit in place.add.values():
		if not unit is Dictionary: return false
		var field=""
		match unit.get("kind"):
			"flight": field="npc"
			"ally":
				match unit.get("type"):
					"mbt": field="mbt"
					"mlrs": field="guns"
		if field=="": continue
		if not whole_number(unit.get("count")) or unit.count<1: return false
		totals[field]+=int(unit.count)
		if field=="mbt" and unit.get("reserve",false)==true:
			totals.reserve_tanks+=int(unit.count)
	# Earlier directors sent plan summaries without a reserve breakdown.
	if intel.has("reserve_tanks"):
		for key in totals:
			if intel.get(key)!=totals[key]: return false
	intel.merge(totals,true)
	return true

func valid_counts(values):
	if not values is Dictionary: return false
	for k in values:
		if not k is String or not whole_number(values[k]) or values[k]<0: return false
	return true

func valid_command(w,spec):
	# Earlier boards omit the strategic layer. Validate it as a unit when present.
	var cmd=w.get("command")
	if cmd==null: return true
	if not cmd is Dictionary or cmd.get("hq")!=spec.base or not w.nodes.has(spec.base): return false
	if not cmd.get("sectors") is Dictionary or cmd.sectors.size()!=w.nodes.size(): return false
	if not cmd.get("orders") is Array or not cmd.get("news") is Array: return false
	if cmd.orders.size()>w.nodes.size() or cmd.news.size()>24: return false
	if not w.nodes.has(cmd.get("objective")) or cmd.get("priority") not in ["research","supply","resupply","aircraft"]: return false
	for key in ["horizon","fuel","parts"]:
		if not whole_number(cmd.get(key)) or cmd[key]<0: return false
	for k in w.nodes:
		var depot=cmd.sectors.get(k)
		if not depot is Dictionary or not depot.get("low") is bool or not valid_counts(depot.get("seen")): return false
		if not whole_number(depot.get("trend")): return false
		for key in ["ammo","fuel","parts","observed","fatigue","damage","ready","received","demand","ammo_day","fuel_day","parts_day"]:
			if not whole_number(depot.get(key)) or depot[key]<0: return false
		if depot.ready>100 or depot.ammo_day==0 or depot.fuel_day==0 or depot.parts_day==0: return false
	for job in cmd.orders:
		if not job is Dictionary or not job.get("column") is Dictionary or not whole_number(job.get("due")): return false
		if job.get("role") not in ["Defense","Offensive","Counterattack","Staging","Rotation","Withdrawal","Relief"]: return false
		var m=job.column
		if not w.nodes.has(m.get("from")) or not w.nodes.has(m.get("to")): return false
		var links=w.nodes[m.from].get("links")
		if not links is Array or m.to not in links: return false
		for key in ["personnel","mbt"]:
			if not whole_number(m.get(key)) or m[key]<0: return false
	for event in cmd.news:
		if not event is Dictionary or not whole_number(event.get("day")): return false
		for key in ["origin","target","role"]:
			if not event.get(key) is String: return false
	return true

func valid_action(a):
	if a==null: return true
	if not a is Dictionary or not valid_counts(a.get("losses")) or not valid_counts(a.get("observed",{})): return false
	for k in ["finish","map","weather","light","rank"]:
		if not a.get(k) is String: return false
	for k in ["fuel","ammunition","repairs","progress"]:
		if not whole_number(a.get(k)): return false
	for k in ["artillery","strike","sky"]:
		if not a.get(k) is bool: return false
	return a.has("order") and (a.order==null or a.order is String)

func valid_board(data):
	if not data.get("server_id") is String or data.server_id.length()!=32 or typeof(data.get("offer_seconds")) not in [TYPE_FLOAT,TYPE_INT]: return false
	if not data.has_all(["world","plans","spec","maps","rev","remaining","forecasts","busy"]): return false
	if not data.world is Dictionary or not data.spec is Dictionary or not data.maps is Dictionary or not data.plans is Dictionary: return false
	if not data.forecasts is Array or not data.busy is Array or not data.rev is String or typeof(data.remaining) not in [TYPE_INT,TYPE_FLOAT]: return false
	if not data.world.has_all(["nodes","campaign","day","turn","stock","front","calendar","player_node","reports","history","held","totals","outcome","played","discarded"]): return false
	if not data.world.nodes is Dictionary or data.world.nodes.size()<2 or data.world.nodes.size()>40: return false
	if not data.spec.has_all(["extensions","base","beach","chart","hold","days","priorities"]): return false
	if not data.world.reports is Array or not valid_command(data.world,data.spec): return false
	for report in data.world.reports:
		if not report is Dictionary or not valid_action(report.get("action")): return false
	if data.get("war_id")!=data.world.campaign or not data.world.campaign is String or data.world.campaign.is_empty(): return false
	if data.world.outcome!="" and not data.plans.is_empty(): return false
	if not data.get("briefings") is Dictionary or data.plans.size()>1: return false
	if not data.plans.is_empty() and (not whole_number(data.get("offer_day",data.world.day)) or not whole_number(data.get("offer_deadline"))): return false
	if data.world.outcome!="" and not data.briefings.is_empty(): return false
	for k in data.briefings:
		var intel=data.briefings[k]
		if not intel is Dictionary or not intel.has_all(["node","mission_id","priority","rank","kind","enemy","confidence","npc","mbt"]): return false
		if not intel.rank is String or not intel.kind is String: return false
		for field in ["npc","mbt","guns","confidence"]:
			if not whole_number(intel.get(field)): return false
		if not intel.mission_id is String or intel.mission_id.length()!=32 or not intel.mission_id.is_valid_hex_number(false): return false
		if not data.world.nodes.has(k) or intel.node!=k: return false
		if not whole_number(intel.priority) or int(intel.priority) not in [0,1,2]: return false
	for k in data.plans:
		if not data.briefings.has(k) or not data.plans[k] is Dictionary or data.briefings[k].mission_id!=data.plans[k].get("mission_id"): return false
		var p=data.plans[k]
		if not p is Dictionary or not p.has_all(["title","body","file_hash","mission_id","node","map_id","seed","kind","priority","day","deadline","npc","mbt","guns"]): return false
		if not p.title is String or not p.body is String or not data.world.nodes.has(k): return false
		if not p.file_hash is String or p.file_hash.length()!=64: return false
		if not is_front_title(p.title) or not p.title.is_valid_filename() or p.body.sha256_text()!=p.file_hash: return false
		var intel=data.briefings[k]
		for field in ["seed","priority","day","deadline","npc","mbt","guns"]:
			if not whole_number(p.get(field)): return false
		if not p.kind is String or not p.node is String: return false
		if not p.map_id is String or not data.maps.get(p.map_id) is Dictionary: return false
		if not p.title.ends_with(" "+p.mission_id.left(12)): return false
		if p.kind!=intel.kind or p.priority!=intel.priority: return false
		if p.day!=data.get("offer_day",data.world.day) or p.deadline!=data.get("offer_deadline"): return false
		var op=decode_board(p.body.to_utf8_buffer())
		if not op.get("_uf") is Dictionary or not whole_number(op.get("seed")) or not op.get("grade") is String: return false
		if not whole_number(op._uf.get("day")) or not whole_number(op._uf.get("expires_at")): return false
		if op.get("title")!=p.title or op._uf.get("mission")!=p.mission_id or op._uf.get("campaign")!=data.world.campaign: return false
		if op._uf.get("issuer")!="united-front-service" or op._uf.get("server_id")!=data.server_id or op._uf.get("war_id")!=data.war_id: return false
		if op._uf.get("node")!=k or p.node!=k or op._uf.get("day")!=data.get("offer_day",data.world.day) or typeof(op._uf.get("expires_at")) not in [TYPE_INT,TYPE_FLOAT]: return false
		if op._uf.expires_at!=data.get("offer_deadline") or op.get("format")!="ndiv.variant.1": return false
		# NDIV launches the template grade. Only an enabled Director mission
		# can carry a different campaign rank, which must agree with the briefing.
		var chart=data.maps[p.map_id]
		if op.get("seed")!=p.seed or op.grade not in ["C","B","A","S"]: return false
		if intel.rank not in ["C","B","A","S"] or op._uf.get("rank",op.grade)!=intel.rank: return false
		if op.grade!=intel.rank and not enabled: return false
		var pads=op._uf.get("exfil")
		if pads!=null:
			if not pads is Array or pads.size()>256: return false
			for pad in pads:
				if not pad is Array or pad.size()!=2: return false
				for value in pad:
					if not whole_number(value) or abs(value)>11500: return false
		if not op.get("changes") is Dictionary or not op.get("base") is String or not op.get("zone") is String: return false
		if op.base!=chart.get("base") or op.zone!=chart.get("zone"): return false
		if op.base=="black_marrow":
			if op.zone!="hive_spire" or op.grade!="B" or op.changes.get("tunnel_win")!="events": return false
			if intel.get("tunnel_start") not in ["rim","tunnel"] or op.changes.get("tunnel_start")!=intel.tunnel_start: return false
			if not op.changes.get("events") is Array or op.changes.has("place") or op.changes.has("director"): return false
			for key in ["npc","mbt","guns"]:
				if p[key]!=0 or intel[key]!=0: return false
		elif not verify_support(op.changes,intel): return false
		p.op=op
	return true

func accept_operation(k):
	if not online or not briefings.has(k) or Time.get_ticks_msec()>=board_limit: return
	if action=="accept": return
	if in_battle or pending!="" or own_flight!="":
		dispatch_note=catalog.text("reiRecover")
		return
	if not queue.is_empty():
		dispatch_note=catalog.text("reiPending")
		return
	dispatch_note=catalog.text("reiRequest")
	enqueue("accept","/v1/accept",HTTPClient.METHOD_POST,{"mission_id":briefings[k].mission_id,"request_id":Crypto.new().generate_random_bytes(16).hex_encode()})

func disconnected():
	briefings.clear()
	dispatch_note=""
	forget_loadout()
	world.erase("supply")
	refresh_supply()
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
	if not auto_connect and queue.is_empty() and pending=="" and trace.report.is_empty() and not in_battle:
		paused_by_user=true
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
	if http.request(config.url+path,[connections.VERSION_HEADER,connections.stock_header(),"Authorization: Bearer "+token,"Content-Type: application/json"],method,payload)!=OK:
		action=""
		disconnected()

# NDIV logs OPERATION when the host primes a mission in the ready room.
# Keep that verified trace for launch, but allow the hangar to keep working.
func primed_at_base():
	if in_battle or pending!="" or trace.report.is_empty() or trace.started or trace.confirmed: return false
	if not is_inside_tree(): return false
	var scene=get_tree().current_scene
	return is_instance_valid(scene) and scene.scene_file_path=="res://scenes/chibi_lobby.tscn"

func response(result,code,_headers,body):
	var kind=action
	action=""
	if kind in ["claim","result","cancel"]:
		var retry=result!=HTTPRequest.RESULT_SUCCESS or code>=500 or code==429
		var outcome="retry" if retry else ("accepted" if code>=200 and code<300 else "rejected")
		var detail=decode_board(body).get("error","") if code==409 else ""
		print("UnitedFront sortie ",kind," ",outcome," HTTP ",code," transport ",result," ",detail.left(96) if detail is String else "")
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
	var completed=queue.pop_front() if kind!="board" else null
	if kind=="supply" and cancel_pending:
		confirming=false
		cancel_pending=false
		if code>=200 and code<300:
			var reply=decode_board(body)
			if valid_board(reply): accept_hold(reply,true)
		cancel_loadout()
		rev=""
		timer=0
		if code>=200 and code<300: return
	if kind=="renew":
		# A cancelled or replaced reservation may have a heartbeat in flight.
		if hold_id=="" or completed==null or completed[1]!="/v1/hangar/"+hold_id:
			timer=0
			return
		if code==404:
			reservation_ended()
			return
		if code==204:
			hold_deadline=Time.get_ticks_msec()+int(world.supply.hold_seconds)*1000
			timer=0
			return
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
		if kind in ["supply","renew"]:
			confirming=false
			release_hold()
			var reason=decode_board(body).get("error","")
			if kind=="supply" and draft_model=="":
				hold_status="holdPersonalTree"
			elif kind=="supply" and code==409 and reason in ["Aircraft unavailable","Insufficient aircraft for flight","Gun unavailable"]:
				hold_status="holdGunShort" if reason=="Gun unavailable" else "holdAircraftShort"
			elif kind=="renew":
				hold_status="holdRenew"
			else:
				hold_status="holdRetry"
			hangar_status()
		notice="blocked"
		if kind=="claim":
			rejected=pending
			if not queue.is_empty() and queue[0][0] in ["cancel","result"]: queue.pop_front()
			claim_limit=0
		if kind in ["result","cancel"]: claim_limit=0
		if kind=="accept": dispatch_note=catalog.text("reiRefresh")
		if kind=="team": connections.team_result(false)
		if code==401: token=""
		if kind=="board" or code==401 or code==403: disconnected()
		connections.availability_changed()
		rev=""
		timer=3
		return
	if kind in ["board","team","supply","vote","accept"]:
		var stock_only=kind in ["board","supply","vote"] and primed_at_base()
		if in_battle or (not trace.report.is_empty() and not stock_only):
			if kind=="supply":
				confirming=false
				hold_status="holdRetry"
				hangar_status()
			return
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
		if stock_only:
			# Never replace a primed plan, team or operation file with a polling reply.
			if data.server_id!=director.server_id or data.war_id!=director.campaign:
				disconnected()
				return
			if not unchanged:
				accept_hold(data,kind=="supply")
				world.supply=data.world.get("supply")
				rev=data.rev
				stock_revision_only=true
				refresh_supply()
				panel.queue_redraw()
			if queue.is_empty(): timer=poll_delay()
			return
		director.end_ms=Time.get_ticks_msec()+int(data.remaining*1000)
		board_limit=Time.get_ticks_msec()+int(data.offer_seconds*1000)
		online=true
		if not unchanged:
			accept_hold(data,kind=="supply")
			apply_board(data)
			if kind=="accept":
				dispatch_note=catalog.text("reiConflict")
				if not plans.is_empty():
					dispatch_note=catalog.text("reiBoard")
				elif data.plans.is_empty():
					dispatch_note=catalog.text("reiExpired")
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
		if kind=="result" and completed!=null:
			var saved=read_json(receipt_path())
			var sent=decode_board(completed[3].to_utf8_buffer())
			if saved.has("sortie_id") and saved.sortie_id==sent.get("sortie_id"):
				DirAccess.remove_absolute(ProjectSettings.globalize_path(receipt_path()))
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
	refresh_supply()
	world["mode"]=data.get("mode","singleplayer")
	if world.front==null: world.front={}
	maps=data.maps
	director.campaign=world.campaign
	restore_receipt()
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
	if fresh or briefings!=data.briefings or offers.is_empty(): dispatch_note=""
	briefings=data.briefings if not missing and data.offer_seconds>0 else {}
	if missing: offers.clear()
	for i in director.KEYS.size():
		var k=director.KEYS[i]
		director.LINKS[k]=world.nodes[k].links
		sectors[k]={"letter":("ABCDEFGHIJKLMNOPQRSTUVWXYZ"[i] if i<26 else "A"+"ABCDEFGHIJKLMNOPQRSTUVWXYZ"[i-26])}
	sync_files(offers)
	for k in data.busy:
		if not plans.has(k) and not blocked.has(k): blocked[k]="busy"
	notice="missingMod" if missing else "pending" if not briefings.is_empty() else "recoverHint" if own_flight!="" else "nooffers"
	rev=data.rev if offers.size()==plans.size() else ""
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
	if fresh or not panel.visible or atlas.officer<0: atlas.opened()
	else: atlas.build_rows()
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
	var previous=plans.values().front().title if not plans.is_empty() else ""
	var old=read_json(INDEX)
	var keep={}
	plans={}
	blocked={}
	var dir=DirAccess.open(OPS)
	if dir==null and DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OPS))==OK:
		dir=DirAccess.open(OPS)
	if dir==null:
		if previous!="": refresh_front_board.call_deferred()
		for k in offers: blocked[k]="Mission directory unavailable"
		next_sweep=Time.get_ticks_msec()+30000
		return
	var wanted={}
	for plan in offers.values(): wanted[plan.title+".json"]=plan.file_hash
	next_sweep=Time.get_ticks_msec()+30000
	for name in dir.get_files():
		if not name.is_valid_filename() or not is_front_title(name) or not name.ends_with(".json") or dir.is_link(name): continue
		var path=OPS+name
		var hash=FileAccess.get_sha256(path)
		if hash=="" or wanted.get(name)==hash: continue
		var indexed=wanted.has(name) and old.get(name)==wanted[name]
		# Recover even a truncated file when the index names this exact offer.
		# Unknown files without the director's stamp must stay untouched.
		if not indexed:
			var op=decode_board(FileAccess.get_file_as_bytes(path))
			var meta=op.get("_uf")
			if not meta is Dictionary or meta.get("issuer")!="united-front-service" or op.get("title")!=name.trim_suffix(".json"): continue
			if not meta.get("mission") is String or meta.mission.length()!=32 or not meta.get("campaign") is String: continue
		if old.get(name)==hash and not wanted.has(name):
			if dir.remove(name)!=OK: keep[name]=hash
		else:
			# A lost index or local edit is not proof of ownership. Preserve the file outside NDIV's board.
			var folder="user://uf_review/"
			if DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(folder))==OK:
				var dst=folder+hash+".json"
				var review=DirAccess.open(folder)
				if review==null or review.is_link(hash+".json"): continue
				if FileAccess.get_sha256(path)!=hash: continue
				if not FileAccess.file_exists(dst):
					DirAccess.rename_absolute(ProjectSettings.globalize_path(path),ProjectSettings.globalize_path(dst))
				elif FileAccess.get_sha256(dst)==hash: dir.remove(name)
	for k in offers:
		var p=offers[k]
		var name=p.title+".json"
		var path=OPS+name
		if dir.is_link(name):
			blocked[k]="Linked mission file"
			continue
		if not FileAccess.file_exists(path):
			var temp=path+"."+director.crypto.generate_random_bytes(8).hex_encode()+".uf_tmp"
			var f=FileAccess.open(temp,FileAccess.WRITE)
			if f:
				f.store_buffer(p.body.to_utf8_buffer())
				var stored=f.get_error()==OK
				f.close()
				if stored and FileAccess.get_sha256(temp)==p.file_hash and not FileAccess.file_exists(path):
					DirAccess.rename_absolute(ProjectSettings.globalize_path(temp),ProjectSettings.globalize_path(path))
				if FileAccess.file_exists(temp): DirAccess.remove_absolute(ProjectSettings.globalize_path(temp))
		if director.verify(p):
			keep[name]=p.file_hash
			plans[k]=p
		else:
			blocked[k]="File conflict"
	if previous!=accepted_title():
		refresh_front_board.call_deferred()
	if keep!=old:
		var f=FileAccess.open(INDEX+".tmp",FileAccess.WRITE)
		if f:
			f.store_string(JSON.stringify(keep))
			f.close()
			DirAccess.rename_absolute(ProjectSettings.globalize_path(INDEX+".tmp"),ProjectSettings.globalize_path(INDEX))

# Persist only a verified result. No credentials or downloaded operation body.
# Replay only for the exact flight the authenticated Director still assigns us.
func receipt_path():
	return "user://uf_result_"+(director.server_id+"|"+director.campaign).sha256_text()+".json"

func restore_receipt():
	if own_flight=="" or not queue.is_empty() or in_battle: return
	var saved=read_json(receipt_path())
	if saved.get("sortie_id")!=own_flight or not saved.has_all(["mission_id","file_hash","win","flight_kills"]): return
	enqueue("result","/v1/result",HTTPClient.METHOD_POST,saved)
	print("UnitedFront resuming pending debrief")

func enqueue(kind,path,method,data):
	if kind=="result" and data!=null and director!=null and director.server_id!="":
		var file=FileAccess.open(receipt_path(),FileAccess.WRITE)
		if file:
			file.store_string(JSON.stringify(data))
			file.close()
	queue.append([kind,path,method,JSON.stringify(data) if data!=null else ""])
	timer=0

func update_stock_editor(at_menu):
	var visible_editor=stock_bridge!=null and is_instance_valid(stock_bridge.host) and stock_bridge.editor()!=null
	# Leaving headquarters ends the session. Closing the editor within a
	# scene must preserve the same draft or hold for Nina and the next open.
	if at_menu and not was_at_menu and not visible_editor and draft_model!="" and not confirming:
		cancel_loadout()
	was_at_menu=at_menu
	if visible_editor and not hangar_open: start_stock_draft()
	if visible_editor!=hangar_open and stock_bridge!=null and stock_bridge.active() and not stock_bridge.host.combat:
		stock_bridge.check_editor()
	hangar_open=visible_editor

func _process(dt):
	if release_after_battle and stock_bridge!=null and is_instance_valid(stock_bridge.host) and not stock_bridge.host.combat:
		release_after_battle=false
		stock_bridge.uf_supply_clear()
	if not enabled or paused_by_user: return
	if online and supply_enabled and world.get("supply") is Dictionary and supply_adapter()!=null and not in_battle and pending=="" and (trace.report.is_empty() or primed_at_base()):
		var current_scene=get_tree().current_scene
		update_stock_editor(is_instance_valid(current_scene) and current_scene.scene_file_path=="res://menu.tscn")
		var clock=Time.get_ticks_msec()
		if hold_id!="" and clock>=hold_deadline:
			release_hold()
			hold_status="holdExpired"
			hangar_status()
		if stock_bridge.active():
			fit_hangar()
			if not confirming:
				var changed=stock_bridge.tick()
				var mismatch=hold_id!="" and (not stock_bridge.valid_fit or held_model!=stock_bridge.selected or not stock_bridge.same_guns(held_guns,stock_bridge.last_fit))
				if changed or mismatch:
					draft_model=stock_bridge.selected
					loadout_changed()
				if stock_bridge.corrected:
					stock_bridge.corrected=false
					hold_status="holdCheckHeld" if hold_id!="" else "holdCheckDraft"
					hangar_status()
		if hold_id!="" and clock>=renew_at and action=="" and queue.is_empty() and clock>=retry_at:
			renew_at=clock+12000
			enqueue("renew","/v1/hangar/"+hold_id,HTTPClient.METHOD_POST,null)
	timer-=dt
	trace.drain(plans)
	# A stock-only reply did not update the mission board. Require a full board afterward.
	if stock_revision_only and trace.report.is_empty():
		stock_revision_only=false
		rev=""
	if trace.rejection!="":
		notice="Blocked: "+trace.rejection
		trace.rejection=""
	var sc=get_tree().current_scene
	var combat=is_instance_valid(sc) and sc.has_method("my_tsf")
	var r=trace.report
	var now=Time.get_ticks_msec()
	if claim_limit>0 and now>=claim_limit:
		print("UnitedFront sortie expired before synchronization")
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
		if deployed and (online or auto_connect) and now>=retry_at and now>=next_pulse and token!="" and world.get("mode","")=="multiplayer":
			next_pulse=now+(traffic_rng.randi_range(60000,75000) if hosted() else 30000)
			pulse.request(config.url+"/v1/presence",[connections.VERSION_HEADER,"Authorization: Bearer "+token],HTTPClient.METHOD_POST)
		var net=get_node_or_null("/root/Net")
		var remote=net!=null and net.has_method("online") and net.online()
		balance_spawns(sc,r,remote,net)
		if stock_bounties!=null: stock_bounties.update(sc,r)
		var can_claim=team.get("leader",true) and (not remote or (net.has_method("is_host") and net.is_host()))
		if not r.is_empty() and not r.watch and pending=="" and can_claim:
			claim_limit=now+timeout_seconds*1000
			pending=r.sortie_id
			field_clear=null
			if plans.has(r.node) and (plans[r.node].op._uf.get("early_clear",false) or plans[r.node].op._uf.get("exfil") is Array):
				field_clear=load("res://UnitedFront/FieldClear.gd").new()
			debrief_receipt=""
			debrief_queued=false
			print("UnitedFront sortie claim queued ",r.node," flight ",pending.sha256_text().left(12))
			var ticket={"mission_id":r.mission_id,"file_hash":r.operation_hash,"sortie_id":pending,"extensions":extensions}
			if remote:
				record_slots(net,now,false)
				ticket.wing_peers=flight_peers.values().filter(func(peer): return peer>1)
			if hold_id!="": ticket.hold=hold_id
			enqueue("claim","/v1/claim",HTTPClient.METHOD_POST,ticket)
		if can_claim: observe_specialists(sc,r)
		if field_clear!=null and can_claim and not trace.confirmed and not r.is_empty() and not r.watch and pending==r.sortie_id and pending!=rejected:
			var plan=plans.get(r.node)
			if plan!=null and plan.mission_id==r.mission_id and plan.file_hash==r.operation_hash:
				if field_clear.check(sc,plan.op,now):
					r["early_finish"]=true
					if not r.has("events"): r["events"]=[]
					if not r.events.has(field_clear.finish_event): r.events.append(field_clear.finish_event)
		var hud=sc.get("hud")
		# A guest can leave while the host is reading the debrief. Keep the verified
		# seat map once results have been captured, never bind new seats at debrief.
		if not trace.confirmed and pending!="" and net!=null and (not flight_peers.is_empty() or remote):
			var rows=hud.get("results") if is_instance_valid(hud) else null
			record_slots(net,now,rows is Array and not rows.is_empty())
		if is_instance_valid(hud) and net!=null and not debrief_queued:
			trace.read_rows(hud.get("results"),hud.get("grade"),net.get("my_slot"),flight_peers)
		try_debrief(r,now)
	elif in_battle and is_instance_valid(sc) and sc.scene_file_path in ["res://menu.tscn","res://scenes/chibi_lobby.tscn"]:
		in_battle=false
		if hold_id!="":
			# The sortie owns deployed stock. Only an unclaimed hangar hold can still be released.
			release_hold()
			draft_model=""
			hold_status=""
			release_after_battle=true
		if not team.is_empty() and not team.get("leader",true):
			timer=traffic_rng.randf_range(2,5)
		specialist_watch.clear()
		flight_peers.clear()
		peer_check_at=0
		if pending!="" and pending!=rejected and not debrief_queued: queue_debrief(r)
		pending=""
		field_clear=null
		trace.reset()
	if not in_battle and trace.report.is_empty():
		if (not plans.is_empty() or not briefings.is_empty()) and (not online or now>=board_limit):
			briefings.clear()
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
	# Finish already claimed sortie bookkeeping before stopping offline board polling.
	if not online and not auto_connect and queue.is_empty() and pending=="" and trace.report.is_empty() and not in_battle:
		paused_by_user=true
		return
	if action!="" or timer>0 or now<retry_at: return
	if token=="":
		token=config.get("invite","")
		var path=local_path(config.url) if config.url.begins_with("http://127.0.0.1:") else config.get("token_file","")
		if path!="" and FileAccess.file_exists(path): token=FileAccess.get_file_as_string(path).strip_edges()
		if token=="":
			disconnected()
			timer=3
			return
	if not queue.is_empty():
		var job=queue[0]
		send(job[0],job[1],job[2],job[3])
	elif not in_battle and (trace.report.is_empty() or (supply_enabled and primed_at_base())):
		timer=poll_delay()
		send("board","/v1/board?known="+rev+"&roster="+str(int(squadrons.get("revision",-1))),HTTPClient.METHOD_GET)


# Send while the host is still reading results. Allow late HUD rows to settle.
# Keep pending until scene exit so a successful response cannot trigger a second claim.
func try_debrief(r,now):
	if pending=="" or pending==rejected or debrief_queued or not trace.confirmed: return
	if debrief_receipt!=r.get("receipt",""):
		debrief_receipt=r.get("receipt","")
		debrief_since=now
		return
	if now-debrief_since<1000: return
	debrief_queued=true
	queue_debrief(r)

func queue_debrief(r):
	var p=plans.get(r.get("node",""))
	var reason=""
	if r.is_empty(): reason="mission trace lost"
	elif p==null: reason="plan missing"
	elif r.watch: reason="spectator"
	elif pending!=r.sortie_id: reason="sortie changed"
	elif not trace.started: reason="contact event missing"
	elif not trace.confirmed: reason="no valid host debrief"
	elif not trace.authorized(p): reason="report changed"
	elif not director.verify(p): reason=director.error
	if reason!="":
		print("UnitedFront sortie cancel queued ",pending.sha256_text().left(12)," ",reason)
		enqueue("cancel","/v1/claim/"+pending,HTTPClient.METHOD_DELETE,null)
		return
	print("UnitedFront sortie result queued ",p.node," flight ",pending.sha256_text().left(12)," win ",r.win," pilots ",r.get("pilot_rows",[]).size())
	enqueue("result","/v1/result",HTTPClient.METHOD_POST,{
		"special":r.get("special",{}),"events":r.get("events",[]),"intercepted":r.get("intercepted",false),"lost_peers":r.get("lost_peers",[]),
		"mission_id":p.mission_id,"file_hash":p.file_hash,"sortie_id":pending,
		"win":r.win,"beta":r.beta,"mbt":r.mbt,"mlrs":r.get("mlrs",0),
		"flight_kills":r.flight_kills,"pilot_rows":r.get("pilot_rows",[]),
		"pyrrhic":r.pyrrhic,"bonus":r.get("bonus",false),"setback":r.get("setback",false)})

func available_tsf():
	var amount=0
	for n in world.nodes.values(): amount+=int(n.tsf)
	return amount
