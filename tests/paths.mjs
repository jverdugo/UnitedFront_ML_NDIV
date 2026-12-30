import assert from 'node:assert/strict'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import {localPath,child,saveText} from '../Tools/local-paths.mjs'

const dir=fs.mkdtempSync(path.join(os.tmpdir(),'uf-paths-'))
try {
  assert.throws(()=>localPath(path.parse(dir).root))
  for(const bad of ['..','.','../out','a\\b','x:y','/out',''])assert.throws(()=>child(dir,bad))
  const file=child(dir,'chart.json')
  saveText(file,'old')
  saveText(file,'new')
  const link=child(dir,'redirect')
  fs.symlinkSync(dir,link,'junction')
  assert.throws(()=>saveText(path.join(link,'chart.json'),'changed'))
  assert.equal(fs.readFileSync(file,'utf8'),'new')
  console.log('PASS local paths, replacement, traversal and links')
} finally {fs.rmSync(dir,{recursive:true,force:true})}
