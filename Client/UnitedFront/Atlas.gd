extends RefCounted
const SEA=Color("020314")
const INK=Color("16070b")
const IVORY=Color("fff8ec")
const SUB=Color("c5bfba")
const GREEN=Color("68ff92")
const BRIGHT=[Color("7aa6ff"),Color("55e1ed"),Color("ffdb66"),Color("ff904d"),Color("ff5362")]
const FILL=[Color("202958"),Color("084451"),Color("62501f"),Color("762d17"),Color("630424")]
var style={}
var textures={}
var outline=IVORY
var route=IVORY

func refresh_nodes():
	city.clear()
	for k in g.rules.KEYS:
		city[k]=points(g.world.nodes[k].pos)[0]
	if not city.has(selected): selected=""
	sheet.queue_redraw()

func load_style():
	style=g.read_json(g.DIR+"atlas-icons.json")
	for key in ["icons","assets","labels","overrides"]:
		if not style.get(key) is Dictionary: style[key]={}
	outline=Color.from_string(str(style.assets.get("outline","")),IVORY)
	route=Color.from_string(str(style.assets.get("route","")),IVORY)
	for spec in style.icons.values():
		if spec is Dictionary: load_asset(str(spec.get("image","")))
	load_asset(str(style.assets.get("player","")))

func load_asset(file):
	if file.is_empty() or not file.is_valid_filename() or file.get_extension().to_lower()!="png": return
	var path=g.DIR+"icons/"+file
	if not FileAccess.file_exists(path): return
	var img=Image.new()
	if img.load_png_from_buffer(FileAccess.get_file_as_bytes(path))==OK and img.get_width()<=512 and img.get_height()<=512:
		textures[file]=ImageTexture.create_from_image(img)

func symbol(k,p,c):
	var kind=str(style.overrides.get(k,g.world.nodes[k].get("icon","field")))
	var spec=style.icons.get(kind,{})
	if not spec is Dictionary: spec={}
	var shape=spec.get("shape",kind)
	var r=clampf(float(str(spec.get("radius",7))),4,21)/sqrt(zoom)
	var image=textures.get(spec.get("image",""))
	var tone=Color.from_string(str(spec.get("color","")),c)
	panel.draw_circle(p,r+2,SEA)
	if image:
		panel.draw_texture_rect(image,Rect2(p-Vector2.ONE*r,Vector2.ONE*r*2),false)
	elif shape=="hive":
		var hex=PackedVector2Array()
		for j in 7: hex.append(p+Vector2.UP.rotated(j*PI/3)*r)
		panel.draw_polyline(hex,tone,2,true)
		panel.draw_circle(p,r*0.59,tone,false,1.7,true)
		panel.draw_circle(p,r*0.3,tone)
	elif shape=="city":
		panel.draw_circle(p,r,outline,false,2,true)
		panel.draw_circle(p,r*0.74,tone,false,1.6,true)
		panel.draw_rect(Rect2(p-Vector2.ONE*r*.36,Vector2.ONE*r*.72),tone)
	else:
		panel.draw_circle(p,r,outline,false,1.5,true)
		panel.draw_circle(p,r*(.55 if shape=="ring" else .84),tone)
	if g.plans.has(k): panel.draw_arc(p,r+4,-PI*.85,-PI*.15,16,c,3,true)
	if selected==k: panel.draw_circle(p,r+7,IVORY,false,2,true)
	if g.world.player_node==k: flight(p+Vector2(0,-r-20))

