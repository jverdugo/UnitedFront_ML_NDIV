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
var flags={}
var outline=IVORY
var route=IVORY
var logistics=Color("50ddff")
const SHROUD=Color("9397b0")

func sight(n):
	return int(n.get("recon",{}).get("confidence",2))

func strength(n):
	return "?" if sight(n)==0 else ("~" if sight(n)==1 else "")+digits(n.beta)

func digits(value):
	var number=str(int(value))
	var separator="." if g.catalog.lang=="es" else ","
	for i in range(number.length()-3,0,-3):
		number=number.insert(i,separator)
	return number

func personnel(n):
	return int(n.get("personnel",n.get("infantry",0)+n.get("support",0)+4*n.mbt+3*n.mlrs+n.tsf+2*n.get("aircraft",0)+2*n.get("logistics",0)))

func contact_color(n):
	return SHROUD if sight(n)==0 else BRIGHT[g.rules.threat(n)]

func draw_network():
	if not g.director.spec.has("intelligence"): return
	var focus={}
	var k=selected
	while k!="" and city.has(k) and not focus.has(k):
		focus[k]=true
		k=g.world.nodes[k].get("recon",{}).get("upstream","")
	for node_id in city:
		var intel=g.world.nodes[node_id].get("recon",{})
		var parent_id=intel.get("upstream","")
		if not city.has(parent_id): continue
		var a=city[parent_id]
		var b=city[node_id]
		var direction=a.direction_to(b)
		var mid=a.lerp(b,0.5)
		var bright=focus.has(node_id) or parent_id==selected
		var tone=Color(logistics,1.0 if bright else 0.6 if selected=="" else 0.24)
		var width=(3.2 if bright else 1.5)/sqrt(zoom)
		panel.draw_line(a,b,tone,width,true)
		var d=direction*(8 if bright else 6)/sqrt(zoom)
		panel.draw_colored_polygon(PackedVector2Array([mid+d,mid-d+d.orthogonal()*0.72,mid-d-d.orthogonal()*0.72]),tone)

func badges(k,p,r):
	var n=g.world.nodes[k]
	if not n.has("recon"): return
	var u=1.0/sqrt(zoom)
	var center=p+Vector2(1,-1).normalized()*(r+7*u)
	panel.draw_circle(center,8*u,SEA)
	if not n.recon.connected:
		for side in [-1,1]:
			var v=Vector2(4,4*side)*u
			panel.draw_line(center-v,center+v,BRIGHT[3],2*u,true)
	elif k==g.director.spec.base:
		panel.draw_rect(Rect2(center-Vector2.ONE*5*u,Vector2.ONE*10*u),logistics,false,2*u)
		panel.draw_line(center-Vector2.RIGHT*5*u,center+Vector2.RIGHT*5*u,logistics,2*u)
	else:
		var source=city.get(n.recon.upstream,p)
		var d=source.direction_to(p)*4.5*u
		panel.draw_polyline(PackedVector2Array([center-d+d.orthogonal(),center+d,center-d-d.orthogonal()]),logistics,2*u,true)
	var eye=p+Vector2(-1,1).normalized()*(r+7*u)
	panel.draw_circle(eye,8*u,SEA)
	var color=[SHROUD,BRIGHT[2],logistics][sight(n)]
	panel.draw_polyline(PackedVector2Array([eye+Vector2(-6,0)*u,eye+Vector2(0,-4)*u,eye+Vector2(6,0)*u,eye+Vector2(0,4)*u,eye+Vector2(-6,0)*u]),color,1.4*u,true)
	if sight(n)==0:
		panel.draw_line(eye-Vector2(5,-5)*u,eye+Vector2(5,-5)*u,color,1.8*u,true)
	elif sight(n)==2: panel.draw_circle(eye,2*u,color)


func refresh_nodes():
	city.clear()
	for k in g.rules.KEYS:
		city[k]=points(g.world.nodes[k].pos)[0]
	if not city.has(selected): selected=""
	sheet.queue_redraw()

func load_style():
	for country in ["IJA","UN","EU","US"]:
		var svg=Image.new()
		var path=g.DIR+"flags/"+country+".svg"
		if FileAccess.file_exists(path) and svg.load_svg_from_string(FileAccess.get_file_as_string(path))==OK:
			flags[country]=ImageTexture.create_from_image(svg)
	style=g.read_json(g.DIR+"atlas-icons.json")
	for key in ["icons","assets","labels","overrides"]:
		if not style.get(key) is Dictionary: style[key]={}
	outline=Color.from_string(str(style.assets.get("outline","")),IVORY)
	logistics=Color.from_string(str(style.assets.get("supply","")),logistics)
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

const ARMS=["tsf","mbt","infantry","mlrs","aircraft","logistics"]
const RANKS=["teamUF","platoonUF","companyUF","battalionUF","brigadeUF","divisionUF","corpsUF"]

func echelon(branch,count):
	var limits=[1,3,12,36,108,324,972]
	if branch=="infantry": limits=[4,30,100,400,1200,3600,10800]
	for i in range(6,-1,-1):
		if count>=limits[i]: return i
	return -1

func counter(p,branch,count,u):
	var rank=echelon(branch,count)
	var c=Color("91deff") if rank>0 else (BRIGHT[2] if count>0 else SUB)
	var frame=Rect2(p-Vector2(13,8)*u,Vector2(26,16)*u)
	panel.draw_rect(frame.grow(2*u),SEA)
	panel.draw_rect(frame,c,false,1.4*u)
	var strokes=[]
	match branch:
		"infantry": strokes=[[-12,-7,12,7],[-12,7,12,-7]]
		"tsf": strokes=[[-10,-5,0,6],[0,6,10,-5],[-5,-5,0,0],[0,0,5,-5]]
		"aircraft": strokes=[[0,-7,0,6],[-10,2,0,-4],[0,-4,10,2],[-4,5,4,5]]
		"logistics": strokes=[[-9,0,9,0],[0,-6,0,6],[-9,-3,-9,3],[9,-3,9,3]]
		"mlrs": panel.draw_circle(p,4*u,c)
		"mbt":
			var oval=PackedVector2Array()
			for j in 21: oval.append(p+Vector2.RIGHT.rotated(j*PI/10)*Vector2(9,5)*u)
			panel.draw_polyline(oval,c,1.6*u,true)
	if count==0: strokes.append([-12,7,12,-7])
	if rank>=0:
		panel.draw_rect(Rect2(p-Vector2(13,17)*u,Vector2(26,8)*u),SEA)
		var marks=[1,2,1,2,1,2,3][rank]
		for j in marks:
			var x=(j-(marks-1)*0.5)*6
			if rank<2: panel.draw_circle(p+Vector2(x,-13)*u,2*u,c)
			elif rank<4: strokes.append([x,-16,x,-10])
			else: strokes.append_array([[x-2,-16,x+2,-10],[x+2,-16,x-2,-10]])
	for line in strokes:
		panel.draw_line(p+Vector2(line[0],line[1])*u,p+Vector2(line[2],line[3])*u,c,1.5*u,true)

