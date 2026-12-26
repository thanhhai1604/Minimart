const fs=require('fs'),vm=require('vm'),assert=require('node:assert/strict');
const src=fs.readFileSync(__dirname+'/../MiniMart.Web/wwwroot/js/POS/ThanhToanPOS.js','utf8');
const data=new Map();
const ctx={document:{getElementById:()=>({hidden:true})},MutationObserver:class{observe(){}},indexedDB:{open(){
 const req={result:{close(){},transaction(){
 const tx={objectStore(){return {get(k){return {result:data.get(JSON.stringify(k))}},put(v,k){data.set(JSON.stringify(k),v)}}}};
 queueMicrotask(()=>tx.oncomplete());return tx;
 }}};
 queueMicrotask(()=>req.onsuccess());return req;
}}};
ctx.window=ctx;
vm.runInNewContext(src.replace('{checkout};','{checkout,local,enabled,merge,catalog};'),ctx);
const {local,enabled}=ctx.POSPayments;
(async()=>{
 const a={st:'S1',pos:'01'},methods=['A','B','C','D','E'].map(id=>({id,active:true}));
 assert.equal((await local(a)).length,0);
 await local(a,['A','C','E']);
 assert.equal((await local({...a,pos:'02'})).length,0);
 assert.equal((await local({...a,st:'S2'})).length,0);
 assert.deepEqual(enabled(methods,await local({...a,nv:'other'})).map(x=>x.id),['A','C','E']);
 methods[2].active=false;
 assert.deepEqual(enabled(methods,await local(a)).map(x=>x.id),['A','E']);
 ctx.fetch=async()=>({ok:true,json:async()=>({...a,nv:'N',success:true})});
 ctx.POSIndexedDB={layThongTinDongBo:async()=>({DaDongBoLanDau:true,MaST:a.st,MaPOS:a.pos}),
 layTatCa:async t=>{assert.equal(t,'PTTHANHTOAN');return methods.map(m=>({MaPTTT:m.id,TenPTTT:m.id,TrangThai:Number(m.active)}))}};
 const active=(await ctx.POSPayments.catalog(true)).methods;
 assert.deepEqual(active.map(x=>x.id),['A','B','D','E']);
 const saved=ctx.POSPayments.merge(await local(a),new Set(active.map(x=>x.id)),['A']);
 assert.equal(saved.join(','),'C,A');
 assert.equal(enabled(active,saved).length,1);
 methods[2].active=true;
 await local(a,saved);
 methods.push({id:'NEW',active:true});
 const synced=(await ctx.POSPayments.catalog(false)).methods;
 assert.equal(enabled(synced,await local(a)).map(m=>m.id).join(','),'A,C');
 assert.equal(enabled(synced,await local(a)).some(m=>m.id==='NEW'),false);
 await local(a,[]);assert.equal(enabled(methods,await local(a)).length,0);
 console.log('PASS POS isolation, cashier change, BO filtering, all off');
})().catch(e=>{console.error(e);process.exitCode=1});
