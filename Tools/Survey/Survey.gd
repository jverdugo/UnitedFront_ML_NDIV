extends Node
# Offline survey in a scratch copy only. Never attach this script to normal play.
var tick=0
func _physics_process(_dt):
	tick+=1
	if tick<100:return
	if tick>600:
		get_tree().quit(2)
		return
	var t=get_node("/root/Terrain")
	var p=null
	for node in get_tree().root.find_children("*","Node3D",true,false):
		if node.has_method("trace_building"):
			p=node
			break
	if p==null:return
	var zone=str(t.zone_data.id)
	var request=JSON.parse_string(FileAccess.get_file_as_string("res://request.json"))
	if zone!=request.zone:return
	var center=request.center
	var bounds=[]
	var lanes=[]
	var props=p.tree_solids
	var count=0
	for i in props.size():
		var b=props[i]
		if not b is AABB or b.size.y<0.8:continue
		var building=p.is_building(i)
		if building:count+=1
		if not building and (b.size.x<2 or b.size.z<2):continue
		bounds.append([floori(b.position.x),floori(b.position.z),ceili(b.end.x),ceili(b.end.z),1 if building else 0,ceili(b.end.y)])
	for b in p.solids:
		if b is AABB and b.size.y>0.6:bounds.append([floori(b.position.x),floori(b.position.z),ceili(b.end.x),ceili(b.end.z),2,ceili(b.end.y)])
	for l in p.lanes:
		if l is Array and l.size()>=3 and l[0] is Vector2 and l[1] is Vector2:
			lanes.append([l[0].x,l[0].y,l[1].x,l[1].y,l[2]])
	var surface=[]
	var kinds=[]
	for j in range(-200,201):
		var row=[]
		for i in range(-200,201):
			var x=center[0]+i*10
			var z=center[1]+j*10
			var kind=t.ground_kind(x,z)
			if not kinds.has(kind):kinds.append(kind)
			row.append(roundi(t.height(x,z)*10))
			row.append(kinds.find(kind))
		surface.append(row)
	# Wide-area candidates for flight insertions and objective clusters.
	var pads=[]
	for x in range(-12000,12001,500):
		for z in range(-12000,12001,500):
			var h=t.height(x,z)
			if h<2:continue
			var ok=true
			for dx in range(-120,121,20):
				for dz in range(-30,31,15):
					if abs(t.height(x+dx,z+dz)-h)>6 or t.height(x+dx,z+dz)<1 or t.ground_kind(x+dx,z+dz) not in ["grass","dirt","asphalt"]:
						ok=false
						break
				if not ok:break
			if ok:pads.append([x,z])
	# The 10 m tactical grid cannot cover the distant flight axes. Sample
	# ground elevation and material on a separate map-wide lattice.
	var wide=[]
	for z in range(-12000,12001,50):
		var row=[]
		for x in range(-12000,12001,50):
			var kind=t.ground_kind(x,z)
			if not kinds.has(kind): kinds.append(kind)
			row.append(roundi(t.height(x,z)*10))
			row.append(kinds.find(kind))
		wide.append(row)
	var file=FileAccess.open("res://result.survey",FileAccess.WRITE)
	file.store_string(JSON.stringify({"wide":wide,"wide_step":50,"pads":pads,"zone":zone,"center":center,"step":10,"surface":surface,"kinds":kinds,"bounds":bounds,"lanes":lanes,"buildings":count}))
	file.close()
	print("SURVEY COMPLETE ",zone," buildings ",count," lanes ",lanes.size()," surfaces ",kinds)
	get_tree().quit()