func installation(p,n):
	var u=1.0/sqrt(zoom)
	var c=BRIGHT[4] if n.get("defending") or n.get("integrity",0)<50 else IVORY
	panel.draw_circle(p,12*u,SEA)
	var strokes=[]
	match n.get("facility"):
		"airfield": strokes=[[0,-10,0,9],[-10,2,0,-5],[0,-5,10,2],[-5,8,5,8]]
		"base":
			for j in 5:
				panel.draw_line(p+Vector2.UP.rotated(j*TAU/5)*10*u,p+Vector2.UP.rotated((j+2)*TAU/5)*10*u,c,2*u,true)
		"post": strokes=[[-8,-8,-8,7],[-8,7,8,7],[8,7,8,-8],[-8,-3,8,-3],[0,-8,0,-3]]
		"outpost": strokes=[[-5,9,-5,-9],[-5,-9,9,-5],[9,-5,-5,0]]
		_: strokes=[[-7,-7,7,7],[7,-7,-7,7]]
	for line in strokes:
		panel.draw_line(p+Vector2(line[0],line[1])*u,p+Vector2(line[2],line[3])*u,c,2*u,true)

func roster(n):
	if n.get("facility"): row("uf_"+n.facility,"%d%%"%n.integrity,IVORY if n.integrity>=50 else BRIGHT[4])
	if n.get("defending"): row("uf_raid",name_of(n.defending),BRIGHT[4])
	if n.get("air_cover",false): row("uf_cover")
	for b in ARMS:
		var amount=int(n.get(b,0))
		var rank=echelon(b,amount)
		var size=t(RANKS[rank]) if rank>=0 else ("—" if amount==0 else t("teamUF"))
		rows.append([t("uf_"+b),size if b=="mbt" else "%d  %s"%[amount,size],IVORY,b,amount])
		var unit=n.get("formations",{}).get(b,{})
		if not unit.is_empty(): rows.append([unit.name,unit.alias,SUB,unit.flag])

func command(n):
	var units=n.get("formations",{})
	var best=""
	for b in ARMS:
		if units.has(b) and (best=="" or echelon(b,n.get(b,0))>echelon(best,n.get(best,0))): best=b
	return units.get(best,{})

func draw_flag(code,x,y,w):
	if flags.has(code):
		panel.draw_texture_rect(flags[code],Rect2(x,y,w,w*0.6),false)
	else:
		label(x,y+12,code,12,IVORY,w)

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
	if g.world.nodes[k].get("facility") or g.world.nodes[k].get("defending"): installation(p,g.world.nodes[k])
	badges(k,p,r)
	if g.plans.has(k): panel.draw_arc(p,r+4,-PI*.85,-PI*.15,16,c,3,true)
	if selected==k: panel.draw_circle(p,r+7,IVORY,false,2,true)
	if g.world.player_node==k: flight(p+Vector2(0,-r-20))

# Fit nameplates around the symbols. Active and selected sites get first choice.
func nameplate(k,used):
	var p=city[k]
	var n=g.world.nodes[k]
	var c=contact_color(n)
	var focus=k==selected
	var detail=focus or zoom>=1.65
	var unit=command(n)
	var named=detail and not unit.is_empty()
	var size=Vector2(156 if detail else 137,(82 if named else 61) if detail else 22)/zoom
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
		label(q.x+7,q.y+35,"%d%%  %s BETA"%[n.control,strength(n)],15,c,w-11)
		var caption=digits(personnel(n))+" "+t("uf_personnel")
		if g.plans.has(k): caption="P%d  "%(3-g.plans[k].priority)+caption
		label(q.x+7,q.y+54,caption,15,IVORY,w-11)
		if named:
			draw_flag(unit.flag,q.x+7,q.y+61,25)
			label(q.x+37,q.y+74,unit.alias,15,IVORY,w-41)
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
			var c=contact_color(g.world.nodes[k])
			panel.draw_circle(city[k],112,Color(c,0.15))
			panel.draw_circle(city[k],112,Color(c,0.7),false,2,true)
		return
	for k in coast:
		var level=g.rules.threat(g.world.nodes[k]) if g.world.nodes.has(k) else -1
		var fogged=g.world.nodes.has(k) and sight(g.world.nodes[k])==0
		for p in coast[k][0]:
			panel.draw_colored_polygon(p,Color("292b40") if fogged else FILL[level] if level>=0 else Color("351020") if k=="JP-35" else Color("222039"))
		if level>=2 and not fogged: panel.draw_multiline(coast[k][1],Color(SEA,0.65),4,true)
	for k in coast:
		for p in coast[k][0]:
			panel.draw_polyline(p+PackedVector2Array([p[0]]),Color(IVORY,0.7),1.45,true)
	var kyoto=g.director.spec.chart=="Kyoto98.json"
	for i in 3:
		var x=187+i*285 if kyoto else 276+i*400
		var y=142+i*259 if kyoto else 181+i*240
		panel.draw_dashed_line(Vector2(x,81),Vector2(x,750),Color(IVORY,0.24),1.6,13)
		panel.draw_dashed_line(Vector2(16,y),Vector2(1184,y),Color(IVORY,0.24),1.6,13)
		label(x+7,105,["135° E","135°30′ E","136° E"][i] if kyoto else "%d° E"%(130+i),15,SUB)
		label(1122,y-7,["35°45′","35°22′30″","35° N"][i] if kyoto else ["34° N","33°30′","33° N"][i],15,SUB)
	if kyoto:
		label(805,490,"BIWA",15,SUB,64,1,true)
	else:
		for a in [[190,561,"SASEBO"],[264,392,"KARATSU"],[654,525,"HITA"],[879,520,"BEPPU"],[779,418,"NAKATSU"],[831,118,"YAMAGUCHI"],[779,197,"UBE"],[527,718,"KUMAMOTO"]]:
			if city.has(a[2].to_lower()): continue
			if a[2]=="HITA": rule(a[0],a[1],a[0]+8,a[1]+23,SUB,1)
			panel.draw_circle(Vector2(a[0],a[1]),4,IVORY,false,1.5,true)
			label(a[0]-85 if a[2]=="KARATSU" else a[0]+9,a[1]+32 if a[2]=="HITA" else a[1]+5,a[2],16,SUB,-1,0,true)
		for a in [[330,230,"GENKAI SEA"],[949,291,"SUO NADA"],[978,133,"HONSHU"],[192,675,"NAGASAKI"],[1101,694,"BUNGO STRAIT"]]:
			label(a[0]-80,a[1],t(a[2]),17,SUB,160,1,true)
	var scale_width=78 if kyoto else 54
	for i in 4: box(47+i*scale_width,116,scale_width,8,IVORY if i%2==0 else Color("676473"))
	label(46,147,"0",16)
	label(35+2*scale_width,147,"25",16)
	label(17+4*scale_width,147,"50 km",16)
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
const COUNT=13
const VIEWS=["warTab","sectorTab","ordersTab","frontTab","historyTab","guideTab"]
var view=0
var roster_open=false
var unit_index=0
const SWITCH=Rect2(31,29,292,40)
const FREE_PILOTS=Rect2(510,89,320,38)
const GO_NODE=Rect2(1260,153,292,40)

