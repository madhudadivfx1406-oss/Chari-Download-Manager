const assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),path=require("node:path");
const ctx=vm.createContext({URL});vm.runInContext(fs.readFileSync(path.join(__dirname,"../extension/media-utils.js"),"utf8"),ctx);
const M=ctx.ChariMedia;
for(const format of ["mp4","mp3","mxf","webm"]){const r=M.candidate("/sample."+format,"https://example.test/", "",1920,1080);assert.equal(r.format,format.toUpperCase());assert.match(M.label(r,1048576),/1.0 MiB/)}
for(const url of ["blob:https://example.test/x","https://example.test/playlist.m3u8","https://example.test/manifest.mpd","https://www.youtube.com/foo.mp4","https://r1.googlevideo.com/example.mp4","https://user:secret@example.test/foo.mp4","https://example.test/not-a-file"])assert.equal(M.candidate(url,"https://example.test/"),null);
assert.equal(M.size(0),"Size unknown");
console.log("PASS source format, resolution and size display; streaming URLs and embedded credentials not treated as files");
const a=M.youtubePage("https://www.youtube.com/watch?v=abcdefghijk","(123) First video - YouTube");
const b=M.youtubePage("https://www.youtube.com/watch?v=12345678901","Second video - YouTube");
assert.equal(a.title,"First video");assert.equal(b.title,"Second video");assert.notEqual(a.id,b.id);assert.equal(a.ownerStudio,"https://studio.youtube.com/video/abcdefghijk/edit");
assert.equal(M.youtubePage("https://www.youtube.com/shorts/abcdefghijk","Short").id,a.id);
assert.equal(M.youtubePage("https://youtube.com.example.test/watch?v=abcdefghijk","Fake"),null);
assert.equal(M.youtubePage("https://www.youtube.com/feed/subscriptions","Home"),null);
assert.equal(M.youtubePage("https://www.youtube.com/watch?v=bad","Invalid"),null);
console.log("PASS current YouTube video identity, title, Shorts and ownership-bound Studio URL");
const button=(label,visible=true,disabled=false)=>({disabled,textContent:label,getAttribute(n){return n==="aria-label"?label:null},getClientRects(){return visible?[{}]:[]}});
const more=button("More actions"), direct=button("Download"), hidden=button("Download",false), disabled=button("Download",true,true);
function mockDoc(list,menu){return {querySelector(){return {querySelectorAll(sel){return sel.includes("More actions")?list.filter(e=>e.textContent==="More actions"):list}}},querySelectorAll(){return menu||[]}}}
assert.equal(M.nativeOfflineAction(mockDoc([direct,more])).kind,"direct");
assert.equal(M.nativeOfflineAction(mockDoc([hidden,disabled,more])).kind,"menu");
assert.equal(M.nativeOfflineAction(mockDoc([disabled])).kind,"missing");
assert.equal(M.nativeOfflineMenuItem(mockDoc([],[hidden,direct])),direct);
assert.equal(M.nativeOfflineMenuItem(mockDoc([],[hidden])),null);
console.log("PASS official download control is selected only when visible and not disabled");
const saved=button("Remove from downloads");assert.equal(M.nativeOfflineAction(mockDoc([saved,more])).kind,"saved");assert.equal(M.nativeOfflineSaved(mockDoc([],[saved])),true);assert.equal(M.nativeOfflineMenuItem(mockDoc([],[saved])),null);console.log("PASS saved video state does not offer download or removal");