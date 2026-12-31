import {inspectPage} from './pick-scan.mjs'
import {overlay} from './overlay.mjs'
chrome.action.onClicked.addListener(async tab=>{
 const target={tabId:tab.id}
 try{
  const [{result}]=await chrome.scripting.executeScript({target,func:inspectPage})
  await chrome.scripting.executeScript({target,func:overlay,args:[result,chrome.i18n.getUILanguage().startsWith('zh')]})
  await chrome.action.setBadgeText({tabId:tab.id,text:''})
 }catch{await chrome.action.setBadgeText({tabId:tab.id,text:'!'})}
})
