extends SceneTree

# Run in an isolated Godot project with Client/UnitedFront copied into res://.
func _initialize():
	var atlas=load("res://UnitedFront/Atlas.gd").new()
	var parts={}
	for file in ["rei.png","rei_rest.png","rei_blink.png","rei_calm_rest.png"]:
		parts[file]=Image.load_from_file("res://UnitedFront/icons/"+file)
	atlas.prepare_rei(parts)
	assert(atlas.rei_worried.size()==3 and atlas.rei_lips.size()==2)
	var catalog=load("res://UnitedFront/Catalog.gd").new()
	for code in ["en","es"]:
		catalog.languages[code]=JSON.parse_string(FileAccess.get_file_as_string("res://UnitedFront/lang/"+code+".json"))
	var plan={"confidence":2,"enemy":5100,"priority":1,"pattern":"elastic","weather":"rain","light":"day","approach":{"bearing":9,"ground":"ridge","eta":123,"visible":false,"bottleneck":200}}
	atlas.g={"catalog":catalog,"briefings":{"test":plan},"plans":{"test":{}},"world":{"nodes":{"test":{"name":"Test"}}}}
	atlas.officer=0
	for code in ["en","es"]:
		catalog.lang=code
		for level in [2,1,0]:
			plan.confidence=level
			var lines=" ".join(atlas.response_line()[2])
			assert(lines.contains("009°")== (level==2))
			assert(lines.contains("123")== (level==2))
			assert(not lines.contains("uf_"))
			assert(lines.contains(catalog.text("uf_masked"))==(level==2))
			if level==2: print(lines)
			for task in ["none","scout","wall","cluster","kills","lead"]:
				plan.support={"air":"clear","artillery":task,"duration":30,"push":675,"requirement":260 if task=="scout" else 90}
				var orders=atlas.response_line()[3]
				assert(orders.size()==2 and orders[0].contains("11:15"))
				assert(orders[1].contains("30 s")== (task!="none"))
				if task=="kills": assert(orders[1].contains("90"))
				if task=="scout": assert(orders[1].contains("260 m"))
				assert(not " ".join(orders).contains("rei"))
			plan.support={"air":"none","artillery":"none"}
			assert(atlas.response_line()[3]==[catalog.text("reiAirNone"),catalog.text("reiArtyNone")])
			plan.erase("support")
		for sample in [[0,""],[9.99,""],[10,"reiWatch"],[24.99,"reiWatch"],[25,"reiHigh"],[44.99,"reiHigh"],[45,"reiCritical"],[60,"reiCritical"]]:
			atlas.g.world.reaver_pressure=sample[0]
			var alert=atlas.reaver_alert()
			if sample[1]=="":
				assert(alert.is_empty())
			else:
				assert(alert[0]==(sample[0]>=25))
				assert(alert[1]==catalog.text(sample[1])%String.num(sample[0],2))
				assert(alert[1].contains("%") and not alert[2].begins_with("rei"))
		plan.tunnel_start="rim"
		assert(atlas.reaver_alert().is_empty())
		assert(atlas.rei_report(plan)[0].contains("Black Marrow"))
		plan.tunnel_start="tunnel"
		assert(atlas.rei_report(plan)[0].contains(catalog.text("hive_tunnel")))
		plan.erase("tunnel_start")
		atlas.g.world.reaver_alerts=[1,2,72]
		atlas.g.world.reaver_pressure=72
		assert(atlas.reaver_alert()[1]==catalog.text("reiCritical")%String.num(72,2))
		atlas.g.world.reaver_pressure=2
		assert(atlas.reaver_alert()[0] and atlas.reaver_alert()[1]==catalog.text("reiHigh")%String.num(2,2))
		atlas.g.world.erase("reaver_alerts")
		plan.types={"reaver":4}
		plan.confidence=1
		assert(atlas.reaver_alert().is_empty())
		plan.confidence=2
		assert(atlas.reaver_alert()[0] and atlas.reaver_alert()[2].contains("4"))
		plan.erase("types")
		plan.confidence=0
		plan.cull=true
		plan.kind="Attack"
		plan.rank="A"
		assert(atlas.briefing()[0].contains(catalog.text("reiCull")))
		assert(atlas.reaver_alert()[0] and atlas.reaver_alert()[2].contains("900 m"))
		assert(atlas.response_line()[2].has(catalog.text("reiCullStock")))
		atlas.officer=1
		assert(atlas.reaver_alert().is_empty())
		atlas.officer=0
		plan.cull_radius=650
		assert(atlas.reaver_alert()[2].contains("650 m"))
		plan.erase("cull_radius")
		plan.erase("cull")
		assert(atlas.credit_warning().is_empty())
		var history={"wins":10,"reduced":5,"orders":4,"slowed":1}
		var stock={"percent":5,"order_percent":5,"credit_history":history}
		atlas.g.world.supply=stock
		for who in [0,1]:
			atlas.officer=who
			var warning=atlas.credit_warning()
			assert(warning.size()==4-who and warning[0].contains("5%"))
			assert(warning[0].contains("Projected" if code=="en" else "Previsión"))
			assert(warning[1].contains("5%") and warning.back().contains("F7"))
		stock.order_percent=1
		stock.credit_locked=true
		assert(atlas.credit_warning()[0].contains("1%"))
		assert(atlas.credit_warning()[0].contains("At launch" if code=="en" else "Al salir"))
		stock.order_percent=100
		stock.percent=100
		assert(atlas.credit_warning().is_empty())
		history.slowed=3
		assert(atlas.credit_warning()[1].contains("3") and atlas.credit_warning()[1].contains("4"))
		atlas.officer=0
		assert(atlas.credit_warning()[0].contains("100%") and atlas.credit_warning()[1].contains("10"))
		history.reduced=4
		assert(atlas.credit_warning().is_empty())
		stock.credit_share=40
		assert(not atlas.credit_warning().is_empty())
		stock.credit_minimum=5
		assert(atlas.credit_warning().is_empty())
		stock.erase("credit_share")
		stock.erase("credit_minimum")
		history.wins=2
		history.reduced=2
		assert(atlas.credit_warning().is_empty())
		history.slowed=0
		atlas.g.supply_enabled=true
		atlas.g.hold_id=""
		stock.credit_locked=false
		stock.percent=1
		stock.order_percent=1
		for who in [0,1]:
			atlas.officer=who
			var lines=atlas.credit_warning()
			assert(lines[1]==catalog.text("creditMissing") and lines[2]==catalog.text("creditFit"))
			assert(not lines.has(catalog.text("creditConfirm")))
		atlas.g.confirming=true
		assert(atlas.credit_warning()==[catalog.text("creditSync")])
		atlas.g.confirming=false
		stock.hold="abc"
		atlas.g.hold_id="abc"
		stock.order_percent=5
		assert(atlas.credit_warning()[2]==catalog.text("creditOthers"))
		stock.order_percent=100
		assert(atlas.credit_warning().is_empty())
		assert(atlas.full_credit_lines()[1]==catalog.text("creditReserved"))
		stock.credit_locked=true
		stock.hold=null
		atlas.g.hold_id=""
		assert(atlas.full_credit_lines()==[catalog.text("creditLaunch")%[catalog.text("creditOrders"),100]])
		stock.order_percent=1
		assert(atlas.credit_warning().back()==catalog.text("creditFixed"))
		atlas.officer=0
		atlas.g.supply_enabled=false
		atlas.g.world.erase("supply")
	print("PASS localized Reaver thresholds, worried alerts, fog and culling orders")
	print("PASS Rei and Nina localized flight and campaign credit warnings")
	print("PASS Rei wing support, timing, artillery objectives and unavailable states")
	print("PASS localized terrain report and fog of war")
	quit()
