import {axes,linkAxes} from './axes.mjs'
import assert from 'node:assert/strict'
import {network} from './network.mjs'
import {probe} from './probe.mjs'
import {compile,evidence} from './evidence.mjs'
const surface=Array.from({length:401},()=>Array.from({length:802},(_,i)=>i%2?0:100))
const raw={center:[0,0],step:10,kinds:['grass'],surface,bounds:[]}
const graph=network(raw,'south')
assert.equal(graph.lines.length,3)
assert.equal(graph.corridors.length,3)
assert.equal(network({...raw,bounds:[[-2000,320,2000,330]]},'south').lines.length,0)
const m=probe({zone:'flat',base:'test',front:{safe_side:'south'}},graph.corridors)
const events=m.changes.events.map(({id})=>({id,at_s:[id.startsWith('mid')?50:id.startsWith('arrive')?100:2]}))
const report={zone:m.zone,base:m.base,title:m.title,seed:m.seed,events}
assert.throws(()=>evidence(m,{...report,seed:0}))
const chart=()=>compile({side:'south',warnings:[],operations:[{status:'observed',base:m.base,results:evidence(m,report)}]})
assert.equal(chart().lanes.length,2)
events.find(e=>e.id==='mid0').at_s=[]
events.find(e=>e.id==='arrive1').at_s=[190]
assert.equal(chart().lanes.length,0)
console.log('PASS navigation, blocked supply, identity, truck exclusion, midpoint and timeout')
const pads=[[-7000,3200],[-5000,500],[-4000,-1500],[-3000,-3500]]
const plain={center:[0,0],pads,bounds:[]}
assert.equal(axes(plain,'south').length,1)
assert.equal(axes({...plain,bounds:[[-6890,3190,-6880,3210]]},'south').length,0)
console.log('PASS flight frontage obstacle check')

const leg=x=>({start:[x,3200],screen:[x,400],ridge:[x,-1700],gate:[x,-3500]})
const linked=linkAxes([leg(0),leg(2400),leg(11200)])
assert.deepEqual(linked.map(a=>a.alternate),[1,0,undefined])
assert.equal(linkAxes([leg(0),leg(100)])[0].alternate,undefined)
console.log('PASS surveyed cross-front links and distance exclusions')

import {corridors,roads,tactical} from './tactical.mjs'
import {assess} from './assess.mjs'
const flat={...raw,lanes:[]}
const lanes=corridors(flat,'south')
assert.equal(lanes.length,3)
assert.ok(lanes.every(c=>c.route.length<=8&&c.clearance>=50&&c.seconds>=100))
assert.equal(corridors({...flat,bounds:[[-2200,-250,2200,-230,1,100]]},'south').length,0)
assert.equal(roads([[0,0,150,0],[150,0,200,10],[150,0,150,100]])[0].junctions,1)
const wide=Array.from({length:481},()=>Array.from({length:962},(_,i)=>i%2?0:100))
const axis=leg(0),atlas={axes:[axis],sites:{},center:[0,0]}
const survey={...flat,wide,wide_step:50,pads:Object.values(axis)}
assert.equal(tactical(survey,atlas,'south').sectors[0].view,true)
const obstacle=tactical({...survey,bounds:[[-60,-800,60,-600,1,60]]},atlas,'south')
assert.equal(obstacle.sectors[0].view,false)
assert.equal(obstacle.sectors[0].clear,false)
assert.equal(tactical({...survey,pads:[]},atlas,'south').sectors[0].usable,false)
const mission={title:'check',seed:42,base:'map',zone:'test',grade:'B',changes:{director:{sets:{alpha:{waves:2,size:100}}},events:[{id:'contact',do:[['say','cp_op_hold_line']]}]}}
const flight={...mission,ran_s:100,events:[{id:'contact',fired:1}],waves:[],flight:{swamped_s:[90]}}
assert.throws(()=>assess(mission,{...flight,seed:1}))
assert.equal(assess(mission,flight).blocked.length,1)
assert.equal(assess(mission,{...flight,waves:[{set:'alpha',beta:97}]}).custom,97)
console.log('PASS terrain visibility, blocked approaches, roads, staging pads and simulation evidence')

mission.changes.director.sets.alpha.first=101
assert.equal(assess(mission,flight).blocked.length,0)
console.log('PASS deferred launches excluded from stalled formations')
