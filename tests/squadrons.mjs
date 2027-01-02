// Run against a Release DLL with the setup port free.
import assert from 'node:assert/strict'
import {spawn} from 'node:child_process'
import {mkdtempSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {resolve,join} from 'node:path'
import {once} from 'node:events'
import {setTimeout as wait} from 'node:timers/promises'

const dir=mkdtempSync(join(tmpdir(),'uf-roster-'))
const origin='http://127.0.0.1:5090'
async function setup(check){
  const p=spawn('dotnet',[resolve(process.argv[2]),'--setup'],{env:{...process.env,UF_STATE:dir}})
  let output=''
  p.stdout.on('data',chunk=>output+=chunk)
  try{
    for(let i=0;i<150 && !output.includes('temporary setup key: ') && p.exitCode===null;i++) await wait(100)
    const key=output.match(/temporary setup key: (\S+)/)?.[1]
    assert.ok(key,'Setup failed to start')
    const headers={Origin:origin,Authorization:'Bearer '+key,'Content-Type':'application/json'}
    // The setup key is printed before Kestrel begins listening.
    const get=async()=>{
      for(let attempt=0;attempt<100;attempt++){
        try{
          const response=await fetch(origin+'/manage',{headers})
          assert.equal(response.status,200)
          return response.json()
        }catch(error){
          if(error.cause?.code!=='ECONNREFUSED'||p.exitCode!==null)throw error
          await wait(100)
        }
      }
      throw Error('Setup did not become ready')
    }
    const save=async current=>(await fetch(origin+'/manage/save',{headers,method:'POST',body:JSON.stringify(current)})).status
    await check(await get(),save)
  }finally{
    if(p.exitCode===null){const done=once(p,'exit');p.kill();await done}
  }
}
try{
  await setup(async({expanded:current,squadronNames,specialHp},save)=>{
    assert.equal(current.rotateScenarios,true)
    assert.equal(current.director.mode,"multiplayer")
    assert.equal(current.director.player_supply,true)
    assert.equal(new Set(squadronNames).size,8)
    assert.deepEqual(specialHp,{aberrant_alpha:130,reaver:400,fort_laser:1600,aberrant_brute:280,artillery:300,spitter:250,tunneler:3600})
    assert.equal(await save({...current,specialHp:{tunneler:0}}),400)
    assert.equal(current.director.reaver_win_percent,0.5)
    assert.equal(current.director.reaver_pyrrhic_percent,0.2)
    assert.equal(await save({...current,director:{...current.director,reaver_high_percent:45}}),400)
    assert.equal(current.director.metal_earn_percent,10)
    assert.equal(current.director.metal_capacity,999)
    for(const invalid of [{metal_capacity:0},{metal_capacity:10000},{metal_earn_percent:0},{metal_earn_percent:101}]){
      assert.equal(await save({...current,director:{...current.director,...invalid}}),400)
    }
    Object.assign(current.director,{metal_capacity:1200,metal_earn_percent:25,reaver_high_percent:22.75,reaver_radius:725,reaver_cull_percent:40,
      reaver_win_percent:0.45,reaver_pyrrhic_percent:0.15,airstrikes:false,s_tunneler:0,surface_operations:true,early_clear:false,exfiltration:false})
    current.specialHp={...specialHp,reaver:525}
    current.squadrons=[...squadronNames]
    current.squadrons[0]=squadronNames[1].toLowerCase()
    assert.equal(await save(current),400)
    current.squadrons[0]='Test Wing'
    assert.equal(await save(current),200)
  })
  await setup(({current,squadronNames})=>{
    assert.equal(current.rotateScenarios,true)
    assert.equal(current.specialHp.reaver,525)
    assert.equal(current.director.reaver_high_percent,22.75)
    assert.equal(current.director.metal_capacity,1200)
    assert.equal(current.director.metal_earn_percent,25)
    assert.equal(current.director.reaver_radius,725)
    assert.equal(current.director.reaver_cull_percent,40)
    assert.equal(current.director.reaver_win_percent,0.45)
    assert.equal(current.director.reaver_pyrrhic_percent,0.15)
    assert.equal(current.director.airstrikes,false)
    assert.equal(current.director.surface_operations,true)
    assert.equal(current.director.early_clear,false)
    assert.equal(current.director.exfiltration,false)
    assert.equal(current.director.s_tunneler,0)
    assert.equal(squadronNames[0],'Test Wing')
  })
  console.log('PASS squadron and mission setup and restart')
}finally{rmSync(dir,{recursive:true,force:true})}