# Fit nameplates around the symbols. Active and selected sites get first choice.
func nameplate(k,used):
	var p=city[k]
	var n=g.world.nodes[k]
	var c=BRIGHT[g.rules.threat(n)]
	var focus=k==selected
	var detail=focus or zoom>=1.65
	var size=Vector2(156 if detail else 137,61 if detail else 22)/zoom
	var gap=24/sqrt(zoom)
	var best=Rect2()
	var score=INF
	for direction in [Vector2(1,-1),Vector2(-1,-1),Vector2(1,1),Vector2(-1,1),Vector2(0,1),Vector2(0,-1),Vector2(1,0),Vector2(-1,0)]:
		var rect=Rect2(p+direction*(size*.5+Vector2.ONE*gap)-size*.5,size)
		var viewport=Rect2(MAP.position-pan/zoom,MAP.size/zoom)
		if not viewport.encloses(rect): continue
		var penalty=0.0
		if not MAP.encloses(rect): penalty+=100000
		for other in used:
			penalty+=rect.intersection(other).get_area()
		if penalty<score:
			best=rect
			score=penalty
		if score==0: break
	if score==INF or (score>0 and not focus): return
	used.append(best.grow(2/zoom))
	var a=p.clamp(best.position,best.end)
	panel.draw_line(p,a,Color(outline,.65),1.0/zoom,true)
	var q=(best.position-MAP.position)*zoom+pan
	panel.draw_set_transform(Vector2.ZERO,0,Vector2.ONE)
	var w=size.x*zoom
	box(q.x,q.y,w,size.y*zoom,Color(SEA,.88))
	box(q.x,q.y,3,size.y*zoom,c)
	label(q.x+7,q.y+16,g.sectors[k].letter+"  "+n.name.to_upper(),16,IVORY,w-11 if detail else w-48)
	if not detail: label(q.x+w-39,q.y+16,"P%d"%(3-g.plans[k].priority) if g.plans.has(k) else "%d%%"%n.control,15,c,34,2)
	if detail:
		label(q.x+7,q.y+35,"%s  %d%%  %d BETA"%[style.labels.get(k,""),n.control,n.beta],15,c,w-11)
		var caption="%d MBT   %d TSF"%[n.mbt,n.tsf]
		if g.plans.has(k):
			var plan=g.plans[k]
			caption="P%d  "%(3-plan.priority)+t(plan.kind).to_upper()
		label(q.x+7,q.y+54,caption,15,IVORY,w-11)
	panel.draw_set_transform(pan-MAP.position*zoom,0,Vector2.ONE*zoom)

var choice=false
var offset=0
var g
var panel
var font=SystemFont.new()
var coast={}
var city={}

func points(a):
	var p=PackedVector2Array()
	for i in range(0,a.size(),2): p.append(Vector2(a[i],a[i+1]))
	return p

func setup(host):
	g=host
	panel=g.panel
	sheet=Control.new()
	sheet.mouse_filter=Control.MOUSE_FILTER_IGNORE
	sheet.clip_contents=true
	sheet.size=MAP.size
	panel.add_child(sheet)
	sheet.draw.connect(draw_sheet)
	font.font_names=PackedStringArray(["Bahnschrift","Yu Gothic","MS Gothic"])
	load_style()
	refresh_nodes()
	if g.director.spec.chart=="": return
	var data=g.read_json(g.DIR+g.director.spec.chart)

	data.erase("cities")
	for k in data:
		var shapes=[]
		var stripes=PackedVector2Array()
		for a in data[k][0]: shapes.append(points(a))
		for a in data[k][1]: stripes.append_array(points(a))
		coast[k]=[shapes,stripes]

func label(x,y,t,sz=19,c=IVORY,w=-1,align=0,halo=false):
	var pos=Vector2(x,y)
	if w>0 and t!="":
		var width=font.get_string_size(t,HORIZONTAL_ALIGNMENT_LEFT,-1,sz).x
		if width>w: sz=maxi(10,floori(sz*(w-2)/width))
	if halo: panel.draw_string_outline(font,pos,t,align,w,sz,6,SEA)
	panel.draw_string(font,pos,t,align,w,sz,c)

func box(x,y,w,h,c):
	panel.draw_rect(Rect2(x,y,w,h),c)

func rule(x,y,u,v,c=IVORY,weight=2):
	panel.draw_line(Vector2(x,y),Vector2(u,v),c,weight,true)

func flight(p):
	var icon=textures.get(style.assets.get("player",""))
	if icon:
		panel.draw_texture_rect(icon,Rect2(p-Vector2(15,15),Vector2(30,30)),false)
		return
	panel.draw_colored_polygon(PackedVector2Array([p+Vector2(-15,11),p+Vector2(0,-15),p+Vector2(15,11),p+Vector2(0,5)]),GREEN)

