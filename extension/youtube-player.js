(() => {
 const M = globalThis.ChariMedia;
 let host, root, current, generation=0, open=false, busy=false, pending=false, message="", menu, group="Video", extra;
 function el(tag, cls, text) {
  const n=document.createElement(tag); n.className=cls;
  if(text) n.textContent=text;
  return n;
 }
 function button(label, cls, action) {
  const b=el("button",cls,label); b.type="button";
  b.onclick=e=>{e.stopPropagation();if(e.isTrusted&&current?.id===M.youtubePage(location.href)?.id)action();};
  return b;
 }
 function icon(kind){
  const ns="http://www.w3.org/2000/svg";
  const svg=document.createElementNS(ns,"svg"),line=document.createElementNS(ns,"path");
  svg.setAttribute("viewBox","0 0 24 24");svg.setAttribute("aria-hidden","true");
  svg.setAttribute("class",kind);svg.setAttribute("fill","none");svg.setAttribute("stroke","currentColor");
  svg.setAttribute("stroke-width",kind==="chevron"?"2.6":"2.25");
  svg.setAttribute("stroke-linejoin","round");svg.setAttribute("stroke-linecap","round");
  line.setAttribute("d",kind==="chevron"?"M6 9l6 6 6-6":"M12 3v11m-4.5-4.5L12 14l4.5-4.5M4 15v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3");
  svg.append(line);return svg;
 }
 function container(){
  const firstVisible=selector=>Array.from(document.querySelectorAll(selector)).find(n=>n.getClientRects().length);
  const target=location.pathname.startsWith("/shorts/")?
   firstVisible("ytd-reel-video-renderer[is-active] .html5-video-player, ytd-reel-video-renderer[is-active] #player-container"):
   firstVisible("#movie_player, #player .html5-video-player");
  return target||document.fullscreenElement||document.documentElement;
 }
 function place(){
  const target=container();
  if(!target)return;
  if(host.parentNode!==target)target.append(host);
  const fixed=target===document.documentElement;
  root.setAttribute("data-small",(fixed?innerWidth:target.clientWidth)<500||(!fixed&&target.clientHeight<275)?"yes":"no");
  host.style.setProperty("position",fixed?"fixed":"absolute","important");
  host.style.setProperty("top",fixed?"82px":document.fullscreenElement?"58px":"12px","important");
  host.style.setProperty("right","14px","important");
  host.style.setProperty("z-index","2147483646","important");
  host.style.setProperty("pointer-events","auto","important");
  host.style.setProperty("--room",Math.max(120,(fixed?innerHeight-95:target.clientHeight)-75)+"px");
  host.style.setProperty("--width",Math.max(160,(fixed?innerWidth:target.clientWidth)-30)+"px");
 }
 function init(){
  host=el("div","");host.id="chari-youtube-file";
  const shadow=host.attachShadow({mode:"closed"});
  const style=el("style","","");
  style.textContent=
   ":host{all:initial;display:block;direction:ltr} *{box-sizing:border-box} "+
   ".root{font:13px/1.4 system-ui,sans-serif;color:#f7faff;letter-spacing:normal;text-align:left;white-space:normal;cursor:auto}"+
   "button{font:inherit;color:inherit;background:none;cursor:pointer;border:0;padding:7px 10px;border-radius:8px}"+
   "button:focus-visible,summary:focus-visible{outline:2px solid #5ce6c0;outline-offset:-2px}button:hover,button.on{background:#294262}button:disabled{opacity:.55;cursor:wait}"+
   ".trigger{display:inline-flex;vertical-align:top;align-items:center;justify-content:center;gap:9px;height:46px;padding:0 14px 0 6px;white-space:nowrap;border-radius:999px;border:1px solid #c6ffed;background:linear-gradient(112deg,#88ffcf 0%,#53ebcb 53%,#52d8f2 100%);color:#062337;box-shadow:0 0 0 1.5px #06182dd9,0 4px 13px #02132652,0 1px 3px #03162145;line-height:1;font-size:15px;font-weight:750;letter-spacing:-.25px;transition:transform .16s ease,box-shadow .16s ease,filter .16s ease}\n.trigger svg{display:block;flex:none;pointer-events:none}.trigger .download-mark{box-sizing:border-box;width:32px;height:32px;color:#88ffdc;background:#092640;border-radius:50%;padding:6px}.trigger .chevron{width:17px;height:17px}.trigger .split{display:block;height:17px;width:1px;background:#07395544;margin-left:3px}\n.trigger:focus-visible{outline:3px solid white;outline-offset:3px;box-shadow:0 0 0 7px #062034}.trigger:active{transform:scale(.975);filter:brightness(.96)}\n@media(hover:hover){.trigger:hover:not(:active){transform:translateY(-1px);filter:brightness(1.08);box-shadow:0 0 0 1.5px #06182df0,0 5px 18px #03172980,0 0 15px #64f5ce52}}\n@media(prefers-reduced-motion:reduce){.trigger,.trigger:active,.trigger:hover:not(:active){transition:none;transform:none}}\n.root[data-small=\"yes\"] .trigger{height:37px;padding:0 10px 0 4px;gap:6px;font-size:13px}.root[data-small=\"yes\"] .download-mark{width:27px;height:27px;padding:5px}.root[data-small=\"yes\"] .split{display:none}.root[data-small=\"yes\"] .chevron{width:14px;height:14px}\n@media(forced-colors:active){.trigger{border:2px solid ButtonText}.trigger .download-mark{color:ButtonText;background:ButtonFace}}\n.primary{color:#06251b;background:#67e1bf}"+
   ".panel{width:min(342px,var(--width));max-height:var(--room);overflow:auto;overscroll-behavior:contain;background:#0d1c30fa;border:1px solid #ffffff30;box-shadow:0 8px 28px #0006;padding:12px;border-radius:14px}"+
   ".top,.choice,.tabs{display:flex;align-items:center;justify-content:space-between;gap:6px}.top{font-weight:700;color:#75e8c9}.title{font-size:14px;font-weight:600;margin:6px 0 12px;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;overflow-wrap:anywhere}"+
   ".tabs{background:#061224;padding:3px;border-radius:10px;margin-bottom:6px}.tabs button{flex:1}.choice{width:100%;padding:10px 7px;text-align:left;border-bottom:1px solid #ffffff16}.size{font-size:12px;color:#8de5d1;white-space:nowrap}"+
   ".note,.muted{color:#bdcde3;font-size:12px;overflow-wrap:anywhere;margin:8px 2px}.primary{font-weight:650}.primary:hover{color:#fff}summary{cursor:pointer;color:#a3c0dd;font-size:12px;padding:9px 0}details a,details button{display:block;color:#a3d9ff;padding:5px 0;text-decoration:none}details button:hover{background:none;text-decoration:underline}details .opts{max-height:150px;overflow:auto}";
  root=el("div","root");shadow.append(style,root);
  for(const type of ["click","dblclick","mousedown","mouseup","pointerdown","pointerup","keydown","keyup","touchstart","wheel"])
   host.addEventListener(type,e=>{e.stopPropagation();if(type==="keydown"&&e.key==="Escape"&&open){open=false;draw();root.firstChild.focus();}});
 }
 async function request(row) {
  if(busy||pending)return;
  const id=current.id, token=generation;
  busy=true;message=row?"Sending selection to Chari…":"Checking available formats…";draw();
  try{
   const r=await chrome.runtime.sendMessage(row?{type:"youtube-save",id,selector:row.selector,format:row.format}:{type:"youtube-list",id});
   if(token!==generation||id!==M.youtubePage(location.href)?.id)return;
   if(!r?.ok)throw Error(r?.error||"Chari did not respond.");
   if(row){message=r.message;pending=true;}
   else {
    if(r.menu.id!==id||!r.menu.rows?.length)throw Error("No compatible files found.");
    menu=r.menu;group=menu.rows.some(video)?"Video":"Audio";message="";
   }
  }catch(e){if(token===generation)message=e.message||"Reload this tab to reconnect to Chari.";}
  finally{if(token===generation){busy=false;draw();}}
 }
 const video=row=>["mp4","webm"].includes(row.format);
 function draw(){
  root.replaceChildren();
  if(!open){
   const trigger=button("","trigger",()=>{open=true;if(!menu&&!busy)request();else draw();});
   trigger.append(icon("download-mark"),el("span","caption","Download"),el("span","split"),icon("chevron"));
   trigger.title="Download video or audio with Chari";
   trigger.setAttribute("aria-label","Download video or audio with Chari");
   root.append(trigger);return;
  }
  const panel=el("div","panel"),top=el("div","top","CHARI   /   Download");
  const close=button("✕","",()=>{open=false;draw();root.firstChild.focus();});close.ariaLabel="Close Chari";
  top.append(close);panel.append(top,el("div","title",menu?.title||current.title));
  if(menu){
   const tabs=el("div","tabs");
   for(const name of ["Video","Audio"]){
    if(!menu.rows.some(r=>video(r)===(name==="Video")))continue;
    const b=button(name,group===name?"on":"",()=>{group=name;draw();});b.setAttribute("aria-pressed",String(group===name));tabs.append(b);
   }
   panel.append(tabs);
  }
  const note=el("div","note",message);note.setAttribute("role","status");panel.append(note);
  if(pending)panel.append(button("Choose another format","",()=>{pending=false;message="";draw();}));
  else if(menu){
   for(const row of menu.rows.filter(r=>video(r)===(group==="Video"))){
    const item=button(row.label,"choice",()=>request(row));item.disabled=busy;
    item.append(el("span","size",(row.estimate&&row.bytes>0?"≈ ":"")+M.size(row.bytes)));panel.append(item);
   }
   panel.append(el("div","note",group==="Video"?"Includes audio. ≈ means estimated file size.":"MP3 is converted. ≈ means estimated file size."));
  }
  if(!busy&&!pending)panel.append(button(menu?"Refresh options":"Try again",menu?"":"primary",()=>{menu=null;request();}));
  const more=el("details","");more.append(el("summary","","YouTube offline options and direct links"));extra(more);panel.append(more);root.append(panel);
 }
 function update(page,renderExtra){
  if(!page){
   if(current){generation++;host?.remove();current=null;menu=null;open=busy=pending=false;}
   return;
  }
  if(!host)init();
  const changed=page.id!==current?.id;
  if(changed){generation++;menu=null;open=busy=pending=false;message="";}
  const titleChange=page.title!==current?.title;
  extra=renderExtra;current=page;place();
  if(changed||titleChange||!root.firstChild)draw();
 }
 window.addEventListener("resize",()=>{if(current)place();});
 document.addEventListener("fullscreenchange",()=>{if(current)place();});
 globalThis.ChariPlayer={update};
})();