func unit_card(i):
	return Rect2(36+568*(i%2),165+143*floori(i/2.0),552,131)

func unit_join(i):
	return Rect2(unit_card(i).position+Vector2(476,15),Vector2(60,54))

func unit_rate(stats):
	return "—" if stats.engagements==0 else "%d%%"%roundi(100.0*stats.wins/stats.engagements)

func last_node(stats):
	return name_of(stats.node) if stats.node!="" else t("noEngagements")

func roster_rows():
	if g.squadrons.is_empty(): return
	var own=int(g.squadrons.squadron)
	var mine=g.squadrons.get("squadronless",[]) if own<0 else g.squadrons.units[own].members
	for pilot in mine:
		if not pilot.get("self",pilot.nickname==g.squadrons.nickname): continue
		section("myContribution")
		row("myRecord","%d / %d"%[pilot.wins,pilot.engagements],GREEN)
		if pilot.engagements>0:
			row("lastSector",last_node(pilot),SUB)
			row("pilotLastKills",digits(pilot.last_kills) if typeof(pilot.get("last_kills")) in [TYPE_FLOAT,TYPE_INT] else t("unmeasured"),SUB)
			if pilot.get("measured",0)>0: row("creditedKills",digits(pilot.kills),GREEN)
		break
	var members=g.squadrons.get("squadronless",[])
	if unit_index==-1:
		section("squadronless")
	else:
		var unit=g.squadrons.units[unit_index]
		members=unit.members
		rows.append([unit.name,null,IVORY])
		row("engagements",int(unit.stats.engagements))
		row("won",int(unit.stats.wins),GREEN)
		row("lost",int(unit.stats.engagements-unit.stats.wins),BRIGHT[3])
		row("pyrrhic",int(unit.stats.pyrrhic))
		row("creditedKills",digits(unit.stats.kills))
	section("unitPilots")
	if members.is_empty(): row("none")
	for pilot in members:
		rows.append([pilot.nickname,"%d / %d   ·   %s"%[pilot.wins,pilot.engagements,unit_rate(pilot)],GREEN if pilot.get("self",pilot.nickname==g.squadrons.nickname) else IVORY])
		if pilot.node!="":
			row("lastSector",last_node(pilot),SUB)
			var last=pilot.get("last_kills")
			row("pilotLastKills",digits(last) if typeof(last) in [TYPE_FLOAT,TYPE_INT] else "—",SUB)
			if typeof(pilot.get("measured")) in [TYPE_FLOAT,TYPE_INT] and pilot.measured>0 and typeof(pilot.get("kills")) in [TYPE_FLOAT,TYPE_INT]:
				row("pilotTotalKills",digits(pilot.kills)+" / "+digits(pilot.measured),GREEN)
	page=clampi(page,0,maxi(0,rows.size()-COUNT))

var roster_refresh_at=0
func toggle_roster():
	roster_open=not roster_open
	choice=false
	dragging=false
	page=0
	if roster_open:
		if Time.get_ticks_msec()>=roster_refresh_at:
			g.timer=0
			roster_refresh_at=Time.get_ticks_msec()+15000
		unit_index=int(g.squadrons.squadron) if g.squadrons.has("squadronless") else maxi(0,int(g.squadrons.squadron))
		g.unit_message=""
	build_rows()
	panel.queue_redraw()

func roster_input(e,cursor):
	if e is InputEventKey and e.pressed:
		match e.keycode:
			KEY_ESCAPE: toggle_roster()
			KEY_PAGEUP: page-=COUNT-1
			KEY_PAGEDOWN: page+=COUNT-1
			_: return false
	elif e is InputEventMouseButton and e.pressed:
		if e.button_index==MOUSE_BUTTON_WHEEL_UP: page-=2
		elif e.button_index==MOUSE_BUTTON_WHEEL_DOWN: page+=2
		elif e.button_index==MOUSE_BUTTON_LEFT:
			var board=g.squadrons
			if board.has("squadronless") and FREE_PILOTS.has_point(cursor):
				unit_index=-1
				page=0
				build_rows()
			var node=board.units[unit_index].stats.node if unit_index>=0 else ""
			if GO_NODE.has_point(cursor) and city.has(node):
				selected=node
				roster_open=false
				pan=MAP.get_center()-MAP.position-(city[node]-MAP.position)*zoom
				clamp_pan()
				show_view(1)
				return true
			if cursor.x>=1550 and cursor.y>=226: page=roundi((cursor.y-226)/507*maxi(0,rows.size()-COUNT))
			for i in 8:
				if not unit_card(i).has_point(cursor): continue
				unit_index=i
				page=0
				if unit_join(i).has_point(cursor):
					if board.nickname=="":
						g.connections.open_connection()
						g.connections.nickname.grab_focus()
					elif g.own_flight!="": g.unit_message="flight_active"
					elif g.world.phase!="active": g.unit_message="war_closed"
					elif g.connections.allowed(): g.edit_units({"squadron":-1 if board.squadron==i else i})
				build_rows()
				break
	else: return false
	page=clampi(page,0,maxi(0,rows.size()-COUNT))
	panel.queue_redraw()
	return true