func geography():
	if coast.is_empty():
		for x in range(45,1184,70): rule(x,80,x,750,Color("162438"),1)
		for y in range(95,750,70): rule(16,y,1184,y,Color("162438"),1)
		for k in city:
			var c=BRIGHT[g.rules.threat(g.world.nodes[k])]
			panel.draw_circle(city[k],112,Color(c,0.15))
			panel.draw_circle(city[k],112,Color(c,0.7),false,2,true)
		return
	for k in coast:
		var level=g.rules.threat(g.world.nodes[k]) if g.world.nodes.has(k) else -1
		for p in coast[k][0]:
			panel.draw_colored_polygon(p,FILL[level] if level>=0 else Color("351020") if k=="JP-35" else Color("222039"))
		if level>=2: panel.draw_multiline(coast[k][1],Color(SEA,0.65),4,true)
	for k in coast:
		for p in coast[k][0]:
			panel.draw_polyline(p+PackedVector2Array([p[0]]),Color(IVORY,0.7),1.45,true)
	for i in 3:
		var x=276+i*400
		var y=181+i*240
		panel.draw_dashed_line(Vector2(x,81),Vector2(x,750),Color(IVORY,0.24),1.6,13)
		panel.draw_dashed_line(Vector2(16,y),Vector2(1184,y),Color(IVORY,0.24),1.6,13)
		label(x+7,105,"%d° E"%(130+i),15,SUB)
		label(1122,y-7,["34° N","33°30′","33° N"][i],15,SUB)
	for a in [[190,561,"SASEBO"],[264,392,"KARATSU"],[654,525,"HITA"],[879,520,"BEPPU"],[779,418,"NAKATSU"],[831,118,"YAMAGUCHI"],[779,197,"UBE"],[527,718,"KUMAMOTO"]]:
		if city.has(a[2].to_lower()): continue
		if a[2]=="HITA": rule(a[0],a[1],a[0]+8,a[1]+23,SUB,1)
		panel.draw_circle(Vector2(a[0],a[1]),4,IVORY,false,1.5,true)
		label(a[0]-85 if a[2]=="KARATSU" else a[0]+9,a[1]+32 if a[2]=="HITA" else a[1]+5,a[2],16,SUB,-1,0,true)
	for a in [[330,230,"玄界灘","GENKAI SEA"],[949,291,"周防灘","SUO NADA"],[978,133,"本州","HONSHU"],[192,675,"長崎県","NAGASAKI"],[1101,694,"豊後水道","BUNGO STRAIT"]]:
		label(a[0]-80,a[1],a[2],18,IVORY,160,1,true)
		label(a[0]-80,a[1]+21,t(a[3]),17,SUB,160,1,true)
	for i in 4: box(47+i*54,116,54,8,IVORY if i%2==0 else Color("676473"))
	label(46,147,"0",16)
	label(143,147,"25",16)
	label(233,147,"50 km",16)
	var center=Vector2(80,251)
	panel.draw_circle(center,30,SUB,false,1.4,true)
	for i in 8:
		var d=Vector2.UP.rotated(i*PI/4)
		var end=center+d*(52 if i%2==0 else 27)
		var side=d.orthogonal()*7
		panel.draw_colored_polygon(PackedVector2Array([center,center+side,end]),IVORY)
		panel.draw_polyline(PackedVector2Array([center,center-side,end]),SUB,1,true)
	label(72,191,"N",21)

const MAP=Rect2(16,80,1168,670)
const LEVEL=["safe","allied","stalemate","heavy","overrun"]
const COUNT=15
var zoom=1.0
var pan=Vector2.ZERO
var scale_ui=1.0
var origin=Vector2.ZERO
var dragging=false
var page=0
var rows=[]
var selected=""
var forecasts=[]
var current_turn=-1

func t(key):
	return g.catalog.text(key)

func opened():
	choice=false
	dragging=false
	if current_turn!=g.world.turn:
		current_turn=g.world.turn
		selected=""
		page=0
	build_rows()

func clamp_pan():
	pan=pan.clamp(MAP.size*(1.0-zoom),Vector2.ZERO)

func magnify(cursor,factor):
	var old=zoom
	zoom=clampf(old*factor,1.0,3.5)
	var anchor=cursor-MAP.position
	pan=anchor-(anchor-pan)*zoom/old
	clamp_pan()

