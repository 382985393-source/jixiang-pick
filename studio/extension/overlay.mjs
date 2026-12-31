export function overlay(data,zh){
 const old=globalThis.__pickOverlay
 if(old?.host?.isConnected)old.close()
 const host=document.createElement('div')
 host.style.cssText='all:initial!important;position:fixed!important;z-index:2147483647!important;top:0!important;left:0!important;display:block!important'
 const shadow=host.attachShadow({mode:'closed'})
 const css=document.createElement('style')
 css.textContent='*{box-sizing:border-box;font:14px/1.5 system-ui,sans-serif;color:#193633}aside{position:fixed;right:10px;top:10px;background:white;width:min(350px,92vw);max-height:80vh;overflow:auto;padding:14px;border:1px solid #9bbab0;border-radius:8px;box-shadow:0 8px 36px #1d2e2826}button{cursor:pointer;color:#006553;text-align:left;padding:8px;background:white;border:1px solid #c8dbd6;border-radius:5px;margin:2px;overflow-wrap:anywhere}button:focus-visible{outline:2px solid #006553}button:hover{background:#ebf8f3}strong{display:block;font-weight:700;font-size:16px;margin-bottom:8px}section button{width:100%;border:none;border-bottom:1px solid #c8dbd6}i{position:fixed;pointer-events:none;border:3px solid #006553;background:#07887017}'
 const panel=document.createElement('aside'),mark=document.createElement('i')
 mark.hidden=true
 shadow.append(css,mark,panel);document.documentElement.append(host)
 let selected=null
 function position(){
  if(!selected?.isConnected)return
  const b=selected.getBoundingClientRect()
  Object.assign(mark.style,{left:b.x+'px',top:b.y+'px',width:b.width+'px',height:b.height+'px'})
 }
 function close(){
  host.remove();removeEventListener('scroll',position,true);removeEventListener('resize',position)
  delete globalThis.__pickOverlay
 }
 globalThis.__pickOverlay={host,close}
 addEventListener('scroll',position,true);addEventListener('resize',position)
 function draw(){
  const t=(a,b)=>zh?a:b
  const title=document.createElement('strong')
  title.textContent=t('小挑 · ','Pick · ')+data.width+' px · '+data.total+t(' 项',data.total===1?' issue':' issues')+(data.limited?t(' · 未完整',' · Partial'):'')
  panel.replaceChildren(title)
  function button(root,label,fn){
   const b=document.createElement('button');b.type='button';b.textContent=label;b.onclick=fn;root.append(b)
  }
  button(panel,t('关闭','Close'),close)
  button(panel,t('换边','Move'),()=>{panel.style.left=panel.style.left?'':'10px';panel.style.right=panel.style.left?'auto':'10px'})
  button(panel,t('导出','Export'),()=>{
   const a=document.createElement('a')
   a.href=URL.createObjectURL(new Blob([JSON.stringify({width:data.width,total:data.total,limited:data.limited,issues:data.issues},null,2)],{type:'application/json'}))
   a.download='Pick-review.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),5000)
  })
  button(panel,t('English','中文'),()=>{zh=!zh;draw()})
  const list=document.createElement('section'),credit=document.createElement('small')
  credit.textContent='© 2026 Jixiang UI Review Contributors · '+t('社区许可 1.0','Community License 1.0')
  panel.append(list,credit)
  data.issues.forEach((i,n)=>button(list,(n+1)+'. '+(zh?i.zh:i.en)+' '+i.value+' · '+i.selector,()=>{
   try{selected=document.querySelector(i.selector)}catch{selected=null}
   mark.hidden=!selected
   if(selected){selected.scrollIntoView({block:'center',behavior:'instant'});position()}
  }))
 }
 draw()
}
