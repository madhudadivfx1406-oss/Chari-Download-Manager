// No background page scanning. Inspect visible anchors only when the popup asks.
(() => {
 const magnet=url=>typeof url==="string"&&url.length<=8192&&!/[\x00-\x1f\x7f"#]/.test(url)&&
  /^magnet:\?/i.test(url)&&/(?:\?|&)xt=urn(?::|%3a)btih(?::|%3a)(?:[a-f0-9]{40}|[a-z2-7]{32})(?:&|$)/i.test(url);
 let enabled=true;
 chrome.storage.local.get("torrentGrabber").then(x=>enabled=x.torrentGrabber!==false).catch(()=>{enabled=false;});
 chrome.storage.onChanged.addListener((changes,area)=>{
  if(area==="local"&&changes.torrentGrabber)enabled=changes.torrentGrabber.newValue!==false;
 });
 function label(url,anchor){
  const q=new URL(url).searchParams;
  return (q.get("dn")||anchor.getAttribute("title")||anchor.textContent?.trim()||
   q.get("xt")||"Magnet link").replace(/[\u0000-\u001f\u202a-\u202e\u2066-\u2069]/g," ").slice(0,100);
 }
 chrome.runtime.onMessage.addListener((m,s,reply)=>{
  if(m?.type!=="find-magnets"||s.id!==chrome.runtime.id||s.url!==chrome.runtime.getURL("popup.html"))return false;
  const seen=new Set(),items=[];
  for(const a of document.querySelectorAll('a[href^="magnet:" i]')){
   const url=a.getAttribute("href");
   if(!magnet(url)||!a.getClientRects().length)continue;
   const hash=url.match(/(?:\?|&)xt=urn(?::|%3a)btih(?::|%3a)([a-z0-9]+)/i)[1].toLowerCase();
   if(seen.has(hash))continue;
   seen.add(hash);items.push({url,name:label(url,a),hash:hash.slice(0,8)});
   if(items.length===50)break;
  }
  reply({items});return false;
 });
 document.addEventListener("click",e=>{
  if(!enabled||!e.isTrusted||e.defaultPrevented||e.button!==0||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey)return;
  const anchor=e.target?.closest?.("a[href]")||e.composedPath?.().find(n=>n.matches?.("a[href]"));
  const url=anchor?.getAttribute("href");
  if(!magnet(url))return;
  e.preventDefault();e.stopPropagation();
  const fallback=()=>{window.location.href=url;};
  try{chrome.runtime.sendMessage({type:"magnet-click",url}).then(r=>{if(!r?.ok)fallback();},fallback);}
  catch{fallback();}
 },true);
})();
