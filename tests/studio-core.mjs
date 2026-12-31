import {test} from 'node:test'
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync,mkdtempSync} from 'node:fs'
import {join} from 'node:path'
import {createRequire} from 'node:module'
import {analyze,browserPath,sources,runtime,prepare,home,engine} from '../studio/src/review.mjs'
import {pageURL,publicIP} from '../studio/src/brief.mjs'
import {improve} from '../studio/src/assist.mjs'
import {commands,variant} from '../studio/public/commands.mjs'
import {labelsZH} from '../studio/public/rules.mjs'
import {inspectPage} from '../studio/extension/pick-scan.mjs'
import {overlay} from '../studio/extension/overlay.mjs'
import {execFileSync} from 'node:child_process'
const {chromium}=createRequire(import.meta.url)(join(runtime,'playwright-core'))
const tree={'index.html':'<!doctype html><html lang="en"><head><title>Test</title><style>p{background:white;color:#aaa;font-size:8px}</style></head><body><p id="one">Little</p><p id="two">Little</p><script>document.title="Ready"</script><img src="https://example.invalid/missing.png" alt=""></body></html>'}
prepare()
test('63 matching IDs, 24 commands and local JSON/SARIF/GitLab/GitHub modes',()=>{
 const run=(...args)=>{
  try{return execFileSync(engine,['detect','--no-config',...args],{windowsHide:true,encoding:'utf8',env:{...process.env,DO_NOT_TRACK:'1',IMPECCABLE_TELEMETRY:'off',IMPECCABLE_NO_UPDATE_CHECK:'1'}})}
  catch(e){assert.equal(e.status,2);return e.stdout}
 }
 const rows=JSON.parse(run('--list-rules','--json'))
 assert.equal(rows.length,63);assert.deepEqual(rows.map(r=>r.id),Object.keys(labelsZH))
 assert.equal(Object.keys(commands).length,24)
 const path=join(mkdtempSync(join(home,'test-')),'file.html')
 writeFileSync(path,tree['index.html'])
 assert(JSON.parse(run('--json',path)).some(r=>r.antipattern==='low-contrast'))
 assert.equal(JSON.parse(run('--sarif',path)).version,'2.1.0')
 assert(JSON.parse(run('--gitlab',path)).length)
 assert(run('--github',path).includes('::'))
})
test('No private URLs, local references, unsafe files or secrets',()=>{
 for(const x of ['http://example.com','https://127.0.0.1','https://[::1]/','https://example.com/?a=b','https://x.local/','file:///D:/'])assert.throws(()=>pageURL(x))
 for(const x of ['10.1.2.1','0.0.0.0','198.18.2.4','169.254.169.254','127.0.0.1','192.168.0.2'])assert(!publicIP(x))
 for(const x of ['../page.html','CON.md','.env','a/../../b.css','dir/file.exe','AGENTS.md'])assert.throws(()=>sources({[x]:'x'}))
 assert.throws(()=>sources({'a.txt':'password='+'x'.repeat(25)}))
 assert.throws(()=>variant(tree,'index.html','warm','*{color:red}'))
})
test('Real rendering and native workspace changes, with an injected assistant and bounded recheck',async()=>{
 const current=await analyze({tree})
 assert.equal(current.views.length,3);assert(current.critical>=6);assert(current.blocked)
 const x={command:'polish',engine:'codex',confirm:true,rounds:2,shareImages:true}
 let calls=0
 const mock=async(k,p,o)=>{
  assert.equal(o.images.length,3);assert.equal(o.stage,'write');assert.equal(k,'codex')
  const path=join(o.workspace,'index.html')
  const body=readFileSync(path,'utf8')
  const text=++calls===1?body.replace('#aaa','#111'):body.replace('8px','16px')
  writeFileSync(path,text)
  return {summary:'Contrast and type'}
 }
 await assert.rejects(improve(current,{...x,confirm:false},new AbortController().signal,mock))
 assert.equal(calls,0)
 const r=await improve(current,x,new AbortController().signal,mock)
 assert.equal(calls,2);assert.equal(r.result.critical,0);assert.equal(r.history.length,2)
 assert.match(tree['index.html'],/#aaa/)
 for(const engine of ['agy','claude']){
  const review=await improve(current,{...x,engine,command:'critique',rounds:1,shareImages:false},new AbortController().signal,async(k,p,o)=>{
    assert.equal(o.images.length,0);assert.equal(k,engine);return {summary:'Inspect the hierarchy'}
  })
  assert.equal(review.result,current)
 }
 await assert.rejects(improve(current,{...x,rounds:1},new AbortController().signal,async()=>({summary:'No edits'})),/noChange/)
})
test('Browser overlay locates, switches language and detaches in a real page',async()=>{
 const b=await chromium.launch({headless:true,executablePath:browserPath(),chromiumSandbox:true})
 try{
  const p=await b.newPage({offline:true})
  await p.addInitScript(()=>{})
  await p.evaluate(()=>{const old=Element.prototype.attachShadow;Element.prototype.attachShadow=function(opts){const r=old.call(this,opts);globalThis.overlayTest=r;return r}})
  await p.setContent(tree['index.html'])
  const data=await p.evaluate(inspectPage)
  await p.evaluate(overlay,data)
  assert(await p.evaluate(()=>{const root=globalThis.overlayTest;root.querySelector('section button').click();const ok=!root.querySelector('i').hidden;root.querySelectorAll('button')[3].click();const zh=root.querySelector('strong').textContent.includes('小挑');root.querySelector('button').click();return ok&&zh&&!root.host.isConnected}))
 }finally{await b.close()}
})
