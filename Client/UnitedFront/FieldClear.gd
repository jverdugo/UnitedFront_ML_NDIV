extends RefCounted
# Only the authoritative NDIV story ends a sortie. No synthetic debrief or kill credit.
var next_check=0
var finish_event=""
var finished=false
var exfil_at=null
var entered={}
var retry_at=0

func choose_pad(pads,origin,pilots,threats):
	var best=null
	var score=INF
	for point in pads:
		var pos=Vector2(point[0],point[1])
		var distance=pos.distance_to(origin)
		if distance<10000 or distance>15000: continue
		if pilots.any(func(p):return p.distance_to(pos)<1000): continue
		if threats.any(func(p):return p.distance_to(pos)<2500): continue
		var cost=absf(distance-12500)
		if cost<score:
			score=cost
			best=pos
	return best

func pilots_in_flight(sc):
	var pilots={}
	var player=sc.get("player")
	if is_instance_valid(player) and player.get("alive")==true:
		pilots[player.slot]=Vector2(player.pos.x,player.pos.z)
	var net=sc.get_node_or_null("/root/Net")
	if net!=null and net.online():
		for slot in sc.remotes:
			var pilot=sc.remotes[slot]
			if slot in net.sortie_group and is_instance_valid(pilot) and pilot.get("alive")==true:
				pilots[slot]=Vector2(pilot.pos.x,pilot.pos.z)
	return pilots

func holding(pilots,now):
	var inside={}
	for slot in pilots:
		if pilots[slot].distance_to(exfil_at)>350: continue
		inside[slot]=entered.get(slot,now)
		if now-inside[slot]>=3000: return true
	entered=inside
	return false

func extract(sc,story,wd,op,now):
	var pads=op._uf.get("exfil")
	if not pads is Array or not story.events.fired.has("wp3"): return false
	var pilots=pilots_in_flight(sc)
	if exfil_at==null:
		if now<retry_at or not pilots.has(sc.player.slot): return false
		retry_at=now+2500
		var threats=[]
		for unit in op.changes.place.add.values():
			if unit.kind in ["herd","laser","heavy","fort","big","spawn","generator"]:
				threats.append(Vector2(unit.at[0],unit.at[1]))
		var unused={}
		for slot in wd.pool:
			if slot.get("state")=="free": unused[slot.bi]=true
		for i in sc.swarm.blobs.size():
			if unused.has(i): continue
			var pos=sc.swarm.blobs[i].pos
			threats.append(Vector2(pos.x,pos.z))
		exfil_at=choose_pad(pads,pilots[sc.player.slot],pilots.values(),threats)
		if exfil_at==null: return false
		var point=[int(exfil_at.x),int(exfil_at.y)]
		var mark=["mark",point,"EXFIL  /  HOLD 3 S",350]
		story.events._go({"id":"uf_exfil_open","when":{"t":0},"do":[mark,["say","cp_op_move_objective"]]},sc.mission_t)
		print("UnitedFront EXFIL ",point," distance ",roundi(exfil_at.distance_to(pilots[sc.player.slot]))," m")
		return false
	return holding(pilots,now)


func waves_done(sets,states,fired):
	if not sets is Dictionary or sets.is_empty() or not states is Dictionary: return false
	if not fired.has("contact") or not fired.has("phase2"): return false
	for key in sets:
		var waves=sets[key].get("waves",0)
		if waves<=0 or not states.has(key): return false
		# Earlier phases retire even if population pressure delayed a launch.
		if key=="sector0" and fired.has("retire1"): continue
		if key=="sector1" and fired.has("retire2"): continue
		if states[key].get("n",-1)<waves: return false
	return true

