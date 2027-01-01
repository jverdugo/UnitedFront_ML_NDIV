extends RefCounted
const PREF="user://united_front_language.txt"
signal language_changed
var languages={}
var lang="en"
var epoch=0
var day=1

func setup(g):
	var folder=OS.get_executable_path().get_base_dir().path_join("UnitedFront/lang")
	if not DirAccess.dir_exists_absolute(folder): folder=g.DIR+"lang"
	var config={"language":"auto"}
	var base=g.read_json(folder.path_join("en.json"))
	languages.en=base
	for file in DirAccess.get_files_at(folder):
		if not file.ends_with(".json"): continue
		var data=g.read_json(folder.path_join(file))
		if data.is_empty(): continue
		var clean={}
		for k in base:
			var value=data.get(k)
			if value is String and not value.strip_edges().is_empty():
				if placeholders(base[k])!=placeholders(value): continue
				clean[k]=value
		languages[file.get_basename()]=clean
	var code=config.get("language","auto")
	if FileAccess.file_exists(PREF): code=FileAccess.get_file_as_string(PREF).strip_edges()
	if code=="auto": code=OS.get_locale_language()
	if languages.has(code): lang=code

func update_calendar(g):
	var calendar=g.world.get("calendar",{})
	var date=str(calendar.get("start_date","1998-07-07"))
	epoch=Time.get_unix_time_from_datetime_string(date+"T00:00:00")
	if Time.get_date_string_from_unix_time(epoch)!=date: epoch=Time.get_unix_time_from_datetime_string("1998-07-07T00:00:00")
	day=maxi(1,int(calendar.get("first_war_day",1)))
	g.world.calendar={"start_date":Time.get_date_string_from_unix_time(epoch),"first_war_day":day}

# Godot format arguments must keep their order and precision across languages.
func placeholders(value):
	var tokens=[]
	var i=0
	while i<value.length():
		var pos=value.find("%",i)
		if pos<0: break
		var token=value.substr(pos,4) if value.substr(pos,4)=="%.2f" else value.substr(pos,2)
		tokens.append(token)
		i=pos+token.length()
	return tokens

func text(k):
	return languages[lang].get(k,languages.en.get(k,k))

func date(turn):
	return Time.get_date_string_from_unix_time(epoch+86400*(int(turn)-1))

func select(code):
	if not languages.has(code): return
	lang=code
	var f=FileAccess.open(PREF,FileAccess.WRITE)
	if f: f.store_string(lang)
	language_changed.emit()

func cycle():
	var codes=languages.keys()
	select(codes[(codes.find(lang)+1)%codes.size()])

# F7 grants access. Only the Director can confirm a reservation or lock a flight rate.
func stock_pending(game,stock):
	if stock.get("credit_locked",false): return false
	var held=stock.get("hold") if stock.get("hold") is String else ""
	var local=game.get("hold_id")
	return game.get("confirming") or game.get("cancel_pending") or held!=(local if local else "") or (stock.get("percent")==100 and held=="")

func stock_guidance(game,stock,rate):
	if stock.get("credit_locked",false):
		return [text("creditFixed")]
	if not game.get("supply_enabled"):
		return [text("creditSolo" if rate==1 else "creditWing"),text("creditConfirm")]
	if stock_pending(game,stock):
		return [text("creditSync")]
	var held=stock.get("hold")
	if held is String and held!="" and held==game.get("hold_id"):
		if rate==5: return [text("creditReserved"),text("creditOthers")]
		if rate>=100: return [text("creditReserved")]
		return [text("creditSync")]
	if game.get("bridge_checked") and game.get("stock_bridge")==null:
		return [text("ninaUnavailable")]
	return [text("creditMissing"),text("creditFitWing" if rate==5 else "creditFit")]
