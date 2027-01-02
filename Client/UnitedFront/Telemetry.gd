extends Logger
# Keep Godot logging thread work small. Only project-specific messages leave the queue.
var lock=Mutex.new()
var inbox=[]
var report={}
var auth
var rejection=""
var selected=""
var started=false
var confirmed=false
var local_debrief={}

func _log_message(message:String, _error:bool) -> void:
	if message.begins_with("Research | debrief ") or message.contains("CUSTOM MISSION picked: ") or message.contains("OPERATION ") or message.contains("EVENTS ") or message.contains("MISSION STATUS ") or message.contains("ROLL "):
		lock.lock()
		inbox.append(message.strip_edges())
		lock.unlock()

func drain(plans,practice_guest=false):
	lock.lock()
	var lines=inbox
	inbox=[]
	lock.unlock()
	# Practice guests fly the host's copy without a personal Director dispatch.
	# Xinba handles their debrief independently of the war telemetry logger.
	if practice_guest: return
	for batch in lines:
		for line in batch.split("\n",false): feed(line.strip_edges(),plans)

func reset():
	local_debrief={}
	report={}
	started=false
	confirmed=false

func authorized(p):
	return confirmed and not report.is_empty() and report.get("mission_id")==p.mission_id and report.get("campaign")==auth.campaign and report.get("operation_hash")==p.file_hash and report.get("receipt")==auth.receipt(report)

func reject(why):
	reset()
	rejection=why
	print("UnitedFront rejected: ",why)

func matches_operation(details,op):
	if not details is Dictionary: return false
	var expected=JSON.parse_string(JSON.stringify(op.changes))
	expected["title"]=op.title
	# NDIV rolls chance and one_of events independently of the mission seed.
	# Only accept its runtime integer when the signed file did not specify luck.
	if details.has("luck") and not expected.has("luck"):
		var roll=details.luck
		if typeof(roll) not in [TYPE_INT,TYPE_FLOAT] or not is_finite(roll) or roll!=floor(roll) or roll<0 or roll>4294967295: return false
		expected["luck"]=roll
	return details==expected

func matches_roll(line):
	# NDIV logs open_<zone> at selection and open_map when the world loads.
	# Only accept that alias for the exact operation already verified above.
	if line.begins_with("ROLL %s seed %d grade %s | zone %s | "%[report.base,report.seed,report.grade,report.zone]): return true
	if report.base!="open_"+report.zone: return false
	return line.begins_with("ROLL open_map seed %d grade %s | zone %s | "%[report.seed,report.grade,report.zone])