func draw_roster():
	var board=g.squadrons
	box(16,80,1168,670,SEA)
	label(40,119,t("tsfUnits"),27,IVORY,510)
	if board.has("squadronless"):
		panel.draw_rect(FREE_PILOTS,GREEN if unit_index==-1 else Color("322431"))
		label(515,115,t("squadronless")+"  ·  "+str(board.squadronless.size()),19,SEA if unit_index==-1 else IVORY,310,1)
	label(835,117,board.nickname if board.nickname!="" else t("callSign")+"  —",22,GREEN,325,2)
	var hint="setNickname" if board.nickname=="" else "unitHint"
	label(40,148,t(g.unit_message if g.unit_message!="" else hint),18,BRIGHT[2] if g.unit_message!="" else SUB,1118)
	for i in 8:
		var unit=board.units[i]
		var own=i==board.squadron
		var rect=unit_card(i)
		var x=rect.position.x
		var y=rect.position.y
		var accent=GREEN if own else BRIGHT[1] if unit_index==i else SUB
		panel.draw_rect(rect,Color("0c282b") if own else Color("14172d"))
		panel.draw_rect(rect,accent if unit_index==i else Color("42425a"),false,2)
		box(x,y,5,131,accent)
		label(x+18,y+36,"%02d"%[i+1],22,accent)
		label(x+65,y+36,unit.name,25,IVORY,395)
		label(x+19,y+69,"%s %d    ·    %s %d    ·    %s %s"%[t("pilotsShort").capitalize(),unit.members.size(),t("opsShort").capitalize(),unit.stats.engagements,t("winRate").capitalize(),unit_rate(unit.stats)],19,SUB,445)
		rule(x+18,y+84,x+534,y+84,Color("414259"))
		label(x+19,y+113,t("lastSector")+"   "+last_node(unit.stats),19,accent,385)
		if own: label(x+409,y+113,t("myUnit"),17,GREEN,125,2)
		var btn=unit_join(i)
		panel.draw_rect(btn,accent)
		label(btn.position.x,btn.position.y+38,"−" if own else "+",34,SEA,60,1)

func unit_activity(k):
	for unit in g.squadrons.get("units",[]):
		if unit.stats.node!=k: continue
		row("TSF %02d"%int(unit.id+1),unit.name,GREEN)
		for pilot in unit.last_crew: rows.append([pilot,t("lastEngagement"),SUB])


func show_view(index):
	view=index
	page=0
	dragging=false
	build_rows()
	panel.queue_redraw()

func tab_box(index):
	return Rect2(1190+130*(index%3),148+36*floori(index/3.0),126,33)

func campaign_rows(w,spec):
	var base_control=int(w.nodes[spec.base].control)
	var held=int(w.held)
	var rules=w.get("conditions",{})
	section("victoryGoal")
	row("line","%d / %d"%[w.day,spec.days] if spec.days>0 else "%d / ∞"%w.day,BRIGHT[2])
	if spec.days>0: row("decisionDate",g.catalog.date(spec.days))
	row("sectorCount","%d / %d"%[held,spec.hold],GREEN if held>=spec.hold else BRIGHT[3])
	row("base",name_of(spec.base))
	row("baseStatus","%d%% / 50%%"%base_control,GREEN if base_control>=50 else BRIGHT[4])
	row("positionNow",t("onTarget" if held>=spec.hold and base_control>=50 else "atRisk"),GREEN if held>=spec.hold and base_control>=50 else BRIGHT[3])
	row("halfRule")
	if spec.days>0: row("holdDeadline")
	if spec.days==0: row("clearGoal")
	elif rules.get("victory_on_clear",false): row("earlyGoal")
	if not w.has("conditions"): row("olderRules")
	if w.outcome!="": row("endReason",t("end_"+w.get("reason","")))
	section("warLoss")
	row("zeroGoals")
	if spec.days>0: row("deadlineLoss")
	if rules.get("defeat_on_base_loss",false): row("loseBase")
	if rules.get("defeat_on_exhaustion",false): row("loseArmy")
	row("guideHint")

func sector_rows(k,n):
	var value=int(n.control)
	var objective=n.get("objective",true)
	rows.append([t("control"),"%d%%"%value,GREEN if value>=50 else BRIGHT[3],value,"gauge"])
	row("ownership",t("sectorHeld" if value>=50 else "sectorBelow"),GREEN if value>=50 else BRIGHT[3])
	if value<50: row("toHold",t("pointsLeft")%(50-value),BRIGHT[2])
	else: row("marginHeld","+%d"%[value-50],GREEN)
	row("keySector" if objective else "fieldSector",t("countsNow" if objective and value>=50 else "noCount"))
	row("thresholdHint")
	row("BETA",strength(n),contact_color(n))
	row("sectorPool")
	unit_activity(k)
	if sight(n)==0: row("unknownPool")
	elif sight(n)==1: row("roughPool")
	if g.plans.has(k): row("ordersTab","P%d  ·  "%(3-g.plans[k].priority)+t(g.plans[k].kind),GREEN)
	section("pushRule")
	var readiness=g.world.get("advance",{}).get(k,"")
	if readiness!="": row("readiness",t(readiness),GREEN if readiness=="groupReady" else BRIGHT[2])
	else: row("legacyAdvance")
	row("controlGate","%d%% / 60%%"%value,GREEN if value>=60 else SUB)
	var outgoing=false
	for move in forecasts:
		if move.from==k:
			outgoing=true
			row("BETA" if move.beta else "alliedMove","→ "+name_of(move.to),BRIGHT[4] if move.beta else GREEN)
	if not outgoing: row("noPush")
	row("pushTarget")
	section("forces")

