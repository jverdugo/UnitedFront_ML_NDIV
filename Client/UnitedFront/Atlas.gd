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

# Keep these identifiers independent of tactical priority and recon visibility.
const ROLE_KEYS={"P":"ufPlant","W":"ufHub","HQ":"ufHeadquarters"}
const ROLE_COLORS={"P":GREEN,"W":Color("50ddff"),"HQ":Color("ffdb66")}
func supply_roles(k):
	var info=hq_data()
	var d=info.get("sectors",{}).get(k,{})
	var connected=g.world.nodes[k].get("recon",{}).get("connected",true)
	var roles={}
	if info.get("hq")==k: roles["HQ"]=connected
	if d.get("hub",false): roles["W"]=d.get("online",false) and connected
	if d.get("production",false): roles["P"]=d.get("online",false)
	return roles

func role_rect(k,roles):
	var width=22*roles.size()+(10 if roles.has("HQ") else 0)
	var anchor=city[k]-Vector2(8,14)/sqrt(zoom)
	return Rect2(anchor-Vector2(width,10)/zoom,Vector2(width,20)/zoom)

func draw_roles(k,roles):
	var q=(role_rect(k,roles).position-MAP.position)*zoom+pan
	for code in roles:
		var width=30 if code=="HQ" else 20
		var tone=ROLE_COLORS[code] if roles[code] else BRIGHT[3]
		box(q.x-1,q.y-1,width+2,22,SEA)
		panel.draw_rect(Rect2(q,Vector2(width,20)),tone,false,1)
		label(q.x,q.y+16,code,16,tone,width,1)
		if not roles[code]: rule(q.x+1,q.y+19,q.x+width-1,q.y+1,tone,2)
		q.x+=width+2

func badges(k,p,r):
	var n=g.world.nodes[k]
	var depot=hq_data().get("sectors",{}).get(k,{})
	var u=1.0/sqrt(zoom)
	if not n.has("recon"): return
	var center=p+Vector2(1,-1).normalized()*(r+7*u)
	panel.draw_circle(center,8*u,SEA)
	if not n.recon.connected:
		for side in [-1,1]:
			var v=Vector2(4,4*side)*u
			panel.draw_line(center-v,center+v,BRIGHT[3],2*u,true)
	elif k==g.director.spec.base or depot.get("hub",false) and n.recon.upstream=="":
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
	label(q.x+7,q.y+16,("HQ  " if hq_data().get("hq")==k else g.sectors[k].letter+"  ")+n.name.to_upper(),16,IVORY,w-11 if detail else w-48)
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
var pilot_font=SystemFont.new()
var coast={}
var city={}

func points(a):
	var p=PackedVector2Array()
	for i in range(0,a.size(),2): p.append(Vector2(a[i],a[i+1]))
	return p

func setup(host):
	g=host
	var patches={}
	for file in ["intelligence.png","procurement.png","rei.png","nina.png","rei_rest.png","rei_blink.png","nina_rest.png","nina_blink.png",
			"rei_calm_rest.png","nina_tired.png","nina_worried.png","nina_worried_rest.png","nina_worried_blink.png"]:
		if not FileAccess.file_exists(g.DIR+"icons/"+file): continue
		var portrait=Image.new()
		if portrait.load_png_from_buffer(FileAccess.get_file_as_bytes(g.DIR+"icons/"+file))==OK:
			if file.begins_with("rei"):
				patches[file]=portrait
				if file!="rei.png": continue
			if file=="nina_tired.png":
				portrait.resize(220,182,Image.INTERPOLATE_LANCZOS)
			portrait.generate_mipmaps()
			textures[file]=ImageTexture.create_from_image(portrait)
	prepare_rei(patches)
	panel=g.panel
	panel.texture_filter=CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	sheet=Control.new()
	sheet.mouse_filter=Control.MOUSE_FILTER_IGNORE
	sheet.clip_contents=true
	sheet.size=MAP.size
	panel.add_child(sheet)
	sheet.draw.connect(draw_sheet)
	setup_unit_controls()
	load_visibility()
	font.font_names=PackedStringArray(["Bahnschrift","Yu Gothic","MS Gothic"])
	pilot_font.font_names=font.font_names
	pilot_font.font_weight=700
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

func label(x,y,t,sz=19,c=IVORY,w=-1,align=0,halo=false,face=font):
	var pos=Vector2(x,y)
	if w>0 and t!="":
		var width=face.get_string_size(t,HORIZONTAL_ALIGNMENT_LEFT,-1,sz).x
		if width>w: sz=maxi(10,floori(sz*(w-2)/width))
	if halo: panel.draw_string_outline(face,pos,t,align,w,sz,6,SEA)
	panel.draw_string(face,pos,t,align,w,sz,c)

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
const GO_NODE=Rect2(1196,153,175,44)
const VISIBILITY_BOX=Rect2(1380,153,191,44)
var hidden_units={}
var visibility_file=""
var visibility_pending=0

func load_visibility():
	var scope=(g.director.server_id+"|"+g.token).sha256_text()
	visibility_file="user://uf_squadron_visibility_"+scope+".json"
	hidden_units.clear()
	var saved=g.read_json(visibility_file)
	if saved.get("war")!=g.world.campaign or not saved.get("ids") is Array: return
	for id in saved.ids:
		if typeof(id) in [TYPE_FLOAT,TYPE_INT] and id>=0 and id<512: hidden_units[int(id)]=true

func unit_title(unit):
	return "■■■■■■" if hidden_units.has(int(unit.id)) else unit.name

func report_visibility(hidden):
	if not g.squadrons.get("visibility_metrics",false) or not g.online or g.practice or g.token=="" or visibility_pending>=4: return
	# Best-effort analytics have no effect on the gameplay request queue.
	var report=HTTPRequest.new()
	report.max_redirects=0
	report.body_size_limit=1024
	report.timeout=5
	unit_search.add_child(report)
	visibility_pending+=1
	report.request_completed.connect(func(_result,_code,_headers,_body):
		visibility_pending-=1
		report.queue_free())
	var url=g.config.url+"/v1/squadron/visibility?hidden="+("true" if hidden else "false")
	if report.request(url,[g.connections.VERSION_HEADER,"Authorization: Bearer "+g.token],HTTPClient.METHOD_POST)!=OK:
		visibility_pending-=1
		report.queue_free()

func toggle_visibility(id):
	if id<0 or id>=g.squadrons.units.size(): return
	var hide=not hidden_units.has(id)
	if hide:
		hidden_units[id]=true
		if editing_patch==id: end_patch_edit()
		patch_cache.erase(id)
	else:
		hidden_units.erase(id)
		patch_retry=0
	g.unit_message="unitHidden" if hide else "unitShown"
	var file=FileAccess.open(visibility_file,FileAccess.WRITE)
	if file:
		file.store_string(JSON.stringify({"war":g.world.campaign,"ids":hidden_units.keys()}))
		file.close()
	else: g.unit_message="unitHideTemporary"
	report_visibility(hide)
	first_unit_row=0 if not unit_search.text.is_empty() else first_unit_row
	build_rows()
	panel.queue_redraw()

const NAME_BOX=Rect2(40,840,592,60)
const REVIEW_BOX=Rect2(1248,840,312,60)
const CONFIRM_BOX=Rect2(960,840,264,60)
const UNIT_ROWS=4
const UNIT_TRACK=Rect2(1162,165,18,560)
var unit_name=LineEdit.new()
var proposed=""
var first_unit_row=0
var scrolling_units=false

const SEARCH_BOX=Rect2(844,86,312,43)
const PATCH_BOX=Rect2(654,840,206,60)
const CLEAR_PATCH=Rect2(1172,844,52,52)
const PATCH_BYTES=96*96*4
const LEGACY_PATCH_BYTES=48*48*4
var unit_search=LineEdit.new()
var unit_matches=[]
var patch_dialog:FileDialog
var patch_request:HTTPRequest
var patch_retry=0
var patch_cache={}
var patch_versions={}
var editing_patch=-1
var creation_draft=[]
const CANCEL_PATCH=Rect2(40,840,264,60)
var patch_size=0
var patch_error=""
var patch_pixels=PackedByteArray()
var patch_preview:Texture2D

func setup_unit_controls():
	for field in [unit_name,unit_search]:
		field.hide()
		field.max_length=28
		field.add_theme_font_override("font",font)
		field.add_theme_font_size_override("font_size",21)
		field.add_theme_color_override("font_color",IVORY)
		field.add_theme_color_override("caret_color",BRIGHT[1])
		panel.add_child(field)
	unit_name.size=NAME_BOX.size
	unit_search.size=SEARCH_BOX.size
	unit_search.clear_button_enabled=true
	unit_search.text_changed.connect(search_units)
	patch_dialog=FileDialog.new()
	patch_dialog.access=FileDialog.ACCESS_FILESYSTEM
	patch_dialog.file_mode=FileDialog.FILE_MODE_OPEN_FILE
	patch_dialog.filters=PackedStringArray(["*.png ; PNG"])
	patch_dialog.use_native_dialog=true
	unit_search.add_child(patch_dialog)
	patch_dialog.file_selected.connect(select_patch)
	patch_request=HTTPRequest.new()
	patch_request.max_redirects=0
	patch_request.timeout=8
	patch_request.body_size_limit=6*49152+1024
	unit_search.add_child(patch_request)
	patch_request.request_completed.connect(patches_received)

func search_units(_query=""):
	first_unit_row=0
	refresh_matches()
	panel.queue_redraw()

func refresh_matches():
	unit_matches.clear()
	var query=unit_search.text.strip_edges()
	var number=query.trim_prefix("#")
	for unit in g.squadrons.get("units",[]):
		var id=int(unit.id)
		if number.is_valid_int() and int(number)==id+1:
			unit_matches.push_front(id)
		elif query=="" or unit_title(unit).findn(query)>=0:
			unit_matches.append(id)

func clear_patch():
	patch_preview=null
	patch_error=""
	patch_size=0
	patch_pixels=PackedByteArray()
	panel.queue_redraw()

func patch_limit_kb():
	var limit=g.squadrons.get("max_png_kb",64)
	return clampi(int(limit),1,1024) if typeof(limit) in [TYPE_INT,TYPE_FLOAT] else 64

func patch_edge():
	match int(g.squadrons.get("patch_bytes",0)):
		PATCH_BYTES: return 96
		LEGACY_PATCH_BYTES: return 48
	return 0

func patch_size_label():
	return "%.2f / %d KB"%[ceilf(patch_size*100.0/1024.0)/100.0,patch_limit_kb()]

func select_patch(path):
	clear_patch()
	patch_error="patch_invalid"
	g.unit_message=patch_error
	var file=FileAccess.open(path,FileAccess.READ)
	if not file: return
	patch_size=file.get_length()
	if patch_size>patch_limit_kb()*1024:
		patch_error="patchLarge"
		g.unit_message=patch_error
		return
	if patch_size<33: return
	var data=file.get_buffer(patch_size)
	if data.size()!=patch_size or data.slice(0,16).hex_encode()!="89504e470d0a1a0a0000000d49484452": return
	# Bound dimensions before asking the PNG decoder to allocate pixels.
	for offset in [16,20]:
		var dimension=data[offset]*16777216+data[offset+1]*65536+data[offset+2]*256+data[offset+3]
		if dimension<1 or dimension>1024: return
	var source=Image.new()
	if source.load_png_from_buffer(data)!=OK: return
	source.convert(Image.FORMAT_RGBA8)
	var edge=patch_edge()
	if edge==0: return
	var ratio=float(edge)/maxi(source.get_width(),source.get_height())
	source.resize(maxi(1,roundi(source.get_width()*ratio)),maxi(1,roundi(source.get_height()*ratio)),Image.INTERPOLATE_LANCZOS)
	var square=Image.create(edge,edge,false,Image.FORMAT_RGBA8)
	square.fill(Color.TRANSPARENT)
	square.blit_rect(source,Rect2i(Vector2i.ZERO,source.get_size()),(square.get_size()-source.get_size())/2)
	patch_pixels=square.get_data()
	patch_preview=ImageTexture.create_from_image(square)
	patch_error=""
	g.unit_message=""