func feed(line,plans):
	if line.begins_with("CUSTOM MISSION picked: "):
		selected=line.trim_prefix("CUSTOM MISSION picked: ").strip_edges()
		return
	if line.begins_with("OPERATION ") and line.contains(", grade ") and line.contains(", seed "):
		reset()
		var source=selected
		selected=""
		for p in plans.values():
			var op=p.op
			var prefix="OPERATION %s on %s, grade %s, seed %d: "%[op.base,op.zone,op.grade,p.seed]
			if line.begins_with(prefix):
				if not source.is_empty() and source!="user://operations/"+p.title+".json":
					reject("Unexpected source file")
					return
				if not auth.verify(p):
					reject(auth.error)
					return
				var details=JSON.parse_string(line.trim_prefix(prefix))
				if not matches_operation(details,op):
					reject("Mission data mismatch")
					return
				report={"node":p.node,"turn":p.turn,"seed":p.seed,"base":op.base,"title":op.title,"watch":false,"beta":0,"mbt":0,"flight_kills":0,"personal_kills":0,"wing_rows":0,"ending":"unknown","groups":{}}
				report["mission_id"]=p.mission_id
				report["grade"]=op.grade
				report["zone"]=op.zone
				report["operation_hash"]=p.file_hash
				report["campaign"]=auth.campaign
				report["issuer"]=op._uf.issuer
				report["map_id"]=p.map_id
				report["sortie_id"]=auth.crypto.generate_random_bytes(16).hex_encode()
				report["sector_limit"]=p.beta if p.beta>0 else 1000000
				report["escort"]=p.kind=="Escort"
				rejection=""
				print("UnitedFront verified ",p.mission_id," ",p.node," turn ",p.turn)
				return
		if line.contains('"title":"UnitedFront '): reject("Unknown or expired mission")
		return
	if report.is_empty(): return
	# Xinba exposes only the local pilot's breakdown. Keep no account identifiers.
	if started and not report.watch and line.begins_with("Research | debrief "):
		var summary=JSON.parse_string(line.trim_prefix("Research | debrief "))
		if summary is Dictionary and typeof(summary.get("kills")) in [TYPE_INT,TYPE_FLOAT] and typeof(summary.get("lasers")) in [TYPE_INT,TYPE_FLOAT]:
			if summary.lasers>0 and summary.lasers<=summary.kills and summary.lasers==floor(summary.lasers):
				local_debrief={"kills":summary.kills,"lasers":int(summary.lasers)}
		return
	if line.begins_with("ROLL ") and not matches_roll(line):
		reject("Runtime mission mismatch for "+report.node)
		return
	if line.begins_with("OPERATION applied to ") and line.contains('"watch":true'): report.watch=true
	if line.begins_with("EVENTS ") and line.contains(" fires ("):
		var fields=line.split(" ",false)
		if fields.size()<4: return
		var event=fields[2]
		if confirmed: return
		if event in ["arty_call","air_support","sky_clear","hunt_complete","laser_fort_down","uf_clear","uf_extracted","arrived","fallback","regroup","salvaged","overrun","setback","bonus","intercepted"]:
			if not report.has("events"): report["events"]=[]
			if not report.events.has(event): report.events.append(event)
		if event=="_watch": report.watch=true
		if event.begins_with("ufgun"): report["mlrs"]=maxi(report.get("mlrs",0),event.substr(5).to_int())
		if event=="intercepted": report["intercepted"]=true
		if event=="contact" or (report.base=="black_marrow" and event=="descent"): started=true
		if event.begins_with("kya"): report.mbt=maxi(report.mbt,event.substr(3).to_int())
		if event in ["bonus","setback","arrived","fallback","regroup","salvaged","overrun"]:
			report[event]=true
			report.ending=event
	# A delayed display message must not change an already sealed debrief.
	if not confirmed and line.begins_with("MISSION STATUS "+report.base+": "): report["status"]=line.get_slice(": ",1)

func read_rows(rows,grade,slot,peers={}):
	if not started or report.is_empty() or report.watch or slot<=0: return
	if not rows is Array or rows.is_empty() or not grade is Dictionary or not grade.get("completed") is bool: return
	var kills=0
	var seen={}
	var individual=[]
	var losses=[]
	for row in rows:
		if not row is Array or row.size()<11 or not (row[0] is int or row[0] is float) or seen.has(int(row[0])): continue
		seen[int(row[0])]=true
		kills+=maxi(0,int(row[3]))
		if row[0]==slot: report.personal_kills=int(row[3])
		var peer=1 if row[0]==slot else peers.get(int(row[0]),0)
		if peer>0 and individual.size()<8:
			# The native debrief stores survival in column 2. Only seats mapped
			# to human peers can spend player inventory, including a rescued pilot's hull.
			if row[2] is bool and not row[2] and not losses.has(peer): losses.append(peer)
			individual.append({"peer":peer,"slot":int(row[0]),"kills":maxi(0,int(row[3]))})
	if not seen.has(slot): return
	report["lost_peers"]=losses
	report.pilot_rows=individual
	report.wing_rows=seen.size()
	report.flight_kills=mini(report.sector_limit,maxi(report.flight_kills,kills))
	# Native formations have no sector-wide kill counter. Credit observed flight kills only.
	report.beta=report.flight_kills
	if report.has("special"): report.special.erase("laser")
	if local_debrief.get("kills",-1)==report.personal_kills and report.personal_kills>0:
		if not report.has("special"): report["special"]={}
		report.special.laser=mini(report.beta,local_debrief.lasers)
	var recovered=report.get("fallback",false) and report.get("regroup",false) and report.get("salvaged",false) and not report.get("overrun",false)
	report["pyrrhic"]=grade.completed and recovered
	report["win"]=report.pyrrhic or (grade.completed and not report.get("fallback",false) and (not report.escort or report.get("arrived",false) or report.get("early_finish",false)))
	report["receipt"]=auth.receipt(report)
	confirmed=true