func guide_rows(w,spec):
	section("ownership")
	row("halfRule")
	row("colorMeaning")
	row("tempRule")
	row("controlBuffer")
	section("betaGuide")
	for key in ["sectorPool","poolVsMission","exactPool","roughPool","unknownPool"]: row(key)
	section("controlHow")
	row("winGain")
	row("killGain")
	row("tankCost")
	row("partialGain")
	if w.mode=="multiplayer": row("weightedGain")
	row("dailyChange")
	section("pushRule")
	if w.has("advance"):
		row("pushGate")
		row("groupRule" if w.nodes[spec.base].has("infantry") else "groupLegacy")
		row("mobilityRule")
		row("groupDeployed")
	else: row("legacyAdvance")
	for key in ["pushTarget","pushEnemy","pushForecast"]: row(key)
	if w.get("conditions",{}).get("reclaim",false): row("reclaimRule")
	if spec.get("intelligence") is Dictionary:
		row("relayGate","%d%%"%int(spec.intelligence.get("relay_control",50)))
		row("relayHelp")
	section("key")
	for key in ["routes","forecast","actual","axes","intelArrows","intelCut","intelEyes","orderPriority","lastMarker","unitMarker"]: row(key)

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
		if not city.has(selected): selected=""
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
	if e is InputEventMouseButton: cursor=(panel.make_input_local(e).position-origin)/scale_ui
	if not g.squadrons.is_empty() and e is InputEventMouseButton and e.pressed and e.button_index==MOUSE_BUTTON_LEFT and SWITCH.has_point(cursor):
		toggle_roster()
		return true
	if roster_open: return roster_input(e,cursor)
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
			if e.pressed:
				for i in VIEWS.size():
					if tab_box(i).has_point(cursor):
						show_view(i)
						return true
				if Rect2(16,750,507,194).has_point(cursor):
					show_view(5)
					return true
			if e.pressed and MAP.has_point(cursor):
				dragging=true
				for k in city:
					if cursor.distance_to(MAP.position+pan+(city[k]-MAP.position)*zoom)<23*zoom:
						selected=k if selected!=k or view not in [1,2] else ""
						if view!=2: view=1
						page=0
						build_rows()
						dragging=false
						break
			elif e.pressed and cursor.x>=1550 and cursor.y>=224 and cursor.y<750:
				page=roundi((cursor.y-224)/507*maxi(0,rows.size()-COUNT))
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

func intel_rows(k,n):
	if not n.has("recon"): return
	var intel=n.recon
	var color=[SHROUD,BRIGHT[2],logistics][sight(n)]
	row("intel",t(["intelBlind","intelEstimate","intelConfirmed"][sight(n)]),color)
	if sight(n)>0:
		row("intelBy",t(intel.source))
		if n.beta>0: row("formationSize",t("size_"+intel.formation))
		if intel.until>=g.world.day: row("intelDays",str(int(intel.until-g.world.day+1)))
	row("suppliedBy",t("supplyHub") if k==g.director.spec.base and intel.connected else name_of(intel.upstream) if intel.connected else t("cut"),logistics if intel.connected else BRIGHT[3])
	for child in g.rules.LINKS[k]:
		if g.world.nodes[child].recon.upstream==k: row("feeds",name_of(child),logistics)