func can_edit_patch(id):
	return id>=0 and not hidden_units.has(id) and id<g.squadrons.units.size() and g.squadrons.units[id].get("can_edit_patch",false)==true

func edit_patch_box(id):
	return Rect2(unit_card(id).position+Vector2(373,89),Vector2(161,36))

func begin_patch_edit(id):
	if not can_edit_patch(id): return
	if editing_patch<0:
		creation_draft=[patch_preview,patch_pixels,patch_size,patch_error]
	editing_patch=id
	proposed=""
	unit_name.release_focus()
	clear_patch()
	g.unit_message=""

func end_patch_edit():
	if editing_patch<0: return
	editing_patch=-1
	patch_preview=creation_draft[0]
	patch_pixels=creation_draft[1]
	patch_size=creation_draft[2]
	patch_error=creation_draft[3]
	creation_draft=[]
	g.unit_message=""
	panel.queue_redraw()

func refresh_patch_versions():
	for unit in g.squadrons.units:
		var id=int(unit.id)
		var version=unit.get("patch_revision",0)
		if patch_versions.get(id,0)!=version:
			patch_versions[id]=version
			patch_cache.erase(id)
			# An earlier download may still contain the old image.
			if patch_request!=null: patch_request.cancel_request()
			patch_retry=0
	if editing_patch>=0 and not can_edit_patch(editing_patch): end_patch_edit()

func fetch_patches():
	if patch_request==null or Time.get_ticks_msec()<patch_retry or patch_request.get_http_client_status()!=HTTPClient.STATUS_DISCONNECTED: return
	var query=""
	var count=0
	for id in visible_units():
		if not hidden_units.has(id) and g.squadrons.units[id].get("has_patch",false) and not patch_cache.has(id):
			query+="&ids="+str(id)
			count+=1
			if count==6: break # Remaining visible patches load on the next redraw.
	if query=="" or g.practice or not g.online or g.token=="": return
	var url=g.config.url+"/v1/squadron/patches?war="+g.world.campaign.uri_encode()+query
	patch_retry=Time.get_ticks_msec()+10000
	patch_request.request(url,[g.connections.VERSION_HEADER,"Authorization: Bearer "+g.token])

func patches_received(result,code,_headers,body):
	if result!=HTTPRequest.RESULT_SUCCESS or code!=200: return
	var received=g.decode_board(body)
	var added=false
	for key in received:
		if not key.is_valid_int() or not received[key] is String or received[key].length() not in [12288,49152]: continue
		if hidden_units.has(int(key)): continue
		var pixels=Marshalls.base64_to_raw(received[key])
		if pixels.size() not in [LEGACY_PATCH_BYTES,PATCH_BYTES]: continue
		var edge=96 if pixels.size()==PATCH_BYTES else 48
		var picture=Image.create_from_data(edge,edge,false,Image.FORMAT_RGBA8,pixels)
		patch_cache[int(key)]=ImageTexture.create_from_image(picture)
		added=true
	if added:
		patch_retry=0
		panel.queue_redraw()

func form_button(rect,caption,color,ink=SEA):
	panel.draw_rect(rect,color)
	label(rect.position.x+6,rect.position.y+rect.size.y/2+8,caption,22,ink,rect.size.x-12,1)

func creation_available():
	var board=g.squadrons
	return board.get("can_create",false)==true and board.units.size()<int(board.get("max_squadrons",513))

func draw_unit_form():
	var board=g.squadrons
	box(16,750,1568,194,Color("14172d"))
	box(16,750,1568,44,INK)
	rule(16,750,1584,750)
	rule(16,794,1584,794)
	label(40,825,t("unitWarEnd"),21,BRIGHT[2],1520)
	label(40,931,t("patch_owner"),19,BRIGHT[1],1520,1)
	if editing_patch>=0:
		var target=board.units[editing_patch]
		label(40,780,t("patchChange" if target.has_patch else "patchAdd")+"   ·   %02d  "%[editing_patch+1]+unit_title(target),24,IVORY,1520)
		draw_patch_controls()
		form_button(CANCEL_PATCH,t("patchCancel"),SUB)
		form_button(REVIEW_BOX,t("patchSave"),GREEN if patch_preview!=null else SUB)
		return
	if not creation_available():
		label(40,780,t("tsfUnits"),24,IVORY,500)
		label(40,878,t("squadron_full" if board.has("can_create") else "unitUpgrade"),23,IVORY,1520,1)
		return
	label(40,780,t("unitCreate"),24,IVORY,500)
	label(550,779,t("unitPermanent"),20,IVORY,1010,2)
	draw_patch_controls()
	if proposed=="":
		unit_name.position=origin+NAME_BOX.position*scale_ui
		unit_name.scale=Vector2.ONE*scale_ui
		unit_name.placeholder_text=t("unitPlaceholder")
	else:
		label(NAME_BOX.position.x,878,proposed,24,IVORY,NAME_BOX.size.x)
		form_button(CONFIRM_BOX,t("unitConfirm"),GREEN)
	form_button(REVIEW_BOX,t("unitReview" if proposed=="" else "unitCancel"),BRIGHT[1] if proposed=="" else SUB)

func draw_patch_controls():
	if patch_edge()==0: return
	if proposed=="":
		form_button(PATCH_BOX,t("patchChoose"),Color("30354b"),IVORY)
	if patch_preview:
		panel.draw_texture_rect(patch_preview,Rect2(880 if proposed=="" else 654,842,56,56),false)
	var invalid=patch_error!=""
	label(950 if proposed=="" else 720,878,patch_size_label(),20,BRIGHT[3] if invalid else SUB,210,1)
	if proposed=="" and (invalid or patch_preview!=null):
		form_button(CLEAR_PATCH,"×",Color("30354b"),IVORY)

func last_unit_row():
	return maxi(0,ceili(unit_matches.size()/2.0)-UNIT_ROWS)

func visible_units():
	return unit_matches.slice(first_unit_row*2,(first_unit_row+UNIT_ROWS)*2)

func show_membership():
	unit_search.clear()
	refresh_matches()
	unit_index=int(g.squadrons.squadron) if g.squadrons.has("squadronless") else maxi(0,int(g.squadrons.squadron))
	first_unit_row=clampi(floori(unit_index/2.0)-1,0,last_unit_row())
	page=0

func unit_card(i):
	var slot=unit_matches.find(i)-first_unit_row*2
	return Rect2(36+568*(slot%2),165+143*floori(slot/2.0),552,131)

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
		rows.append([unit_title(unit),null,IVORY])
		row("engagements",int(unit.stats.engagements))
		row("won",int(unit.stats.wins),GREEN)
		row("lost",int(unit.stats.engagements-unit.stats.wins),BRIGHT[3])
		row("pyrrhic",int(unit.stats.pyrrhic))
		row("creditedKills",digits(unit.stats.kills))
	section("unitPilots")
	if members.is_empty(): row("none")
	for pilot in members:
		rows.append([pilot.nickname,"%d / %d   ·   %s"%[pilot.wins,pilot.engagements,unit_rate(pilot)],GREEN if pilot.get("self",pilot.nickname==g.squadrons.nickname) else IVORY,pilot_font])
		if pilot.node!="":
			row("lastSector",last_node(pilot),SUB)
			var last=pilot.get("last_kills")
			row("pilotLastKills",digits(last) if typeof(last) in [TYPE_FLOAT,TYPE_INT] else "—",SUB)
			if typeof(pilot.get("measured")) in [TYPE_FLOAT,TYPE_INT] and pilot.measured>0 and typeof(pilot.get("kills")) in [TYPE_FLOAT,TYPE_INT]:
				row("pilotTotalKills",digits(pilot.kills)+" / "+digits(pilot.measured),GREEN)
	page=clampi(page,0,maxi(0,rows.size()-COUNT))

var roster_refresh_at=0
func toggle_roster():
	end_patch_edit()
	scrolling_units=false
	roster_open=not roster_open
	proposed=""
	choice=false
	dragging=false
	page=0
	if roster_open:
		if Time.get_ticks_msec()>=roster_refresh_at:
			g.timer=0
			roster_refresh_at=Time.get_ticks_msec()+15000
		show_membership()
		g.unit_message=""
	build_rows()
	panel.queue_redraw()

func unit_form_input(cursor):
	if editing_patch<0:
		if not creation_available(): return false
		if proposed=="" and NAME_BOX.has_point(cursor): return false
	elif CANCEL_PATCH.has_point(cursor):
		end_patch_edit()
		return true
	unit_name.release_focus()
	if proposed=="" and patch_edge()>0 and PATCH_BOX.has_point(cursor):
		patch_dialog.title=t("patchChoose")
		patch_dialog.popup_centered_ratio(0.7)
	elif proposed=="" and CLEAR_PATCH.has_point(cursor) and (patch_error!="" or patch_preview!=null):
		clear_patch()
		g.unit_message=""
	elif proposed!="" and REVIEW_BOX.has_point(cursor):
		proposed=""
		g.unit_message=""
	elif (proposed=="" and REVIEW_BOX.has_point(cursor)) or (proposed!="" and CONFIRM_BOX.has_point(cursor)):
		if g.squadrons.nickname=="": g.unit_message="setNickname"
		elif g.own_flight!="": g.unit_message="flight_active"
		elif g.world.phase!="active": g.unit_message="war_closed"
		elif patch_size>patch_limit_kb()*1024: g.unit_message="patchLarge"
		elif patch_error!="": g.unit_message=patch_error
		elif editing_patch>=0:
			if not can_edit_patch(editing_patch): g.unit_message="patch_owner"
			elif patch_preview==null: g.unit_message="patchSelect"
			elif not g.connections.allowed(): g.unit_message="unitBusy"
			else:
				g.edit_units({"patch_for":editing_patch,"patch":Marshalls.raw_to_base64(patch_pixels),"png_bytes":patch_size})
		elif proposed=="":
			proposed=unit_name.text.strip_edges()
			if proposed.length()<2:
				proposed=""
				g.unit_message="squadron_invalid"
			else: g.unit_message=""
		elif not g.connections.allowed(): g.unit_message="unitBusy"
		else:
			var request={"create":proposed,"confirmed":true}
			if patch_preview!=null:
				request.patch=Marshalls.raw_to_base64(patch_pixels)
				if patch_edge()==96: request.png_bytes=patch_size
			g.edit_units(request)
			proposed=""
	else: return false
	panel.queue_redraw()
	return true

func roster_input(e,cursor):
	if e is InputEventMouseMotion and scrolling_units:
		scrolling_units=(e.button_mask & MOUSE_BUTTON_MASK_LEFT)!=0
		if scrolling_units:
			first_unit_row=clampi(roundi((cursor.y-UNIT_TRACK.position.y)/UNIT_TRACK.size.y*last_unit_row()),0,last_unit_row())
			panel.queue_redraw()
			return true
	if e is InputEventMouseButton and e.button_index==MOUSE_BUTTON_LEFT:
		scrolling_units=e.pressed and UNIT_TRACK.has_point(cursor)
		if SEARCH_BOX.has_point(cursor) or (unit_name.visible and NAME_BOX.has_point(cursor)): return false
		if e.pressed: unit_search.release_focus()
		if e.pressed and unit_form_input(cursor): return true
	if e is InputEventKey and e.pressed and e.keycode==KEY_ESCAPE and editing_patch>=0:
		end_patch_edit()
		return true
	if e is InputEventKey and e.pressed and e.keycode==KEY_ESCAPE and (proposed!="" or unit_name.has_focus() or unit_search.has_focus()):
		unit_search.release_focus()
		unit_name.release_focus()
		proposed=""
		panel.queue_redraw()
		return true
	if e is InputEventKey and e.pressed:
		match e.keycode:
			KEY_ESCAPE: toggle_roster()
			KEY_PAGEUP: first_unit_row-=UNIT_ROWS
			KEY_PAGEDOWN: first_unit_row+=UNIT_ROWS
			_: return false
	elif e is InputEventMouseButton and e.pressed:
		if e.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
			var step=1 if e.button_index==MOUSE_BUTTON_WHEEL_DOWN else -1
			if cursor.y>=750: return true
			if cursor.x<1184: first_unit_row+=step
			else: page+=2*step
		elif e.button_index==MOUSE_BUTTON_LEFT:
			var board=g.squadrons
			if UNIT_TRACK.has_point(cursor):
				first_unit_row=roundi((cursor.y-UNIT_TRACK.position.y)/UNIT_TRACK.size.y*last_unit_row())
			if board.has("squadronless") and FREE_PILOTS.has_point(cursor):
				end_patch_edit()
				unit_index=-1
				page=0
				build_rows()
			var node=board.units[unit_index].stats.node if unit_index>=0 else ""
			if unit_index>=0 and VISIBILITY_BOX.has_point(cursor):
				toggle_visibility(unit_index)
				return true
			if GO_NODE.has_point(cursor) and city.has(node):
				selected=node
				end_patch_edit()
				roster_open=false
				pan=MAP.get_center()-MAP.position-(city[node]-MAP.position)*zoom
				clamp_pan()
				show_view(1)
				return true
			if cursor.x>=1550 and cursor.y>=226 and cursor.y<750: page=roundi((cursor.y-226)/507*maxi(0,rows.size()-COUNT))
			for i in visible_units():
				if not unit_card(i).has_point(cursor): continue
				unit_index=i
				page=0
				if can_edit_patch(i) and edit_patch_box(i).has_point(cursor):
					if editing_patch!=i: begin_patch_edit(i)
				elif editing_patch>=0 and editing_patch!=i: end_patch_edit()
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
	first_unit_row=clampi(first_unit_row,0,last_unit_row())
	page=clampi(page,0,maxi(0,rows.size()-COUNT))
	panel.queue_redraw()
	return true

