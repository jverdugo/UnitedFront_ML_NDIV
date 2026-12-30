// Operator-selected local roots. Do not traverse links, drive-relative paths or alternate streams.
import path from 'node:path'
import fs from 'node:fs'

export function localPath(input) {
  if(typeof input!=='string'||!input.trim()||/[\x00-\x1f]|^[\\/]{2}|^[A-Za-z]:[^\\/]/.test(input))throw Error('Expected a local path')
  const full=path.resolve(input)
  const root=path.parse(full).root
  if(full===root||!full.startsWith(root)||full.slice(root.length).includes(':'))throw Error('Select a directory below the filesystem root')
  for(let p=full;p!==root;p=path.dirname(p)){
    if(fs.lstatSync(p,{throwIfNoEntry:false})?.isSymbolicLink())throw Error('Linked paths are not supported')
  }
  return full
}

export function child(root,...names) {
  const prefix=path.resolve(root)+path.sep
  for(const name of names){
    if(!name||name==='.'||name==='..'||/[\\/:\x00-\x1f]/.test(name))throw Error('Invalid path component')
  }
  const file=localPath(path.resolve(root,...names))
  if(!file.startsWith(prefix))throw Error('Path outside selected directory')
  return file
}

import {randomUUID} from 'node:crypto'
export function saveText(file,text) {
  const target=localPath(file)
  const temp=child(path.dirname(target),randomUUID()+'.tmp')
  const fd=fs.openSync(temp,'wx',0o600)
  try {
    try {fs.writeFileSync(fd,text)} finally {fs.closeSync(fd)}
    fs.renameSync(temp,target)
  } finally {fs.rmSync(temp,{force:true})}
}