func build_rows():
	rows.clear()
	if g.squadrons.is_empty(): roster_open=false
	if roster_open:
		roster_rows()
		return
	forecasts=[]
	var deployed=0
	var enemy=0
	var control=0
	var hot=0
	var known=0
	for k in g.rules.KEYS:
		var n=g.world.nodes[k]
		deployed+=personnel(n)
		if sight(n)>0:
			known+=1
			enemy+=int(n.beta)
		control+=int(n.control)
		if sight(n)>0 and g.rules.threat(n)>=3: hot+=1
	var w=g.world
	var spec=g.director.spec
	var stock=w.stock
	var f=w.front
	forecasts=g.director.intentions(w) if w.outcome=="" else []
	if view==0:
		if w.get("phase")=="final":
			section("finalOps")
			row("pendingFlights",str(int(w.pending_flights)),BRIGHT[2])
		if w.outcome!="": section(w.outcome)
		campaign_rows(w,spec)
		row("warMode",t(w.mode))
		row("meanControl","%d%%"%roundi(control/g.rules.KEYS.size()),BRIGHT[1])
		row("ammo",stock.ammo,BRIGHT[2])
		row("regionalTotal",g.available_tsf(),GREEN)
		section("stock")
		row(spec.formation)
		row("integrations",", ".join(g.extensions) if not g.extensions.is_empty() else t("none"))
		row(spec.airframe)
		row("reserveStrength",digits(personnel(stock)))
		row("airframes",stock.tsf)
		row("storm" if w.day<=spec.storm_days else "cut" if w.nodes[spec.base].control<40 else "open", "",BRIGHT[2])
		row("allies",digits(deployed)+" "+t("uf_personnel"))
		row("intelKnown" if spec.has("intelligence") else "enemy",("~" if spec.has("intelligence") else "")+digits(enemy) if known>0 else "?",BRIGHT[4])
		row("hot","%d / %d"%[hot,city.size()],BRIGHT[3])
		row("ready","%d / %d"%[g.plans.size(),city.size()])
		if not g.blocked.is_empty(): row("blocked",str(g.blocked.size()),BRIGHT[4])
		row("lastSector",name_of(g.world.player_node),GREEN)
	elif view==1:
		if selected!="":
			section("focus")
			var n=g.world.nodes[selected]
			var level=g.rules.threat(n)
			row(n.name,t(LEVEL[level]) if sight(n)>0 else t("intelBlind"),contact_color(n))
			sector_rows(selected,n)
			row("regional",int(n.tsf))
			row("uf_combined",digits(personnel(n)))
			row("uf_support",digits(n.get("support",0)))
			intel_rows(selected,n)
			if n.has("infantry") or n.has("formations"): roster(n)
		else: row("pickSector")
		section("sectors")
		for k in g.rules.KEYS:
			var level=g.rules.threat(g.world.nodes[k])
			var node=w.nodes[k]
			row(name_of(k),"%d%%  "%node.control+(t(LEVEL[level]) if sight(node)>0 else t("intelBlind")),contact_color(node))
	elif view==2:
		if not g.team.is_empty():
			row("leader" if g.team.leader else "wing",name_of(g.team.node),GREEN)
			row("team","%d / 8"%int(g.team.members),GREEN)
		if selected!="":
			var n=w.nodes[selected]
			section(n.name)
			if g.plans.has(selected):
				var p=g.plans[selected]
				row("P%d"%(3-p.priority),t(g.director.PRIORITY[p.priority]),BRIGHT[2+p.priority])
				var hunt=p.title.contains(" Laserjagd ") and p.op.changes.place.add.has("battery")
				var culling=false
				for ev in p.op.changes.events:
					if ev.get("id","")=="clearance":
						culling=true
						row("huntFallback" if hunt else "routeKills",str(ev["when"]["kills"]))
				var role="culling" if culling else p.kind
				if hunt:
					role="laserUltra" if p.title.contains(" Laserjagd Ultra ") else "laserjagd"
				elif p.title.contains(" Laser Raid ") and p.op.changes.place.add.has("battery"):
					role="laserRaid"
				row(role,"%s  /  %s"%[p.op.grade,str(int(p.seconds/60))+" min" if p.seconds else t("stages")])
				row("operationBase",p.op.base.replace("_"," ").to_upper())
				row("deploy","%d MLRS"%p.guns)
				row("activeCap",p.op.changes.active_cap)
				var assets=p.op.changes.place.add
				if assets.has("battery") and sight(n)==2 and not hunt:
					row("optionalBattery","%d, %d"%assets.battery.at)
				var launch="deckStart" if p.op.base=="hive_landing_horde" else "padStart"
				if assets.has("insertion"):
					launch="orbitalStart" if p.op.changes.get("insertion","")=="orbital" else "groundStart"
				row("deploymentMode",t(launch))
				for leg in range(3):
					var sector=p.op.changes.get("director",{}).get("sets",{}).get("sector"+str(leg),{})
					if sector.has("toward"):
						var label=t("phasePoint")+" "+str(leg+1)
						if hunt and sight(n)==2:
							label=t("huntBattery")+" "+str(leg+1)
							if leg==2: label+=" + "+t("huntHeavy")
						row(label,"%d, %d"%sector.toward)
				var wall=assets.has("infiltrators") and p.op.base=="seawall"
				var corridor=p.kind=="Escort" and assets.has("raiders")
				if assets.has("front"): row("postHold","%d, %d"%assets.front.at)
				if n.has("recon"):
					var changes=p.op.changes
					if sight(n)==2:
						row("intelWeather",t(changes.weather))
						if assets.has("tunnel"): row("tunnelThreat","%d, %d"%assets.tunnel.at,BRIGHT[3])
						for strain in ["lasers","heavy_lasers","forts"]:
							if changes.get(strain,false): row("intelThreat",t("intel_"+strain),BRIGHT[3])
					elif sight(n)==0: row("intelThreat",t("intelBlind"),SHROUD)
					for trigger in changes.events:
						if trigger.get("id","")=="flank_on" and sight(n)==2:
							var flank_sec=int(trigger["when"]["t"])
							row("flankETA","%02d:%02d"%[int(flank_sec/60),flank_sec%60])
				if wall and sight(n)==0:
					row("secondary",t("intelBlind"),SHROUD)
				elif wall:
					var wall_target=assets.lookout
					row("secondary",t("laserHunt")+" x%d"%wall_target.count,Color("62e7ad"))
					if sight(n)==2: row("targetPos","%d, %d"%wall_target.at)
					if sight(n)==2: row("huntStart","%02d:%02d"%[int(p.seconds/240),int(p.seconds/4)%60])
					if sight(n)==2 and assets.has("guard_fort"): row("fortCover","1",Color("ff9472"))
				elif corridor:
					var quota=120+60*int(p.priority)
					row("routeKills","%d / %d min"%[quota,int(p.seconds/60)])
					row("routeBonus",str(int(quota/2)),Color("62e7ad"))
				else:
					var aim=assets.cluster if p.kind=="Attack" else assets.lookout
					row("secondary",t("hunt" if p.kind=="Attack" else "scout"),Color("62e7ad"))
					if p.kind!="Attack" or sight(n)==2: row("targetPos","%d, %d"%aim.at)
				row("reward",(t("armorAvailable")+" + " if p.mbt>0 else "")+t("wallDrop"))
				if p.guns>0: row("fireMission","30 s")
				var trucks=p.kind=="Defense" and assets.has("convoy")
				row("danger",t("guard" if trucks else "screen"),Color("ff9472"))
				row("targetPos","%d, %d"%(assets.convoy.at if trucks else assets.relay.at))
				row("warning")
				if not corridor and not wall: row("rear","%d, %d"%assets.rear.at)
				if sight(n)==2: row("incoming" if p.kind=="Defense" else "Bearing",t(bearing(selected)))
				row("npc",p.npc)
				row("cost","≤ %d"%p.cost if w.mode=="multiplayer" else p.cost)
				row("impact",t("weighted") if w.mode=="multiplayer" else "±%d"%spec.priorities[p.priority])
				if p.kind=="Escort" or p.get("wall_delivery",false): row("delivery","≤ %d"%spec.delivery if w.mode=="multiplayer" else "+%d"%spec.delivery)
				row("ID",p.mission_id.left(12))
				section("mix")
				if sight(n)==2:
					for u in spec.mix: row(u,"%d%%"%roundi(p.op.changes.get("wave_"+u,spec.mix[u])*100))
				else: row("intel",t("intelBlind"),SHROUD)
			elif sight(n)==0: row("intel",t("intelBlind"))
			else: row(g.blocked[selected] if g.blocked.has(selected) else "played" if selected in w.played else "short" if n.beta>=10 else "idle")
		else: row("pickSector")
		section("orders")
		for tier in [2,1,0]:
			for k in g.plans:
				var order=g.plans[k]
				if order.priority==tier: row("P%d  "%(3-tier)+name_of(k),t(order.kind)+("  L%d"%order.level if order.level>0 else "  ?"),BRIGHT[2+tier])
		if g.plans.is_empty(): row("recoverHint" if g.own_flight!="" else "nooffers")
	elif view==3:
		section("pressure")
		if forecasts.is_empty(): row("none")
		for line in forecasts: row(name_of(line.from),"→  "+name_of(line.to),BRIGHT[4] if line.beta else BRIGHT[1])
		section("lossesToday")
		if f.is_empty(): row("none")
		else:
			row("wave",t("intelBlind") if sight(w.nodes[spec.beach])<2 else "+%d BETA"%f.wave,BRIGHT[4])
			for id in f.get("opened",[]): row("sectorOpened",name_of(id),BRIGHT[2])
			for id in f.get("closed",[]): row("sectorClosed",name_of(id),SUB)
			if f.supply!=null:
				row("supply","+"+digits(personnel(f.supply))+" "+t("uf_personnel"))
				row("ammo","+%d"%f.supply.ammo)
				row("airframes","+%d"%f.supply.tsf)
			if f.reserve!=null: row(name_of(f.reserve.node),"+"+digits(personnel(f.reserve))+" "+t("uf_personnel"),GREEN)
			if not f.get("deliveries",[]).is_empty(): section("uf_replacements")
			for leg in f.get("deliveries",[]):
				row(name_of(leg.from if leg.from else g.director.spec.base)+" → "+name_of(leg.to),"+%d / %d / %d"%[leg.infantry,leg.logistics,leg.aircraft],GREEN)
			for battle in f.battles:
				row(name_of(battle.node),"%+d%%   −%d BETA"%[battle.change,battle.beta],GREEN if battle.change>=0 else BRIGHT[4])
				if battle.air: row("support",name_of(battle.node))
				if not battle.supplied: row("short",name_of(battle.node))
		section("moves")
		var moves=f.get("moves",[])
		if moves.is_empty(): row("none")
		for m in moves:
			row(name_of(m.from)+" → "+name_of(m.to),"%d BETA"%m.beta if m.beta else digits(m.personnel)+" "+t("uf_personnel") if m.has("personnel") else t("columnMove"),BRIGHT[4] if m.beta else BRIGHT[1])
	elif view==4:
		var wins=0
		for r in w.reports: wins+=int(r.win)
		section("losses")
		row("uf_combined",digits(personnel(w.totals)))
		row("BETA",digits(w.totals.beta))
		wins=int(w.get("wins",wins))
		row("won",wins)
		row("lost",int(w.get("report_count",w.reports.size()))-wins)
		section("history")
		for j in range(w.history.size()-1,-1,-1):
			var daily=w.history[j]
			row(g.catalog.date(daily.day),"−%d %s / −%d BETA"%[personnel(daily.losses),t("uf_personnel"),daily.losses.beta])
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
	else: guide_rows(w,spec)
	page=clampi(page,0,maxi(0,rows.size()-COUNT))