func field_empty(sc,story,wd,add,fired):
	var swarm=sc.get("swarm")
	if not is_instance_valid(swarm) or swarm.get("authority")!=true or not swarm.has_method("balive"): return false
	var blobs=swarm.get("blobs")
	var pool=wd.get("pool")
	if not blobs is Array or blobs.is_empty() or not pool is Array or pool.is_empty(): return false
	# The director parks reusable formations off-map with live members.
	# Sleeping field groups and pending individuals still count.
	var unused={}
	for slot in pool:
		if slot.get("state")=="free": unused[slot.bi]=true
	for key in ["counter","pursuit"]:
		var trigger="setback" if key=="counter" else "regroup"
		if not fired.has(trigger) and add.get(key,{}).get("reserve")==true:
			var group="op_"+key
			if story.groups.has(group): unused[story.groups[group]]=true
	# A Tunneler is optional, including while underground. Only its
	# unreleased formations are parked. Released batches still count.
	var parked={}
	for node in sc.find_children("*","Node3D",true,false):
		var script=node.get_script()
		if script==null: continue
		var name=script.resource_path.get_file().get_basename()
		if name=="big_tunneler":
			var reserve=node.get("_res")
			if reserve is Array:
				for group in reserve:
					if group is Dictionary and is_instance_valid(group.get("node")):
						parked[group.node]=true
		elif name in ["alpha_tank","big_spitter","big_artillery","big_fort_laser","reaver"] and node.get("dead")!=true:
			return false
	for i in blobs.size():
		if unused.has(i) or parked.has(blobs[i].get("node")): continue
		if not blobs[i].get("creatures") is Array: return false
		for creature in blobs[i].creatures:
			if swarm.balive(creature): return false
	# Let NDIV account for targets outside the regular swarm, including
	# Heavy Lasers still waiting for their scheduled raise event.
	for key in add:
		var kind=add[key].get("kind")
		if kind=="generator": return false
		if kind in ["heavy","fort"]:
			if not story.events.has_method("_holds"): return false
			if not story.events._holds({"loss":{"of":kind+":op_"+key,"pct":100}},0.0): return false
	return true

# A cull issues four non-respawning Reavers. Ordinary attacks can also
# have four, so require the issued interception objective as well.
func is_cull(op):
	if not op.changes.get("events",[]).any(func(e): return e.get("id")=="intercepted"): return false
	var targets=op.changes.place.add.values().filter(func(u): return u.get("kind")=="big" and u.get("beta")=="reaver")
	return targets.size()==4

func check(sc,op,now,reaver_kills=0):
	if finished or now<next_check: return false
	next_check=now+500
	if op.base in ["hive_landing_horde","black_marrow"]: return false
	var changes=op.changes
	if changes.get("endless",false) or changes.has("tunnel_win"): return false
	var story=sc.get("story")
	if not is_instance_valid(story) or story.get("slave")!=false or story.get("ending")!="": return false
	var ss=story.get("ss")
	var events=story.get("events")
	if not is_instance_valid(ss) or not ss.has_method("authority") or not ss.authority(): return false
	if ss.get("aborted")!=false or ss.get("op_result")!=0: return false
	if not is_instance_valid(events) or not events.has_method("_go") or events.get("_ended")!=false: return false
	var wd=ss.get("director")
	var fired=events.get("fired")
	if not is_instance_valid(wd) or not fired is Dictionary: return false
	if fired.has("fallback") or fired.has("overrun") or fired.has("uf_clear"): return false
	var culled=reaver_kills==4 and is_cull(op)
	var cleared=false
	if not culled:
		if not waves_done(changes.get("director",{}).get("sets"),wd.get("op_sets"),fired): return false
		cleared=op._uf.get("early_clear")==true and field_empty(sc,story,wd,changes.place.add,fired)
		if not cleared and not extract(sc,story,wd,op,now): return false
	finished=true
	var id="uf_cull" if culled else ("uf_clear" if cleared else "uf_extracted")
	# Killing every target satisfies the existing interception credit even
	# before HQ reveals the sites. Do not replay the coordinate event.
	finish_event="intercepted" if culled else id
	var line="cp_op_area_clear" if cleared else "cp_op_success"
	events._go({"id":id,"when":{"t":0},"do":[["say",line],["win"]]},sc.mission_t)
	return ss.op_result==1
