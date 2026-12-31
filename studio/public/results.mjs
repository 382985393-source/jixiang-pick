// Match the exact selector, rule and screen. A disappearing control is not a verified fix.
const key=i=>i.selector+'\n'+i.rule
const id=i=>i.width+'\n'+key(i)
const collect=r=>r.views.flatMap(v=>v.issues)
export function proposals(review,selector=''){
 if(!review||(review.remote&&!review.canPreview)||!review.entry||review.views.length!==3)return []
 const groups=new Map()
 for(const item of collect(review)){
  if(selector&&selector!==item.selector)continue
  if(!item.adjustment||!item.selector||item.selector.length>=360||!/^[#\w> ():.-]+$/.test(item.selector))continue
  if(!groups.has(key(item)))groups.set(key(item),[])
  groups.get(key(item)).push(item)
 }
 const fixes=[]
 for(const group of groups.values()){
   const first=group[0],v=first.adjustment
   // Skip conflicting styles, hidden variants, ambiguous selectors and incomplete measurements.
   if(!review.views.every(view=>!view.limited&&group.some(i=>i.width===view.width&&i.adjustment===v)&&
     view.elements.some(e=>e.selector===first.selector&&e.checked?.includes(first.rule))))continue
   let css
   if(first.rule==='contrast'&&/^#[0-9a-f]{6}$/i.test(v))css='color: '+v+' !important;'
   if(first.rule==='small'&&v==='14px')css='font-size: 14px !important;'
   if(first.rule==='target'&&v==='32px')css='min-width: 32px !important; min-height: 32px !important;'
   if(first.rule==='tight'&&v==='1.5')css='line-height: 1.5 !important;'
   if(css)fixes.push({...first,css})
 }
 return fixes
}
export const cssFor=fixes=>fixes.map(i=>i.selector+' { '+i.css+' }').join('\n')
export function patchedTree(review,selector=''){
 const fixes=proposals(review,selector)
 if(!fixes.length||!Object.hasOwn(review.tree,review.entry))return null
 const html=review.tree[review.entry]
 const css=cssFor(fixes)
 const patch='<style data-pick-repair>\n'+css+'\n</style>\n'
 const index=html.toLowerCase().lastIndexOf('</head>')
 const end=index>=0?index:html.toLowerCase().lastIndexOf('</body>')
 const next=end<0?html+'\n'+patch:html.slice(0,end)+patch+html.slice(end)
 return {...review.tree,[review.entry]:next}
}
export function comparison(before,after){
 if(!before||!after||before===after)return null
 const previous=new Map(collect(before).map(i=>[id(i),i]))
 const now=new Map(collect(after).map(i=>[id(i),i]))
 const fixed=[],added=[],unverified=[],remaining=[]
 for(const [k,i] of previous){
  if(now.has(k)){remaining.push(now.get(k));continue}
  const view=after.views.find(v=>v.width===i.width)
  const tested=view&&!view.limited&&view.elements.some(el=>el.selector===i.selector&&el.checked?.includes(i.rule))
  ;(tested?fixed:unverified).push(i)
 }
 for(const [k,i] of now)if(!previous.has(k))added.push(i)
 const worse=[...added.filter(i=>i.severe),...remaining.filter(i=>i.severe&&!previous.get(id(i))?.severe)]
 return {fixed,added,unverified,remaining,worse}
}
export function uniqueCount(rows){return new Set(rows.map(key)).size}
export function groupIssues(rows){
 const map=new Map()
 for(const row of rows){
  let group=map.get(key(row))
  if(!group){group={...row,widths:[],values:[]};map.set(key(row),group)}
  group.severe||=row.severe
  group.widths.push(row.width)
  if(row.value&&!group.values.includes(row.value))group.values.push(row.value)
 }
 return [...map.values()]
}