func handle(e):
	var cursor=(panel.get_local_mouse_position()-origin)/scale_ui
	if e is InputEventMouseButton:
		if e.pressed and e.button_index==MOUSE_BUTTON_LEFT and Rect2(1375,84,205,60).has_point(cursor):
			choice=not choice
			offset=0
			panel.queue_redraw()
			return true
		if choice:
			if e.pressed and e.button_index==MOUSE_BUTTON_LEFT:
				var index=floori((cursor.y-150)/39)
				if cursor.x>=1184 and index>=0 and index<COUNT and index+offset<g.catalog.languages.size():
					g.catalog.select(g.catalog.languages.keys()[index+offset])
					build_rows()
				choice=false
			elif e.pressed and e.button_index in [MOUSE_BUTTON_WHEEL_DOWN,MOUSE_BUTTON_WHEEL_UP]:
				offset=clampi(offset+(1 if e.button_index==MOUSE_BUTTON_WHEEL_DOWN else -1),0,maxi(0,g.catalog.languages.size()-COUNT))
			panel.queue_redraw()
			return true
		if e.button_index==MOUSE_BUTTON_LEFT:
			dragging=false
			if e.pressed and MAP.has_point(cursor):
				dragging=true
				for k in city:
					if cursor.distance_to(MAP.position+pan+(city[k]-MAP.position)*zoom)<23*zoom:
						selected=k if selected!=k else ""
						page=0
						build_rows()
						dragging=false
						break
			elif e.pressed and cursor.x>=1550 and cursor.y>=150 and cursor.y<750:
				page=roundi((cursor.y-150)/600*maxi(0,rows.size()-COUNT))
		elif e.pressed and e.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
			var up=e.button_index==MOUSE_BUTTON_WHEEL_UP
			if MAP.has_point(cursor): magnify(cursor,1.2 if up else 1.0/1.2)
			elif cursor.x>=1184: page+=-3 if up else 3
		elif e.pressed and e.button_index==MOUSE_BUTTON_RIGHT:
			zoom=1.0
			pan=Vector2.ZERO
	elif e is InputEventMouseMotion:
		if not dragging: return false
		pan+=e.relative/scale_ui
		clamp_pan()
	elif e is InputEventKey and e.pressed:
		match e.keycode:
			KEY_PAGEUP: page-=COUNT-1
			KEY_PAGEDOWN: page+=COUNT-1
			KEY_EQUAL,KEY_PLUS,KEY_KP_ADD: magnify(MAP.get_center(),1.2)
			KEY_MINUS,KEY_KP_SUBTRACT: magnify(MAP.get_center(),1/1.2)
			KEY_0:
				zoom=1.0
				pan=Vector2.ZERO
			KEY_L:
				if not e.echo:
					g.catalog.cycle()
					build_rows()
			_: return false
	else: return false
	page=clampi(page,0,maxi(0,rows.size()-COUNT))
	panel.queue_redraw()
	return true

func row(key,value="",color=IVORY):
	rows.append([t(key),str(value),color])

func section(key):
	rows.append([t(key),null,IVORY])

func bearing(k):
	var p=g.plans[k]
	var units=p.op.changes.place.add
	var a=g.maps[p.map_id].allies
	var end=units.convoy.from if p.kind=="Escort" and units.has("convoy") else units.flank_gate.at
	var v=Vector2(end[0]-a[0],end[1]-a[1])
	return ("E" if v.x>0 else "W") if abs(v.x)>abs(v.y) else ("S" if v.y>0 else "N")

func name_of(k):
	if g.world.nodes.has(k): return g.world.nodes[k].name
	return g.director.spec.get("detachments",{}).get(k,{}).get("name",k)