func draw_roster():
	var board=g.squadrons
	box(16,80,1168,670,SEA)
	label(40,119,t("tsfUnits"),27,IVORY,325)
	if board.has("max_squadrons"):
		label(370,117,"%d / %d"%[board.units.size(),board.max_squadrons],19,SUB,120,2)
	if board.has("squadronless"):
		panel.draw_rect(FREE_PILOTS,GREEN if unit_index==-1 else Color("322431"))
		label(515,115,t("squadronless")+"  ·  "+str(board.squadronless.size()),19,SEA if unit_index==-1 else IVORY,310,1)
	unit_search.position=origin+SEARCH_BOX.position*scale_ui
	unit_search.scale=Vector2.ONE*scale_ui
	unit_search.placeholder_text=t("unitSearch")
	label(850,149,board.nickname,18,GREEN,306,2)
	if unit_matches.is_empty(): label(36,370,t("unitNoMatch"),24,SUB,1120,1)
	fetch_patches()
	var hint="setNickname" if board.nickname=="" else "unitHint"
	var message=t(g.unit_message if g.unit_message!="" else hint)
	if g.unit_message=="patchLarge": message=message%patch_limit_kb()
	label(40,148,message,18,BRIGHT[2] if g.unit_message!="" else SUB,790)
	var limit=last_unit_row()
	panel.draw_rect(UNIT_TRACK,Color("24253a"))
	var thumb=maxf(24,UNIT_TRACK.size.y*UNIT_ROWS/(limit+UNIT_ROWS))
	box(1166,UNIT_TRACK.position.y+(UNIT_TRACK.size.y-thumb)*first_unit_row/maxi(1,limit),10,thumb,BRIGHT[1])
	for i in visible_units():
		var unit=board.units[i]
		var own=i==board.squadron
		var rect=unit_card(i)
		var x=rect.position.x
		var y=rect.position.y
		var accent=GREEN if own else BRIGHT[1] if unit_index==i else SUB
		panel.draw_rect(rect,Color("0c282b") if own else Color("14172d"))
		panel.draw_rect(rect,accent if unit_index==i else Color("42425a"),false,2)
		box(x,y,5,131,accent)
		label(x+18,y+36,"%02d"%[i+1],22,accent,43)
		var inset=0
		if not hidden_units.has(i) and patch_cache.has(i):
			panel.draw_texture_rect(patch_cache[i],Rect2(x+62,y+15,54,54),false)
			inset=66
		label(x+65+inset,y+36,unit_title(unit),25,IVORY,395-inset)
		label(x+(131 if inset else 19),y+69,"%s %d    ·    %s %d    ·    %s %s"%[t("pilotsShort").capitalize(),unit.members.size(),t("opsShort").capitalize(),unit.stats.engagements,t("winRate").capitalize(),unit_rate(unit.stats)],19,SUB,333 if inset else 445)
		rule(x+18,y+84,x+534,y+84,Color("414259"))
		var editable=can_edit_patch(i)
		label(x+19,y+113,t("lastSector")+"   "+last_node(unit.stats),19,accent,345 if editable else 385)
		if editable:
			panel.draw_rect(edit_patch_box(i),BRIGHT[1])
			label(x+373,y+113,t("patchChange" if unit.has_patch else "patchAdd"),17,SEA,161,1)
		elif own: label(x+409,y+113,t("myUnit"),17,GREEN,125,2)
		var btn=unit_join(i)
		panel.draw_rect(btn,accent)
		label(btn.position.x,btn.position.y+38,"−" if own else "+",34,SEA,60,1)

func unit_activity(k):
	for unit in g.squadrons.get("units",[]):
		if unit.stats.node!=k: continue
		row("TSF %02d"%int(unit.id+1),unit_title(unit),GREEN)
		for pilot in unit.last_crew: rows.append([pilot,t("lastEngagement"),SUB])


func show_view(index):
	view=index
	page=0
	dragging=false
	build_rows()
	panel.queue_redraw()

func tab_box(index):
	return Rect2(1190+130*(index%3),148+36*floori(index/3.0),126,33)

func convoy_status(cmd):
	if not cmd.convoy_active: return t("convoyPause")
	if cmd.convoy_days==0: return t("convoyOverdue")
	return t("convoyDays")%int(cmd.convoy_days)

func campaign_rows(w,spec):
	var base_control=int(w.nodes[spec.base].control)
	var held=int(w.held)
	var rules=w.get("conditions",{})
	section("victoryGoal")
	row("line","%d / %d"%[w.day,spec.days] if spec.days>0 else "%d / ∞"%w.day,BRIGHT[2])
	if spec.days>0: row("decisionDate",g.catalog.date(spec.days))
	row("sectorCount","%d / %d"%[held,spec.hold],GREEN if held>=spec.hold else BRIGHT[3])
	row("base",name_of(spec.base))
	row("baseStatus","%d%%"%base_control,GREEN if base_control>=50 else (BRIGHT[3] if base_control>0 else BRIGHT[4]))
	var cmd=hq_data()
	if cmd.has("convoy_days"):
		row("convoyGoal",t("convoyDone" if cmd.convoy_ready else "convoyNeed"),GREEN if cmd.convoy_ready else BRIGHT[3])
	var secured=held>=spec.hold and base_control>0 and cmd.get("convoy_ready",true)
	row("positionNow",t("onTarget" if secured else "atRisk"),GREEN if secured else BRIGHT[3])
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

func hq_data():
	var info=g.world.get("command")
	return info if info is Dictionary else {}

func dispatch_line(event):
	if event.role=="Shortage": return t("cmd_shortage")%event.origin
	if event.target=="": return event.origin+" · "+t("cmd_role_"+event.role)
	return "%s · %s → %s"%[t("cmd_role_"+event.role),event.origin,event.target]

func tactical_note(k):
	var info=hq_data()
	if info.is_empty(): return ""
	var d=info.sectors.get(k)
	if d==null: return ""
	if d.low: return t("cmd_convoy")%name_of(k)
	for job in info.orders:
		var m=job.column
		if k==m.to or k==m.from:
			return t("cmd_move")%[t("cmd_role_"+job.role),name_of(m.from),name_of(m.to),m.personnel,m.mbt,job.due]
	return ""

func depot_rows(k):
	var info=hq_data()
	if info.is_empty() or not info.sectors.has(k): return
	var d=info.sectors[k]
	if k==info.hq: section(t("cmd_master"))
	rows.append([t("cmd_readiness"),"%d%%"%d.ready,GREEN if d.ready>=70 else BRIGHT[3],d.ready,"gauge"])
	for item in [[t("cmd_ammo"),d.ammo,d.ammo_day],[t("cmd_fuel"),d.fuel,d.fuel_day],[t("cmd_parts"),d.parts,d.parts_day]]:
		var days=float(item[1])/item[2]
		var tone=BRIGHT[4] if days<1 else BRIGHT[3] if days<2 else GREEN
		rows.append(["%s  ·  %d"%[item[0],item[1]],t("cmd_days")%days,tone,minf(100,days*25),"gauge"])
	var status=t("ufRunning") if d.get("online",false) else t("ufOffline")
	var roles=supply_roles(k)
	if roles.has("HQ"): row("ufHeadquarters",t("ufRunning") if roles.HQ else t("ufOffline"),ROLE_COLORS.HQ)
	if roles.has("W"): row("ufHub",t("ufRunning") if roles.W else t("ufOffline"),ROLE_COLORS.W)
	if d.get("production",false):
		row(t("ufPlant"),t("ufPlantControl") if g.world.nodes[k].control<50 else status)
		if d.get("online",false): row(t("ufDaily"),"%d / %d / %d"%info.get("output",[3,2,1]),GREEN)
	for path in d.get("routes",[]):
		if path.size()>1: row(t("ufLast"),name_of(path[1]),BRIGHT[1])
	var route_data=g.world.nodes[k].get("recon",{})
	var upstream=route_data.get("upstream","")
	row(t("cmd_via"),name_of(upstream) if upstream!="" else (("HQ" if k==info.hq else t("ufHub")) if route_data.get("connected",true) else t("cmd_cut")),BRIGHT[2] if route_data.get("connected",true) else BRIGHT[4])
	row(t("cmd_delivery"),"%d / %d"%( [d.received,d.demand] ) if d.demand else t("cmd_none"))
	row(t("cmd_fatigue"),"%d / %d"%[d.fatigue,d.damage])
	for job in info.orders:
		var m=job.column
		if k==m.to or k==m.from:
			row("D%d · %s"%[job.due,t("cmd_role_"+job.role)],name_of(m.from)+" → "+name_of(m.to),BRIGHT[2])
			row(t("cmd_units"),"%d / %d"%[m.personnel,m.mbt])
	if d.observed>0:
		section(t("cmd_survey")%d.observed)
		row(t("cmd_trend"),"%+d"%d.trend)
		for species in d.seen:
			if d.seen[species]>0: row(t("beta_"+species),"~%d"%d.seen[species],BRIGHT[3])

func sector_rows(k,n):
	var value=int(n.control)
	var objective=n.get("objective",true)
	rows.append([t("control"),"%d%%"%value,GREEN if value>=50 else BRIGHT[3],value,"gauge"])
	depot_rows(k)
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
	var outgoing=hq_data().get("orders",[]).any(func(job): return job.column.from==k)
	for move in forecasts:
		if move.from==k:
			outgoing=true
			row("BETA" if move.beta else "alliedMove","→ "+name_of(move.to),BRIGHT[4] if move.beta else GREEN)
	if not outgoing: row("noPush")
	row("pushTarget")
	section("forces")

