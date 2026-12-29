import {axes} from './axes.mjs'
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
