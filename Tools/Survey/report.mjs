import fs from 'node:fs'
import {localPath,saveText} from '../local-paths.mjs'
const input=localPath(process.argv[2]),dest=localPath(process.argv[3])
if(!dest.endsWith('.html'))throw Error('Choose an HTML destination')
const charts=JSON.parse(fs.readFileSync(input,'utf8'))
if(!Object.keys(charts).length)throw Error('No charts')
const html=`<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>United Front · Terrain review</title><style>
*{box-sizing:border-box}body{margin:0;background:#0c171c;color:#e5edee;font:15px/1.5 system-ui,sans-serif}main{max-width:1280px;margin:auto;padding:24px}h1{font-size:29px;letter-spacing:-1px;margin:4px 0 15px}small,h3{font:bold 12px monospace;letter-spacing:1.8px;color:#82d6c1;text-transform:uppercase}header,.tools{display:flex;align-items:center;justify-content:space-between;gap:15px;flex-wrap:wrap}select,button{background:#1a3039;border:1px solid #46606b;color:inherit;padding:9px;font:inherit;border-radius:5px}select{min-width:175px}button:hover{cursor:pointer;background:#23505c}article{display:grid;grid-template-columns:minmax(0,1fr) 335px;gap:21px}svg{background:#101f27;border:1px solid #31444d;width:100%;display:block;margin:14px 0 10px}aside{padding:18px;background:#12242c}h2{font-size:22px;margin:0 0 5px}h3{margin:22px 0 10px}p{color:#b0c4cd;margin:6px 0 14px}dl{display:grid;grid-template-columns:1fr auto;gap:6px;margin:10px 0}dd{margin:0;text-align:right;color:#f7cb81;font-variant-numeric:tabular-nums}label{font-size:14px}input{accent-color:#73d9c2}footer{color:#9bb3bd;font-size:13px}.tools{justify-content:flex-start}.legend{display:flex;gap:16px;flex-wrap:wrap;font-size:13px;color:#c9d2d6}i{display:inline-block;width:16px;height:3px;vertical-align:middle;margin-right:5px}@media(max-width:800px){article{grid-template-columns:1fr}main{padding:14px}aside{padding:13px}}
</style><main><header><div><small>United Front / Survey</small><h1>Terrain and approach review</h1></div><div class="tools"><label>Zone <select id="zone"></select></label><label>Flight <select id="axis" style="min-width:60px"></select></label></div></header>
<article><section><div class="tools"><label><input id="waves" type="checkbox" checked> Wave approaches</label><label><input id="reserves" type="checkbox" checked> Reserve routes</label><label><input id="roads" type="checkbox"> Junctions</label><button id="zoom">Inspect center</button></div><svg viewBox="0 0 800 640" aria-label="Surveyed tactical locations, north up" id="map"></svg>
<div class="legend"><span><i style="background:#75e4c8"></i>Selected flight</span><span><i style="background:#f99d85"></i>Candidate wave</span><span><i style="background:#f6d38b"></i>Reserve</span><span><i style="background:#eda7ee"></i>Observed spawn</span></div></section>
<aside><small id="mode"></small><h2 id="heading"></h2><p id="totals"></p><h3>Selected flight</h3><dl id="flight"></dl><h3>Ridge surroundings</h3><dl id="ground"></dl><h3>Reserve approaches</h3><div id="routes"></div><footer>Terrain estimates use a 50 m grid. Reserve paths use a 10 m grid. An observed spawn confirms deployment only. Junctions are sampled from the five longest road networks.</footer></aside></article>
<p>North is up. Coordinates are meters east and south of the map origin. This schematic shows candidate paths across the zone. An individual mission uses a subset of them.</p></main>
<script>
const charts=${JSON.stringify(charts).replaceAll('<','\\u003c')}
const el=id=>document.getElementById(id),zone=el('zone'),axis=el('axis'),svg=el('map')
for(const k of Object.keys(charts).sort())zone.add(new Option(k.replaceAll('_',' '),k))
zone.value=charts.asagiri?'asagiri':zone.options[0].value
let close=false
function render(){
 const c=charts[zone.value],a=c.sectors[+axis.value]
 const places=[c.center,...c.sectors.flatMap(s=>[s.gate,s.ridge,s.screen,s.start]),...c.corridors.flatMap(r=>[r.at,...r.route])]
 const xs=places.map(p=>p[0]),zs=places.map(p=>p[1]),lo=Math.min,hi=Math.max
 const [x,z]=close?c.center:[(lo(...xs)+hi(...xs))/2,(lo(...zs)+hi(...zs))/2]
 const scale=close?.14:lo(660/(hi(...xs)-lo(...xs)),510/(hi(...zs)-lo(...zs)))
 const project=p=>[400+(p[0]-x)*scale,320+(p[1]-z)*scale]
 svg.replaceChildren()
 function draw(name,props,text){
  const e=document.createElementNS('http://www.w3.org/2000/svg',name)
  for(const k in props)e.setAttribute(k,props[k])
  if(text)e.textContent=text
  svg.append(e);return e
 }
 function line(points,color,width=1,opacity=1){return draw('polyline',{points:points.map(p=>project(p).join(',')).join(' '),stroke:color,'stroke-width':width,fill:'none',opacity})}
 function dot(p,color,r=4,label=''){
  const [cx,cy]=project(p)
  const e=draw('circle',{cx,cy,r,fill:color,stroke:'#102028','stroke-width':1})
  const title=document.createElementNS('http://www.w3.org/2000/svg','title');title.textContent=label+' ['+p.join(', ')+']';e.append(title)
  if(label)draw('text',{x:cx+9,y:cy-8,fill:color,'font-size':14,stroke:'#102028','stroke-width':4,'paint-order':'stroke'},label)
 }
 const step=close?500:1000
 for(let j=-24000;j<=24000;j+=step){line([[j,-24000],[j,24000]],'#223640');line([[-24000,j],[24000,j]],'#223640')}
 if(el('waves').checked)for(const p of c.paths)line([p.from,p.to],'#f99d85',1,.11)
 if(el('roads').checked)for(const part of c.roads)for(const p of part.sites)dot(p,'#b2c6e6',3)
 for(const s of c.sectors)if(s!==a)line([s.start,s.screen,s.ridge,s.gate],'#597582',1.6)
 line([a.start,a.screen,a.ridge,a.gate],'#75e4c8',3)
 if(el('reserves').checked)c.corridors.forEach((r,i)=>{line([r.at,...r.route],'#f6d38b',3);dot(r.at,'#f6d38b',5,'R'+(i+1))})
 for(const p of c.paths.filter(p=>p.observed)){line([p.from,p.to],'#eda7ee',2);dot(p.from,'#eda7ee',8)}
 dot(c.center,'#fff',6,'Center')
 for(const k of ['start','screen','ridge','gate'])dot(a[k],'#75e4c8',6,k.toUpperCase())
 draw('text',{x:22,y:31,fill:'#d7e5ed','font-size':16},'↑ N')
 draw('line',{x1:24,x2:24+scale*1000,y1:608,y2:608,stroke:'white','stroke-width':3})
 draw('text',{x:24,y:599,fill:'white','font-size':14},'1 km')
 el('mode').textContent=c.orientation==='sheet'?'Sheet orientation':'Axis orientation'
 el('heading').textContent=zone.value.toUpperCase().replaceAll('_',' ')
 el('totals').textContent=c.sectors.length+' flight axes · '+c.paths.length+' candidate lines · '+c.paths.filter(p=>p.observed).length+' observed'
 function rows(id,items){el(id).replaceChildren();for(const [k,v] of items)for(const [tag,t] of [['dt',k],['dd',v]]){let e=document.createElement(tag);e.textContent=t;el(id).append(e)}}
 rows('flight',[['Start',a.start.join(', ')],['Route length',(a.metres/1000).toFixed(1)+' km'],['Gate bearing',a.bearing+'°'],['Pad screen',a.usable?'Passed':'Review'],['Sight to screen',a.view?'Open':'Masked']])
 rows('ground',[['Class',a.terrain.type],['Elevation',a.terrain.height+' m'],['Local grade',a.terrain.grade+'%'],['Open samples',a.terrain.open+'%'],['Building footprints',a.terrain.buildings]])
 el('routes').replaceChildren()
 for(const [i,r] of c.corridors.entries()){const p=document.createElement('p');p.textContent='R'+(i+1)+' · '+r.metres+' m · ≈ '+r.seconds+' s · '+r.route.length+' points';el('routes').append(p)}
 if(!c.corridors.length)el('routes').textContent='No screened reserve route. Retain original placement.'
}
function change(){axis.replaceChildren();charts[zone.value].sectors.forEach((_,i)=>axis.add(new Option(i+1,i)));render()}
zone.onchange=change;axis.onchange=render
for(const box of document.querySelectorAll('input'))box.onchange=render
el('zoom').onclick=()=>{close=!close;el('zoom').textContent=close?'Show zone':'Inspect center';render()}
change()
</script></html>`
saveText(dest,html)
