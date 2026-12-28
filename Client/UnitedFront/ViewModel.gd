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
	return FileAccess.file_exists(path) and FileAccess.get_sha256(path)==plan.file_hash and plan.op._uf.campaign==campaign and plan.op._uf.war_id==campaign and plan.op._uf.server_id==server_id

func receipt(r):
	var data=r.duplicate(true)
	data.erase("receipt")
	return crypto.hmac_digest(HashingContext.HASH_SHA256,session,JSON.stringify(data).to_utf8_buffer()).hex_encode()
