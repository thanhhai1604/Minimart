// Chạy bằng node tests/BanHang.test.cjs, không gọi API hoặc cơ sở dữ liệu thật.
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const nodes={},listeners={};
function el(id){
 return nodes[id]??={id,value:'',hidden:false,classList:{contains(){return false},toggle(){},add(){},remove(){}},
  addEventListener(){},append(){},replaceChildren(){},focus(){},select(){},showModal(){this.open=true},close(){this.open=false},
  checkValidity(){return true},querySelector(q){return q===':checked'?{value:'id'}:null}};
}
const shift={maST:'S',maPOS:'P',maNV:'N',maCa:'C'};
const data=new Map(),requests=[];
const context={console,document:{getElementById:el,createElement:el,addEventListener(k,f){listeners[k]=f},
 querySelector:q=>q.startsWith('meta')?{content:'GUEST'}:q.startsWith('#posAnti')?{value:'csrf'}:null},
 sessionStorage:{getItem:k=>data.get(k),setItem:(k,v)=>data.set(k,v)},
 POSMainScreen:{coTheBanHang:()=>true,layTrangThaiCa:()=>({caBanHang:shift})},
 POSIndexedDB:{
  async layTatCa(){return []},
  async timTheoIndex(t,i,v){return v==='123'?[{MaSP:'A',TenSP:'Sữa',DonViTinh:'Hộp',MaThue:'VAT'}]:[]},
  async lay(t,k){
   if(t==='SANPHAM'&&k==='B')return {MaSP:'B',TenSP:'Táo',DonViTinh:'kg'};
   if(t==='THUE')return {ThueSuat:5};
   if(t==='KHACHHANG')return {MaKH:'KH01',SoDT:'0900',TenKH:'An',DiemKhaDung:500};
   if(t==='SANPHAMTONKHO'){assert.equal(k[0],'S');return {GiaBan:k[1]==='A'?10500:20000,TrangThaiKinhDoanh:1}}
  }
 },
 addEventListener(){},async fetch(url,options){
  requests.push(url);
  if(url.endsWith('/current'))return {ok:true,json:async()=>({success:true,shiftStatus:'ACTIVE_SHIFT',shift,permissions:{canSell:true,canHoldOrder:true,canRestoreHeldOrder:true}})};
  assert.equal(options.headers.RequestVerificationToken,'csrf');
  const body=JSON.parse(options.body);
  assert.equal(body.maCa,'C');
  return {ok:true,json:async()=>({success:body.xacNhan.tenDN==='approver'})};
 }};
context.window=context;
const src=fs.readFileSync(path.join(__dirname,'../MiniMart.Web/wwwroot/js/POS/BanHang.js'),'utf8');
vm.runInNewContext(src.replace('window.MiniMartSales={enter,leave};',
 'window.api={enter,leave,fn,scan,draw,edit,customer,get:()=>cart,wait:()=>queue,submit:async()=>{await action();dismiss();draw()},hold,cancelOrder,confirmCancel,totals,held:()=>held,verifyShift};'),context);
const api=context.api;
const scan=v=>{el('sCode').value=v;el('sScan').onsubmit({preventDefault(){}})};
(async()=>{
 await assert.rejects(api.verifyShift({...shift,maPOS:'other'}));
 await api.enter();
 assert.equal(el('sF6').disabled,true);
 assert(!el('sWho').innerHTML.includes('GUEST'));
 el('sPlus').onclick();scan('123');scan('123');await api.wait();
 assert.equal(api.get().items[0].qty,3);
 assert.match(el('sSummary').innerHTML,/1.500 ₫/);
 assert(!el('sSummary').innerHTML.includes('s-order-note'));
 const before=requests.length;
 api.edit();el('sQty').valueAsNumber=4;await api.submit();assert.equal(requests.length,before);
 api.edit();el('sQty').valueAsNumber=3;el('sUser').value='cashier';await assert.rejects(api.submit());
 assert.equal(api.get().items[0].qty,4);el('sUser').value='approver';await api.submit();
 assert(requests.at(-1).endsWith('authorize-quantity'));
 for(const weight of [1.25,2.1]){
  await api.scan('B',0,9);el('sQty').valueAsNumber=weight;await api.submit();
 }
 assert.equal(api.get().items.length,3);
 assert.equal(api.totals(api.get()).units,5);
 api.fn(6);el('sUser').value='cashier';await assert.rejects(api.submit());
 assert.equal(api.get().items.length,3);
 el('sUser').value='approver';await api.submit();
 assert.equal(api.get().items[0].qty,1.25);
 assert(requests.at(-1).endsWith('authorize-remove-item'));
 assert(el('sF6').disabled);
 api.customer();el('sFind').value='KH01';await api.submit();assert.match(el('sWho').innerHTML,/500/);
 api.fn(4);el('sText').value='Giao hàng\n<test>';await api.submit();
 const summary=el('sSummary').innerHTML;
 assert(summary.indexOf('s-order-note')>summary.indexOf('</details>'));
 assert(summary.includes('&lt;test&gt;'));
 api.hold();const overview=el('sFields').innerHTML.split('<small class="s-reminder">')[0];
 api.cancelOrder();assert(el('sFields').innerHTML.startsWith(overview));
 el('sContinue').onclick();assert.equal(el('sCheckout').hidden,false);el('sBack').onclick();
 api.cancelOrder();el('sPark').onclick();assert.equal(api.held().length,1);assert.equal(api.get().items.length,0);
 scan('123');await api.wait();api.cancelOrder();el('sDiscard').onclick();
 el('sUser').value='cashier';await assert.rejects(api.submit());assert.equal(api.get().items.length,1);
 el('sUser').value='approver';await api.submit();assert(requests.at(-1).endsWith('authorize-cancel-order'));assert.equal(api.get().items.length,0);
 assert.equal(api.held().length,1);assert(!JSON.stringify([...data]).includes('approver'));
 scan('123');await api.wait();api.confirmCancel(api.held()[0],true);
 el('sUser').value='cashier';await assert.rejects(api.submit());assert.equal(api.held().length,1);
 el('sUser').value='approver';await api.submit();assert.equal(api.held().length,0);assert.equal(api.get().items.length,1);
 const sale=api.get();
 sale.paymentLines=[['CHUYENKHOAN',6000]];
 api.edit(true);el('sUser').value='approver';await assert.rejects(api.submit(),/trực tuyến/);
 assert.equal(sale.items.length,1);
 sale.paymentLines=[['TIENMAT',10000]];await assert.rejects(api.submit(),/sản phẩm cuối/);
 sale.paymentLines=[['DIEMTHUONG',20000]];api.customer();assert.match(el('sTitle').textContent,/điểm thưởng/);
 console.log('PASS: session, scan queue, VAT, kg, F6, customer, notes, checkout, hold, cancel');
})().catch(e=>{console.error(e);process.exitCode=1});