func build_rows():
	rows.clear()
	forecasts=[]
	var tanks=0
	var enemy=0
	var control=0
	var hot=0
	for k in g.rules.KEYS:
		var n=g.world.nodes[k]
		tanks+=int(n.mbt)
		enemy+=int(n.beta)
		control+=int(n.control)
		if g.rules.threat(n)>=3: hot+=1
	var w=g.world
	var spec=g.director.spec
	var stock=w.stock
	var f=w.front
	forecasts=g.director.intentions(w) if w.outcome=="" else []
	if w.get("phase")=="final":
		section("finalOps")
		row("pendingFlights",str(int(w.pending_flights)),BRIGHT[2])
	if w.outcome!="": section(w.outcome)
	if selected!="":
		section("focus")
		var n=g.world.nodes[selected]
		var level=g.rules.threat(n)
		row(n.name,t(LEVEL[level]),BRIGHT[level])
		if n.get("objective",true): row("keySector")
		elif n.get("opened_day",0)>0: row("fieldSector")
		row("regional",n.tsf)
		row("control",str(int(n.control))+"%")
		row("forces","%d MBT / %d BETA"%[n.mbt,n.beta])
		if g.plans.has(selected):
			var p=g.plans[selected]
			row("P%d"%(3-p.priority),t(g.director.PRIORITY[p.priority]),BRIGHT[2+p.priority])
			row(p.kind,"%s  /  %s"%[p.op.grade,str(int(p.seconds/60))+" min" if p.seconds else t("stages")])
			row("operationBase",p.op.base.replace("_"," ").to_upper())
			row("deploy","%d MLRS"%p.guns)
			row("activeCap",p.op.changes.active_cap)
			var assets=p.op.changes.place.add
			var wall=assets.has("infiltrators") and p.op.base=="seawall"
			var corridor=p.kind=="Escort" and assets.has("raiders")
			if assets.has("front"): row("postHold","%d, %d"%assets.front.at)
			if wall:
				var hunt=assets.lookout
				row("secondary",t("laserHunt")+" x%d"%hunt.count,Color("62e7ad"))
				row("targetPos","%d, %d"%hunt.at)
				row("huntStart","%02d:%02d"%[int(p.seconds/240),int(p.seconds/4)%60])
				if assets.has("guard_fort"): row("fortCover","1",Color("ff9472"))
			elif corridor:
				var quota=120+60*int(p.priority)
				row("routeKills","%d / 6 min"%quota)
				row("routeBonus",str(int(quota/2)),Color("62e7ad"))
			else:
				var aim=assets.cluster if p.kind=="Attack" else assets.lookout
				row("secondary",t("hunt" if p.kind=="Attack" else "scout"),Color("62e7ad"))
				row("targetPos","%d, %d"%aim.at)
			row("reward",("%d MBT + "%p.mbt if p.mbt>0 else "")+t("wallDrop") if wall else "%d MBT"%p.mbt)
			if p.guns>0: row("fireMission","30 s")
			var trucks=p.kind=="Defense" and assets.has("convoy")
			row("danger",t("guard" if trucks else "screen"),Color("ff9472"))
			row("targetPos","%d, %d"%(assets.convoy.at if trucks else assets.relay.at))
			row("warning")
			if not corridor and not wall: row("rear","%d, %d"%assets.rear.at+" / 180 s")
			row("incoming" if p.kind=="Defense" else "Bearing",t(bearing(selected)))
			row("npc",p.npc)
			row("cost","≤ %d"%p.cost if w.mode=="multiplayer" else p.cost)
			row("impact",t("weighted") if w.mode=="multiplayer" else "±%d"%spec.priorities[p.priority])
			if p.kind=="Escort" or p.get("wall_delivery",false): row("delivery","≤ %d"%spec.delivery if w.mode=="multiplayer" else "+%d"%spec.delivery)
			row("ID",p.mission_id.left(12))
			section("mix")
			for u in spec.mix: row(u,"%d%%"%roundi(spec.mix[u]*100))
		else: row(g.blocked[selected] if g.blocked.has(selected) else "played" if selected in w.played else "short" if n.beta>=10 else "idle")
		section("state")
	if not g.team.is_empty():
		row("leader" if g.team.leader else "wing",name_of(g.team.node),GREEN)
		row("team","%d / 8"%int(g.team.members),GREEN)
	row("warMode",t(w.mode))
	row("line",("%d / %d"%[w.day,spec.days] if spec.days>0 else "%d / ∞"%w.day),BRIGHT[2])
	if not g.online: row("offline","",BRIGHT[4])
	row("objective","%d / %d"%[g.director.held(w),spec.hold],BRIGHT[1])
	row("base",name_of(spec.base),GREEN if w.nodes[spec.base].control>=50 else BRIGHT[4])
	row("control","%d%%"%roundi(control/g.rules.KEYS.size()),BRIGHT[1])
	row("ammo",stock.ammo,BRIGHT[2])
	row("regionalTotal",g.available_tsf(),GREEN)
	section("orders")
	for tier in [2,1,0]:
		for k in g.plans:
			var order=g.plans[k]
			if order.priority==tier: row("P%d  "%(3-tier)+name_of(k),t(order.kind)+"  L%d"%order.level,BRIGHT[2+tier])
	if g.plans.is_empty(): row("nooffers")
	section("stock")
	row(spec.formation)
	row("integrations",", ".join(g.extensions) if not g.extensions.is_empty() else t("none"))
	row(spec.airframe)
	row("reserve","%d MBT / %d MLRS"%[stock.mbt,stock.mlrs])
	row("airframes",stock.tsf)
	row("storm" if w.day<=spec.storm_days else "cut" if w.nodes[spec.base].control<40 else "open", "",BRIGHT[2])
	row("allies","%d MBT"%tanks)
	row("enemy",str(enemy),BRIGHT[4])
	row("hot","%d / %d"%[hot,city.size()],BRIGHT[3])
	row("ready","%d / %d"%[g.plans.size(),city.size()])
	if not g.blocked.is_empty(): row("blocked",str(g.blocked.size()),BRIGHT[4])
	row("lastSector",name_of(g.world.player_node),GREEN)
	section("pressure")
	if forecasts.is_empty(): row("none")
	for line in forecasts: row(name_of(line.from),"→  "+name_of(line.to),BRIGHT[4] if line.beta else BRIGHT[1])
	section("lossesToday")
	if f.is_empty(): row("none")
	else:
		row("wave","+%d BETA"%f.wave,BRIGHT[4])
		for id in f.get("opened",[]): row("sectorOpened",name_of(id),BRIGHT[2])
		for id in f.get("closed",[]): row("sectorClosed",name_of(id),SUB)
		if f.supply!=null:
			row("supply","+%d MBT / %d MLRS"%[f.supply.mbt,f.supply.mlrs])
			row("ammo","+%d"%f.supply.ammo)
			row("airframes","+%d"%f.supply.tsf)
		if f.reserve!=null: row(name_of(f.reserve.node),"+%d MBT / %d MLRS / %d TSF"%[f.reserve.mbt,f.reserve.mlrs,f.reserve.tsf],GREEN)
		for battle in f.battles:
			row(name_of(battle.node),"%+d%%   −%d BETA"%[battle.change,battle.beta],GREEN if battle.change>=0 else BRIGHT[4])
			if battle.air: row("support",name_of(battle.node))
			if not battle.supplied: row("short",name_of(battle.node))
	section("moves")
	var moves=f.get("moves",[])
	if moves.is_empty(): row("none")
	for m in moves:
		row(name_of(m.from)+" → "+name_of(m.to),"%d BETA"%m.beta if m.beta else "%d MBT"%m.mbt,BRIGHT[4] if m.beta else BRIGHT[1])
	section("sectors")
	for k in g.rules.KEYS:
		var level=g.rules.threat(g.world.nodes[k])
		row(name_of(k),t(LEVEL[level]),BRIGHT[level])
	var wins=0
	for r in w.reports: wins+=int(r.win)
	section("losses")
	for u in ["mbt","mlrs","tsf","beta"]: row(u.to_upper(),w.totals[u])
	wins=int(w.get("wins",wins))
	row("won",wins)
	row("lost",int(w.get("report_count",w.reports.size()))-wins)
	section("history")
	for j in range(w.history.size()-1,-1,-1):
		var daily=w.history[j]
		row(g.catalog.date(daily.day),"−%d MBT / −%d BETA"%[daily.losses.mbt,daily.losses.beta])
	for i in range(g.world.reports.size()-1,-1,-1):
		var r=g.world.reports[i]
		row(g.catalog.date(r.day),name_of(r.node)+"  "+t("pyrrhic" if r.get("pyrrhic",false) else "win" if r.win else "loss"))
		if w.mode=="multiplayer" and r.get("delta") is Dictionary:
			var d=r.delta
			if d.get("active_pilots",0)>0:
				row("sectorShare","%d / %d · %.1f%%"%[d.sector_pilots,d.active_pilots,100.0*d.sector_pilots/d.active_pilots])
			row("warDelta","%+.0f%% · %.1f%% ×"%[d.control,d.weight*100],BRIGHT[1])
			row("killsDelta","%d / %d"%[r.beta,d.kills])
			row("opNumber","%d → %d  /  #%d"%[d.launch_day,r.day,d.operation])
		if r.get("bonus",false): row("secondary",t("reward"))
		if r.get("setback",false): row("danger",t("counter"))
	if g.world.reports.is_empty(): row("none")
	section("key")
	for k in ["routes","forecast","actual","axes"]: row(k)
	page=clampi(page,0,maxi(0,rows.size()-COUNT))

