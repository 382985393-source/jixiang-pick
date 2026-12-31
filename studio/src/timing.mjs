const minute=60000
export const timeFields=['planTimeout','writeTimeout','repairTimeout','reviewTimeout','maxTimeout']
export function timing(c,stage,round){
 const name=stage==='write'&&round>1?'repair':stage
 const timeout=c[name+'Timeout']??c.timeout
 return {timeout,maximum:c.smartTimeout?Math.max(timeout,c.maxTimeout):timeout}
}

// All elapsed comparisons use the monotonic clock. Liveness and progress are separate signals.
export function watchdog(ms,maximum=ms,initial=0){
 let limit=ms,last=-Infinity,first=null,extensions=0,outputs=0,consumed=0
 const hard=Math.max(ms,Math.min(120*minute,maximum))
 const recent=Math.min(2*minute,ms/2)
 const warning=Math.min(5*minute,ms/2)
 return {
   output(elapsed){
     if(elapsed>=limit)return
     if(first===null)first=elapsed
     if(last!==elapsed)outputs++
     last=elapsed
   },
   get deadline(){return limit},
   inspect(elapsed){
     let extended=false
     if(elapsed>=limit&&elapsed<hard&&limit<hard&&last>consumed&&elapsed-last<=recent&&
         outputs>=2&&last-first>=Math.min(1000,ms/10)){
       const next=Math.min(hard,limit+5*minute)
       if(next>elapsed){limit=next;consumed=last;extensions++;extended=true}
     }
     const expired=elapsed>=limit
     const state=expired?'timeout':first===null?(elapsed>=Math.max(ms*.8,ms-5*minute)?'quiet':'waiting'):
       elapsed-last>=warning?'stalled':'output'
     return {state,extensions,extended,outputs,deadline:initial+limit,
       nextCheck:expired?0:initial+Math.min(limit,elapsed+30000),lastOutput:first===null?0:initial+last}
   }
 }
}