func report_panel():
	box(1184,80,400,670,INK)
	box(1185,81,398,64,Color("411122"))
	label(1202,121,t("unitRoster" if roster_open else "state"),23,IVORY,165)
	box(1380,94,185,39,IVORY)
	label(1386,122,t("language")+"  ▾",21,INK,173,1)
	if choice:
		var codes=g.catalog.languages.keys()
		for j in mini(COUNT,codes.size()-offset):
			var code=codes[j+offset]
			label(1206,178+j*39,code.to_upper()+"    "+g.catalog.languages[code].get("language",code),22,GREEN if code==g.catalog.lang else IVORY,350)
		return
	if roster_open:
		var k=g.squadrons.units[unit_index].stats.node if unit_index>=0 else ""
		panel.draw_rect(GO_NODE,BRIGHT[1] if city.has(k) else Color("322431"))
		label(1266,180,t("locateUnit") if city.has(k) else t("squadronless" if unit_index==-1 else "noEngagements"),18,SEA if city.has(k) else SUB,280,1)
	for i in VIEWS.size():
		if roster_open: break
		var rect=tab_box(i)
		panel.draw_rect(rect,IVORY if view==i else Color("322431"))
		label(rect.position.x+4,rect.position.y+23,t(VIEWS[i]),18,INK if view==i else IVORY,118,1)
	for i in mini(COUNT,rows.size()-page):
		var r=rows[i+page]
		var y=226+i*39
		if r.size()==4:
			draw_flag(r[3],1205,y+7,38)
			label(1253,y+15,r[0],16,IVORY,295)
			label(1253,y+32,r[3]+"   /   "+r[1],15,SUB,295)
		elif r.size()>4 and r[4] is String:
			label(1205,y+20,r[0],18,SUB,230)
			label(1446,y+20,r[1],20,r[2],102,2)
			box(1205,y+26,344,7,Color("453445"))
			box(1205,y+26,3.44*r[3],7,r[2])
			box(1376,y+22,2,15,IVORY)
		elif r.size()>4:
			counter(Vector2(1221,y+21),r[3],r[4],1.0)
			label(1244,y+25,r[0],18,SUB,124)
			label(1370,y+25,r[1],18,IVORY,180,2)
		elif r[1]==null:
			box(1186,y,377,35,Color("39202a"))
			label(1205,y+25,r[0],20,IVORY,350)
		else:
			label(1205,y+25,r[0],21,SUB,345 if r[1]=="" else 171)
			label(1378,y+25,r[1],21,r[2],171,2)
			rule(1205,y+34,1548,y+34,Color("38252b"),1)
	box(1566,226,6,507,Color("50323a"))
	var h=507.0*COUNT/maxi(COUNT,rows.size())
	box(1566,226+(507-h)*page/maxi(1,rows.size()-COUNT),6,h,IVORY)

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
	draw_network()
	for line in forecasts: vector(city[line.from],city[line.to],BRIGHT[4] if line.beta else BRIGHT[1],true)
	for m in report.get("front",{}).get("moves",[]):
		if not city.has(m.from) or not city.has(m.to): continue
		var shift=city[m.from].direction_to(city[m.to]).orthogonal()*10
		vector(city[m.from]+shift,city[m.to]+shift,BRIGHT[4] if m.beta>0 else BRIGHT[1],false)

	var used=[]
	var order=[]
	for k in city:
		var p=city[k]
		var c=contact_color(g.world.nodes[k])
		if not coast.has(k):
			panel.draw_circle(p,34,Color(c,.19))
			panel.draw_circle(p,34,Color(c,.56),false,1,true)
		var inset=(23 if g.world.nodes[k].has("recon") else 18)/sqrt(zoom)
		used.append(Rect2(p-Vector2.ONE*inset,Vector2.ONE*inset*2))
		if g.world.player_node==k: used.append(Rect2(p-Vector2(18,52),Vector2(36,36)))
		if k==selected: continue
		if g.plans.has(k): order.push_front(k)
		else: order.append(k)
	if city.has(selected): order.push_front(selected)
	for k in order:
		var n=g.world.nodes[k]
		if not n.has("infantry"): continue
		var best="mbt"
		for b in ARMS:
			if echelon(b,n.get(b,0))>echelon(best,n.get(best,0)): best=b
		if echelon(best,n.get(best,0))<1: continue
		for offset in [Vector2(-36,-12),Vector2(36,16),Vector2(-36,18),Vector2(36,-15)]:
			var center=city[k]+offset/sqrt(zoom)
			var frame=Rect2(center-Vector2(16,18)/zoom,Vector2(32,29)/zoom)
			if used.any(func(rect): return rect.intersects(frame)): continue
			counter(center,best,n.get(best,0),1.0/zoom)
			used.append(frame)
			break
	for k in order: nameplate(k,used)
	for k in city: symbol(k,city[k],contact_color(g.world.nodes[k]))
	var badges_by_node={}
	for unit in g.squadrons.get("units",[]):
		var node=unit.stats.node
		if not city.has(node): continue
		if not badges_by_node.has(node): badges_by_node[node]=[]
		badges_by_node[node].append("%02d"%int(unit.id+1))
	for node in badges_by_node:
		var ids=badges_by_node[node]
		var mark="TSF "+"·".join(ids) if ids.size()<=2 else "TSF ×%d"%ids.size()
		var p=city[node]+Vector2(0,-30)/zoom
		panel.draw_rect(Rect2(p-Vector2(38,10)/zoom,Vector2(76,20)/zoom),GREEN)
		label(p.x-37/zoom,p.y+5/zoom,mark,maxi(6,roundi(14/zoom)),SEA,74/zoom,1)


