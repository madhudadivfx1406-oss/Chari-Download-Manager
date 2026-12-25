const assert=require("node:assert/strict");
const vm=require("node:vm");
const fs=require("node:fs");
const path=require("node:path");
const calls={pause:[],native:[],resume:[],download:[]},items=new Map(),storage={};
const event=()=>({callbacks:[],addListener(fn){this.callbacks.push(fn);}});
const local={async get(k){if(k===null)return {...storage};return {[k]:storage[k]};},async set(o){Object.assign(storage,o);},async remove(k){delete storage[k];}};
const changed=event();
const chrome={
 runtime:{onInstalled:event(),onMessage:event(),onStartup:event(),getURL:x=>"chrome-extension://test/"+x,async sendNativeMessage(h,m){calls.native.push(m);return {ok:true};}},
 contextMenus:{onClicked:event(),removeAll:async()=>{},create:()=>{}},
 action:{setBadgeText:async()=>{},setTitle:async()=>{}},
 storage:{local,session:{get:async k=>({[k]:storage[k]}),set:async o=>Object.assign(storage,o),remove:async k=>delete storage[k]}},
 tabs:{onRemoved:event(),onUpdated:event()},
 downloads:{download:async o=>{calls.download.push(o);return 500;},onCreated:event(),onChanged:changed,onDeterminingFilename:event(),search:async({id})=>items.has(id)?[{...items.get(id)}]:[],pause:async id=>{calls.pause.push(id);items.get(id).paused=true;},resume:async id=>{calls.resume.push(id);items.get(id).paused=false;},cancel:async()=>{}},
 alarms:{onAlarm:event(),create:async()=>{}}
};
const src=fs.readFileSync(path.join(__dirname,"../extension/background.js"),"utf8");
vm.runInNewContext(src,{chrome,URL,Date,Number,crypto:{randomUUID:()=>require("node:crypto").randomUUID()},setTimeout,console});
function item(id,danger,state="in_progress"){items.set(id,{id,danger,state,paused:false,incognito:false,url:"https://example.invalid/test.bin",filename:"test.bin",totalBytes:10000,mime:"application/octet-stream",startTime:new Date().toISOString()});}
const flush=()=>new Promise(r=>setTimeout(r,100));
async function change(id,danger){items.get(id).danger=danger;for(const fn of changed.callbacks)fn({id,danger:{current:danger}});await flush();}
(async()=>{
 item(1,"uncommon");for(const f of chrome.downloads.onCreated.callbacks)f(items.get(1));await flush();assert(!calls.pause.includes(1),"Warning was silently overridden");
 await change(1,"accepted");assert(calls.pause.includes(1),"User-approved download not handed off");assert(calls.native.some(x=>x.action==="auto-download"&&x.url==="https://example.invalid/test.bin"),"Native handoff missing");
 item(2,"content");await change(2,"content");assert(!calls.pause.includes(2),"Blocked content was silently taken over");
 item(3,"accepted","complete");await change(3,"accepted");assert(!calls.pause.includes(3),"Completed file downloaded again");
 item(4,"safe");for(const f of chrome.downloads.onCreated.callbacks)f(items.get(4));await flush();assert(calls.pause.includes(4),"Ordinary safe download was not captured");await change(4,"url");assert(calls.native.some(x=>x.action==="cancel-ticket"),"New warning did not stop handoff");
 const sender={tab:{id:9,incognito:false},frameId:0,url:"https://example.test/"};
 storage.m9=[{url:"https://example.test/fixture.mp4",name:"fixture.mp4"},{url:"https://r.googlevideo.com/stream.mp4",name:"bad.mp4"}];
 async function media(url){return await new Promise(resolve=>{for(const f of chrome.runtime.onMessage.callbacks){if(f({type:"media-download",url},sender,resolve))return;}resolve({ok:false});});}
 assert((await media("https://example.test/fixture.mp4")).ok);assert.equal(calls.download.length,1);assert.equal(calls.download[0].conflictAction,"uniquify");
 assert(!(await media("https://example.test/unknown.mp4")).ok);assert(!(await media("https://r.googlevideo.com/stream.mp4")).ok);assert.equal(calls.download.length,1);
 console.log("PASS floating panel explicit direct file request routes through browser download and rejects unlisted or streaming sources");
 const link="magnet:?xt=urn:btih:0123456789abcdef0123456789abcdef01234567&dn=Example";
 const invokeMagnet=()=>new Promise(resolve=>chrome.runtime.onMessage.callbacks[0]({type:"magnet-click",url:link},sender,resolve));
 storage.autoTakeover=false;assert((await invokeMagnet()).ok);assert.equal(calls.native.at(-1).action,"torrent");
 storage.torrentGrabber=false;assert(!(await invokeMagnet()).ok);
 storage.autoTakeover=true;
 const torrentItem=id=>{item(id,"safe");Object.assign(items.get(id),{filename:"fixture.torrent",exists:true,endTime:new Date().toISOString()});};
 torrentItem(8);for(const f of chrome.downloads.onCreated.callbacks)f(items.get(8));await flush();assert(!calls.pause.includes(8));
 async function complete(id){items.get(id).state="complete";for(const f of changed.callbacks)f({id,state:{current:"complete"}});await flush();}
 const count=()=>calls.native.filter(m=>m.action==="torrent-file").length;
 await complete(8);assert.equal(count(),0);storage.torrentGrabber=true;storage.autoTakeover=false;
 torrentItem(9);await complete(9);await complete(9);assert.equal(count(),1);
 torrentItem(10);items.get(10).danger="uncommon";await complete(10);assert.equal(count(),1);await change(10,"accepted");assert.equal(count(),2);
 let scan,click,setting;const anchor={getAttribute:key=>key==="href"?link:"",getClientRects:()=>[{}]};
 const ext={runtime:{id:"test",getURL:chrome.runtime.getURL,onMessage:{addListener:f=>scan=f},sendMessage:async m=>({ok:true})},storage:{local,onChanged:{addListener:f=>setting=f}}};
 vm.runInNewContext(fs.readFileSync(path.join(__dirname,"../extension/torrent-grabber.js"),"utf8"),{URL,chrome:ext,document:{addEventListener:(k,f)=>click=f,querySelectorAll:()=>[anchor,anchor]}});
 let list;scan({type:"find-magnets"},{id:"test",url:ext.runtime.getURL("popup.html")},r=>list=r.items);assert.equal(list.length,1);assert.equal(list[0].name,"Example");
 let intercepted=0;const event={target:{closest:()=>anchor},isTrusted:true,button:0,preventDefault:()=>intercepted++,stopPropagation:()=>{}};
 click(event);click({...event,isTrusted:false});setting({torrentGrabber:{newValue:false}},"local");click(event);assert.equal(intercepted,1);
 console.log("PASS independent magnet grabber, click and scan, duplicate prevention, disabled setting, torrent warning and safe completion");
 assert(!src.includes("acceptDanger("),"Automatic warning acceptance present");
 console.log("PASS: explicit browser Keep decision enables handoff; pending/new warnings remain untouched; completed files not redownloaded.");
})().catch(e=>{console.error(e);process.exitCode=1;});
