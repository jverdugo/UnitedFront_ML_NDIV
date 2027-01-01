// An AI flight is a diagnostic, never evidence of human difficulty or completion.
export function assess(op,report){
 for(const key of ['base','zone','seed','title','grade'])if(op[key]!==report[key])throw Error('Mismatched flight '+key)
 if(!Array.isArray(report.events)||!Array.isArray(report.waves)||!Number.isFinite(report.ran_s))throw Error('Incomplete simulation')
 const events=new Map(report.events.map(e=>[e.id,e]))
 const waiting=[],blocked=[],skipped=[]
 for(const e of op.changes.events){
  const observed=events.get(e.id)
  if(observed?.fired>0)continue
  if(e.after?.some(parent=>!events.get(parent)?.fired)){skipped.push(e.id);continue}
  waiting.push({id:e.id,reason:observed?.waiting_for??'unobserved'})
 }
 const entries=new Map()
 for(const [key,group] of Object.entries(op.changes.director?.sets??{})){
  const sent=report.waves.filter(w=>w.set===key)
  const activations=op.changes.events.filter(e=>e.do.some(a=>a[0]==='waves'&&a[1]===key&&a[2]==='on'))
   .flatMap(e=>events.get(e.id)?.at_s??[])
  if(group.start!==false)activations.push(Math.max(0,report.fight_starts_s??0))
  const triggered=activations.length>0
  const due=triggered?Math.min(...activations)+(group.first??20):null
  const record=report.wave_sets?.[key]
  const count=record?.sent??sent.length
  const actual=sent.reduce((total,w)=>total+w.beta,0)
  entries.set(key,{triggered,due,count,actual,scheduled:group.size*group.waves,first:sent[0]?.t??null})
  if(triggered&&!count&&due+5<=report.ran_s)blocked.push({key,reason:record?.held_by||'no launch observed'})
 }
 const swamped=report.flight?.swamped_s?.length??0
 const lost=report.flight?.lost??null
 const flags=[]
 if(!events.get('contact')?.fired)flags.push('no contact')
 if(blocked.length)flags.push('check spawn clearance, timing and population cap')
 if(waiting.some(e=>['scouted','surveyed','secured','rescued'].includes(e.id)))flags.push('optional route needs pilot test')
 if(swamped||report.ended==='lost')flags.push('review pressure')
 if(report.notes?.some(line=>/no rounds|no propellant/i.test(line)))flags.push('review field resupply')
 const sets=Object.fromEntries(entries)
 const custom=Object.values(sets).reduce((sum,set)=>sum+set.actual,0)
 const native=report.waves.filter(w=>w.set==='mission').reduce((total,w)=>total+w.beta,0)
 return {partial:report.ended==='stopped',title:op.title,seed:op.seed,seconds:report.ran_s,ended:report.ended,playersReported:report.players,
  swamped,lost,custom,native,sets,waiting,skipped,blocked,flags,notes:report.notes}
}
