import {StringDecoder} from 'node:string_decoder'
import {Issue} from './base.mjs'

// Parse transport events only. Never persist raw events, diagnostic messages or private output.
export function codexEvents(progress,classify,usage,toolActivity){
 const decoder=new StringDecoder('utf8')
 let pending='',last='',failure='',invalid=false,done=false,failed=false
 const seen=new Set()
 const consume=row=>{
   if(!row.trim())return
   let e
   try{e=JSON.parse(row)}catch{invalid=true;return}
   if(!e||typeof e.type!=='string'){invalid=true;return}
   if(e.type==='turn.failed'||e.type==='error'){
     const code=classify(String(e.error?.message||e.message||'').slice(0,2000))
     if(e.type==='turn.failed'){failed=true;failure=code==='toolerror'?failure||code:code}
     else if(!done&&code!=='toolerror')failure=code
     return
   }
   if(e.type==='turn.completed'){
     if(done||failed||!last)invalid=true
     if(!done&&!failed)usage?.(e.usage)
     done=true;if(!failed)failure=''
     return
   }
   if(toolActivity&&!done&&!failed&&e.type==='item.completed'&&['command_execution','file_change'].includes(e.item?.type)){
     if(e.item.id&&seen.has(e.item.id))return
     if(e.item.id)seen.add(e.item.id)
     progress()
     toolActivity(e.item.type==='file_change'?'edits':'commands')
     return
   }
   if(e.type==='item.completed'&&e.item?.type==='agent_message'){
     if(done||typeof e.item.text!=='string'||!e.item.text.trim()){invalid=true;return}
     if(e.item.id&&seen.has(e.item.id))return
     if(e.item.id)seen.add(e.item.id)
     if(e.item.text!==last)progress()
     last=e.item.text
   }
 }
 function feed(value){
   pending+=value
   let i
   while((i=pending.indexOf('\n'))>=0){consume(pending.slice(0,i));pending=pending.slice(i+1)}
 }
 return {
   push(chunk){feed(decoder.write(chunk))},
   get complete(){return done&&!invalid&&!failure&&!!last&&!pending.trim()},
   result(exitCode){
     feed(decoder.end()+'\n')
     if(failure)throw new Issue(failure)
     if(!this.complete||exitCode!==0)throw new Issue('toolerror')
     return last
   }
 }
}
