import {test} from 'node:test'
import assert from 'node:assert/strict'
import {publicPage} from '../studio/src/public-page.mjs'
import {analyze,render,prepare,reviewTree,trialFix} from '../studio/src/review.mjs'
import {comparison,proposals,patchedTree,uniqueCount,groupIssues} from '../studio/public/results.mjs'
import {reportHTML} from '../studio/src/report.mjs'
import {Issue} from '../studio/src/base.mjs'
prepare()
const base='https://public.example.org/'
const resolve=async()=>[{address:'192.1.2.3'}]
const page=text=>({type:'text/html',body:Buffer.from(text)})
test('Pinned HTTPS with redirects, address fallback and no private hops',async()=>{
 const hits=[]
 const remote=await publicPage(base,{resolve:async()=>[{address:'192.1.2.3'},{address:'192.1.2.4'}],fetchPinned:async(url,ip)=>{
   hits.push([url.pathname,ip])
   if(ip.endsWith('.3'))throw Object.assign(Error(),{code:'ETIMEDOUT'})
   if(url.pathname==='/')return {location:'/new'}
   return page('OK')
 }})
 assert.equal(remote.tree['index.html'],'OK');assert.equal(remote.redirects,1)
 assert.equal(hits.length,4)
 for(const location of ['/','http://site.example.com','https://localhost/','https://127.0.0.1/','https://other.example.org/?secret=code']){
   await assert.rejects(publicPage(base,{resolve,fetchPinned:async()=>({location})}),/redirect/)
 }
 let count=0
 await assert.rejects(publicPage(base,{resolve:async h=>h==='public.example.org'?resolve():[{address:'192.168.1.1'}],
   fetchPinned:async()=>{count++;return {location:'https://internal.example.org/'}}}),/badURL/)
 assert.equal(count,1)
})
test('Failures are classified without propagating raw responses',async()=>{
 await assert.rejects(publicPage(base,{resolve:async()=>{throw Error('diagnostic')}}),e=>e.message==='dns')
 for(const code of ['denied','notFound','tooBig','siteTimeout']){
  await assert.rejects(publicPage(base,{resolve,fetchPinned:async()=>{throw new Issue(code)}}),e=>e.message===code)
 }
 await assert.rejects(publicPage(base,{resolve,fetchPinned:async()=>({type:'image/jpeg'})}),/notHTML/)
 await assert.rejects(analyze({url:base,dynamic:true}),/confirm/)
 const a=new AbortController();a.abort()
 await assert.rejects(analyze({tree:{'x.html':'hi'}},a.signal),/stopped/)
})
test('Isolated script execution is opt-in, loads supported resources, blocks POST, cross-origin and live routes',async()=>{
 const loaded=[]
 const html='<html lang="en"><title>Test</title><body><p id="static">Hello</p><script src="/app.js"></script><script src="https://other.example.org/test.js"></script></body></html>'
 const code="const el=document.createElement('button');el.id='dynamic';el.textContent='Go';document.body.append(el);fetch('/post.json',{method:'POST'}).catch(()=>{});fetch('/api').catch(()=>{});fetch('/ok.json').then(r=>r.json()).then(()=>{el.id='ready'})"
 const deps={resolve,fetchPinned:async(u,ip)=>{
  assert.equal(ip,'192.1.2.3')
  loaded.push(u.href)
  if(u.pathname==='/')return page(html)
  return u.pathname==='/ok.json'?{type:'application/json',body:Buffer.from('{}')}:{type:'text/javascript',body:Buffer.from(code)}
 }}
 for(const dynamic of [false,true]){
   const remote=await publicPage(base,{...deps,dynamic})
   const r=await render(remote.tree,'index.html',remote)
   assert.equal(r.views.length,3)
   for(const v of r.views)assert.equal(v.elements.some(e=>e.selector==='#ready'),dynamic)
   if(!dynamic)assert.deepEqual(loaded,[base])
 }
 assert.deepEqual(loaded,[base,base,base+'app.js',base+'ok.json'])
})
test('Apply measured changes, verify every width on a tall page, and never count missing controls as fixed',async()=>{
 const html='<html lang="en"><head><title>Test</title><style>body{background:white}p{font-size:8px;color:#aaa}button{width:18px;height:18px}article{margin-top:1600px;background:#101010}#dark{color:#333;font-size:16px}</style></head><body><p id="light">Low</p><button id="action">A</button><article><p id="dark">Dark</p></article></body></html>'
 const before=await analyze({tree:{'index.html':html}})
 assert.equal(proposals(before).length,4)
 assert.equal(proposals(before,'#light').length,2)
 assert(!proposals({...before,remote:true}).length)
 const tree=patchedTree(before)
 assert.equal(before.tree['index.html'],html)
 assert(!tree['index.html'].includes('* {'))
 const after=await analyze({tree})
 const delta=comparison(before,after)
 assert.equal(uniqueCount(delta.fixed),4)
 assert.equal(delta.fixed.length,12)
 assert(!delta.worse.length)
 for(const v of after.views){
   assert(v.height>1600)
   assert.equal(Buffer.from(v.image,'base64').readUInt32BE(20),Math.ceil(1.5*v.height))
 }
 const unknown=comparison(before,{...after,views:after.views.map(v=>({...v,elements:[]}))})
 assert.equal(unknown.fixed.length,0)
 assert.equal(unknown.unverified.length,12)
 const reverse=comparison(after,before)
 assert(reverse.worse.length>0)
 assert.equal(groupIssues(delta.fixed)[0].widths.length,3)
 const report=reportHTML(after,before,'zh',false)
 assert.match(report,/重测通过 · 4/)
 assert(!report.includes('base64,')&&!report.includes('<script'))
 const withImages=reportHTML(after,before,'en',true)
 assert.equal(withImages.match(/data:image\/png;base64,/g).length,6)
 assert.match(withImages,/Verified fixes · 4/)
})
test('Conflicting fixes, unsafe selectors, missing evidence and extra markup stay out of automatic edits',()=>{
 const sample={entry:'a.html',tree:{'a.html':'<title>OK</title>'},detector:{issues:[],total:0},views:[360,768,1280].map(width=>({width,elements:[{selector:'#p',checked:['contrast']}],issues:[{width,selector:'#p',rule:'contrast',adjustment:'#121212'}]}))}
 assert.equal(proposals(sample).length,1)
 sample.views[0].issues[0].adjustment='#eeeeee'
 assert.equal(patchedTree(sample),null)
 for(const v of sample.views){v.issues[0].adjustment='#ab0000';v.issues[0].selector='</style><script>'}
 assert.equal(proposals(sample).length,0)
 assert(!reportHTML(sample,null,'en',false).includes('</style><script>'))
})
test('Website CSS preview uses only cached resources and exposes neither site code nor private data',async()=>{
 let network=0
 const text='<html lang="en"><head><title>Test</title><link rel="stylesheet" href="/style.css"></head><body><p id="target">private-text-fixture</p></body></html>'
 const remote=await publicPage(base,{resolve,fetchPinned:async u=>{
  network++
  return u.pathname==='/'?page(text):{type:'text/css',body:Buffer.from('#target { color: #aaaaaa; background-color: white; font-size: 10px; }')}
 }})
 const snapshot=await reviewTree({},remote)
 const reads=network
 assert.equal(snapshot.canPreview,true)
 assert.equal(reads,2)
 assert.equal(proposals(snapshot).length,2)
 const next=await trialFix(snapshot,'#target')
 assert.equal(network,reads)
 assert(next.hasPatch)
 assert(!next.critical)
 assert.equal(uniqueCount(comparison(snapshot,next).fixed),2)
 assert.equal(Object.keys(next.tree).length,0)
 assert(!JSON.stringify(snapshot).includes('private-text-fixture'))
 assert(!JSON.stringify(next).includes('private-text-fixture'))
 assert(!JSON.stringify(next).includes('!important;'))
 assert(next.css.includes('#target { color:'))
 assert(!next.css.includes('private-text-fixture'))
 await assert.rejects(trialFix(snapshot,'#invalid'),/noChange/)
})
