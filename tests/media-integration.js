const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict"),cp=require("node:child_process");
const dir=path.resolve(process.argv[2]), exe=path.join(dir,"ChariDownloadManager.exe");
const media=path.join(dir,"MediaTools");
const origin="chrome-extension://accddcmpihfonooamjhobolpncikkbmj/";
function native(msg,source=origin){
 const body=Buffer.from(JSON.stringify(msg)),hdr=Buffer.alloc(4);hdr.writeUInt32LE(body.length);
 const out=cp.execFileSync(exe,[source],{input:Buffer.concat([hdr,body]),windowsHide:true,timeout:15000});
 assert.equal(out.readUInt32LE(),out.length-4);return JSON.parse(out.subarray(4));
}
const id="abcdefghijk",query={action:"youtube-list",id};
const audio=(format_id,ext)=>({format_id,ext,acodec:ext==="webm"?"opus":"mp4a",protocol:"https",vcodec:"none",filesize:2000,abr:ext==="webm"?150:128});
const video=(format_id,ext,height)=>({format_id,ext,height,protocol:"https",vcodec:ext==="mp4"?"avc1.4":"vp9",acodec:"none",filesize:6000});
const sample={id,title:"Test / file",duration:10,availability:"public",live_status:"not_live",formats:[
 audio("140","m4a"),audio("251","webm"),video("137","mp4",1080),video("248","webm",1080),
 {...video("18","mp4",360),acodec:"mp4a"},{...video("999","mp4",4320),has_drm:true},
 {...video("22","mp4",720),filesize:null,tbr:1000},video("--exec","mp4",9000)
]};
const load=patch=>fs.writeFileSync(path.join(media,"sample.json"),JSON.stringify({...sample,...patch}));
load({});
const r=native(query);assert.equal(r.ok,true,r.error);const rows=r.menu.rows;
assert.equal(rows.length,6);
assert.equal(rows.find(v=>v.selector==="137+140").bytes,8000);
assert(rows.find(v=>v.selector==="248+251").estimate);
assert(!rows.find(v=>v.selector==="18").estimate);
assert.equal(rows.find(v=>v.selector==="22+140").bytes,1252000);
assert.equal(rows.find(v=>v.format==="mp3").bytes,240000);
for(const patch of [{id:"wrong"},{is_live:true},{availability:"private"},{has_drm:true},{formats:[video("137","mp4",1080)]}]){
 load(patch);assert(!native(query).ok);
}
assert(!native(query,"chrome-extension://other/").ok);
assert(!native({...query,id:"abcdefghijk & cmd"}).ok);
for(const selector of ["bestaudio","137+140;whoami","1\n","--exec","140/22"])assert(!native({action:"youtube-save",id,format:"mp4",selector}).ok);
load({});
const reply=native({action:"youtube-save",id,title:"Class 1 / Question?",selector:"137+140",format:"mp4",bytes:8000});
assert(reply.ok,reply.error);
const inbox=path.join(dir,"BrowserInbox"),files=fs.readdirSync(inbox);assert.equal(files.length,1);assert(files[0].endsWith(".request"));
const job=JSON.parse(fs.readFileSync(path.join(inbox,files[0]),"utf8"));assert.equal(job.selector,"137+140");assert.equal(job.expected,"8000");assert.equal(job.url,"https://www.youtube.com/watch?v="+id);assert(job.name.endsWith(".mp4")&&!job.name.includes("/"));
console.log("PASS native framing, video identity, selectors, format pairing, estimates, missing audio, private/live/DRM rejection");

const magnet="magnet:?xt=urn:btih:0123456789abcdef0123456789abcdef01234567&dn=Test%20fixture";
const encoded=magnet.replace("urn:btih:","urn%3Abtih%3A");
const torrent=path.join(dir,"fixture data.torrent");
fs.writeFileSync(torrent,"d4:infod4:name7:fixtureee");
assert(native({action:"ping"}).torrentGrabber);
assert(native({action:"torrent",url:magnet}).ok);
assert(native({action:"torrent-file",url:torrent}).ok);
assert(!native({action:"torrent",url:"magnet:?dn=xt=urn:btih:0123456789abcdef0123456789abcdef01234567"}).ok);
assert(!native({action:"torrent-file",url:exe}).ok);
for(const [args,rc] of [
 [["--open-magnet",encoded],0],[["--open-torrent",torrent],0],
 [["--open-magnet","https://example.invalid/"],2],[["--open-torrent",exe],2],
 [["--open-magnet",magnet,"extra"],2],[["--open-magnet",magnet+"\n"],2]
]){
 const result=cp.spawnSync(exe,args,{windowsHide:true,timeout:7500});
 assert.equal(result.status,rc,JSON.stringify(args));
}
const queued=fs.readdirSync(inbox).map(name=>JSON.parse(fs.readFileSync(path.join(inbox,name),"utf8"))).filter(q=>q.kind==="torrent");
assert.equal(queued.length,4);assert.equal(queued.filter(q=>q.url===magnet).length,2);assert.equal(queued.filter(q=>q.url===torrent).length,2);
console.log("PASS native and Windows command-line magnets, encoded info hash, .torrent paths with spaces, invalid inputs refused");