func guide_rows(w,spec):
	if not hq_data().is_empty():
		section("ufSupplyKey")
		row("ufPlant",t("ufLocal"),GREEN)
		row("ufYield")
		row("ufHub",t("ufDistribution"),ROLE_COLORS.W)
		row("ufWarehouseRule")
		row("ufHeadquarters",name_of(w.command.hq),ROLE_COLORS.HQ)
		row("ufHqRule")
		row("ufCombined")
		row("ufSlashed",t("ufOffline"),BRIGHT[3])
		row("ufControlRule")
		row("ufFacilityRule")
		row("ufRouteRule")
		row("ufSelectRule")
		section("ufWarehouses")
		for k in w.command.sectors:
			var roles=supply_roles(k)
			if roles.has("W"): row(name_of(k),t("ufRunning") if roles.W else t("ufOffline"),ROLE_COLORS.W if roles.W else BRIGHT[3])
		section("WAR DIRECTOR 2.0")
		row(t("cmd_white"),t("cmd_hq"))
		row(t("cmd_amber"),t("cmd_low"))
		row(t("cmd_blue"),t("Attack"))
		row(t("cmd_green"),t("cmd_support"))
		row(t("cmd_orange"),t("cmd_role_Withdrawal"))
		row(t("cmd_gauge"),t("cmd_capacity"))
		row(t("cmd_rule"),"",BRIGHT[4])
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
	if w.get("supply") is Dictionary:
		section("cmd_guide0")
		row("cmd_guide1")
		row("cmd_guide2")
		row("cmd_guide3")
		row("cmd_guide4")
		row("cmd_guide5")
		row("cmd_guide6")
		section("cmd_guide7")
		row("cmd_guide8")
		row("cmd_guide9")
		row("cmd_guide10")
		row("cmd_guide11")
		row("cmd_guide12")
		section("directorStock")
		row("stockMenu")
		row("stockConfirm")
		row("stockFull")
		row("stockRewards")
		section("deskControl")
		row("deskSupplyRule")
		row("deskEnemyRate")
		row("deskAllyRate")
		row("deskCarry")
	section("pushRule")
	if not hq_data().is_empty():
		row(t("cmd_role_Offensive"),t("cmd_prep"))
		row(t("cmd_other"),t("cmd_one"))
		row(t("cmd_review"),t("cmd_daily"))
	elif w.has("advance"):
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
	nina_window=""
	officer=-1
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

var officer=-1
var briefing_time=0.0
var first_line=0
const DESKS=[Rect2(242,948,310,25),Rect2(562,948,345,25)]

var dispatch_node=""
const ACCEPT_BOX=Rect2(488,604,660,45)
const METAL_BOX=Rect2(864,604,284,45)
var metal_request=""

func metal_stock():
	var supply=g.world.get("supply")
	return int(supply.get("global_stock",{}).get("metal_cloud",0)) if supply is Dictionary else 0

func metal_option(p):
	return not g.wing_blocked and not g.practice and p.get("metal_available")==true and g.team.is_empty() and metal_stock()>0

func ranked_nodes():
	var result=[]
	for tier in [2,1,0]:
		for k in g.briefings:
			if g.briefings[k].priority==tier: result.append(k)
	return result

func order_available(job):
	var offer=g.briefings.get(job.node)
	var grades=["C","B","A","S"]
	var required=grades.find(job.get("grade","C"))
	return offer is Dictionary and required>=0 and grades.find(offer.rank)>=required

func mission_name(plan):
	if plan.has("tunnel_start"): return "BLACK MARROW"
	if plan.get("task","")!="": return t(plan.task)
	return t("reiCull" if plan.get("cull",false) else plan.kind)

func briefing():
	var lines=[]
	if officer==0:
		for k in ranked_nodes():
			var plan=g.briefings[k]
			var tag="✓ " if g.plans.has(k) else ""
			if plan.kind=="Escort" or plan.get("wall_delivery",false): tag+=t("convoyTag")+" "
			lines.append(t("reiRow")%[tag,3-plan.priority,name_of(k),mission_name(plan),plan.rank])
		if lines.is_empty(): lines.append(t("recoverHint" if g.own_flight!="" else "nooffers"))
	return lines

const LOW_TSF=4
const LOW_GUNS=8
var last_message=""

func stock_count(items):
	var count=0
	for amount in items.values(): count+=maxi(0,int(amount))
	return count

# Read only the Director's redacted briefing, even after a mission is accepted.
func rei_report(p):
	if p.has("tunnel_start"):
		return [t("hiveBrief")%t("hive_"+p.tunnel_start)]
	var level=int(p.confidence)
	if level==0 or p.get("enemy")==null:
		return [t("reiFog"),t("reiFogTypes")]
	if level==1:
		var groups=[]
		var signals=p.get("signatures",[])
		if signals is Array:
			for signal_name in signals:
				if signal_name in ["Laser contacts","Heavy contacts","Specialist contacts"]:
					groups.append(t(signal_name))
		return [t("reiRough")%int(p.enemy),t("reiUnidentified") if groups.is_empty() else t("reiPossibleTypes")%", ".join(groups)]
	if level!=2: return [t("reiFog"),t("reiFogTypes")]
	var strength=t("reiSurvey")%int(p.enemy)
	if p.get("waves")!=null: strength+=t("reiWaveReport")%int(p.waves)
	var spotted=[]
	var types=p.get("types",{})
	if types is Dictionary:
		for id in types:
			var key="beta_"+str(id)
			if g.catalog.languages.en.has(key) and int(types[id])>0:
				spotted.append("%s × %d"%[t(key),int(types[id])])
	if spotted.size()>3: return [strength,t("reiManyTypes")%[", ".join(spotted.slice(0,3)),spotted.size()-3]]
	return [strength,t("reiNoSightings") if spotted.is_empty() else t("reiSightings")%", ".join(spotted)]

func rei_support(p):
	var orders=p.get("support")
	if not orders is Dictionary: return []
	var air=t("reiAirNone")
	match orders.get("air"):
		"clear":
			var push=int(orders.push)
			air=t("reiAirClear")%[int(push/60),push%60]
		"auto": air=t("reiAirAuto")
	var artillery=t("reiArtyNone")
	var task=""
	match orders.get("artillery"):
		"cluster": task=t("reiArtyCluster")
		"wall": task=t("reiArtyWall")
		"kills": task=t("reiArtyKills")%int(orders.requirement)
		"scout": task=t("reiArtyScout")%int(orders.requirement)
		"lead": task=t("reiArtyLead")%int(orders.requirement)
	if task!="": artillery=t("reiArtyReady")%[int(orders.duration),task]
	return [air,artillery]

# Pressure is a campaign probability. Only identified contacts and explicit
# orders establish that the highlighted mission contains Reavers.
func reaver_alert():
	if officer!=0: return []
	var risk=clampf(float(g.world.get("reaver_pressure",0)),0,100)
	var limits=g.world.get("reaver_alerts",[10,25,45])
	if not limits is Array or limits.size()!=3: limits=[10,25,45]
	var level=int(risk>=limits[0])+int(risk>=limits[1])+int(risk>=limits[2])
	var selected=g.briefings.get(dispatch_node,{})
	if selected.has("tunnel_start"): return []
	var types=selected.get("types")
	var seen=selected.get("confidence")==2 and types is Dictionary and int(types.get("reaver",0))>0
	var cull=selected.get("cull",false)
	var offers=0
	for plan in g.briefings.values():
		if plan.get("cull",false): offers+=1
	if level==0 and not seen and offers==0: return []
	var heading=t(["reiRisk","reiWatch","reiHigh","reiCritical"][level])%String.num(risk,2)
	if offers>0: heading+="  ·  "+t("reiCullCount")%offers
	var line=t(["reiOtherCull","reiWatchLine","reiHighLine","reiCriticalLine"][level])
	if cull: line=t("reiCullLine")%int(selected.get("cull_radius",900))
	elif seen: line=t("reiSeenLine")%int(types.reaver)
	return [level>=2 or seen or offers>0,heading,line]

func response_line():
	if officer==0:
		var orders=ranked_nodes()
		if not orders.is_empty():
			if not orders.has(dispatch_node):
				dispatch_node=g.plans.keys().front() if not g.plans.is_empty() and orders.has(g.plans.keys().front()) else orders.front()
				first_line=maxi(0,orders.find(dispatch_node)-PAGE_ROWS+1)
			var selected=g.briefings[dispatch_node]
			var intro=t("reiClear")%name_of(dispatch_node) if g.plans.has(dispatch_node) else t("reiSelected")%[name_of(dispatch_node),3-selected.priority,mission_name(selected),selected.rank]
			var lines=rei_report(selected)
			if selected.get("early_clear",false): lines.append(t("reiClearField"))
			if selected.get("exfiltration",false): lines.append(t("reiExfil"))
			if selected.get("cull",false): lines.append(t("reiCullStock"))
			if g.plans.has(dispatch_node) and selected.get("light") is String and selected.get("weather") is String:
				var conditions=t("uf_"+selected.light)+" · "+t("uf_"+selected.weather)
				if int(selected.confidence)==2 and selected.get("pattern") is String:
					conditions+=" · "+t("uf_"+selected.pattern)
				var approach=selected.get("approach")
				if int(selected.confidence)==2 and approach is Dictionary and approach.has_all(["bearing","ground","eta"]):
					var ground=t("uf_terrain_"+str(approach.ground))
					var cue=t("uf_approach")%[int(approach.bearing),ground,int(approach.eta)]
					if int(approach.get("bottleneck",9999))<=100:
						cue+=" "+t("uf_narrow")
					elif approach.get("visible")==false:
						cue+=" "+t("uf_masked")
					lines.push_front(cue)
				lines.push_front(conditions+".")
			var sitrep=tactical_note(dispatch_node)
			if sitrep!="": lines.push_front(sitrep)
			if selected.get("task","")!="": lines.push_front(t(selected.task+"Goal"))
			if selected.rank=="S": lines.push_front(t("rankSalvage"))
			if selected.get("metal_cloud",false): lines.push_front(t("metalWindow"))
			var tasks=rei_support(selected)
			if not tasks.is_empty(): return [selected.priority==2,intro,lines,tasks]
			return [selected.priority==2,intro,lines]
		if g.own_flight!="": return [false,t("reiFlight")]
		return [false,t("reiWait")]
	var stock=g.world.get("supply")
	if not stock is Dictionary or not stock.get("available") is Dictionary or not stock.get("guns") is Dictionary:
		return [false,t("ninaDisabled")]
	var job=nina_job(stock)
	stock=stock.get("global_stock",stock)
	var units=stock_count(stock.available)
	var guns=stock_count(stock.guns)
	if job is Dictionary:
		var low=units<=LOW_TSF or guns<=LOW_GUNS
		var warning=t("ninaLowBoth") if units<=LOW_TSF and guns<=LOW_GUNS else t("ninaLowUnits") if units<=LOW_TSF else t("ninaLowGuns") if guns<=LOW_GUNS else ""
		return [low,t("ninaProgress")%[warning,g.order_label(job),name_of(job.node),job.success/100.0]]
	if units<=LOW_TSF and guns<=LOW_GUNS:
		if units==0 and guns==0: return [true,t("ninaEmpty")]
		return [true,t("ninaBoth")%[units,guns]]
	if units==0: return [true,t("ninaNoUnits")]
	if guns==0: return [true,t("ninaNoGuns")]
	if units<=LOW_TSF: return [true,t("ninaUnits")%[units]]
	if guns<=LOW_GUNS: return [true,t("ninaGuns")%[guns]]
	return [false,t("ninaReady")%[units,guns]]

const PORTRAIT_AREA=Rect2(16,80,452,670)

func draw_room():
	var room=textures.get(["intelligence.png","procurement.png"][officer])
	if not room: return
	var dimensions=room.get_size()
	var cover=maxf(PORTRAIT_AREA.size.x/dimensions.x,PORTRAIT_AREA.size.y/dimensions.y)
	var crop=PORTRAIT_AREA.size/cover
	panel.draw_texture_rect_region(room,PORTRAIT_AREA,Rect2((dimensions-crop)*0.5,crop))

# Build small, feathered animation cells in the current portrait's coordinates.
# Never lay the old portrait's hair, chin or headset over the new illustration.
const REI_FACE=Vector2(268,192)
const REI_EYES=Rect2i(4,33,212,68)
const REI_LIPS=Rect2i(89,130,68,52)
var rei_lips=[]
var rei_lids=[]
var rei_worried=[]
const REI_BROWS=Rect2i(4,8,212,93)

# Lift the inner brow ends, tapering the motion before the irises and hairline.
func worried_frame(face):
	var frame=face.get_region(REI_BROWS)
	for x in frame.get_width():
		var px=x+REI_BROWS.position.x
		var lift=15.0*smoothstep(24,91,px)*(1.0-smoothstep(94,107,px)) if px<110 else 17.0*smoothstep(128,141,px)*(1.0-smoothstep(141,201,px))
		if lift==0: continue
		for y in 58:
			var py=y+REI_BROWS.position.y
			var source=py+lift*smoothstep(9,32,py)*(1.0-smoothstep(37,64,py))
			frame.set_pixel(x,y,face.get_pixel(px,floori(source)).lerp(face.get_pixel(px,ceili(source)),source-floorf(source)))
	frame.generate_mipmaps()
	return ImageTexture.create_from_image(frame)


