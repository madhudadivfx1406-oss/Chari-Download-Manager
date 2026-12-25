(()=> {
 const formats=new Set(["mp4","mp3","mxf","webm","mov","m4v","mkv","avi","mpeg","mpg","ogv","wav","flac","aac","m4a","ogg"]);
 const youtube=h=>/(^|\.)(youtube\.com|youtu\.be|youtube-nocookie\.com|googlevideo\.com)$/i.test(h);
 function candidate(raw,base,name="",width=0,height=0){
  try {
   const u=new URL(raw,base); if(!/^https?:$/.test(u.protocol)||u.username||u.password||u.href.length>8192||youtube(u.hostname))return null;
   const filename=decodeURIComponent(u.pathname.split("/").pop()||"");
   const match=filename.match(/\.([a-z0-9]+)$/i);if(!match||!formats.has(match[1].toLowerCase()))return null;
   const safe=(name||filename).replace(/[\\/:*?"<>|\x00-\x1f]/g,"_").slice(0,200);
   return {url:u.href,name:safe||filename,format:match[1].toUpperCase(),width:Number(width)||0,height:Number(height)||0};
  }catch{return null}
 }
 function size(n){if(!Number.isSafeInteger(n)||n<=0)return "Size unknown";const units=["B","KiB","MiB","GiB","TiB"];let i=0;while(n>=1024&&i<units.length-1){n/=1024;i++}return n.toFixed(i?1:0)+" "+units[i]}
 function label(row,n){return row.format+" • "+(row.height?row.height+"p • ":"")+size(n)+" • "+row.name}
 function youtubePage(raw,title=""){
  try{
   const u=new URL(raw); if(!["www.youtube.com","youtube.com","m.youtube.com"].includes(u.hostname)||u.username||u.password||u.port||u.protocol!=="https:")return null;
   const id=u.pathname==="/watch"?u.searchParams.get("v"):u.pathname.match(/^\/shorts\/([\w-]{11})\/?$/)?.[1];
   if(!id||! /^[a-zA-Z0-9_-]{11}$/.test(id))return null;
   return {id,title:String(title).replace(/\s*[-–]\s*YouTube\s*$/i,"").replace(/^\(\d+\)\s*/,"").trim().slice(0,200)||"Current YouTube video",ownerStudio:"https://studio.youtube.com/video/"+id+"/edit"};
  }catch{return null}
 }
 function nativeOfflineAction(doc){
  const visible=e=>e&&e.getClientRects().length&&!e.disabled&&e.getAttribute("aria-disabled")!=="true";
  const scope=doc.querySelector("ytd-watch-metadata #above-the-fold");
  if(!scope)return {kind:"missing"};
  const direct=Array.from(scope.querySelectorAll("button")).find(e=>visible(e)&&/^(download|download video)$/i.test((e.getAttribute("aria-label")||e.textContent||"").trim()));
  if(direct)return {kind:"direct",element:direct};
  const saved=Array.from(scope.querySelectorAll("button")).find(e=>visible(e)&&/^(downloaded|remove from downloads)$/i.test((e.getAttribute("aria-label")||e.textContent||"").trim()));if(saved)return {kind:"saved"};
  const menu=Array.from(scope.querySelectorAll('button[aria-label="More actions"]')).find(visible);
  return menu?{kind:"menu",element:menu}:{kind:"missing"};
 }
 function nativeOfflineMenuItem(doc){
  return Array.from(doc.querySelectorAll('ytd-popup-container ytd-menu-service-item-download-renderer[role="menuitem"]')).find(e=>e.getClientRects().length&&e.getAttribute("aria-disabled")!=="true"&&/^download$/i.test(e.textContent.trim()))||null;
 }
 function nativeOfflineSaved(doc){return Array.from(doc.querySelectorAll('ytd-popup-container [role="menuitem"]')).some(e=>e.getClientRects().length&&/^remove from downloads$/i.test(e.textContent.trim()))}
 globalThis.ChariMedia={candidate,size,label,youtube,youtubePage,nativeOfflineAction,nativeOfflineMenuItem,nativeOfflineSaved};
})();