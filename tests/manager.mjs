import {localPath,child} from '../Tools/local-paths.mjs'
import {readFileSync,readdirSync} from 'node:fs'
import assert from 'node:assert/strict'
const root=localPath(process.argv[2])
const read=(...parts)=>readFileSync(child(root,...parts),'utf8')
assert.deepEqual(readdirSync(root).sort(),['INSTALL.txt','UnitedFront','mods','override.cfg'])
const cfg=read('override.cfg').replaceAll('\r\n','\n').trimEnd()
assert.equal(cfg,'[autoload]\nUnitedFrontUI="res://UnitedFront/UI.gd"\nUnitedFront="res://UnitedFront/UnitedFront.gd"')
const scripts=readdirSync(child(root,'UnitedFront')).filter(n=>n.endsWith('.gd')).sort()
const refs=[...cfg.matchAll(/res:\/\/UnitedFront\/(\w+\.gd)"/g)].map(m=>m[1])
for(const script of scripts){
 const code=read('UnitedFront',script)
 if(/^const DIR\s*=\s*"res:\/\/UnitedFront\/"/m.test(code)){
  for(const m of code.matchAll(/load\(DIR\s*\+\s*"(\w+\.gd)"\)/g))refs.push(m[1])
 }
 for(const m of code.matchAll(/load\("res:\/\/UnitedFront\/(\w+\.gd)"\)/g))refs.push(m[1])
}
assert.deepEqual([...new Set(refs)].sort(),scripts)
const mod=(...p)=>JSON.parse(read('mods','united_front',...p))
const meta=mod('mod.json')
assert.equal(meta.game_version,'0.8')
assert.equal(meta.version,read('UnitedFront','VERSION').trim())
assert.equal(meta.version,mod('data','united_front','active.json').version)
for(const {id} of meta.settings)mod('options',id,'assets','united_front',id+'.json')
console.log('PASS manager layout, autoload order,',scripts.length,'scripts and companion settings')