func prepare_rei(parts):
	if not parts.has_all(["rei.png","rei_rest.png","rei_blink.png","rei_calm_rest.png"]): return
	var base=parts["rei.png"]
	var face=base.get_region(Rect2i(Vector2i(REI_FACE),Vector2i(220,182)))
	rei_lips.clear()
	rei_lids.clear()
	rei_worried=[worried_frame(face)]
	# Preserve the original brow and lashes. Compress each iris towards
	# the closed lash line before the lid reaches its resting position.
	rei_lids.append(null) # The original portrait already has open eyes.
	for amount in [0.45,1.0]:
		var eyes=face.get_region(REI_EYES)
		var shut=parts["rei_blink.png"]
		for y in eyes.get_height():
			for x in eyes.get_width():
				var at=Vector2i(x,y)+REI_EYES.position
				var left=at.x<106
				var delta=Vector2(at)-Vector2(52,65) if left else Vector2(at)-Vector2(172,57)
				delta.y+=delta.x*(0.06 if left else 0.15)
				var distance=(delta/Vector2(43,23)).length()
				if distance>=1.0:
					eyes.set_pixel(x,y,Color.TRANSPARENT)
					continue
				var color=shut.get_pixelv(at)
				var source_y=at.y+(delta.y-5)*amount/maxf(0.1,1.0-amount)
				if amount<1.0 and absf(source_y-at.y+delta.y)<16:
					color=face.get_pixel(at.x,floori(source_y)).lerp(face.get_pixel(at.x,ceili(source_y)),source_y-floorf(source_y))
				color.a*=1.0-smoothstep(0.76,1.0,distance)
				eyes.set_pixel(x,y,color)
		var blinking=face.duplicate()
		blinking.blend_rect(eyes,Rect2i(Vector2i.ZERO,eyes.get_size()),REI_EYES.position)
		rei_worried.append(worried_frame(blinking))
		eyes.fix_alpha_edges()
		eyes.generate_mipmaps()
		rei_lids.append(ImageTexture.create_from_image(eyes))
	for variant in ["rei_calm_rest.png","rei_rest.png"]:
		var frames=[]
		for step in 5:
			var mouth=face.get_region(REI_LIPS)
			var amount=step*0.25
			for y in mouth.get_height():
				for x in mouth.get_width():
					var at=Vector2i(x,y)+REI_LIPS.position
					var delta=Vector2(at)-Vector2(123,160)
					var distance=(delta/Vector2(31,24)).length()
					if distance>=1.0:
						mouth.set_pixel(x,y,Color.TRANSPARENT)
						continue
					var skin=parts[variant].get_pixelv(at)
					# Narrow the opening between syllables without moving the jaw.
					var v=159.0+delta.y/maxf(0.1,amount)
					if step>0 and absf(v-159.0)<19.0:
						var pixel=face.get_pixel(at.x,floori(v)).lerp(face.get_pixel(at.x,ceili(v)),v-floorf(v))
						skin=skin.lerp(pixel,1.0-smoothstep(15.0,19.0,absf(v-159.0)))
					skin.a*=1.0-smoothstep(0.76,1.0,distance)
					mouth.set_pixel(x,y,skin)
			mouth.fix_alpha_edges()
			mouth.generate_mipmaps()
			frames.append(ImageTexture.create_from_image(mouth))
		rei_lips.append(frames)

func draw_rei_face(corner,ratio,urgent,worried):
	if rei_lips.is_empty(): return
	var cycle=fmod(briefing_time,4.35)
	var lid=roundi(2.0*smoothstep(0.0,0.082,0.113-absf(cycle-1.72)))
	var opening=0
	if briefing_time<3.2:
		var beat=sin(briefing_time*15.0)+0.28*sin(briefing_time*22.0)
		var envelope=1.0-smoothstep(2.8,3.2,briefing_time)
		opening=roundi(clampf(beat+0.22,0.0,1.0)*envelope*(4 if urgent else 3))
	var eyes=Rect2(Vector2(REI_EYES.position),Vector2(REI_EYES.size))
	var lips=Rect2(Vector2(REI_LIPS.position),Vector2(REI_LIPS.size))
	var anchor=corner+REI_FACE*ratio
	if worried:
		panel.draw_texture_rect(rei_worried[lid],Rect2(anchor+Vector2(REI_BROWS.position)*ratio,Vector2(REI_BROWS.size)*ratio),false)
	elif lid>0: panel.draw_texture_rect(rei_lids[lid],Rect2(anchor+eyes.position*ratio,eyes.size*ratio),false)
	panel.draw_texture_rect(rei_lips[int(urgent)][opening],Rect2(anchor+lips.position*ratio,lips.size*ratio),false)

func tired_nina():
	var stock=g.world.get("supply")
	return officer==1 and stock is Dictionary and stock.get("tired",false)

func draw_portrait(alert=false,worried=false):
	draw_room()
	var key=["rei","nina"][officer]
	var sprite=textures.get(key+".png")
	if not sprite: return
	var breath=sin(briefing_time*1.85)*1.4 if officer==1 else 0.0
	var fit=minf(PORTRAIT_AREA.size.x/sprite.get_width(),(PORTRAIT_AREA.size.y-10.0+breath)/sprite.get_height())
	var ratio=Vector2.ONE*fit
	var size=sprite.get_size()*ratio
	var corner=Vector2(PORTRAIT_AREA.get_center().x-size.x/2,PORTRAIT_AREA.end.y-size.y)
	if officer==0:
		# Keep face scale fixed and move every layer together.
		corner.y+=1.2*(1.0-cos(briefing_time*1.65))
	panel.draw_texture_rect(sprite,Rect2(corner,size),false)
	if officer==0:
		draw_rei_face(corner,ratio,alert,worried)
		return
	if tired_nina() and textures.has("nina_tired.png"):
		var offset=Vector2(210+(sprite.get_width()-648)*0.5,210)
		panel.draw_texture_rect(textures["nina_tired.png"],Rect2(corner+offset*ratio,Vector2(220,182)*ratio),false)
		return
	var blink=fmod(briefing_time,4.9)
	var closed=blink>=1.65 and blink<1.8
	var talking=briefing_time<3.2 and int(briefing_time*10)%8 in [0,1,3,5]
	var variant="nina_worried" if alert else key
	if talking and not closed and variant==key: return
	var face=textures.get(variant+("_blink.png" if closed else ".png" if talking else "_rest.png"))
	if face:
		var region=Rect2(Vector2.ZERO,face.get_size())
		if talking and closed: region.size.y=99
		var face_origin=Vector2(210+(sprite.get_width()-648)*0.5,210)
		panel.draw_texture_rect_region(face,Rect2(corner+face_origin*ratio,region.size*ratio),region)

const PAGE_ROWS=8
func draw_orders():
	var keys=ranked_nodes()
	if keys.is_empty():
		label(488,236,t("recoverHint" if g.own_flight!="" else "nooffers"),22,IVORY,660)
		return
	first_line=clampi(first_line,0,maxi(0,keys.size()-PAGE_ROWS))
	var lines=briefing()
	for i in mini(PAGE_ROWS,keys.size()-first_line):
		var idx=first_line+i
		var active=keys[idx]==dispatch_node
		if active: box(484,207+i*32,672,32,BRIGHT[2])
		label(493,231+i*32,lines[idx],21,SEA if active else IVORY,658)
	if keys.size()>PAGE_ROWS: label(488,482,t("deskScroll")%[first_line+1,first_line+PAGE_ROWS,keys.size()],16,IVORY)
	var p=g.briefings[dispatch_node]
	draw_projection(p)
	var cmd=hq_data()
	if cmd.has("convoy_days"):
		var cargo=p.kind=="Escort" or p.get("wall_delivery",false)
		var hint=t("convoyReward" if cargo else "convoyHint")
		label(488,550,convoy_status(cmd)+"  ·  "+hint,18,GREEN if cargo else BRIGHT[2],655)
	var title=t("reiRank")%[name_of(dispatch_node),mission_name(p),p.rank]
	if p.get("seconds",0)>0: title+="  ·  %d min"%int(p.seconds/60)
	if p.rank=="S": title+="  ·  "+t("rankBonus")
	label(488,577,title,21,BRIGHT[2],660)
	if g.wing_blocked:
		box(488,604,660,45,INK)
		label(488,634,t("wingLocked"),20,BRIGHT[2],660,1)
		return
	var ready=g.plans.has(dispatch_node)
	var option=not ready and metal_option(p)
	var enabled=option and metal_request==p.mission_id
	var width=366 if option else 660
	box(488,604,width,45,GREEN if ready else BRIGHT[2])
	label(488,634,t("reiAccepted") if ready else t("reiAccept")+name_of(dispatch_node),20,SEA,width,1)
	if option:
		box(864,604,284,45,GREEN if enabled else INK)
		label(864,634,("[X] " if enabled else "[ ] ")+t("metalToggle")%metal_stock(),18,SEA if enabled else IVORY,284,1)
	var hint=t("metalWindow") if p.get("metal_cloud",false) or enabled else t("reiHelp")
	if not ready and p.get("metal_available") and metal_stock()==0 and g.world.get("supply") is Dictionary:
		var inventory=g.world.supply.get("global_stock",{})
		var rate=inventory.get("metal_earn_percent",100.0/max(1,int(inventory.get("metal_deliveries",1))))
		hint=t("metalEarn")%int(rate)
	label(488,676,g.dispatch_note if g.dispatch_note!="" and not p.get("metal_cloud",false) else hint,17,IVORY,664)

func draw_beta_counts(counts,y,regular):
	var ids=["tank","warrior","grappler","destroyer"] if regular else counts.keys()
	var rows=ceili(ids.size()/2.0)
	var step=24 if regular else mini(24,floori(103.0/rows))
	for i in ids.size():
		var id=ids[i]
		var x=1206+180*floori(i/float(rows))
		var line=y+(i%rows)*step
		var value=int(counts.get(id,0))
		var key=str(id) if regular else "beta_"+str(id)
		var title=t(key) if g.catalog.languages.en.has(key) else str(id).capitalize()
		label(x,line,title,mini(17,step-1),IVORY,111)
		label(x+112,line,("≈ " if regular else "× ")+str(value),mini(17,step-1),BRIGHT[2] if regular else IVORY,60,2)

func draw_projection(p):
	var level=clampi(int(p.confidence),0,2)
	var tint=[BRIGHT[3],BRIGHT[2],GREEN][level]
	label(488,524,t("reiIntel")+[t("reiBlind"),t("reiEstimate"),t("reiConfirmed")][level],20,tint,655)
	box(1185,162,398,501,INK)
	label(1206,198,t("reiBeta"),21,BRIGHT[2],355)
	var count=t("reiUnknownCount") if level==0 or p.enemy==null else ("≈ " if level==1 else "")+str(int(p.enemy))
	label(1206,238,t("reiSector"),19,IVORY)
	label(1390,238,count,22,tint,167,2)
	if p.has("tunnel_start"):
		label(1206,300,"BLACK MARROW",21,BRIGHT[2],350)
		label(1206,340,t("hive_"+p.tunnel_start),20,IVORY,350)
		label(1206,405,t("hiveSuperior"),20,IVORY,350)
	elif level==2:
		label(1206,273,t("reiWaves")%[str(int(p.waves)) if p.get("waves")!=null else "?",str(int(p.active_cap)) if p.get("active_cap")!=null else "?"],18,IVORY,352)
		var regular=p.get("regular",{})
		if regular is Dictionary and not regular.is_empty():
			label(1206,302,t("reiRegular")%int(p.get("reserves",0)),17,BRIGHT[2],352)
			draw_beta_counts(regular,327,true)
		else:
			label(1206,328,t("reiOldReport"),17,IVORY,350)
		label(1206,383,t("reiSpecials"),17,BRIGHT[2],352)
		var types=p.get("types",{})
		if types is Dictionary and not types.is_empty():
			draw_beta_counts(types,407,false)
		else:
			label(1206,418,t("reiNoTypes"),18,IVORY,350)
	elif level==1:
		label(1206,295,t("reiPossible"),17,BRIGHT[2])
		var signals=p.get("signatures",[])
		if not signals is Array or signals.is_empty(): label(1206,340,t("reiUnclear"),20,IVORY)
		elif signals.size()>0:
			for i in mini(3,signals.size()): label(1206,340+i*33,t(str(signals[i])),20,IVORY,350)
		label(1206,473,t("reiCounts"),18,IVORY,350)
	else:
		label(1206,308,t("reiNoReport"),21,IVORY,353)
		label(1206,351,t("reiUnknown"),18,IVORY,350)
	rule(1206,514,1558,514,IVORY)
	label(1206,540,t("reiSupport"),20,GREEN)
	var reason=p.get("support_reason")
	if reason:
		var detail=t("ufAid_"+reason)
		if reason=="relief": detail=detail%name_of(p.support_from)
		label(1206,562,detail,16,BRIGHT[2],352)
	var reserve=int(p.get("reserve_tanks",0))
	var support=[[t("deskTSF"),p.npc],[t("reiTanks"),int(p.mbt)-reserve],[t("reiRockets"),p.get("guns",0)]]
	if reserve>0:
		support.append([t("reiReserveTanks"),reserve])
	for i in support.size():
		var y=587+i*23
		label(1206,y,support[i][0],19,IVORY,220)
		label(1430,y,str(int(support[i][1])),20,IVORY,120,2)

