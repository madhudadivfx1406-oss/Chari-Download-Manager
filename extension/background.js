const HOST = "com.chari.download_manager";
const valid = (u) => { try {const a=new URL(u);return ["http:","https:"].includes(a.protocol)&&!a.username&&!a.password&&u.length<=8192&&!/\.(m3u8|mpd)$/i.test(a.pathname);} catch{return false;} };
const isMagnet = u => typeof u==="string" && u.length<=8192 && !/[\x00-\x1f\x7f"#]/.test(u) && /^magnet:\?/i.test(u) && /(?:\?|&)xt=urn(?::|%3a)btih(?::|%3a)(?:[a-f0-9]{40}|[A-Z2-7]{32})(?:&|$)/i.test(u);
const torrentFile = item => /\.torrent$/i.test(item.filename||"") || /^application\/x-bittorrent(?:;|$)/i.test(item.mime||"") || [item.url,item.finalUrl].some(u=>{try{return /\.torrent$/i.test(new URL(u).pathname)}catch{return false}});
async function send(url,name="") {
 if(isMagnet(url)){try{return await chrome.runtime.sendNativeMessage(HOST,{action:"torrent",url});}catch(e){return {ok:false,error:String(e.message||e)};}}
 if(!valid(url)) return {ok:false,error:"Only direct HTTP(S) files are supported."};
 try { return await chrome.runtime.sendNativeMessage(HOST,{action:"download",url,name:String(name||"").slice(0,200)}); }
 catch(e){return {ok:false,error:String(e.message||e)};}
}
chrome.runtime.onInstalled.addListener(async()=>{chrome.runtime.sendNativeMessage(HOST,{action:'ping'}).catch(()=>{});await chrome.contextMenus.removeAll();chrome.contextMenus.create({id:"chari",title:"Download with Chari",contexts:["link","video","image"]});});
chrome.contextMenus.onClicked.addListener(async(i,tab)=>{if(i.menuItemId!=="chari")return;const r=await send(i.linkUrl||i.srcUrl||"");if(!r.ok&&tab?.id){await chrome.action.setBadgeText({tabId:tab.id,text:"!"}); await chrome.action.setTitle({tabId:tab.id,title:"Chari: "+r.error});}});
chrome.runtime.onMessage.addListener((m,s,reply)=>{
 if(m?.type==="youtube-list"||m?.type==="youtube-save"){
  youtubeMessage(m,s).then(reply,e=>reply({ok:false,error:String(e.message||e)}));return true;
 }
 if(m?.type==="media"&&s.tab?.id!=null&&s.frameId===0&&/^https?:\/\//i.test(s.url||"")&&!s.tab.incognito){
 const rows=Array.isArray(m.items)?m.items.filter(x=>x&&typeof x.url==="string"&&valid(x.url)).slice(0,30).map(x=>({url:x.url,name:String(x.name||"").slice(0,200),format:String(x.format||"").slice(0,10),height:Number(x.height)||0})):[];
 chrome.storage.session.set({["m"+s.tab.id]:rows}).then(()=>chrome.action.setBadgeText({tabId:s.tab.id,text:rows.length?String(rows.length):""}));return false;
 }
 if(m?.type==="media-download"&&s.tab?.id!=null&&s.frameId===0&&/^https?:\/\//i.test(s.url||"")&&!s.tab.incognito){
  (async()=>{const items=(await chrome.storage.session.get("m"+s.tab.id))["m"+s.tab.id]||[];const row=items.find(x=>x.url===m.url);if(!row||!valid(row.url)||!/[.](mp4|mp3|mxf|webm|mov|m4v|mkv|avi|mpeg|mpg|ogv|wav|flac|aac|m4a|ogg)$/i.test(new URL(row.url).pathname)||/(^|\.)(youtube\.com|youtu\.be|youtube-nocookie\.com|googlevideo\.com)$/i.test(new URL(row.url).hostname))return {ok:false,error:"No supported direct media file detected."};
   try{const id=await chrome.downloads.download({url:row.url,conflictAction:"uniquify",saveAs:false});return {ok:true,id}}catch(e){return {ok:false,error:String(e.message||e)}}})().then(reply,e=>reply({ok:false,error:String(e)}));return true;
 }
 if(m?.type==="magnet-click"&&s.tab?.id!=null&&s.frameId===0&&/^https?:\/\//i.test(s.url||"")&&!s.tab.incognito&&isMagnet(m.url)){chrome.storage.local.get("torrentGrabber").then(o=>o.torrentGrabber===false?{ok:false}:send(m.url)).then(reply,()=>reply({ok:false}));return true;}
 if(s.url!==chrome.runtime.getURL("popup.html"))return false;
 if(m?.type==="send"){send(m.url,m.name).then(reply);return true;}
 if(m?.type==="ping"){chrome.runtime.sendNativeMessage(HOST,{action:"ping"}).then(reply,e=>reply({ok:false,error:String(e.message||e)}));return true;}
 return false;
});
chrome.tabs.onRemoved.addListener(id=>chrome.storage.session.remove(["m"+id,"yt:"+id]));
chrome.tabs.onUpdated.addListener((id,c)=>{if(c.status==="loading"){chrome.storage.session.remove("m"+id);chrome.action.setBadgeText({tabId:id,text:""});}});
chrome.downloads.onCreated.addListener(async d=>{if(d.incognito||!valid(d.finalUrl||d.url))return;await chrome.storage.session.set({recent:{url:d.finalUrl||d.url,name:(d.filename||"").split(/[\\/]/).pop()}});});
// Automatic takeover of eligible new browser downloads. Never intercept existing paused downloads.
const activeTakeovers=new Set();
// The browser, not Chari, records a user-approved warning decision.
const browserApproved = danger => danger==="safe" || danger==="accepted" || danger==="deepScannedSafe";
const getItem=async id=>(await chrome.downloads.search({id}))[0];
const trackedKey=id=>"takeover:"+id;
const native=async m=>{try{return await chrome.runtime.sendNativeMessage(HOST,m)}catch(e){return {ok:false,error:String(e.message||e)}}};
const setNotice=async s=>chrome.storage.session.set({takeoverNotice:s});
async function restore(item,ticket,reason){await native({action:"cancel-ticket",ticket});if(item?.paused&&item.state==="in_progress"&&browserApproved(item.danger)){try{await chrome.downloads.resume(item.id)}catch{}}if(item)await chrome.storage.local.remove(trackedKey(item.id));await setNotice(reason);}
async function tryTakeover(initial){
 if(activeTakeovers.has(initial.id))return;activeTakeovers.add(initial.id);
 try{
  const opt=await chrome.storage.local.get("autoTakeover");if(opt.autoTakeover===false)return;
  // Pause as soon as the browser exposes a safe, in-progress direct HTTP(S) transfer.
  // Waiting for every metadata field lets small files finish before handoff.
  let item=await getItem(initial.id);
  if(!item||torrentFile(item)||item.incognito||item.paused||item.state!=="in_progress"||!browserApproved(item.danger)||!valid(item.finalUrl||item.url))return;
  const ticket=crypto.randomUUID().replaceAll("-","");
  if((await chrome.storage.local.get(trackedKey(item.id)))[trackedKey(item.id)])return;
  await chrome.storage.local.set({[trackedKey(item.id)]:{ticket,created:Date.now()}});
  try{await chrome.downloads.pause(item.id)}catch{await chrome.storage.local.remove(trackedKey(item.id));return;}
  item=await getItem(item.id);
  if(!item?.paused||item.state!=="in_progress"){await chrome.storage.local.remove(trackedKey(initial.id));return;}
  for(let i=0;i<5&&!item.filename;i++){await new Promise(r=>setTimeout(r,75));item=await getItem(initial.id);if(!item||!item.paused||item.state!=="in_progress"){await chrome.storage.local.remove(trackedKey(initial.id));return;}}
  if(torrentFile(item)){await restore(item,ticket,"Browser is saving torrent metadata.");return;}
  if(!browserApproved(item.danger)){await native({action:"cancel-ticket",ticket});await chrome.storage.local.remove(trackedKey(item.id));await setNotice("Browser safety check requires your attention.");return;}
  const url=item.finalUrl||item.url;
  let name=(item.filename||"").split(/[\\/]/).pop();
  if(!name){try{name=decodeURIComponent(new URL(url).pathname.split("/").pop())||"download.bin";}catch{name="download.bin";}}
  if(!valid(url)){await restore(item,ticket,"Browser transfer is not a direct supported URL.");return;}
  const r=await native({action:"auto-download",url,name,ticket,expected:String(Number.isSafeInteger(item.totalBytes)&&item.totalBytes>=0?item.totalBytes:-1),mime:String(item.mime||"").slice(0,200)});
  if(!r.ok){await restore(item,ticket,"Chari unavailable; browser download restored.");return;}
  await setNotice("Chari is taking over "+name+". Confirm its save dialog.");await chrome.alarms.create("chari-takeovers",{periodInMinutes:0.5});
 }catch(e){let t=(await chrome.storage.local.get(trackedKey(initial.id)))[trackedKey(initial.id)];if(t){await restore(await getItem(initial.id),t.ticket,"Handoff failed; browser resumed.");}}
 finally{activeTakeovers.delete(initial.id)}
}
async function checkTakeovers(){
 const all=await chrome.storage.local.get(null);
 for(const [key,v] of Object.entries(all)){
  if(!key.startsWith("takeover:")||!v?.ticket)continue;
  const id=Number(key.substring(9));const item=await getItem(id);
  if(!item||item.state==="complete"||!item.paused){await native({action:"cancel-ticket",ticket:v.ticket});await chrome.storage.local.remove(key);continue;}
  if(!browserApproved(item.danger)){await native({action:"cancel-ticket",ticket:v.ticket});await chrome.storage.local.remove(key);await setNotice("Browser safety check requires your attention.");continue;}
  const r=await native({action:"status",ticket:v.ticket});
  if(r.ok&&r.state==="complete"){try{await chrome.downloads.cancel(id);await chrome.storage.local.remove(key);await setNotice("Chari completed the download; the duplicate browser task was cancelled.");}catch{}}
  else if(r.state==="blocked"){await chrome.storage.local.remove(key);await setNotice("Windows attachment protection blocked the transfer; the browser task remains paused for your review.");}
  else if(r.state==="failed"||r.state==="cancelled"||((!r.ok||r.state==="pending")&&Date.now()-v.created>180000)||(r.state==="confirming"&&Date.now()-v.created>600000)){await restore(item,v.ticket,"Chari could not finish; browser download resumed.");}
 }
}
chrome.alarms.onAlarm.addListener(a=>{if(a.name==="chari-takeovers")checkTakeovers().catch(()=>{});});
chrome.runtime.onStartup.addListener(()=>{chrome.alarms.create("chari-takeovers",{periodInMinutes:0.5});checkTakeovers().catch(()=>{});});
chrome.downloads.onCreated.addListener(d=>{tryTakeover(d).catch(()=>{});});
// Torrent files are small metadata downloaded normally by Edge. Only completed safe files are handed off.
const torrentSeen=new Set();
async function grabTorrent(id){
 if(torrentSeen.has(id))return;
 const item=await getItem(id);
 if(!item||item.incognito||item.state!=="complete"||!browserApproved(item.danger)||!item.exists||!/\.torrent$/i.test(item.filename||""))return;
 if(Date.now()-Date.parse(item.endTime||item.startTime)>120000)return;
 const opt=await chrome.storage.local.get("torrentGrabber");
 if(opt.torrentGrabber===false||torrentSeen.has(id))return;
 torrentSeen.add(id);
 if(torrentSeen.size>512)torrentSeen.delete(torrentSeen.values().next().value);
 const r=await native({action:"torrent-file",url:item.filename});
 await setNotice(r.ok?"Torrent metadata sent to Chari. Confirm the save folder.":"Torrent file saved by your browser. Open it manually in Chari.");
}
chrome.downloads.onChanged.addListener(d=>{if(d.state?.current==="complete"||browserApproved(d.danger?.current))grabTorrent(d.id).catch(()=>{});});
chrome.downloads.onChanged.addListener(d=>{
 if(d.danger&&!browserApproved(d.danger.current)){
  (async()=>{const k=trackedKey(d.id),t=(await chrome.storage.local.get(k))[k];if(t?.ticket){await native({action:"cancel-ticket",ticket:t.ticket});await chrome.storage.local.remove(k);await setNotice("Browser download safety check requires your attention; Chari stopped.");}})().catch(()=>{});
 }
 if(d.danger?.current==="accepted"||d.danger?.current==="deepScannedSafe"){getItem(d.id).then(i=>{if(i&&!i.paused&&i.state==="in_progress")tryTakeover(i).catch(()=>{});});}
 if((d.filename||d.totalBytes)&&!d.state){getItem(d.id).then(i=>{if(i&&Date.now()-Date.parse(i.startTime)<10000)tryTakeover(i).catch(()=>{});});}
});
chrome.downloads.onDeterminingFilename.addListener((item,suggest)=>{suggest();tryTakeover(item).catch(()=>{});});
// Keep the selectable menu in extension-only session storage. Only a matching
// row for this tab and video can be handed to the desktop queue.
async function youtubeMessage(m,s){
 const denied={ok:false,error:"Video changed or options expired. Refresh options."};
 if(s.tab?.id==null||s.tab.incognito||s.frameId!==0||typeof m.id!=="string"||!/^[A-Za-z0-9_-]{11}$/.test(m.id))return denied;
 const u=new URL(s.url);
 if(u.protocol!=="https:"||u.username||u.password||u.port||!["www.youtube.com","youtube.com","m.youtube.com"].includes(u.hostname))return denied;
 const id=u.pathname==="/watch"?u.searchParams.get("v"):u.pathname.match(/^\/shorts\/([\w-]{11})\/?$/)?.[1];
 if(id!==m.id)return denied;
 const key="yt:"+s.tab.id;
 if(m.type==="youtube-list"){
  const result=await native({action:"youtube-list",id});
  if(!result.ok)return result.error==="Unknown request"?{ok:false,error:"Run Chari Setup to update the Windows app."}:result;
  if(result.menu?.id!==id||!Array.isArray(result.menu.rows))return denied;
  await chrome.storage.session.set({[key]:{menu:result.menu,time:Date.now()}});
  return result;
 }
 const saved=(await chrome.storage.session.get(key))[key];
 if(saved?.menu?.id!==id||Date.now()-saved.time>15*60*1000)return denied;
 const row=saved.menu.rows.find(x=>x.format===m.format&&x.selector===m.selector);
 if(!row)return denied;
 return native({action:"youtube-save",id,title:saved.menu.title,format:row.format,selector:row.selector,bytes:row.bytes});
}