func report_panel():
	box(1184,80,400,670,INK)
	box(1185,81,398,64,Color("411122"))
	label(1202,121,t("state"),23,IVORY,165)
	box(1380,94,185,39,IVORY)
	label(1386,122,t("language")+"  ▾",21,INK,173,1)
	if choice:
		var codes=g.catalog.languages.keys()
		for j in mini(COUNT,codes.size()-offset):
			var code=codes[j+offset]
			label(1206,178+j*39,code.to_upper()+"    "+g.catalog.languages[code].get("language",code),22,GREEN if code==g.catalog.lang else IVORY,350)
		return
	for i in mini(COUNT,rows.size()-page):
		var r=rows[i+page]
		var y=154+i*39
		if r[1]==null:
			box(1186,y,377,35,Color("39202a"))
			label(1205,y+25,r[0],20,IVORY,350)
		else:
			label(1205,y+25,r[0],21,SUB,345 if r[1]=="" else 171)
			label(1378,y+25,r[1],21,r[2],171,2)
			rule(1205,y+34,1548,y+34,Color("38252b"),1)
	box(1566,153,6,585,Color("50323a"))
	var h=585.0*COUNT/maxi(COUNT,rows.size())
	box(1566,153+(585-h)*page/maxi(1,rows.size()-COUNT),6,h,IVORY)

