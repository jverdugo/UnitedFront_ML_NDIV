extends Node
# Run only in the survey scratch copy. Record identifiers, never terrain assets.
func _ready():
	var zones=[]
	var terrain={}
	var missions=[]
	for folder in ["zones","missions"]:
		var root="res://data/"+folder+"/"
		for file in DirAccess.get_files_at(root):
			if not file.ends_with(".json"): continue
			var data=JSON.parse_string(FileAccess.get_file_as_string(root+file))
			if not data is Dictionary or not data.has("id"): continue
			if folder=="zones":
				if data.has("map"):
					zones.append(data.id)
					terrain[data.id]={"name":data.get("name",data.id),"map":data.map.get_file(),"layout":FileAccess.file_exists(root+data.id+"_layout.json")}
				continue
			if data.get("category")=="training" or data.get("simulation",false) or data.get("tutorial",false): continue
			var maps=[]
			if data.get("zone") is String: maps.append(data.zone)
			for zone in data.get("zones",{}):
				if not maps.has(zone): maps.append(zone)
			if not maps.is_empty(): missions.append({"id":data.id,"zones":maps})
	var output=FileAccess.open("res://inventory.json",FileAccess.WRITE)
	output.store_string(JSON.stringify({"zones":zones,"missions":missions,"terrain":terrain}))
	output.close()
	get_tree().quit()
