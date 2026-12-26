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

func _log_message(message:String, _error:bool) -> void:
	if message.contains("CUSTOM MISSION picked: ") or message.contains("OPERATION ") or message.contains("EVENTS ") or message.contains("MISSION STATUS ") or message.contains("ROLL "):
		lock.lock()
		inbox.append(message.strip_edges())
		lock.unlock()

func drain(plans):
	lock.lock()
	var lines=inbox
	inbox=[]
	lock.unlock()
	for batch in lines:
		for line in batch.split("\n",false): feed(line.strip_edges(),plans)

func reset():
	report={}
	started=false
	confirmed=false

func authorized(p):
	return confirmed and not report.is_empty() and report.get("mission_id")==p.mission_id and report.get("campaign")==auth.campaign and report.get("operation_hash")==p.file_hash and report.get("receipt")==auth.receipt(report)

func reject(why):
	reset()
	rejection=why
	print("United Front rejected: ",why)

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
				var expected=JSON.parse_string(JSON.stringify(op.changes))
				expected["title"]=op.title
				if not details is Dictionary or details!=expected:
					reject("Mission data mismatch")
					return
				report={"node":p.node,"turn":p.turn,"seed":p.seed,"base":op.base,"title":op.title,"watch":false,"beta":0,"mbt":0,"flight_kills":0,"personal_kills":0,"wing_rows":0,"ending":"unknown","groups":{}}
				report["mission_id"]=p.mission_id
				report["operation_hash"]=p.file_hash
				report["campaign"]=auth.campaign
				report["issuer"]=op._uf.issuer
				report["map_id"]=p.map_id
				report["sortie_id"]=auth.crypto.generate_random_bytes(16).hex_encode()
				if p.kind=="Attack": report["clear_target"]=p.beta
				rejection=""
				print("United Front verified ",p.mission_id," ",p.node," turn ",p.turn)
				return
		if line.contains('"title":"United Front '): reject("Unknown or expired mission")
		return
	if report.is_empty(): return
	if line.begins_with("ROLL ") and not line.begins_with("ROLL %s seed %d "%[report.base,report.seed]):
		reset()
		return
	if line.begins_with("OPERATION applied to ") and line.contains('"watch":true'): report.watch=true
	if line.begins_with("EVENTS ") and line.contains(" fires ("):
		var fields=line.split(" ",false)
		if fields.size()<4: return
		var event=fields[2]
		if event=="_watch": report.watch=true
		if event=="ufgun": report["mlrs"]=1
		if event=="contact": started=true
		if event.begins_with("kyb"):
			var parts=event.substr(3).split("x")
			if parts.size()==2:
				var group=parts[0]
				report.groups[group]=maxi(report.groups.get(group,0),parts[1].to_int())
				var total=0
				for count in report.groups.values(): total+=count
				report.beta=maxi(report.beta,total)
		if event.begins_with("kya"): report.mbt=maxi(report.mbt,event.substr(3).to_int())
		if event in ["cleared","repelled"]:
			report.beta=plans[report.node].beta
			report.ending=event
		if event in ["deadline","convoylost","breach","arrived","held"]: report.ending=event
	if line.begins_with("MISSION STATUS "+report.base+": "): report["status"]=line.get_slice(": ",1)

func read_rows(rows,grade,slot):
	if not started or report.is_empty() or report.watch or slot<=0: return
	if not rows is Array or rows.is_empty() or not grade is Dictionary or not grade.get("completed") is bool: return
	var kills=0
	var seen={}
	for row in rows:
		if not row is Array or row.size()<11 or not (row[0] is int or row[0] is float) or seen.has(int(row[0])): continue
		seen[int(row[0])]=true
		kills+=maxi(0,int(row[3]))
		if row[0]==slot: report.personal_kills=int(row[3])
	if not seen.has(slot): return
	report.wing_rows=seen.size()
	report.flight_kills=maxi(report.flight_kills,kills)
	# Overlapping evidence is never added together.
	report.beta=maxi(report.beta,report.flight_kills)
	report["win"]=grade.completed
	if grade.completed and report.has("clear_target") and report.ending=="unknown":
		report.beta=maxi(report.beta,report.clear_target)
		report.ending="clear_verified_by_objective"
	report["receipt"]=auth.receipt(report)
	confirmed=true