# The map's lower strip becomes the dialogue area while an officer is open.
func full_credit_lines():
	var stock=g.world.get("supply")
	if not stock is Dictionary or not stock.has("percent"): return []
	var rate=int(stock.percent) if officer==0 else int(stock.get("order_percent",stock.percent))
	if rate!=100: return []
	var subject=t("creditWar" if officer==0 else "creditOrders")
	if stock.get("credit_locked",false): return [t("creditLaunch")%[subject,rate]]
	var status={"sync":"stockSync","guns":"stockGuns","aircraft":"stockAircraft"}.get(stock.get("wing_issue"),"stockReady")
	return [t("creditForecast")%[subject,rate],t(status)]

func draw_dialogue(reply,warning):
	var accent=BRIGHT[1] if officer==0 else BRIGHT[2]
	var edge=BRIGHT[3] if reply[0] else accent
	box(16,750,1568,194,Color("101529"))
	box(16,750,452,194,Color("18243c") if officer==0 else Color("302033"))
	rule(16,750,1584,750,edge,3)
	rule(468,762,468,932,accent,2)
	panel.draw_colored_polygon(PackedVector2Array([Vector2(468,835),Vector2(481,847),Vector2(468,859)]),accent)
	var speaker=t("reiName" if officer==0 else "ninaName")
	label(42,888,speaker,31,IVORY,400,1)
	if warning.is_empty():
		var beat=minf(briefing_time,3.2)*6.0
		for i in 19:
			var amplitude=5.0+22.0*absf(sin(i*2.3+beat))*sin(PI*i/18.0)
			box(150+i*10,815-amplitude,5,2*amplitude,accent)
	else:
		for i in warning.size():
			label(34,779+i*25,warning[i],19 if i==0 else 17,GREEN if i==0 else IVORY,416,1)
	# Keep both unlock instructions visible without shrinking Rei's spoken intel.
	if officer==0 and reply.size()==4:
		box(484,686,1099,60,INK)
		label(497,711,t("reiWingTasks"),17,GREEN,180)
		label(497,735,t("reiOptional"),16,BRIGHT[2],180)
		for i in 2: label(692,711+i*24,reply[3][i],18,IVORY,875)
	var report=reply.size()>=3
	var top=775
	if report:
		label(506,793,reply[1],22,edge,1040)
		top=804
	var speech="“%s”"%(" ".join(reply[2]) if report else reply[1])
	var size=25 if report else 28
	var height=font.get_multiline_string_size(speech,HORIZONTAL_ALIGNMENT_LEFT,1040,size).y
	while height>930-top and size>16:
		size-=1
		height=font.get_multiline_string_size(speech,HORIZONTAL_ALIGNMENT_LEFT,1040,size).y
	var baseline=top+(930-top-height)*0.5+font.get_ascent(size)
	panel.draw_multiline_string(font,Vector2(506,baseline),speech,HORIZONTAL_ALIGNMENT_LEFT,1040,size,-1,IVORY)

func draw_desk():
	for i in DESKS.size():
		var rect=DESKS[i]
		box(rect.position.x,948,rect.size.x,25,BRIGHT[2] if officer==i else SEA)
		panel.draw_rect(rect,BRIGHT[2],false,1)
		label(rect.position.x,967,[t("reiMenu"),t("ninaMenu")][i],18,SEA if officer==i else IVORY,rect.size.x,1)
	if officer<0: return
	box(16,80,1568,670,SEA)
	var reply=response_line()
	if tired_nina() and nina_window=="vote": reply=[false,t("voteJoke")]
	var warning=full_credit_lines()
	var alert=reaver_alert()
	if not alert.is_empty() and alert[0]: reply[0]=true
	var message=str([reply,warning,alert])
	if last_message!=message:
		last_message=message
		briefing_time=0.0
	draw_portrait(reply[0],not alert.is_empty() and alert[0])
	label(488,142,[t("reiName"),t("ninaName")][officer],32,IVORY,305)
	if alert.is_empty():
		label(488,181,[t("reiTitle"),t("ninaTitle")][officer],20,BRIGHT[2])
	else:
		label(798,142,alert[1],20,BRIGHT[3] if alert[0] else BRIGHT[2],358,2)
		label(488,181,alert[2],20,IVORY,668)
	rule(488,198,1156,198,BRIGHT[2])
	if officer==0: draw_orders()
	else: draw_logistics()
	draw_dialogue(reply,warning)
	label(1350,140,t("deskBack"),20,IVORY,190,2)
	if officer==1 and nina_window!="": draw_nina_window()

const LOG_TABS=["deskTSF","deskGuns","deskResearch","deskSupply"]
const STOCK_BUTTON=Rect2(1380,648,164,42)
const VOTE_BUTTON=Rect2(850,648,292,42)
const VOTE_LIST=Rect2(514,224,990,405)
const REPORT_BUTTON=Rect2(1210,648,162,42)
const NINA_BACK=Rect2(1350,111,180,44)
const NINA_PREV=Rect2(514,644,65,44)
const NINA_NEXT=Rect2(997,644,65,44)
const TSF_ROWS=9
const REPORT_ROWS=13
var nina_window=""
var nina_offset=0
var report_revision=-1
var report_rows=[]

func nina_button(rect,caption,fill=INK,enabled=true):
	panel.draw_rect(rect,fill if enabled else SEA)
	panel.draw_rect(rect,IVORY if enabled else SHROUD,false,2.5)
	label(rect.position.x+8,rect.get_center().y+8,caption,24,(IVORY if fill==INK else SEA) if enabled else SHROUD,rect.size.x-16,1)

func nina_lines(stock):
	if report_revision!=g.supply_revision:
		report_revision=g.supply_revision
		report_rows=[]
		for line in g.supply_report(stock):
			var part=""
			for word in line.split(" "):
				var candidate=part+" "+word if part!="" else word
				if part!="" and font.get_string_size(candidate,0,-1,24).x>975:
					report_rows.append(part)
					part=word
				else: part=candidate
			report_rows.append(part)
	return report_rows

func nina_ready():
	return g.supply_enabled and not g.in_battle and g.online and g.supply_adapter()!=null

func draw_nina_window():
	var stock=g.world.get("supply")
	if not stock is Dictionary:
		nina_window=""
		return
	var report=nina_window=="report"
	var voting=nina_window=="vote"
	var rows=stock.get("ballot",[]) if voting else (nina_lines(stock) if report else g.supply_choices().keys())
	var limit=REPORT_ROWS if report else TSF_ROWS
	nina_offset=clampi(nina_offset,0,maxi(0,rows.size()-limit))
	var end=mini(rows.size(),nina_offset+limit)
	box(468,80,1100,668,Color(SEA,0.85))
	box(486,100,1060,610,SEA)
	box(486,100,1060,66,INK)
	panel.draw_rect(Rect2(486,100,1060,610),IVORY,false,2)
	label(514,143,t("ninaName")+"   /   "+t("ninaVote" if voting else ("ninaReport" if report else "ninaStockButton")).to_upper(),27,IVORY,816)
	label(1350,140,t("deskBack"),24,IVORY,180,2)
	rule(486,166,1546,166,BRIGHT[2])
	if voting:
		label(514,203,t("voteHelp"),20,IVORY,990)
		if rows.is_empty(): label(514,272,t("voteDone"),22,SUB,990)
		for i in range(nina_offset,end):
			var item=rows[i]
			var y=224+(i-nina_offset)*45
			box(514,y,990,42,BRIGHT[2] if item.mine else INK)
			var ink=SEA if item.mine else IVORY
			label(526,y+28,g.supply_name(item.id),21,ink,345)
			label(880,y+28,g.order_label(item),19,ink,240)
			label(1130,y+28,item.grade+"+",19,ink,46)
			label(1180,y+28,t("voteCount")%int(item.count),19,ink,135,2)
			label(1324,y+28,t("voteMine" if item.mine else "voteCast"),19,ink,166,2)
	elif report:
		for i in range(nina_offset,end):
			var y=201+(i-nina_offset)*35
			label(514,y,rows[i],24,BRIGHT[2] if i==0 or i>0 and rows[i-1]=="" else IVORY,998)
	else:
		label(514,207,t("ninaChoose"),23,BRIGHT[2])
		label(941,207,t("ninaFreeUnits"),22,IVORY,103,2)
		rule(1081,190,1081,686)
		var loan=stock.get("emergency") is String
		for i in range(nina_offset,end):
			var id=rows[i]
			var y=224+(i-nina_offset)*45
			var selected=id==g.draft_model
			box(514,y,548,43,IVORY if selected else INK if i%2==0 else SEA)
			label(528,y+29,g.supply_name(id),24,SEA if selected else IVORY,440)
			label(970,y+29,"1" if loan else str(int(stock.available[id])),24,SEA if selected else GREEN,74,2)
		if rows.is_empty(): label(514,268,t("ninaNoFit"),21,SUB,548)
		label(1104,207,t("ninaStockButton").to_upper(),23,BRIGHT[2])
		label(1104,254,g.supply_name(g.draft_model) if g.draft_model!="" else "—",26,IVORY,400)
		var hint=t("ninaLoanFit" if loan else "ninaFitHelp")
		if not g.supply_enabled: hint=t("ninaEnable")
		elif g.supply_adapter()==null: hint=t("ninaUnavailable")
		panel.draw_multiline_string(font,Vector2(1104,298),g.stock_status(),0,400,23,3,BRIGHT[2])
		panel.draw_multiline_string(font,Vector2(1104,382),hint,0,400,22,6,IVORY)
	if rows.size()>limit:
		nina_button(NINA_PREV,"◀",INK,nina_offset>0)
		label(590,674,t("deskScroll")%[nina_offset+1,end,rows.size()],22,IVORY,396,1)
		nina_button(NINA_NEXT,"▶",INK,end<rows.size())

func nina_input(e):
	if e is InputEventKey and e.keycode==KEY_F9: return false
	if e is InputEventKey and e.pressed and e.keycode==KEY_ESCAPE:
		nina_window=""
		panel.queue_redraw()
		return true
	if not e is InputEventMouseButton or not e.pressed: return true
	var cursor=(panel.make_input_local(e).position-origin)/scale_ui
	var stock=g.world.get("supply")
	var left=e.button_index==MOUSE_BUTTON_LEFT
	panel.queue_redraw()
	if not stock is Dictionary or (left and NINA_BACK.has_point(cursor)):
		nina_window=""
		return true
	var report=nina_window=="report"
	var voting=nina_window=="vote"
	var rows=stock.get("ballot",[]) if voting else (nina_lines(stock) if report else g.supply_choices().keys())
	var limit=REPORT_ROWS if report else TSF_ROWS
	var step=0
	if e.button_index==MOUSE_BUTTON_WHEEL_UP: step=-1
	elif e.button_index==MOUSE_BUTTON_WHEEL_DOWN: step=1
	elif left and NINA_PREV.has_point(cursor): step=-limit
	elif left and NINA_NEXT.has_point(cursor): step=limit
	elif left and voting:
		if VOTE_LIST.has_point(cursor):
			var index=nina_offset+floori((cursor.y-224)/45)
			if index<rows.size(): g.research_vote("" if rows[index].mine else rows[index].id)
	elif left and not report:
		if nina_ready():
			if Rect2(514,224,548,45*TSF_ROWS).has_point(cursor):
				var index=nina_offset+floori((cursor.y-224)/45)
				if index<rows.size(): g.preview_supply(rows[index])
	nina_offset=clampi(nina_offset+step,0,maxi(0,rows.size()-limit))
	return true