func insets(r):
	box(16,750,1568,194,SEA)
	box(16,750,1568,44,INK)
	for x in [523,1040]: rule(x,750,x,944)
	for y in [750,794]: rule(16,y,1584,y)
	label(16,781,t("key")+"   ›   "+t("guideTab"),23,IVORY,507,1)
	label(523,781,t("forces"),23,IVORY,517,1)
	label(1040,781,t("after"),23,IVORY,544,1)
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
	var deployed=0
	var beta=0
	var covered=0
	for i in g.rules.KEYS.size():
		var k=g.rules.KEYS[i]
		var n=g.world.nodes[k]
		deployed+=personnel(n)
		if sight(n)>0:
			beta+=int(n.beta)
			covered+=1
		var span=470.0/city.size()
		var x=552+i*span
		box(x,855,span-minf(10,span*.15),45,Color("252439"))
		var h=n.control*0.45
		box(x,900-h,span-minf(10,span*.15),h,contact_color(n))
		label(x,924,g.sectors[k].letter if city.size()>8 else "%s  %d%%"%[g.sectors[k].letter,n.control],17,IVORY,span-minf(10,span*.15),1)
	rule(552,877.5,1022,877.5,Color(IVORY,0.7),1.0)
	label(551,834,"%s %s / %s%s BETA"%[digits(deployed),t("uf_personnel"),"~" if covered>0 and g.director.spec.has("intelligence") else "",digits(beta) if covered>0 else "?"],22,IVORY,275)
	label(834,834,t("control").to_upper()+" · 50%",18,SUB,177,2)
	var w=g.world
	if not w.front.is_empty() and (r.is_empty() or r.day<=w.front.day):
		var f=w.front
		label(1064,830,g.catalog.date(f.day)+"   /   "+t("wave")+(" +%d"%f.wave if sight(w.nodes[g.director.spec.beach])==2 else " ?"),21,IVORY,488)
		label(1064,865,"−%d %s    /    −%d BETA"%[personnel(f.losses),t("uf_personnel"),f.losses.beta],20,SUB,488)
		label(1064,905,t("moves")+"   %d"%f.moves.size(),20,IVORY,488)
	elif r.is_empty():
		label(1064,838,g.director.spec.formation,22,IVORY,482)
		label(1064,878,t("wave")+"   /   "+name_of(g.director.spec.beach),22,BRIGHT[4],482)
		label(1064,916,t("storm") if w.day<=g.director.spec.storm_days else t("open"),20,SUB,482)
	else:
		label(1064,830,name_of(r.node)+"   /   "+t("pyrrhic" if r.get("pyrrhic",false) else "win" if r.win else "loss")+"   /   "+t(g.director.PRIORITY[r.priority]),21,IVORY,488)
		var d=r.get("delta")
		var losses=[d.tanks,d.guns,d.aircraft,d.kills] if d is Dictionary else [r.mbt,r.mlrs,r.tsf,r.beta]
		label(1064,868,"−%d %s   /   −%d BETA"%[4*losses[0]+3*losses[1]+losses[2],t("uf_personnel"),losses[3]],20,IVORY,488)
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
	if g.squadrons.is_empty(): label(26,62,"UnitedFront",40,INK,302,1)
	else:
		panel.draw_rect(SWITCH,INK)
		label(34,57,("‹   "+t("tacMap") if roster_open else t("tsfUnits")+"   ›"),21,IVORY,286,1)
	label(353,59,"UnitedFront   /   "+t(g.director.spec.title),26,IVORY,815,1)
	rule(1184,16,1184,750)
	label(1195,57,g.catalog.date(g.world.day),26,IVORY,172,1)
	label(1372,57,t("day")+"  %03d"%(g.catalog.day+int(g.world.day)-1),23,BRIGHT[2],194,1)
	box(16,80,1168,670,SEA)
	sheet.visible=not roster_open
	if roster_open: draw_roster()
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
		label(243,967,t("unitFooter" if roster_open else "hint")+"   "+g.catalog.lang.to_upper(),18,IVORY,681)
	label(935,967,status(),18,BRIGHT[2],472,1)
	label(1415,967,"F9    "+t("close"),18,IVORY,145,2)
	panel.draw_rect(Rect2(16,16,1568,960),IVORY,false,3)
