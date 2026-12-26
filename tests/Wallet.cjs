const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs');
const src=fs.readFileSync(__dirname+'/../MiniMart.Web/wwwroot/js/POS/ThanhToanPOS.js','utf8');
const elements={},el=id=>elements[id]??={hidden:true,append(){},replaceChildren(){}};
let poll,finished=false,requests=[];
const c={document:{getElementById:el,querySelector:()=>({value:'test'}),createElement:el},
 MutationObserver:class{observe(){}},crypto:require('node:crypto').webcrypto,setTimeout:f=>poll=f,
 fetch:async(url,o)=>{
 const d=JSON.parse(o.body),op=url.split('/').pop();requests.push(op);
 return {ok:true,json:async()=>({id:d.id,state:({qr:'waiting',status:'paid',finish:'done'})[op],momo:30000})};
 }};
c.window=c;
vm.runInNewContext(src.replace('{checkout,hotkey};','{flow,balance,amounts};'),c);
const {flow,balance,amounts}=c.POSPayments;
const o={items:[]},tick=()=>new Promise(resolve=>setImmediate(resolve));
const s=flow({maCa:'CA'},o,50000,()=>true,()=>finished=true,()=>{},0);
function draw(){s.bind(draw,balance(50000,0,amounts))}
(async()=>{
 draw();assert(el('pmFinish').disabled);
 assert.throws(()=>s.qr(51000));
 s.qr(30000);s.qr(30000);await tick();assert.equal(requests.length,1);
 assert(!amounts.has('MOMO'));assert(el('pmFinish').disabled);
 await poll();assert.equal(amounts.get('MOMO'),30000);assert(el('pmFinish').disabled);
 s.resume();await tick();assert.equal(amounts.get('MOMO'),30000);
 amounts.set('TIENMAT',20000);draw();assert(!el('pmFinish').disabled);
 el('pmFinish').onclick();el('pmFinish').onclick();await tick();
 assert(finished);assert.equal(requests.filter(x=>x==='finish').length,1);
 console.log('PASS pending, duplicate QR, verified payment, remaining, double submit');
})().catch(e=>{console.error(e);process.exitCode=1});