const ORDER_LINK=Rect2(1210,585,334,48)
var logistics_tab=0
var nina_node=""
const JOB_LIST=Rect2(488,308,654,7*32)

func nina_jobs(stock):
	if not stock is Dictionary: return []
	var jobs=stock.get("orders",[])
	if not stock.has("orders") and stock.get("order") is Dictionary: jobs=[stock.order]
	if logistics_tab<2: return jobs
	return jobs.filter(func(job):return order_tab(job)==logistics_tab)

func nina_job(stock):
	var jobs=nina_jobs(stock)
	for job in jobs:
		if job.node==nina_node: return job
	return null if jobs.is_empty() else jobs[0]


func logistics_button(i):
	return Rect2(488+i*167,214,161,42)

func order_tab(job):
	return 2 if job.get("kind","") in ["research","aircraft","upgrade"] else 3

func draw_logistics():
	for i in LOG_TABS.size():
		var tab=logistics_button(i)
		var selected=i==logistics_tab
		box(tab.position.x,214,161,42,IVORY if selected else INK)
		label(tab.position.x,243,t(LOG_TABS[i]),21,SEA if selected else IVORY,161,1)
	rule(1184,172,1184,651,IVORY)
	label(1210,195,t("ninaActive"),19,BRIGHT[2],334)
	var stock=g.world.get("supply")
	if not stock is Dictionary:
		label(488,315,t("ninaOff"),22,IVORY,660)
		return
	if stock.get("ballot") is Array and g.world.get("phase")=="active":
		nina_button(VOTE_BUTTON,t("ninaVote"))
	nina_button(REPORT_BUTTON,t("ninaReport"))
	nina_button(STOCK_BUTTON,t("ninaStockButton"),BRIGHT[2])
	var job=nina_job(stock)
	if job is Dictionary:
		label(1210,242,g.order_label(job),22,IVORY,334)
		label(1210,284,name_of(job.node),30,BRIGHT[2],334)
		label(1210,323,g.supply_name(job.reward),21,IVORY,334)
		for i in 2:
			var value=(job.success if i==0 else job.failure)/100.0
			var y=387+i*68
			label(1210,y,[t("ninaSuccess"),t("ninaFailure")][i],19,IVORY)
			label(1394,y,"%.2f%%"%value,19,IVORY,150,2)
			box(1210,y+12,334,8,INK)
			box(1210,y+12,334*clampf(value/100.0,0,1),8,GREEN if i==0 else BRIGHT[3])
		label(1210,505,t("stockNina")%int(stock.get("order_percent",stock.percent)),18,BRIGHT[2],334)
		label(1210,543,t("ninaRank")%job.get("grade","C"),20,IVORY,334)
		var ready=order_available(job)
		box(1210,585,334,48,BRIGHT[2] if ready else INK)
		label(1210,616,t("ninaRei") if ready else t("ninaLocked"),20,SEA if ready else IVORY,334,1)
	else:
		label(1210,262,t("ninaIdle"),22,IVORY,334)
	if logistics_tab>=2:
		var jobs=nina_jobs(stock)
		var count=stock.get("orders",jobs).size()
		var limit=int(stock.get("capacity",1))
		label(488,291,t("ninaOrders")%[count,limit,int(stock.get("allied",0))],19,BRIGHT[2],654)
		if limit==0:
			label(488,367,t("ninaPaused"),22,IVORY,654)
		elif jobs.is_empty():
			label(488,367,t("ninaInactive")%t(LOG_TABS[logistics_tab]).to_lower(),22,IVORY,654)
		for i in mini(7,jobs.size()):
			var entry=jobs[i]
			var y=JOB_LIST.position.y+i*32
			if entry==job: box(488,y,654,31,INK)
			label(495,y+22,name_of(entry.node),18,BRIGHT[2] if entry==job else IVORY,205)
			label(706,y+22,g.supply_name(entry.reward),18,IVORY,279)
			label(990,y+22,entry.get("grade","C")+"+",17,IVORY,40)
			label(1034,y+22,"%.2f%%"%(entry.success/100.0),17,GREEN,100,2)
		label(488,554,t("ninaUpgrades")+g.upgrade_names(stock.get("upgrades",[])),19,IVORY,654)
		var prev=stock.get("previous")
		if prev is Dictionary: label(488,603,t("ninaLast")%[g.supply_name(prev.reward),t("ninaDelivered") if prev.success==10000 else t("ninaFailed")],19,IVORY,654)
		return
	var items=stock.get("global_stock",stock).get(["available","guns"][logistics_tab],{})
	label(488,309,t("ninaAvailable")%stock_count(items),20,BRIGHT[2])
	var global=stock.get("global_stock",{})
	var uses=int(global.get("metal_cloud",0))
	var capacity=int(global.get("metal_capacity",0))
	var amount=str(uses) if capacity<=0 else "%d/%d"%[uses,capacity]
	var progress=t("metalFull") if capacity>0 and uses>=capacity else "%.2f%%"%float(global.get("metal_progress",0))
	label(766,309,t("metalInventory")%[amount,progress],17,GREEN,370,2)
	var ids=items.keys()
	ids.sort()
	first_line=clampi(first_line,0,maxi(0,ids.size()-8))
	if ids.is_empty(): label(488,364,t("ninaZero"),22,IVORY)
	for i in mini(8,ids.size()-first_line):
		var id=ids[first_line+i]
		var y=357+i*39
		if i%2==0: box(488,y-27,668,37,INK)
		label(500,y,g.stock_gun_name(id) if logistics_tab==1 else g.supply_name(id),21,IVORY,520)
		label(1030,y,str(int(items[id])),21,GREEN if items[id]>0 else BRIGHT[3],111,2)
	if ids.size()>8: label(488,667,t("deskScroll")%[first_line+1,first_line+8,ids.size()],17,IVORY)

func handle(e):
	if officer==1 and nina_window!="": return nina_input(e)
	if officer>=0 and e is InputEventKey and e.pressed and e.keycode==KEY_ESCAPE:
		officer=-1
		panel.queue_redraw()
		return true
	var cursor=(panel.get_local_mouse_position()-origin)/scale_ui
	if e is InputEventMouseButton: cursor=(panel.make_input_local(e).position-origin)/scale_ui
	if e is InputEventMouseButton and e.pressed and e.button_index==MOUSE_BUTTON_LEFT and not choice and not roster_open:
		for i in DESKS.size():
			if DESKS[i].has_point(cursor):
				officer=-1 if officer==i else i
				first_line=0
				g.dispatch_note=""
				dispatch_node=""
				metal_request=""
				briefing_time=0.0
				dragging=false
				panel.queue_redraw()
				return true
	if officer>=0 and e is InputEventMouseButton:
		if e.pressed:
			if officer==1 and e.button_index==MOUSE_BUTTON_LEFT:
				if VOTE_BUTTON.has_point(cursor) and g.world.get("phase")=="active" and g.world.get("supply") is Dictionary and g.world.supply.get("ballot") is Array:
					nina_window="vote"
					nina_offset=0
					panel.queue_redraw()
					return true
				if (STOCK_BUTTON.has_point(cursor) or REPORT_BUTTON.has_point(cursor)) and g.world.get("supply") is Dictionary:
					nina_window="report" if REPORT_BUTTON.has_point(cursor) else "tsf"
					nina_offset=0
					report_revision=-1
					if nina_window=="tsf":
						var ids=g.supply_choices().keys()
						if g.draft_model=="" and not ids.is_empty(): g.preview_supply(ids[0])
						nina_offset=maxi(0,ids.find(g.draft_model)-TSF_ROWS+1)
					panel.queue_redraw()
					return true
				for i in LOG_TABS.size():
					if logistics_button(i).has_point(cursor):
						logistics_tab=i
						first_line=0
				var stock=g.world.get("supply")
				if logistics_tab>=2 and JOB_LIST.has_point(cursor):
					var jobs=nina_jobs(stock)
					var index=floori((cursor.y-JOB_LIST.position.y)/32)
					if index<jobs.size(): nina_node=jobs[index].node
				var job=nina_job(stock)
				if job is Dictionary and ORDER_LINK.has_point(cursor) and order_available(job):
					officer=0
					dispatch_node=job.node
					first_line=maxi(0,ranked_nodes().find(job.node)-PAGE_ROWS+1)
					g.dispatch_note=""
			if officer==0 and e.button_index==MOUSE_BUTTON_LEFT:
				var keys=ranked_nodes()
				if Rect2(484,207,672,PAGE_ROWS*32).has_point(cursor):
					var idx=first_line+floori((cursor.y-207)/32)
					if idx<keys.size():
						metal_request=""
						dispatch_node=keys[idx]
						g.dispatch_note=""
				elif not g.wing_blocked and ACCEPT_BOX.has_point(cursor) and keys.has(dispatch_node) and not g.plans.has(dispatch_node):
					var order=g.briefings[dispatch_node]
					if METAL_BOX.has_point(cursor) and metal_option(order):
						metal_request="" if metal_request==order.mission_id else order.mission_id
						g.dispatch_note=""
					else:
						g.accept_operation(dispatch_node,metal_option(order) and metal_request==order.mission_id)
						metal_request=""
			if e.button_index==MOUSE_BUTTON_LEFT and Rect2(1350,104,190,55).has_point(cursor): officer=-1
			if e.button_index==MOUSE_BUTTON_WHEEL_DOWN: first_line+=1
			if e.button_index==MOUSE_BUTTON_WHEEL_UP: first_line-=1
			panel.queue_redraw()
		return true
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
	row("suppliedBy",t("supplyHub") if k==g.director.spec.base and intel.connected else (name_of(intel.upstream) if intel.upstream!="" else t("ufHub")) if intel.connected else t("cut"),logistics if intel.connected else BRIGHT[3])
	for child in g.rules.LINKS[k]:
		if g.world.nodes[child].recon.upstream==k: row("feeds",name_of(child),logistics)