func vector(a,b,c,forecast):
	var d=a.direction_to(b)
	var tip=b-d*21
	var start=a+d*21
	panel.draw_line(start,tip,Color(SEA,0.7),7,true)
	if forecast: panel.draw_dashed_line(start,tip,c,3.5,10)
	else: panel.draw_line(start,tip,c,4,true)
	panel.draw_colored_polygon(PackedVector2Array([tip+d*7,tip-d*10+d.orthogonal()*8,tip-d*10-d.orthogonal()*8]),c)

func markers(report):
	for k in city:
		for dest in g.rules.LINKS[k]:
			if k<dest: panel.draw_dashed_line(city[k],city[dest],Color(route,0.43),2,4)
	for line in forecasts: vector(city[line.from],city[line.to],BRIGHT[4] if line.beta else BRIGHT[1],true)
	for m in report.get("front",{}).get("moves",[]):
		if not city.has(m.from) or not city.has(m.to): continue
		var shift=city[m.from].direction_to(city[m.to]).orthogonal()*10
		vector(city[m.from]+shift,city[m.to]+shift,BRIGHT[4] if m.beta>0 else BRIGHT[1],false)

	var used=[]
	var order=[]
	for k in city:
		var p=city[k]
		var c=BRIGHT[g.rules.threat(g.world.nodes[k])]
		if not coast.has(k):
			panel.draw_circle(p,34,Color(c,.19))
			panel.draw_circle(p,34,Color(c,.56),false,1,true)
		var inset=18/sqrt(zoom)
		used.append(Rect2(p-Vector2.ONE*inset,Vector2.ONE*inset*2))
		if g.world.player_node==k: used.append(Rect2(p-Vector2(18,52),Vector2(36,36)))
		if k==selected: continue
		if g.plans.has(k): order.push_front(k)
		else: order.append(k)
	if city.has(selected): order.push_front(selected)
	for k in order: nameplate(k,used)
	for k in city: symbol(k,city[k],BRIGHT[g.rules.threat(g.world.nodes[k])])


func insets(r):
	box(16,750,1568,194,SEA)
	box(16,750,1568,44,INK)
	for x in [523,1040]: rule(x,750,x,944)
	for y in [750,794]: rule(16,y,1584,y)
	label(16,781,"凡例    /    "+t("key"),23,IVORY,507,1)
	label(523,781,"戦力    /    "+t("forces"),23,IVORY,517,1)
	label(1040,781,"戦果    /    "+t("after"),23,IVORY,544,1)
	for i in 6:
		var x=42+235*(i%2)
		var y=833+43*floori(i/2.0)
		if i==5: flight(Vector2(x+21,y-8))
		else:
			box(x,y-19,43,21,FILL[i])
			if i>=2:
				for j in 4: rule(x+2+j*8,y+1,x+14+j*8,y-18,SEA,3)
			panel.draw_rect(Rect2(x,y-19,43,21),BRIGHT[i],false,1.7)
		label(x+59,y,t(LEVEL[i] if i<5 else "flight"),20,IVORY,170)
	var mbt=0
	var beta=0
	for i in g.rules.KEYS.size():
		var k=g.rules.KEYS[i]
		var n=g.world.nodes[k]
		mbt+=int(n.mbt)
		beta+=int(n.beta)
		var span=470.0/city.size()
		var x=552+i*span
		box(x,855,span-minf(10,span*.15),45,Color("252439"))
		var h=n.control*0.45
		box(x,900-h,span-minf(10,span*.15),h,BRIGHT[g.rules.threat(n)])
		label(x,924,g.sectors[k].letter if city.size()>8 else "%s  %d%%"%[g.sectors[k].letter,n.control],17,IVORY,span-minf(10,span*.15),1)
	label(551,834,"%d MBT    /    %d BETA"%[mbt,beta],23)
	label(834,834,t("control").to_upper(),18,SUB,177,2)
	var w=g.world
	if not w.front.is_empty() and (r.is_empty() or r.day<=w.front.day):
		var f=w.front
		label(1064,830,g.catalog.date(f.day)+"   /   "+t("wave")+" +%d"%f.wave,21,IVORY,488)
		label(1064,865,"−%d MBT    −%d MLRS    −%d TSF    −%d BETA"%[f.losses.mbt,f.losses.mlrs,f.losses.tsf,f.losses.beta],20,SUB,488)
		label(1064,905,t("moves")+"   %d"%f.moves.size(),20,IVORY,488)
	elif r.is_empty():
		label(1064,838,g.director.spec.formation,22,IVORY,482)
		label(1064,878,t("wave")+"   /   "+name_of(g.director.spec.beach),22,BRIGHT[4],482)
		label(1064,916,t("storm") if w.day<=g.director.spec.storm_days else t("open"),20,SUB,482)
	else:
		label(1064,830,name_of(r.node)+"   /   "+t("pyrrhic" if r.get("pyrrhic",false) else "win" if r.win else "loss")+"   /   "+t(g.director.PRIORITY[r.priority]),21,IVORY,488)
		var d=r.get("delta")
		var losses=[d.tanks,d.guns,d.aircraft,d.kills] if d is Dictionary else [r.mbt,r.mlrs,r.tsf,r.beta]
		label(1064,868,"−%d MBT   −%d MLRS   −%d TSF   −%d BETA"%losses,20,IVORY,488)
		label(1064,909,t("ammo")+"  %+d     /     "%r.ammo+t("control")+"  %+d%%"%(r.after.control-r.before.control),19,SUB,488)

