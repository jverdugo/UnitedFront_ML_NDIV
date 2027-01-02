extends SceneTree

var leader=true
func is_host():
	return leader

func _initialize():
	var front=load("res://UnitedFront/UnitedFront.gd").new()
	var stage=Node.new()
	var unit=load("res://big_tunneler.gd").new()
	stage.add_child(unit)
	var source=unit.def
	for mode in ["watch","guest","puppet","host","solo"]:
		unit.def=source
		unit.puppet=mode=="puppet"
		leader=mode!="guest"
		front.board_node_added(unit)
		front.balance_spawns(stage,{"watch":mode=="watch"},mode!="solo",self)
		assert(unit.def.total==160)
		assert(unit.def.alive_max==(40 if mode in ["host","solo"] else 120))
		assert(source.total==160 and unit.def.batch==20 and source.alive_max==120)
	stage.free()
	front.free()
	print("PASS Tunneler authority and definition isolation")
	quit()
