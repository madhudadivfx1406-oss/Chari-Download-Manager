const status=document.getElementById("status");async function call(m){try{return await chrome.runtime.sendMessage(m)}catch(e){return {ok:false,error:String(e)}}}
async function send(url,name){status.textContent="Sending…";let r=await call({type:"send",url,name});status.textContent=r.ok?r.message:r.error;}
function add(container,row){const b=document.createElement("button");b.className="media";b.textContent=(row.format?row.format+" • ":"")+(row.height?row.height+"p • ":"")+(row.name||new URL(row.url).hostname);b.onclick=()=>send(row.url,row.name);container.append(b);}
(async()=>{let r=await call({type:"ping"});status.textContent=r.ok?"Connected to Chari "+r.version+(r.torrentGrabber?" | Torrents ready":" | Update Chari to 2.2.2")+(r.mediaReady===false?" | Open Chari Setup for media tools.":""):"Not connected: "+r.error;const [tab]=await chrome.tabs.query({active:true,currentWindow:true});document.getElementById("current").onclick=()=>send(tab.url,"");let items=await chrome.storage.session.get(["m"+tab.id,"recent"]);const list=document.getElementById("items");if(items["m"+tab.id]?.length)items["m"+tab.id].forEach(x=>add(list,x));else list.textContent="No direct media found.";let rec=document.getElementById("recent");if(items.recent)add(rec,items.recent);else rec.textContent="No recent download detected.";document.getElementById("paste").onclick=()=>send(document.getElementById("url").value.trim(),"");})();

(async()=>{const opt=await chrome.storage.local.get("autoTakeover");const c=document.getElementById("auto");c.checked=opt.autoTakeover!==false;c.onchange=()=>chrome.storage.local.set({autoTakeover:c.checked});let info=await chrome.storage.session.get("takeoverNotice");document.getElementById("takeoverNotice").textContent=info.takeoverNotice||"Eligible new downloads open Chari automatically.";})();
(async()=>{const o=await chrome.storage.local.get("mediaPanel");const c=document.getElementById("mediaPanel");c.checked=o.mediaPanel!==false;c.onchange=()=>chrome.storage.local.set({mediaPanel:c.checked});})();(async()=>{
 const toggle=document.getElementById("torrentGrabber"), scan=document.getElementById("scanMagnets"), list=document.getElementById("magnetList");
 toggle.checked=(await chrome.storage.local.get("torrentGrabber")).torrentGrabber!==false;
 toggle.onchange=()=>chrome.storage.local.set({torrentGrabber:toggle.checked});
 scan.onclick=async()=>{
  list.replaceChildren();scan.disabled=true;
  try{
   const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
   if(tab.incognito||!/^https?:/.test(tab.url||""))throw Error();
   const {items}=await chrome.tabs.sendMessage(tab.id,{type:"find-magnets"},{frameId:0});
   if(!items.length)list.textContent="No visible magnet links found. You can paste one below.";
   for(const item of items){
    const b=document.createElement("button");
    b.textContent=item.name+"  ["+item.hash+"]";
    b.onclick=async()=>{b.disabled=true;try{await send(item.url,"");}finally{b.disabled=false;}};
    list.append(b);
   }
  }catch{list.textContent="Open a regular webpage and refresh it before scanning.";}
  finally{scan.disabled=false;}
 };
})();