func build_rows():
	rows.clear()
	if g.squadrons.is_empty(): roster_open=false
	if roster_open:
		if not creation_available():
			proposed=""
			unit_name.hide()
		refresh_patch_versions()
		refresh_matches()
		if unit_index>=g.squadrons.units.size(): show_membership()
		first_unit_row=clampi(first_unit_row,0,last_unit_row())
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
		var cmd=hq_data()
		if not cmd.is_empty():
			var home=w.nodes[cmd.hq]
			section(t("cmd_masterName")+home.name.to_upper())
			row(t("cmd_hold"),"%d%%"%home.control,GREEN if home.control>=65 else BRIGHT[4])
			if cmd.has("convoy_days"):
				row("convoyCover",convoy_status(cmd),GREEN if cmd.convoy_days>3 else BRIGHT[3])
				row("convoyCount",int(cmd.convoys))
			row(t("cmd_hqStock"),"%d / %d"%[cmd.fuel,cmd.parts])
			row(t("cmd_focus")%cmd.horizon,name_of(cmd.objective),BRIGHT[2])
			row(t("cmd_nina"),t("cmd_priority_"+cmd.priority),BRIGHT[2])
			if not cmd.news.is_empty():
				section(t("cmd_dispatches"))
				for event in cmd.news.slice(-3): row(dispatch_line(event),"",BRIGHT[2])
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
				if p.op.base=="black_marrow":
					row("operationBase","BLACK MARROW")
					row("deploymentMode",t("hive_"+p.op.changes.tunnel_start))
					row("hiveGoal",t("hiveSuperior"))
					row("cost",p.cost)
					row("ID",p.mission_id.left(12))
				else:
					var hunt=p.title.contains(" Laserjagd ") and p.op.changes.place.add.has("battery")
					var culling=false
					var checkpoints={}
					for ev in p.op.changes.events:
						if ev.get("id","") in ["wp1","wp2","wp3"]:
							checkpoints[ev.id]=ev["when"]["enter"]
						if ev.get("id","")=="air_support": row("uf_air_task",t("uf_air_reward"),GREEN)
						if ev.get("id","")=="clearance":
							culling=true
							row("huntFallback" if hunt else "routeKills",str(ev["when"]["kills"]))
					var role="culling" if culling else p.kind
					if p.op.get("_uf",{}).get("task","") in ["reconRun","strikeRaid"]: role=p.op._uf.task
					if hunt:
						role="laserUltra" if p.title.contains(" Laserjagd Ultra ") else "laserjagd"
					elif p.title.contains(" Laser Raid ") and p.op.changes.place.add.has("battery"):
						role="laserRaid"
					row(role,"%s  /  %s"%[p.op.get("_uf",{}).get("rank",p.op.grade),str(int(p.seconds/60))+" min" if p.seconds else t("stages")])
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
							var position=sector.toward
							var checkpoint=checkpoints.get("wp"+str(leg+1))
							if checkpoint!=null:
								position=checkpoint.at
								label="WP %d/3 · %d m"%[leg+1,checkpoint.r]
							if hunt and sight(n)==2:
								label=t("huntBattery")+" "+str(leg+1)
								if leg==2: label+=" + "+t("huntHeavy")
							row(label,"%d, %d"%position)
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
						var quota=int(p.op.get("_uf",{}).get("quota",120+60*int(p.priority)))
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
					var issue=p.get("issue")
					if issue is Dictionary:
						row("rankDepot",name_of(issue.source))
						row("rankIssue","%d / %d"%[issue.ammo,issue.fuel])
						if issue.reserveFuel>0: row("rankHqFuel",int(issue.reserveFuel))
						if p.op._uf.get("rank")=="S": row("rankBonus","",GREEN)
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
		for k in g.plans:
			row(name_of(k),t(g.plans[k].kind),GREEN)
		if not g.briefings.is_empty(): row("REI","F9   /   Mission intel",BRIGHT[2])
		elif g.plans.is_empty(): row("recoverHint" if g.own_flight!="" else "nooffers")
	elif view==3:
		var staff=hq_data()
		if not staff.is_empty():
			section(t("cmd_allied"))
			for job in staff.orders:
				var move=job.column
				row("D%d · %s"%[job.due,t("cmd_role_"+job.role)],name_of(move.from)+" → "+name_of(move.to),GREEN)
				row(t("cmd_column"),"%d / %d"%[move.personnel,move.mbt])
			section(t("cmd_log"))
			for j in range(staff.news.size()-1,-1,-1):
				var dispatch=staff.news[j]
				row("D%d  %s"%[dispatch.day,dispatch_line(dispatch)])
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
		for i in range(g.world.reports.size()-1,-1,-1):
			var r=g.world.reports[i]
			row(g.catalog.date(r.day),name_of(r.node)+"  "+t("pyrrhic" if r.get("pyrrhic",false) else "win" if r.win else "loss"))
			if r.get("delta") is Dictionary:
				var d=r.delta
				if w.mode=="multiplayer" and d.get("active_pilots",0)>0:
					row("sectorShare","%d / %d · %.1f%%"%[d.sector_pilots,d.active_pilots,100.0*d.sector_pilots/d.active_pilots])
				row("warDelta","%+.0f%% · %.1f%% ×"%[d.control,d.weight*100],BRIGHT[1])
				row("killsDelta","%d / %d"%[r.beta,d.kills])
				row("opNumber","%d → %d  /  #%d"%[d.launch_day,r.day,d.operation])
			if r.get("action") is Dictionary:
				var a=r.action
				row(t("cmd_finish_"+a.finish),a.map+" · "+a.rank,BRIGHT[2])
				if a.weather!="" or a.light!="": row(t("uf_"+a.weather) if a.weather!="" else "",t("uf_"+a.light) if a.light!="" else "")
				row(t("cmd_stores"),"%+d / %+d / %+d"%[a.fuel,a.ammunition,a.repairs])
				if a.artillery: row(t("cmd_call"),t("cmd_confirmed"),GREEN)
				if a.strike: row(t("cmd_air"),t("cmd_confirmed"),GREEN)
				if a.sky: row(t("cmd_screen"),t("cmd_cleared"),GREEN)
				if a.order!=null: row(a.order,"%+.2f pts"%(float(a.progress)/100))
				for species in a.get("observed",{}): row(t("beta_"+species),t("cmd_observed")%a.observed[species],GREEN)
				for species in a.losses: row(t("beta_"+species),t("cmd_lost")%a.losses[species])
			if r.get("bonus",false): row("secondary",t("reward"))
			if r.get("setback",false):
				row("danger",t("counter"))
				if r.get("action") is Dictionary: row(t("cmd_relay"),t("cmd_confirmed"),BRIGHT[4])
		if g.world.reports.is_empty(): row("none")
		section(t("cmd_dailyHistory"))
		for j in range(w.history.size()-1,-1,-1):
			var daily=w.history[j]
			row(g.catalog.date(daily.day),"−%d %s / −%d BETA"%[personnel(daily.losses),t("uf_personnel"),daily.losses.beta])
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
		label(1201,182,t("locateUnit") if city.has(k) else t("squadronless" if unit_index==-1 else "noEngagements"),17,SEA if city.has(k) else SUB,165,1)
		if unit_index>=0:
			var hidden=hidden_units.has(unit_index)
			panel.draw_rect(VISIBILITY_BOX,BRIGHT[1] if hidden else Color("493042"))
			label(1385,182,t("unitShow" if hidden else "unitHide"),17,SEA if hidden else IVORY,181,1)
	for i in VIEWS.size():
		if roster_open: break
		var rect=tab_box(i)
		panel.draw_rect(rect,IVORY if view==i else Color("322431"))
		label(rect.position.x+4,rect.position.y+23,t(VIEWS[i]),18,INK if view==i else IVORY,118,1)
	for i in mini(COUNT,rows.size()-page):
		var r=rows[i+page]
		var y=226+i*39
		if r.size()==4 and r[3] is Font:
			rule(1205,y-1,1548,y-1,Color("805363"),2)
			label(1205,y+25,r[0],21,BRIGHT[1],171,0,false,r[3])
			label(1378,y+25,r[1],21,r[2],171,2)
		elif r.size()==4:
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
	var ops=hq_data()
	# Highlight the actual last delivery, including detours around busy relays.
	for path in ops.get("sectors",{}).get(selected,{}).get("routes",[]):
		for i in range(1,path.size()):
			if city.has(path[i]) and city.has(path[i-1]):
				panel.draw_dashed_line(city[path[i]],city[path[i-1]],GREEN,3,7)
	for line in forecasts:
		if line.beta or ops.is_empty(): vector(city[line.from],city[line.to],BRIGHT[4] if line.beta else BRIGHT[1],true)
	if not ops.is_empty() and g.world.outcome=="":
		for job in ops.orders:
			var m=job.column
			var tone=Color("70baff") if job.role in ["Offensive","Counterattack"] else BRIGHT[3] if job.role=="Withdrawal" else GREEN
			if city.has(m.from) and city.has(m.to): vector(city[m.from],city[m.to],tone,true)
		for key in city:
			if key==ops.hq: panel.draw_arc(city[key],30/sqrt(zoom),0,TAU,48,IVORY,3/zoom,true)
			if ops.sectors.has(key) and ops.sectors[key].low and g.world.nodes[key].control>0:
				panel.draw_arc(city[key],25/sqrt(zoom),0,TAU,48,BRIGHT[3],3/zoom,true)
	for m in report.get("front",{}).get("moves",[]):
		if not city.has(m.from) or not city.has(m.to): continue
		var shift=city[m.from].direction_to(city[m.to]).orthogonal()*10
		vector(city[m.from]+shift,city[m.to]+shift,BRIGHT[4] if m.beta>0 else BRIGHT[1],false)

	var used=[]
	var marks={}
	# Keep labels and unit counters above the fixed legend when panning.
	if not ops.is_empty():
		used.append(Rect2(MAP.position+(Vector2(0,626)-pan)/zoom,Vector2(MAP.size.x,44)/zoom))
	var order=[]
	for k in city:
		var p=city[k]
		var c=contact_color(g.world.nodes[k])
		if not coast.has(k):
			panel.draw_circle(p,34,Color(c,.19))
			panel.draw_circle(p,34,Color(c,.56),false,1,true)
		var inset=(23 if g.world.nodes[k].has("recon") else 18)/sqrt(zoom)
		used.append(Rect2(p-Vector2.ONE*inset,Vector2.ONE*inset*2))
		var roles=supply_roles(k)
		if not roles.is_empty():
			marks[k]=roles
			used.append(role_rect(k,roles).grow(2/zoom))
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


	panel.draw_set_transform(Vector2.ZERO,0,Vector2.ONE)
	for k in marks: draw_roles(k,marks[k])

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
		if d is Dictionary and d.kills!=r.beta:
			label(1064,868,t("killsDelta")+"  %d / %d   ·   %.1f%%"%[r.beta,d.kills,d.weight*100.0],20,IVORY,488)
		else:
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
	if not hq_data().is_empty():
		box(310,628,848,34,Color(SEA,0.94))
		var x=310
		for code in ROLE_KEYS:
			label(x,652,t(ROLE_KEYS[code]),19,ROLE_COLORS[code],211,1)
			x+=211
		label(x,652,t("ufSlashKey"),18,BRIGHT[3],210,1)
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
	if g.practice: label(26,62,t("practiceTitle"),28,INK,302,1)
	elif g.squadrons.is_empty(): label(26,62,"UnitedFront",40,INK,302,1)
	else:
		panel.draw_rect(SWITCH,INK)
		label(34,57,("‹   "+t("tacMap") if roster_open else t("tsfUnits")+"   ›"),21,IVORY,286,1)
	label(353,45,"UnitedFront   /   "+t(g.director.spec.title),23,IVORY,815,1)
	var hint=t("reiHint")
	if not g.plans.is_empty(): hint=t("reiBoard")
	if officer==1: hint=t("ninaHint")
	var staff=hq_data()
	if not staff.is_empty():
		if g.world.get("reason","")=="base_lost": hint=t("cmd_defeat")
		elif officer==1: hint=t("cmd_theater")+t("cmd_priority_"+staff.priority)
		elif not staff.news.is_empty():
			var today=staff.news.filter(func(item): return item.day==g.world.day)
			if today.is_empty(): today=staff.news.slice(-4)
			var dispatch=today[int(Time.get_ticks_msec()/6000)%today.size()]
			hint="REI  /  D%d  ·  %s"%[dispatch.day,dispatch_line(dispatch)]
	label(353,70,hint,18,BRIGHT[2],815,1)
	rule(1184,16,1184,750)
	label(1195,57,g.catalog.date(g.world.day),26,IVORY,172,1)
	label(1372,57,t("day")+"  %03d"%(g.catalog.day+int(g.world.day)-1),23,BRIGHT[2],194,1)
	box(16,80,1168,670,SEA)
	sheet.visible=not roster_open and officer<0
	unit_search.visible=roster_open
	unit_name.visible=roster_open and editing_patch<0 and proposed=="" and creation_available()
	if roster_open: draw_roster()
	sheet.position=origin+MAP.position*scale_ui
	sheet.scale=Vector2.ONE*scale_ui
	sheet.queue_redraw()
	if officer<0 or roster_open:
		report_panel()
		if roster_open: draw_unit_form()
		else: insets({} if g.world.reports.is_empty() else g.world.reports.back())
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
		if roster_open: label(243,967,t("unitFooter"),18,IVORY,681)
	if not roster_open: draw_desk()
	var footer=status()
	if g.world.get("supply") is Dictionary and g.notice=="":
		var stock=g.world.supply
		footer=t("stockSplit") % [int(stock.percent),int(stock.get("order_percent",stock.percent))]
	label(935,967,footer,18,BRIGHT[2],472,1)
	label(1415,967,"F9    "+t("close"),18,IVORY,145,2)
	panel.draw_rect(Rect2(16,16,1568,960),IVORY,false,3)
