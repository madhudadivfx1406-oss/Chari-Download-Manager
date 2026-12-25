(()=>{
 const M=globalThis.ChariMedia; let last="",timer,host,ui,enabled=true,collapsed=false,rows=[],sizeMap=new Map(),lastHref=location.href;
 const yt=()=>M.youtubePage(location.href,document.title);
 function el(tag,text,cls){const n=document.createElement(tag);if(text)n.textContent=text;if(cls)n.className=cls;return n}
 function panel(){
  if(host?.isConnected)return;
  host=el("div");host.id="chari-media-panel";const sh=host.attachShadow({mode:"closed"});
  const style=el("style");style.textContent=":host{all:initial;position:fixed;top:88px;right:18px;z-index:2147483646;font:13px system-ui;color:#fff} .box{display:flex;flex-direction:column;width:320px;background:#10243d;border:1px solid #3578bb;border-radius:12px;padding:12px;box-shadow:0 8px 28px #0007} .bar{display:flex;justify-content:space-between;gap:8px;align-items:center} button,a{font:inherit;background:#2074be;color:#fff;border:0;border-radius:6px;padding:8px;margin:4px 0;cursor:pointer;text-decoration:none} button:hover,a:hover{background:#2f8edd} .muted{color:#cee1ef;font-size:12px;margin:5px 0} .opts{display:flex;flex-direction:column;max-height:270px;overflow:auto} .option{text-align:left;overflow-wrap:anywhere} .collapse{width:auto} .hidden{display:none}";
  ui=el("div","","box");sh.append(style,ui);document.documentElement.append(host);
 }
 function render(){
  const page=enabled&&yt();
  ChariPlayer.update(page,box=>appendOptions(box,page));
  if(page){host?.remove();return;}
  if(!enabled||(!rows.length&&!yt())){if(host)host.remove();return}panel();ui.replaceChildren();
  const current=yt();const bar=el("div","","bar"),title=el("strong",current?"YouTube download options":"Download this media");bar.append(title);
  const collapse=el("button",collapsed?"+":"−","collapse");collapse.title=collapsed?"Expand Chari":"Minimize Chari";collapse.onclick=e=>{if(!e.isTrusted)return;collapsed=!collapsed;render()};bar.append(collapse);ui.append(bar);if(collapsed)return;
  appendOptions(ui,current);
 }
 function appendOptions(ui,current){
  if(current){
   const name=el("strong",current.title);name.style.cssText="overflow-wrap:anywhere;line-height:1.35;margin:5px 0";ui.append(name);
   const offline=el("button","Download for offline viewing");offline.style.fontWeight="bold";const message=el("p","Uses YouTube's own Download option when available. Offline videos stay in YouTube; not MP3 or MP4 files.","muted");
   offline.onclick=e=>{
    if(!e.isTrusted||!enabled)return;
    const display=(target)=>{target.scrollIntoView({block:"center",inline:"nearest"});target.focus({preventScroll:true});let prior=target.style.outline;target.style.outline="3px solid #2f8edd";setTimeout(()=>target.style.outline=prior,4000);message.textContent="Select YouTube's highlighted Download option to choose the available quality."};
    const action=M.nativeOfflineAction(document);
    if(action.kind==="saved"||M.nativeOfflineSaved(document)){message.textContent="This video is already saved in YouTube. Open View saved YouTube downloads.";return}
    if(action.kind==="direct"){display(action.element);return}
    if(action.kind==="menu"){
     action.element.scrollIntoView({block:"center",inline:"nearest"});
     message.textContent="Opening the video's official Download menu…";
     setTimeout(()=>{const already=M.nativeOfflineMenuItem(document);if(already){display(already);return}action.element.click();setTimeout(()=>{const option=M.nativeOfflineMenuItem(document);if(option){display(option);message.textContent="Select Download in the YouTube menu."}else message.textContent="No official Download item was found; check the video's More actions menu."},350)},80);return;
    }
    message.textContent="YouTube does not expose a supported Download control on this page. Open the video's regular watch page and check More actions.";
   };
   ui.append(offline,message);
   const downloads=el("a","View saved YouTube downloads");downloads.href="https://www.youtube.com/feed/downloads";downloads.target="_blank";downloads.rel="noopener noreferrer";ui.append(downloads);
   const a=el("a","Open in Studio (own uploads only)");a.href=current.ownerStudio;a.target="_blank";a.rel="noopener noreferrer";ui.append(a);
   if(!rows.length)return;
   ui.append(el("p","Creator-linked direct media files (separate from YouTube offline viewing):","muted"));
  }
  const note=el("p","Available source formats only. Resolution appears when known.","muted");ui.append(note);
  const opts=el("div","","opts"),status=el("p","","muted");ui.append(opts);
  for(const row of rows){const b=el("button",M.label(row,sizeMap.get(row.url)),"option");b.title="Download "+row.name;b.onclick=async e=>{
   if(!e.isTrusted||!enabled)return;b.disabled=true;status.textContent="Starting browser transfer for Chari…";
   try{const r=await chrome.runtime.sendMessage({type:"media-download",url:row.url});status.textContent=r?.ok?"Download requested. Chari opens when the browser handoff is ready.":r?.error||"Unable to start."}catch{status.textContent="Chari extension unavailable. Reload this page."}finally{b.disabled=false}
  };opts.append(b)}
  const check=el("button","Check file sizes");check.onclick=async e=>{
   if(!e.isTrusted||!enabled)return;check.disabled=true;status.textContent="Checking server-reported sizes…";
   const snapshot=rows.slice(0,10);
   await Promise.all(snapshot.map(async row=>{try{const r=await fetch(row.url,{method:"HEAD",credentials:"omit",redirect:"error",cache:"no-store",referrerPolicy:"no-referrer",signal:AbortSignal.timeout(6000)});const n=Number(r.headers.get("content-length"));if(r.ok&&/^((video|audio)\/|application\/octet-stream|application\/mxf)/i.test(r.headers.get("content-type")||"")&&Number.isSafeInteger(n)&&n>0)sizeMap.set(row.url,n)}catch{}}));render();
  };ui.append(check,status);
 }
 function scan(){
  if(lastHref!==location.href){lastHref=location.href;sizeMap.clear();collapsed=false;last=""}
  const found=new Map();function add(raw,name,w,h){const row=M.candidate(raw,location.href,name,w,h);if(row&&!found.has(row.url))found.set(row.url,row)}
  if(!M.youtube(location.hostname)){
   for(const v of document.querySelectorAll("video,audio")){if(v.mediaKeys||v.srcObject)continue;add(v.currentSrc||v.src,"",v.videoWidth,v.videoHeight);for(const s of v.querySelectorAll("source[src]"))add(s.src,"",s.src===v.currentSrc?v.videoWidth:0,s.src===v.currentSrc?v.videoHeight:0)}
   for(const a of document.querySelectorAll("a[href]")){if(a.hasAttribute("download")||a.getClientRects().length)add(a.href,a.getAttribute("download")||"")}
  }else if(yt()){
   for(const a of document.querySelectorAll("ytd-watch-metadata #description a[href]")){if(a.getClientRects().length&&(a.hasAttribute("download")||/\bdownload\b/i.test(a.textContent||"")))add(a.href,a.getAttribute("download")||"")}
  }
  rows=[...found.values()].slice(0,30);const key=JSON.stringify([rows,yt()]);
  if(last!==key){last=key;chrome.runtime.sendMessage({type:"media",items:rows}).catch(()=>{});render()}
  else if(yt()&&enabled)ChariPlayer.update(yt(),box=>appendOptions(box,yt()));
  else if(rows.length&&enabled&&!host?.isConnected)render();
  else if(!yt()&&!rows.length&&host?.isConnected)host.remove();
 }
 function schedule(records){if(Array.isArray(records)&&records.length&&records.every(r=>r.target===host||(r.type==="childList"&&[...r.addedNodes,...r.removedNodes].length>0&&[...r.addedNodes,...r.removedNodes].every(n=>n===host))))return;if(!timer)timer=setTimeout(()=>{timer=null;scan()},220)}
 chrome.storage.local.get("mediaPanel").then(o=>{enabled=o.mediaPanel!==false;scan();render()}).catch(()=>{});
 chrome.storage.onChanged.addListener((changes,area)=>{if(area==="local"&&changes.mediaPanel){enabled=changes.mediaPanel.newValue!==false;render()}});
 new MutationObserver(schedule).observe(document.documentElement,{subtree:true,childList:true,attributes:true,attributeFilter:["src","href","is-active"]});document.addEventListener("loadedmetadata",schedule,true);document.addEventListener("encrypted",schedule,true);window.addEventListener("popstate",schedule);document.addEventListener("yt-navigate-finish",scan);let pageSignature="";setInterval(()=>{const x=location.href+"|"+document.title;if(x!==pageSignature){pageSignature=x;schedule()}},750);schedule();
})();
