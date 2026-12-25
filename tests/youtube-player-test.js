const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),assert=require("node:assert/strict");
const script=name=>fs.readFileSync(path.join(__dirname,"..","extension",name+".js"),"utf8");
const noop=()=>{},event={addListener:noop},cache={},calls=[];
let receive;
const sender={frameId:0,tab:{id:7,incognito:false},url:"https://www.youtube.com/watch?v=abcdefghijk"};
const chrome={
 runtime:{onMessage:{addListener:f=>receive=f},onInstalled:event,onStartup:event,getURL:x=>x,sendNativeMessage:async(host,req)=>{
  calls.push(req);
  if(req.action==="youtube-list")return {ok:true,menu:{id:req.id,title:"Verified title",rows:[
   {format:"mp4",selector:"137+140",label:"MP4 1080p",bytes:3000000,estimate:true},
   {format:"mp3",selector:"251",label:"MP3 192 kbps",bytes:1000000,estimate:true}
  ]}};
  return {ok:true,message:"Choose folder"};
 }},
 storage:{session:{async get(k){return {[k]:cache[k]}},async set(o){Object.assign(cache,o)}}},
 contextMenus:{onClicked:event},tabs:{onRemoved:event,onUpdated:event},alarms:{onAlarm:event},
 downloads:{onCreated:event,onChanged:event,onDeterminingFilename:event}
};
vm.runInNewContext(script("background"),{chrome,URL,console});
const send=(m,s=sender)=>new Promise(resolve=>receive(m,s,resolve));
let shadow;
class Element{
 constructor(tag){this.tag=tag;this.style={setProperty:noop};this.children=[];this.clientWidth=800;this.clientHeight=460;this.textContent="";}
 get firstChild(){return this.children[0]}
 attachShadow(){return shadow=new Element("shadow")}
 append(...children){this.children.push(...children);for(const n of children)n.parentNode=this;}
 replaceChildren(){this.children=[];}
 getClientRects(){return [{}]}
 remove(){this.parentNode.children=this.parentNode.children.filter(x=>x!==this);this.parentNode=null;}
 addEventListener(){} setAttribute(k,v){this[k]=v;} focus(){}
}
const player=new Element("player"),location={href:sender.url,pathname:"/watch"};
const document={createElement:t=>new Element(t),createElementNS:(_,t)=>new Element(t),documentElement:new Element("html"),querySelectorAll:()=>[player],addEventListener:noop};
const ctx=vm.createContext({document,location,URL,window:{addEventListener:noop},chrome:{runtime:{sendMessage:send}}});
vm.runInContext(script("media-utils"),ctx);vm.runInContext(script("youtube-player"),ctx);
const update=()=>ctx.ChariPlayer.update(ctx.ChariMedia.youtubePage(location.href,"Video - YouTube"),noop);
const elements=n=>[n,...n.children.flatMap(elements)];
const find=text=>elements(shadow).find(n=>n.textContent===text);
const click=async(text,trust=true)=>{const n=text==="Download"?elements(shadow).find(n=>n.className==="trigger"):find(text);assert(n,text);n.onclick({isTrusted:trust,stopPropagation:noop});await new Promise(setImmediate);};
(async()=>{
 update();assert.equal(player.children.length,1);
 assert(find("Download"));assert.equal(elements(shadow).filter(n=>n.tag==="svg").length,2);
 assert.equal(elements(shadow).find(n=>n.className==="root")["data-small"],"no");
 await click("Download",false);assert.equal(calls.length,0);
 await click("Download");assert(find("MP4 1080p"));assert(find("CHARI   /   Download"));assert(find("≈ 2.9 MiB"));
 await click("Audio");assert(find("MP3 192 kbps"));await click("MP3 192 kbps");
 assert.equal(calls.at(-1).selector,"251");assert.equal(calls.at(-1).title,"Verified title");assert(find("Choose folder"));
 const forged={type:"youtube-save",id:"abcdefghijk",selector:"999",format:"mp4"};
 assert(!(await send(forged)).ok);
 for(const attrs of [{frameId:1},{url:"https://notyoutube.com/watch?v=abcdefghijk"},{tab:{id:7,incognito:true}}])
   assert(!(await send({type:"youtube-list",id:"abcdefghijk"},{...sender,...attrs})).ok);
 assert.equal(calls.length,2);
 location.pathname="/shorts/12345678901";sender.url=location.href="https://www.youtube.com"+location.pathname;
 player.clientWidth=360;update();assert.equal(elements(shadow).find(n=>n.className==="root")["data-small"],"yes");assert(!find("Choose folder"));assert.equal(player.children.length,1);
 assert(!(await send({...forged,selector:"137+140"})).ok);
 await click("Download");await click("MP4 1080p");assert.equal(calls.at(-1).id,"12345678901");
 assert.equal(calls.at(-1).selector,"137+140");
 ctx.ChariPlayer.update(null);assert.equal(player.children.length,0);
 console.log("PASS simulated player placement, trusted clicks, format choice, session validation, Shorts navigation and removal");
})().catch(e=>{console.error(e);process.exitCode=1});
