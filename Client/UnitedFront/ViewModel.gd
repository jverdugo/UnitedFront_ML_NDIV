extends RefCounted
const PRIORITY=["routine","urgent","critical"]
var KEYS=[]
var LINKS={}
var spec={}
var forecasts=[]
var end_ms=0
var campaign=""
var server_id=""
var error=""
var crypto=Crypto.new()
var session=crypto.generate_random_bytes(32)

func remaining(extra=0):
	var seconds=ceili(maxf(0,(end_ms-Time.get_ticks_msec())/1000.0))
	seconds+=int(extra)
	if seconds>=3600: return "%02d:%02d:%02d"%[int(seconds/3600),int(seconds/60)%60,seconds%60]
	return "%02d:%02d"%[int(seconds/60),seconds%60]

func phase_text(w,words):
	match w.get("phase","active"):
		"final":
			var line=words.finalOps+"  "+remaining()
			if w.get("restart_minutes",0)>0:
				line+="  ·  "+words.latestRound+" "+remaining(w.restart_minutes*60)
			return line
		"reset": return words.resetGrace+"  ·  "+words.nextWar+" "+remaining()
		"ended": return words.manualReset
	return ""

func held(w): return int(w.held)
func intentions(_w): return forecasts
func threat(n): return int(n.level)

func verify(plan):
	var path="user://operations/"+plan.title+".json"
	error="Mission file missing or modified"
	if not FileAccess.file_exists(path) or FileAccess.get_sha256(path)!=plan.file_hash: return false
	# The engine launches the file, while telemetry compares a decoded copy.
	# Both must describe exactly the same director-issued operation.
	error="Board operation changed. Refresh the mission."
	if plan.body.sha256_text()!=plan.file_hash or JSON.parse_string(plan.body)!=plan.op: return false
	var stamp=plan.op.get("_uf")
	if not stamp is Dictionary or stamp.get("mission")!=plan.mission_id or stamp.get("node")!=plan.node: return false
	if typeof(plan.op.get("seed")) not in [TYPE_INT,TYPE_FLOAT] or typeof(plan.seed) not in [TYPE_INT,TYPE_FLOAT]: return false
	if plan.op.seed!=plan.seed or plan.op.get("title")!=plan.title: return false
	error="Mission belongs to a different server or campaign"
	if stamp.get("campaign")!=campaign or stamp.get("war_id")!=campaign or stamp.get("server_id")!=server_id: return false
	error=""
	return true

func receipt(r):
	var data=r.duplicate(true)
	data.erase("receipt")
	return crypto.hmac_digest(HashingContext.HASH_SHA256,session,JSON.stringify(data).to_utf8_buffer()).hex_encode()