func status():
	if not g.online: return t("offline")
	var msg=g.notice
	if msg.begins_with("Check "): return t("blocked")+"   "+str(g.blocked.size())
	if msg.begins_with("Blocked:"): return t("blocked")+"  /  "+t(msg.trim_prefix("Blocked: "))
	if msg.begins_with("Verified"): return t("verified")+"  /  "+msg.right(12)
	return t({"Updated. Reopen Custom Missions.":"update","Report rejected or save unavailable":"failed","Unverified or Watch. No change.":"unchanged","Rejected: integrity check failed":"invalid","No eligible formations remain":"empty","Cleanup pending":"cleanup"}.get(msg,msg))

var sheet:Control
func draw_sheet():
	var root=panel
	panel=sheet
	panel.draw_set_transform(pan-MAP.position*zoom,0,Vector2.ONE*zoom)
	if city.size()==g.rules.KEYS.size():
		geography()
		markers(g.world)
	else: label(60,200,t("err"),26)
	panel.draw_set_transform(Vector2.ZERO,0,Vector2.ONE)
	box(10,628,300,34,Color(SEA,0.92))
	label(22,652,"%d%%    − / +      0   %s"%[roundi(zoom*100),t("reset")],19,IVORY,275)
	panel=root

func render():
	scale_ui=minf(panel.size.x/1600.0,panel.size.y/992.0)
	if scale_ui<=0: return
	origin=(panel.size-Vector2(1600,992)*scale_ui)/2
	panel.draw_rect(Rect2(Vector2.ZERO,panel.size),SEA)
	panel.draw_set_transform(origin,0,Vector2.ONE*scale_ui)
	box(16,16,1568,960,INK)
	box(16,16,322,64,IVORY)
	label(26,62,"UnitedFront",40,INK,302,1)
	label(353,59,t(g.director.spec.title),29,IVORY,815,1)
	rule(1184,16,1184,750)
	label(1195,57,g.catalog.date(g.world.day),26,IVORY,172,1)
	label(1372,57,t("day")+"  %03d"%(g.catalog.day+int(g.world.day)-1),23,BRIGHT[2],194,1)
	box(16,80,1168,670,SEA)
	sheet.position=origin+MAP.position*scale_ui
	sheet.scale=Vector2.ONE*scale_ui
	sheet.queue_redraw()
	var r={} if g.world.reports.is_empty() else g.world.reports.back()
	report_panel()
	insets(r)
	rule(16,80,1584,80)
	rule(1184,80,1184,750)
	rule(16,944,1584,944)
	var clock=t("next")+"  "+g.director.remaining()
	if g.world.outcome!="": clock=t("nextWar")+"  "+g.director.remaining() if g.world.get("restart_at")!=null else t(g.world.outcome)
	var phase=g.director.phase_text(g.world,g.connections.words)
	if phase!="":
		label(31,967,phase,19,BRIGHT[2],890)
	else:
		label(31,967,clock,20,BRIGHT[2],205)
		label(243,967,t("hint")+"   "+g.catalog.lang.to_upper(),18,IVORY,681)
	label(935,967,status(),18,BRIGHT[2],472,1)
	label(1415,967,"F9    "+t("close"),18,IVORY,145,2)
	panel.draw_rect(Rect2(16,16,1568,960),IVORY,false,3)
