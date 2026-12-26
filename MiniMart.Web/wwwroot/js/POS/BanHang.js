(() => {
"use strict";
const $=id=>document.getElementById(id), host=$('posContentBody'), main=window.POSMainScreen, db=window.POSIndexedDB;
const root=$('sale');
const paths={
 person:'M16 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0M4 21v-2q0-5 8-5t8 5v2',
 qty:'M3 8h8M7 4v8m6 4h8M4 20 20 4',
 hold:'M4 3h13l4 4v14H3V3h1M8 3v6h8V3M8 21v-7h8v7',
 note:'M5 3h14v18l-3-2-4 2-4-2-3 2zM8 8h8M8 12h6',
 edit:'M13 5H4v16h16v-9M9 15l1-4L19 2l3 3-9 9z',
 trash:'M3 6h18M9 6V3h6v3M6 6l1 15h10l1-15M10 10v7m4-7v7',
 scan:'M3 8V3h5m8 0h5v5M3 16v5h5m8 0h5v-5M7 7v10m4-10v10m3-10v10m3-10v10',
 pay:'M2 5h20v14H2zM2 10h20M6 15h3'
};
const icon=k=>'<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="'+paths[k]+'"/></svg>';
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const num=n=>n.toLocaleString('vi-VN',{maximumFractionDigits:3}),cash=n=>num(n)+' ₫';
const labels=['Khách hàng','Nhập số lượng','Lưu tạm','Ghi chú đơn hàng','Ghi chú sản phẩm','Hủy sản phẩm'];
const dialog=$('sDialog'),code=$('sCode');
// Hộp thoại báo lỗi vẫn cần hiển thị khi không thể mở màn hình.
function showEntryError(title,detail){
 const box=document.createElement('dialog');
 box.className='pos-sales-alert';
 box.innerHTML='<form method="dialog"><h2></h2><p></p><button type="submit">Đóng</button></form>';
 box.querySelector('h2').textContent=title;
 box.querySelector('p').textContent=detail;
 box.onclose=()=>box.remove();
 document.body.append(box);
 box.showModal();
}
let shift,storageKey,cart,held,index=-1,next=1,action,busy=false,queue=Promise.resolve(),epoch=0;
const guest='KHVLMINIMART';
const isGuest=c=>!c||c.MaKH===guest;
const empty=()=>({items:[],maKH:guest,customer:null,note:''});
function who(c){
 if(isGuest(c))return '<b>Khách hàng vãng lai</b>';
 return '<b>'+esc(c.TenKH)+'</b><br><small>'+esc(c.MaKH)+' - '+esc(c.SoDT)+'</small><br><span class="s-points">Điểm khả dụng: <b>'+ (c.DiemKhaDung==null?'—':num(+c.DiemKhaDung))+'</b></span>';
}

const active=()=>!root.hidden && $('sCheckout').hidden;
// Chỉ bán hàng trên đúng phiên và quầy đã được máy chủ xác nhận.
let permissionSet={}, opening=false;
function sameShift(a,b){
 return !!a && !!b && ['maCa','maNV','maST','maPOS'].every(k=>a[k] && a[k]===b[k]);
}
function allowed(){
 return !root.hidden && main.coTheBanHang() && sameShift(main.layTrangThaiCa().caBanHang,shift)
    && !$('posConnection')?.classList.contains('is-offline');
}
async function verifyShift(ca){
 const response=await fetch('/api/pos/shift/current',{
  cache:'no-store',credentials:'same-origin',
  headers:{Accept:'application/json','X-POS-UUID':window.miniMartDeviceUUID||''}
 });
 if(response.status===401){
  location.replace('/POSClient/Login');
  throw Error('Phiên đăng nhập đã hết hạn.');
 }
 const data=await response.json();
 if(!response.ok || !data.success || data.shiftStatus!=='ACTIVE_SHIFT' ||
    !data.permissions?.canSell || !sameShift(ca,data.shift) || data.shift.thoiGianDong){
  throw Error(data.message||'Ca đã thay đổi. Hãy tải lại màn hình để kiểm tra trước khi bán hàng.');
 }
 return data.permissions;
}
const rights=()=>permissionSet;
const focus=()=>{if(active()&&!dialog.open)code.focus()};
function commit(order,holds=held){
 if(!allowed())throw Error('Ca bán hàng đã thay đổi. Vui lòng kiểm tra lại.');
 order={...order,maKH:isGuest(order.customer)?guest:order.customer.MaKH};
 if(order.paymentLines?.length){
  const online=order.paymentLines.reduce((sum,[id,n])=>sum+(['CHUYENKHOAN','MOMO'].includes(id)?n:0),0);
  if(online>totals(order).total)throw Error('Giá trị đơn không thể thấp hơn khoản trực tuyến đã nhận ('+cash(online)+').');
  if(!order.items.length)throw Error('Vui lòng xóa các khoản đã thêm trong Thanh Toán trước khi bỏ sản phẩm cuối cùng.');
 }
 sessionStorage.setItem(storageKey,JSON.stringify({cart:order,held:holds}));
 cart=order;held=holds;
}
function popup(title,html,fn,ok='Xác nhận'){
 dialog.classList.toggle('s-risk',title.startsWith('Hủy'));
 dialog.classList.toggle('s-saving',title==='Lưu Tạm Đơn Hàng');
 dialog.classList.toggle('s-warning',false);
 $('sActions').hidden=false;
 action=fn;$('sTitle').textContent=title;$('sFields').innerHTML=html;$('sError').hidden=true;
 $('sOK').textContent=ok;$('sCancel').hidden=!fn;
 if(!dialog.open)dialog.showModal();
 const input=dialog.querySelector('input:not([type=radio]),textarea');
 input?.focus();input?.select();
}
function info(title,body){
 if(root.hidden)return showEntryError(title,body);
 popup(title,'<p class="s-message">'+esc(body)+'</p>',null,'Đóng');
 dialog.classList.toggle('s-warning',true);
 $('sOK').focus();
}
function dismiss(){dialog.close();$('sFields').replaceChildren();action=null;focus()}
dialog.oncancel=e=>{e.preventDefault();if(!busy)dismiss()};
$('sCancel').onclick=dismiss;$('sClose').onclick=()=>{if(!busy)dismiss()};
$('sForm').onsubmit=async e=>{
 e.preventDefault();if(busy)return;
 busy=true;$('sCancel').disabled=$('sOK').disabled=true;
 try{if(action && await action()===false)return;dismiss();draw()}
 catch(err){$('sError').hidden=false;$('sError').textContent=err.message;if($('sPass'))$('sPass').value=''}
 finally{busy=false;$('sCancel').disabled=$('sOK').disabled=false}
};
const line=(a,b)=>`<div class="s-row"><span>${a}</span><b>${b}</b></div>`;
function totals(order){
 let total=0,units=0,kg=0;const tax={};
 for(const p of order.items){
  total+=p.sum;
  if(p.kg){kg+=p.qty;units++;}else units+=p.qty;
  if(p.rate>0)tax[p.rate]=(tax[p.rate]||0)+p.sum*p.rate/(100+p.rate);
 }
 return {total,units,kg,tax};
}
function orderNote(order=cart){
 const text=order.note?.trim();
 return text ? '<section class="s-order-note"><h3>'+icon('note')+' Ghi chú đơn hàng</h3><p>'+esc(text)+'</p></section>' : '';
}
function orderOverview(order=cart){
 return '<section class="s-box"><h3>Thông tin khách hàng</h3>'+who(order.customer)+'</section>'+
  '<section class="s-box"><h3>Thông tin đơn hàng</h3>'+summary(order)+'</section>'+orderNote(order);
}
function summary(order=cart){
 const {total,units,kg,tax}=totals(order);
 const vat=Object.keys(tax).filter(r=>Math.round(tax[r])>0).sort((a,b)=>a-b);
 const vatTotal=vat.reduce((s,r)=>s+Math.round(tax[r]),0);
 return line('Số lượng',num(units))+
 `<div style="margin:16px 0"><small>Tổng tiền</small><div class="s-total">${cash(total)}</div></div>`+
 (vatTotal?`<details class="s-tax"><summary>Bao gồm thuế <strong>${cash(vatTotal)}</strong></summary>${vat.map(r=>line('Thuế '+num(+r)+'%',cash(Math.round(tax[r])))).join('')}</details>`:'');
}
function draw(){
 const c=cart.customer;
 $('sWho').innerHTML=who(c);
 $('sCustomer').textContent=isGuest(c)?'+ Chọn':'Thay đổi';
 $('sF6').disabled=!cart.items[index];
 $('sVoid').disabled=!cart.items.length;
 $('sHeld').textContent='Đơn lưu tạm · '+held.length;
 $('sHeld').disabled=!held.length||!rights().canRestoreHeldOrder;
 setNext(next);
 $('sF3').disabled=!cart.items.length||!rights().canHoldOrder;
 $('sF5').disabled=!cart.items[index];
 $('sPay').disabled=!cart.items.length;
 $('sEmpty').hidden=!!cart.items.length;

 $('sRows').innerHTML=cart.items.map((p,i)=>`<tr data-i="${i}" aria-selected="${i===index}"><td><b>${esc(p.name)}</b><br><small>${esc(p.id)} · ${esc(p.unit)}</small><div class="s-note">${esc(p.note)}</div></td><td>${cash(p.price)}</td><td><button data-edit="qty" title="Điều chỉnh số lượng có xác nhận">${num(p.qty)} ${icon('edit')}</button></td><td><b>${cash(p.sum)}</b></td><td><button data-edit="note" title="Ghi chú sản phẩm (F5)">${icon('note')}</button></td><td><button data-edit="delete" title="Hủy sản phẩm (F6)" aria-label="Hủy dòng ${i+1}">${icon('trash')}</button></td></tr>`).join('');
 const expanded=$('sSummary').querySelector('details')?.open;
 $('sSummary').innerHTML=summary()+orderNote();
 const vat=$('sSummary').querySelector('details');
 if(vat && expanded)vat.open=true;
}
function step(value,kg=false){
 const min=kg?0.001:1;
 return `<div class="s-step"><button type="button" data-d="-1" aria-label="Giảm">−</button><input id="sQty" type="number" min="${min}" max="9999" step="${min}" value="${value}" required aria-label="Số lượng"><button type="button" data-d="1" aria-label="Tăng">+</button></div><small>${kg?'Khối lượng (kg) · Tối đa 3 chữ số thập phân':'Số lượng từ 1 đến 9999'} · Enter để xác nhận</small>`;
}
$('sFields').onclick=e=>{
 const b=e.target.closest('[data-d]');if(!b)return;
 const q=$('sQty');q.value=Math.min(9999,Math.max(+q.min,(q.valueAsNumber||0)+Number(b.dataset.d))).toFixed(q.step==='1'?0:3);q.oninput?.();q.focus();
};
function qty(){
 const q=$('sQty');if(!q.checkValidity())throw Error('Số lượng không hợp lệ.');return q.valueAsNumber;
}
function add(product,n){
 const old=product.kg?null:cart.items.find(x=>!x.kg&&x.id===product.id);
 if(old && (old.price!==product.price||old.rate!==product.rate||old.kg!==product.kg)) throw Error('Giá, thuế hoặc đơn vị đã thay đổi. Hãy kiểm tra đơn.');
 const value=Math.round(((old?.qty||0)+n)*1000)/1000;
 if(value>9999)throw Error('Số lượng cộng dồn tối đa là 9999.');
 const item={...product,qty:value,sum:Math.round(product.price*value),note:old?.note||''};
 commit({...cart,items:[item,...cart.items.filter(x=>x!==old)]});
 index=0;draw();$('sScroll').scrollTop=0;$('sStatus').textContent='Đã thêm '+num(n)+' '+product.unit+' · '+product.name;
}
async function scan(raw,version,requestedQty=next){
 if(version!==epoch||!active())return;
 if(!allowed())throw Error('Cần kết nối trực tuyến và ca đang mở.');
 const matches=await db.timTheoIndex('SANPHAM','UPC',raw);
 if(matches.length>1)throw Error('UPC trùng nhiều sản phẩm. Vui lòng nhập mã sản phẩm.');
 const p=matches[0]||await db.lay('SANPHAM',raw);
 if(!p)throw Error('Không tìm thấy sản phẩm có mã “'+raw+'”. Vui lòng kiểm tra hoặc quét lại mã.');
 const stock=await db.lay('SANPHAMTONKHO',[shift.maST,p.MaSP]);
 if(!stock||Number(stock.TrangThaiKinhDoanh)!==1||stock.GiaBan==null||!(+stock.GiaBan>=0))throw Error('Sản phẩm chưa có giá bán hợp lệ tại siêu thị này.');
 const tax=p.MaThue?await db.lay('THUE',p.MaThue):null;
 if(p.MaThue && tax?.ThueSuat==null)throw Error('Thiếu thông tin thuế của sản phẩm.');
 let rate=Number(tax?.ThueSuat||0);
 if(rate>0&&rate<1)rate=Math.round(rate*10000)/100;
 if(!(rate>=0&&rate<=100))throw Error('Thuế suất không hợp lệ.');
 const item={id:p.MaSP,name:p.TenSP,price:+stock.GiaBan,unit:p.DonViTinh||'SP',rate,kg:/^(kg|kilogram|ký|kí)$/i.test(String(p.DonViTinh).trim())};
 if(version!==epoch||!active())return;
 if(item.kg){
  draw();
  popup('Nhập khối lượng',esc(item.name)+step(1,true),()=>add(item,qty()));
 }else add(item,requestedQty);
}
let pending=0;
$('sScan').onsubmit=e=>{
 e.preventDefault();const raw=code.value.trim();if(!raw)return;code.value='';
 const version=epoch;const requestedQty=next;setNext(1);pending++;
 queue=queue.then(async()=>{
  if(version!==epoch)return;
  if(dialog.open)await new Promise(resolve=>dialog.addEventListener('close',resolve,{once:true}));
  try{await scan(raw,version,requestedQty)}catch(err){if(version===epoch)info('Không thể thêm sản phẩm',err.message)}
  if(dialog.open)await new Promise(resolve=>dialog.addEventListener('close',resolve,{once:true}));
 }).finally(()=>{pending--;focus()});
};
function customer(){
 if(cart.paymentLines?.some(([id])=>id==='DIEMTHUONG'))
  return info('Đơn đã dùng điểm thưởng','Hãy xóa các dòng điểm thưởng trong Thanh Toán trước khi đổi khách hàng.');
 popup('Tìm khách hàng',`<div class="s-row"><label style="display:block"><input type="radio" name="lookup" value="id" checked> Mã khách hàng</label><label style="display:block"><input type="radio" name="lookup" value="phone"> Số điện thoại</label></div><input id="sFind" required placeholder="Nhập mã hoặc số điện thoại" aria-label="Thông tin tìm kiếm">${cart.customer?'<button type="button" id="sRemove">Chuyển về khách hàng vãng lai</button>':''}`,async()=>{
  const raw=$('sFind').value.trim(),byPhone=dialog.querySelector(':checked').value==='phone';
  const version=epoch;
  if(!raw)throw Error('Vui lòng nhập thông tin.');
  const phone=v=>String(v||'').replace(/[ .()-]/g,'').replace(/^\+84/,'0');
  if(byPhone&&!/^\d+$/.test(phone(raw)))throw Error('Số điện thoại không hợp lệ.');
  const found=byPhone?(await db.layTatCa('KHACHHANG')).filter(c=>phone(c.SoDT)===phone(raw)):
    [await db.lay('KHACHHANG',raw)].filter(Boolean);
  if(version!==epoch)return false;
  if(!found.length){info('Không tìm thấy khách hàng','Không có khách hàng nào có '+(byPhone?'số điện thoại':'mã khách hàng')+' “'+raw+'”. Vui lòng kiểm tra và tìm lại.');return false}
  if(found.length>1)throw Error('Nhiều khách hàng dùng số này. Vui lòng tìm bằng mã.');
  const {MaKH,TenKH,SoDT,DiemKhaDung}=found[0];commit({...cart,customer:isGuest(found[0])?null:{MaKH,TenKH,SoDT,DiemKhaDung}});
 },'Tìm và thêm');
 if($('sRemove'))$('sRemove').onclick=()=>{commit({...cart,customer:null});dismiss();draw()};
}
function memo(product){
 const target=product?cart.items[index]:cart;if(!target)return;
 popup(product?'Ghi chú sản phẩm':'Ghi chú đơn hàng',`<label>${product?esc(target.name):'Nội dung'}<textarea id="sText" rows="4">${esc(target.note)}</textarea></label>`,()=>{
  const note=$('sText').value.trim();commit(product?{...cart,items:cart.items.map(p=>p===target?{...p,note}:p)}:{...cart,note});
 },'Lưu ghi chú');
}
function credentials(reason){
 return `<fieldset id="sApproval"><legend>Xác nhận của nhân viên khác</legend><small>Cần quyền ${reason}.</small><label>Tên đăng nhập<input required id="sUser" autocomplete="off"></label><label>Mật khẩu<input type="password" required id="sPass" autocomplete="new-password"></label></fieldset>`;
}
async function approve(kind,fields={}){
  if(!allowed())throw Error('Ca không còn hoạt động.');
  const token=document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
  if(!token)throw Error('Thiếu mã xác thực phiên.');
  const response=await fetch('/api/pos/shift/authorize-'+kind,{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/json',RequestVerificationToken:token,'X-POS-UUID':window.miniMartDeviceUUID||''},body:JSON.stringify({maCa:shift.maCa,...fields,xacNhan:{tenDN:$('sUser').value.trim(),matKhau:$('sPass').value}})});
  if(response.status===401){location.replace('/POSClient/Login');throw Error('Phiên đã hết hạn.')}
  const data=await response.json();
  if(!response.ok||!data.success)throw Error(data.message||Object.values(data.errors||{}).flat().join(' ')||'Xác nhận thất bại.');
}
function edit(remove=false){
 if(!allowed())return info('Không thể thao tác','Cần ca đang mở.');
 const p=cart.items[index];
 if(!p)return;
 const version=epoch;
 const desc=line('Sản phẩm',esc(p.name))+line('Mã sản phẩm',esc(p.id))+line('Số lượng',num(p.qty)+' '+esc(p.unit))+line('Thành tiền',cash(p.sum))+(p.note?line('Ghi chú',esc(p.note)):'');
 popup(remove?'Hủy sản phẩm':'Điều chỉnh số lượng',desc+(remove?'':step(p.qty,p.kg))+credentials(remove?'hủy sản phẩm':'giảm số lượng sản phẩm'),async()=>{
  const n=remove?0:qty();if(!remove&&n===p.qty)return;
  if(remove||n<p.qty)await approve(remove?'remove-item':'quantity',{maSP:p.id,soLuongCu:p.qty,soLuongMoi:n});
  if(epoch!==version||!cart.items.includes(p))throw Error('Đơn hàng đã thay đổi.');
  if(remove){
   commit({...cart,items:cart.items.filter(x=>x!==p)});
   index=-1;
   $('sStatus').textContent='Đã hủy '+p.name;
   return;
  }
  commit({...cart,items:cart.items.map(x=>x===p?{...x,qty:n,sum:Math.round(n*p.price)}:x)});
 },remove?'Xác Nhận Hủy':'Xác nhận');
 if(!remove){
  const q=$('sQty'), box=$('sApproval');
  q.oninput=()=>{
   box.hidden=box.disabled=!(q.valueAsNumber>0&&q.valueAsNumber<p.qty);
   if(box.hidden){$('sPass').value='';$('sUser').value=''}
  };
  q.oninput();
 }
}
function setNext(n){
 next=Math.min(9999,Math.max(1,n));
 $('sNext').textContent=String(next);
 $('sMinus').disabled=next===1;$('sPlus').disabled=next===9999;
}
function saveHeld(){
 if(!rights().canHoldOrder)throw Error('Không có quyền lưu tạm.');
 commit(empty(),[cart,...held]);index=-1;next=1;$('sStatus').textContent='Đã lưu tạm đơn hàng.';
}
function cancelOrder(){
 if(pending||busy||!cart.items.length)return;
 popup('Hủy Đơn Hàng',orderOverview()+`<div class="s-choices"><button type="button" class="s-primary" id="sContinue">Tiếp Tục Thanh Toán</button>
 <button type="button" id="sPark" class="s-orange">Lưu Tạm</button>
 <button type="button" id="sDiscard" class="s-danger">Xác Nhận Hủy</button></div>`,null);
 $('sActions').hidden=true;
 $('sContinue').onclick=()=>{dismiss();if(allowed())checkout(true)};
 $('sPark').disabled=!rights().canHoldOrder;
 $('sPark').onclick=()=>{
  try{saveHeld();code.value='';dismiss();draw()}
  catch(err){$('sError').hidden=false;$('sError').textContent=err.message}
 };
 $('sDiscard').onclick=()=>confirmCancel(cart,false);
 $('sContinue').focus();
}
function confirmCancel(order,parked){
 const version=epoch;
 popup(parked?'Hủy Đơn Lưu Tạm':'Hủy Đơn Hàng',orderOverview(order)+credentials('hủy đơn hàng'),async()=>{
  await approve('cancel-order');
  if(version!==epoch || !(parked?held.includes(order):cart===order))throw Error('Đơn hàng đã thay đổi.');
  if(parked)commit(cart,held.filter(x=>x!==order));
  else{commit(empty());index=-1;next=1;code.value=''}
  $('sStatus').textContent=parked?'Đã hủy đơn lưu tạm.':'Đã hủy đơn hàng.';
 },'Xác Nhận Hủy');
}
$('sVoid').onclick=cancelOrder;
$('sMinus').onclick=()=>{setNext(next-1);focus()};
$('sPlus').onclick=()=>{setNext(next+1);focus()};
function hold(){
 popup('Lưu Tạm Đơn Hàng',orderOverview()+'<small class="s-reminder">Đơn chỉ lưu trong cửa sổ POS này. Hãy khôi phục trước khi thoát hoặc đóng ca.</small>',saveHeld,'Lưu Tạm');
}
function restore(){
 if(!rights().canRestoreHeldOrder)return;
 const occupied=cart.items.length||cart.customer||cart.note;
 popup('Đơn lưu tạm',(occupied?'<small>Lưu đơn hiện tại trước khi khôi phục đơn khác.</small>':'')+'<div class="s-hold">'+held.map((o,i)=>`<div class="s-row"><button type="button" data-order="${i}" ${occupied?'disabled':''}>${esc(o.customer?.TenKH||'Khách hàng vãng lai')} · ${o.items.length} mặt hàng · ${cash(totals(o).total)}</button><button type="button" class="s-danger" data-drop="${i}">Hủy đơn</button></div>`).join('')+'</div>',null,'Quay lại');
 dialog.querySelectorAll('[data-drop]').forEach(b=>b.onclick=()=>confirmCancel(held[+b.dataset.drop],true));
 dialog.querySelectorAll('[data-order]').forEach(b=>b.onclick=()=>{
  const n=+b.dataset.order;commit(held[n],held.filter((_,i)=>n!==i));index=0;next=1;dismiss();draw();
 });
}
function fn(i){
 if(!active()||busy||pending||dialog.open||$('sF'+i).disabled)return;
 if(!allowed())return info('Không thể thao tác','Vui lòng kiểm tra ca và kết nối.');
 [customer,()=>popup('Nhập số lượng',step(next),()=>{next=qty()}),hold,()=>memo(false),()=>memo(true),()=>edit(true)][i-1]();
}
labels.forEach((_,i)=>$('sF'+(i+1)).onclick=()=>fn(i+1));
$('sCustomer').onclick=()=>fn(1);$('sNext').onclick=()=>fn(2);
$('sHeld').onclick=()=>{if(!pending)restore()};
$('sRows').onclick=e=>{
 const row=e.target.closest('[data-i]');if(!row||pending)return;
 index=+row.dataset.i;const op=e.target.closest('button')?.dataset.edit;draw();
 if(op==='qty')edit();else if(op==='note')fn(5);else if(op==='delete')fn(6);else focus();
};
function paid(id,receipt){
 const bill=receipt.HOADON[0], reward=receipt.rewards.find(x=>x.MaHD===id);
 const member=receipt.KHACHHANG.find(x=>x.MaKH===bill.MaKH);
 const cod=bill.TrangThai===0;
 const change=cod?Math.max(0,receipt.CHITIETTHANHTOAN.reduce((n,p)=>n+p.SoTienThanhToan,0)-bill.TongTienDonHang):bill.TienThua;
 const details=line('Mã đơn hàng',esc(id))+line('Tổng tiền',cash(bill.TongTienDonHang))+
  (cod?line('Cần thu khi giao',cash(receipt.CHITIETTHANHTOAN.find(p=>p.MaPTTT==='COD')?.SoTienThanhToan||0)):'')+
  line('Tiền thừa',cash(change||0))+
  (reward&&!isGuest(member)?line('Điểm đã dùng',num(reward.DiemTru))+
   line('Điểm đã cộng',num(reward.DiemCong))+line('Điểm khả dụng',num(member.DiemKhaDung)):'')+
  (cod?'<p class="s-message">BO sẽ cộng điểm cho khách thành viên sau khi xác nhận đã thu tiền và hoàn thành đơn.</p>':'');
 commit(empty());index=-1;next=1;code.value='';
 checkout(false);draw();
 $('sStatus').textContent='Đã lưu đơn '+id+' vào BO và máy POS.';
 popup(cod?'Đã lưu đơn COD · Chờ thu tiền':bill.TrangThai===1?'Thanh toán thành công':'Đã đồng bộ đơn hàng',
   details+'<button type="button" id="sViewOrders">Xem đơn hàng</button>',null,'Bán tiếp');
 $('sViewOrders').onclick=()=>{dismiss();$('menuDonHang').click()};
 $('sOK').focus();
}
function checkout(on){
 if(!on&&cart?.tender)on=true;
 $('sCheckout').hidden=!on;$('sCart').hidden=$('sBottom').hidden=on;
 $('sCustomer').hidden=$('sPay').hidden=$('sVoid').hidden=on;
 $('paySummary').hidden=!on;root.classList.toggle('paying',on);
 if(on){
  const order=cart;
  $('sAside').scrollTop=0;
  if(!window.POSPayments?.checkout){
   $('paymentOptions').textContent='Không nạp được ThanhToanPOS.js. Vui lòng tải lại POS.';
   return;
  }
  window.POSPayments.checkout(shift,order,totals(order).total,()=>allowed()&&cart===order&&!$('sCheckout').hidden,
   paid,
   ()=>{
     sessionStorage.setItem(storageKey,JSON.stringify({cart,held}));
     $('sWho').innerHTML=who(cart.customer);
   }).catch(err=>{
     console.error(err);
     $('paymentOptions').textContent='Không khởi tạo được thanh toán. Vui lòng kiểm tra phiên bản giao diện POS.';
   });
  $('sBack').focus();
 }else focus();
}
$('sPay').onclick=()=>{if(!pending&&allowed())checkout(true)};
$('sBack').onclick=()=>checkout(false);
document.addEventListener('keydown',e=>{
 if(root.hidden||document.querySelector('.modal.show')||e.altKey||e.ctrlKey||e.metaKey)return;
 if(/^F[1-6]$/.test(e.key)){e.preventDefault();if(!dialog.open&&!e.repeat){if(active())fn(+e.key[1]);else window.POSPayments?.hotkey(e.key)}return}
 if(dialog.open)return;
 if(!active()){if(e.key==='Escape'&&!cart?.tender)checkout(false);return}
 if(e.target===code && (e.key==='+'||e.key==='-')){
  e.preventDefault();setNext(next+(e.key==='+'?1:-1));return;
 }
 if(['ArrowUp','ArrowDown'].includes(e.key)&&cart.items.length){
  e.preventDefault();index=Math.max(0,Math.min(cart.items.length-1,index+(e.key==='ArrowUp'?-1:1)));
  draw();$('sRows').children[index].scrollIntoView({block:'nearest'});focus();
 }else if(e.key.length===1&&e.target!==code&&!e.target.matches('input,textarea'))focus();
},true);
function leave(){epoch++;if(dialog.open)dismiss();root.hidden=true;host.classList.remove('sale-mode')}
async function enter(){
 if(opening)return;
 if(!main?.coTheBanHang?.() || !main?.layTrangThaiCa?.()?.caBanHang)
  return showEntryError('Chưa thể bán hàng','Kiểm tra ca đang mở của bạn, quyền bán hàng và kết nối POS.');
 if(!db?.layTatCa)return showEntryError('Chưa tải được dữ liệu POS','Kiểm tra tệp IndexedDB.js và tải lại màn hình.');
 opening=true;
 const version=epoch;
 try{
 const ca=main.layTrangThaiCa().caBanHang;
 const permissions=await verifyShift(ca);
 if(version!==epoch || !main.coTheBanHang() || !sameShift(ca,main.layTrangThaiCa().caBanHang))return;
 permissionSet=permissions;
 const key='MiniMart.Sales.'+JSON.stringify([ca.maST,ca.maPOS,ca.maNV,ca.maCa]);
 if(storageKey!==key){
  const saved=JSON.parse(sessionStorage.getItem(key)||'null');
  if(saved && (!Array.isArray(saved.cart?.items)||!Array.isArray(saved.held)))
   throw Error('Không đọc được đơn trong phiên. Hãy kiểm tra dữ liệu trước khi tiếp tục.');
  shift=ca;storageKey=key;cart=saved?.cart||empty();held=saved?.held||[];
  index=cart.items.length?0:-1;next=1;code.value='';
 }
 if(!cart.tender)cart.maKH=isGuest(cart.customer)?guest:cart.customer.MaKH;
 root.hidden=false;host.classList.add('sale-mode');host.scrollTop=0;draw();checkout(false);
 }catch(err){
  if(version===epoch){
   leave();
   info('Không thể mở màn hình bán hàng',err instanceof TypeError?'Không kết nối được máy chủ POS.':err.message);
  }
 }finally{opening=false}
}
window.addEventListener('pos:banhang',e=>{e.preventDefault();enter()});
window.addEventListener('click',e=>{
 const b=e.target.closest('[data-shift-action="sales"],#btnWelcomeBanHang,#btnDanhSachBanHang,#posSidebarMenu [data-screen]');
 if(!b||b.disabled)return;
 if(b.matches('[data-shift-action="sales"],#btnWelcomeBanHang,#btnDanhSachBanHang,[data-screen="ban-hang"]')){
  e.preventDefault();e.stopImmediatePropagation();enter();
 }else if((opening||!root.hidden) && b.dataset.screen!=='mo-ca')leave();
},true);
window.addEventListener('pos:matketnoi',leave);
window.addEventListener('offline',leave);
window.MiniMartSales={enter,leave};
window.addEventListener('pos:dialog-error',e=>info('Không thể đóng ca',e.detail));
})();
