'use strict'
const $ = id => document.getElementById(id)
let key, data, settings
function add(parent, tag, text='') {
  const node = document.createElement(tag)
  node.textContent = text
  parent.append(node)
  return node
}
async function api(path='', body) {
  const options = {headers:{Authorization:'Bearer '+key,'Content-Type':'application/json'}}
  if(body) Object.assign(options,{method:'POST',body:JSON.stringify(body)})
  const res = await fetch('/manage'+path,options)
  const text = await res.text()
  if(!res.ok) throw Error(res.status===403?'Check the temporary setup key.':text||'Request failed')
  return text && JSON.parse(text)
}
function run(fn) {
  return async () => {
    $('message').textContent=''
    try { await fn() } catch(e) { $('message').textContent=e.message }
  }
}
function tab(id) {
  for(const button of document.querySelectorAll('nav button')) {
    const active=button.dataset.tab===id
    button.classList.toggle('active',active)
    $(button.dataset.tab).hidden=!active
  }
}
for(const b of document.querySelectorAll('nav button')) b.onclick=()=>tab(b.dataset.tab)
function field(parent,obj,name,options,changed) {
  const val=obj[name]
  const rates={
    reaver_start_percent:'Starting Reaver chance (%)',
    reaver_cap_percent:'Maximum Reaver chance (%)',
    reaver_loss_percent:'Increase per lost stock TSF (points)',
    reaver_win_percent:'Victory reduction per cull (points)',
    reaver_pyrrhic_percent:'Pyrrhic reduction per cull (points)',
    reaver_cull_percent:'Culling share of eligible encounters (%)',
    reaver_pincer_percent:'Pincer share of culls (%)',
    reaver_watch_percent:'Rei watch threshold (%)',
    reaver_high_percent:'Rei high threshold (%)',
    reaver_critical_percent:'Rei critical threshold (%)'
  }
  const mission={player_supply:'Require War Director stock for all pilots',exfiltration:'Offer 10–15 km exfiltration after the last wave',early_clear:'Win after the final wave when only optional Tunnelers remain or the field is clear',surface_operations:'City Lab and surface Hive (requires uf_surface)',
    a_types:'A rank special types',s_types:'S rank special types',reaver_radius:'Contact radius (metres)',airstrikes:'Allow allied airstrikes',artillery_support:'Allow allied artillery',
    metal_earn_percent:'Metal Cloud per delivery (%)',metal_capacity:'Metal Cloud storage limit (uses)'}
  const weight=/^[as]_(alpha|brute|spitter|tunneler|artillery|fort_laser)$/.test(name)
  const title=rates[name]||mission[name]||(weight?name[0].toUpperCase()+' rank '+name.slice(2).replace('_','-')+' weight':'')||(name==='final_minutes'?'Final operations (minutes, 0 = immediate)':name==='restart_minutes'?'New war delay (minutes, 0 = manual)':name==='grace_minutes'?'Mission timeout (minutes)':name.replaceAll('_',' '))
  const label=add(parent,'label',title[0].toUpperCase()+title.slice(1))
  const input=add(label,options?'select':'input')
  if(options) for(const id of options) add(input,'option',id)
  if(typeof val==='boolean') { input.type='checkbox'; input.checked=val }
  else {
    if(typeof val==='number') { input.type='number'; input.step='any' }
    if(rates[name]||weight){input.min=0;input.max=100;input.step=weight?1:0.01}
    if(name==='a_types'||name==='s_types'){input.min=1;input.max=name.endsWith('_types')?4:100;input.step=1}
    if(name==='metal_capacity'||name==='metal_earn_percent'){input.min=1;input.max=name==='metal_capacity'?9999:100;input.step=1}
    if(name==='reaver_radius'){input.min=100;input.max=2000;input.step=1}
    input.value=Array.isArray(val)?JSON.stringify(val):val
  }
  input.oninput=()=>{
    try {
      let v=input.type==='checkbox'?input.checked:input.value
      if(typeof val==='number') {
        v=input.valueAsNumber
        if(!Number.isFinite(v)) throw Error()
      }
      if(Array.isArray(val)) { v=JSON.parse(v); if(!Array.isArray(v)) throw Error() }
      obj[name]=v
      input.setCustomValidity('')
      if(changed) changed()
    } catch { input.setCustomValidity('Check this value') }
  }
}
function group(parent,obj) {
  const grid=add(parent,'div')
  grid.className='grid'
  for(const [k,v] of Object.entries(obj)) {
    if(k==='level'||v===null) continue
    if(typeof v==='object'&&!Array.isArray(v)) {
      const details=add(parent,'details')
      add(details,'summary',k.replaceAll('_',' ').toUpperCase())
      group(details,v)
    } else field(grid,obj,k)
  }
}
function rules(reset) {
  if(reset||!settings.rules) settings.rules=structuredClone(data.templates[settings.director.scenario])
  $('title').textContent=settings.rules.title
  $('rules').replaceChildren()
  group($('rules'),settings.rules)
}
function network(event) {
  if(event?.target===$('lan') && $('lan').checked)$('hosted').checked=false
  if(event?.target===$('hosted') && $('hosted').checked)$('lan').checked=false
  $('lanOptions').hidden=!$('lan').checked
  $('lanPort').disabled=!$('lan').checked
  $('remote').hidden=!$('hosted').checked
  $('endpoint').textContent=$('lan').checked?'Private HTTP / '+($('lanAddress').value||'select an interface')+':'+$('lanPort').value:$('hosted').checked?'https://'+$('address').value+':'+$('port').value:'http://127.0.0.1:'+$('local').value
}
async function player(id,op) {
  if(op!=='create'&&!confirm(op+' access for '+id+'?')) return
  const result=await api('/player/'+encodeURIComponent(id)+'/'+op,{})
  $('inviteBox').hidden=!result.invite
  $('invite').value=result.invite||''
  $('pilot').value=''
  data.players=(await api()).players
  players()
  $('message').textContent='Access updated for '+id
}
function players() {
  $('players').replaceChildren()
  for(const id of data.players) {
    const row=add($('players'),'div')
    row.className='row'
    add(row,'b',id)
    add(row,'button','Rotate').onclick=run(()=>player(id,'rotate'))
    if(id!=='solo') add(row,'button','Revoke').onclick=run(()=>player(id,'revoke'))
  }
}
$('create').onclick=run(()=>player($('pilot').value.trim(),'create'))
$('restore').onclick=()=>rules(true)
$('unlock').onclick=run(async()=>{
  key=$('key').value.trim()
  data=await api()
  $('key').value=''
  settings=data.current
  $('hpFields').replaceChildren()
  for(const [id,hp] of Object.entries(data.specialHp)){
    const field=add(add($('hpFields'),'label',id.replaceAll('_',' ').toUpperCase()+' HP'),'input')
    Object.assign(field,{name:id,type:'number',value:hp,min:id==='tunneler'?100:50,max:20000,step:1,required:true})
  }
  $('maxSquadronPngKb').value=settings.maxSquadronPngKb
  $('maxSquadrons').value=settings.maxSquadrons
  $('unitNames').replaceChildren()
  data.squadronNames.forEach((name,i)=>{
    const input=add(add($('unitNames'),'label','Squadron '+(i+1)),'input')
    Object.assign(input,{value:name,minLength:2,maxLength:28,required:true})
  })
  campaignFields()
  $('telemetry').checked=settings.telemetryEnabled
  $('minimumMod').value=settings.minimumClientVersion
  $('interval').value=settings.telemetryMinutes
  networkFields()
})
function campaignFields(){
  $('fields').replaceChildren()
  const c=settings.director
  $('rotate').checked=!!settings.rotateScenarios
  field($('fields'),c,'mode',['singleplayer','multiplayer'])
  field($('fields'),c,'scenario',Object.keys(data.templates),()=>rules(true))
  for(const id of ['campaign','minutes_per_day','grace_minutes','final_minutes','restart_minutes','reclaim','repeat_waves','victory_on_clear','defeat_on_base_loss','defeat_on_exhaustion']) field($('fields'),c,id)
  field($('fields'),c,'timeout_outcome',['discard','failed'])
  field($('fields'),c,'language',data.languages)
  const groups={
    reavers:['reaver_start_percent','reaver_cap_percent','reaver_loss_percent','reaver_win_percent','reaver_pyrrhic_percent','reaver_radius','reaver_cull_percent','reaver_pincer_percent'],
    alerts:['reaver_watch_percent','reaver_high_percent','reaver_critical_percent'],
    generation:['player_supply','early_clear','exfiltration','surface_operations','airstrikes','artillery_support','metal_earn_percent','metal_capacity',...['a','s'].flatMap(rank=>
      ['types','alpha','brute','spitter','tunneler','artillery','fort_laser'].map(type=>rank+'_'+type))],
  }
  for(const [group,names] of Object.entries(groups)){
    $(group).replaceChildren()
    for(const name of names) field($(group),c,name)
  }
}
$('online').onclick=()=>loadPreset(data.online)
$('expanded').onclick=()=>loadPreset(data.expanded)
function loadPreset(preset){
  settings.director={...preset.director,language:settings.director.language}
  settings.rules=structuredClone(preset.rules)
  settings.rotateScenarios=!!preset.rotateScenarios
  $('telemetry').checked=preset.telemetryEnabled
  $('interval').value=preset.telemetryMinutes
  campaignFields()
  rules(false)
  if(preset===data.expanded)$('minimumMod').value=preset.minimumClientVersion
  $('message').textContent=preset.director.campaign+' loaded. Review settings and save to apply.'
}
function networkFields(){
  $('rate').value=settings.requestsPerMinute
  $('local').value=new URL(settings.director.listen).port||80
  $('address').value=settings.address
  $('port').value=settings.port
  $('lan').checked=!!settings.lan
  $('lanAddress').replaceChildren(new Option('Select an interface',''),...data.lanAddresses.map(ip=>new Option(ip,ip)))
  $('lanAddress').value=settings.lanAddress||''
  $('lanPort').value=settings.lanPort||5089
  $('lanPeers').value=settings.lanPeers||''
  $('hosted').checked=settings.hosted
  $('guests').checked=settings.allowGuests
  $('network').oninput=network
  $('cert').textContent=data.certificate?'PFX detected. Save to validate.':'Certificate missing.'
  network()
  players()
  rules(false)
  tab('campaign')
  $('login').hidden=true
  $('dashboard').hidden=false
}
$('save').onclick=run(async()=>{
  const invalid=document.querySelector('#dashboard input:invalid')
  if(invalid) throw Error('Check '+invalid.parentElement.textContent+' before saving.')
  settings.director.listen='http://127.0.0.1:'+$('local').value
  settings.rotateScenarios=$('rotate').checked
  settings.telemetryEnabled=$('telemetry').checked
  settings.minimumClientVersion=$('minimumMod').value.trim()
  settings.telemetryMinutes=Number($('interval').value)
  settings.requestsPerMinute=Number($('rate').value)
  settings.lan=$('lan').checked
  settings.lanAddress=$('lanAddress').value
  settings.lanPort=Number($('lanPort').value)||5089
  settings.lanPeers=$('lanPeers').value.trim()
  settings.hosted=$('hosted').checked
  settings.allowGuests=settings.hosted && $('guests').checked
  settings.address=$('address').value.trim()
  settings.port=Number($('port').value)
  settings.specialHp=Object.fromEntries(Array.from($('hpFields').querySelectorAll('input'),f=>[f.name,Number(f.value)]))
  settings.maxSquadronPngKb=Number($('maxSquadronPngKb').value)
  settings.maxSquadrons=Number($('maxSquadrons').value)
  settings.squadrons=Array.from($('unitNames').querySelectorAll('input'),input=>input.value.trim())
  await api('/save',settings)
  $('message').textContent='Saved. Stop setup and start the director normally.'
})
