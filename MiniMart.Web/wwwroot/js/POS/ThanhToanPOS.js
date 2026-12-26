(() => {
'use strict';
const $ = id => document.getElementById(id);
const key = c => [c.st,c.pos];
const enabled = (methods,ids) => methods.filter(m=>m.active && ids.includes(m.id));
const merge = (saved,visible,selected) => [...saved.filter(id=>!visible.has(id)),...selected];
const row = (tag,cls,text) => {
    const e=document.createElement(tag);
    e.className=cls;
    if(text!=null)e.textContent=text;
    return e;
};
// Kho riêng, không thuộc danh sách bảng đồng bộ hoặc xóa dữ liệu bán hàng.
async function local(c,ids){
    const db=await new Promise((resolve,reject)=>{
        const req=indexedDB.open('MiniMart.POS.Settings',1);
        req.onupgradeneeded=()=>req.result.createObjectStore('paymentMethods');
        req.onsuccess=()=>resolve(req.result);
        req.onerror=()=>reject(req.error);
    });
    try{
        return await new Promise((resolve,reject)=>{
            const tx=db.transaction('paymentMethods',ids?'readwrite':'readonly');
            const store=tx.objectStore('paymentMethods');
            const op=ids?store.put(ids,key(c)):store.get(key(c));
            tx.oncomplete=()=>resolve(ids||op.result||[]);
            tx.onabort=()=>reject(tx.error||Error('Không truy cập được cấu hình máy.'));
        });
    }finally{db.close()}
}
async function catalog(settings){
    const r=await fetch('/api/pos/shift/payment-methods?settings='+settings,{
        credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json','X-POS-UUID':window.miniMartDeviceUUID||''}
    });
    const data=await r.json();
    if(!r.ok||!data.success||!data.st||!data.pos||!data.nv)
        throw Error(data.message||'Không kiểm tra được quyền POS.');
    const db=window.POSIndexedDB;
    const meta=await db.layThongTinDongBo();
    if(!meta?.DaDongBoLanDau||meta.MaST!==data.st||meta.MaPOS!==data.pos)
        throw Error('Vui lòng đăng nhập lại để đồng bộ dữ liệu của POS này.');
    const rows=await db.layTatCa('PTTHANHTOAN');
    data.methods=rows.filter(m=>m.TrangThai===1)
        .map(m=>({id:m.MaPTTT,name:m.TenPTTT,active:true}));
    return data;
}
function failure(box,error,retry){
    box.replaceChildren(row('p','text-danger',error.message||'Không thể tải dữ liệu.'));
    const b=row('button','btn btn-outline-success','Thử lại');
    b.type='button'; b.onclick=retry; box.append(b);
}
async function settings(host){
    const card=row('section','pm-card');
    host.replaceChildren(card);
    card.textContent='Đang tải phương thức thanh toán…';
    try{
        const c=await catalog(true);
        let saved=await local(c);
        if(!card.isConnected)return;
        card.innerHTML=`<header><div><h3>Phương thức thanh toán</h3><small></small></div><strong></strong></header>
        <div class="pm-list"></div><footer><span role="status"></span>
        <button class="btn btn-outline-secondary" type="button">Hoàn tác</button>
        <button class="btn btn-success" type="button">Lưu cấu hình</button></footer>`;
        const [undo,save]=card.querySelectorAll('button');
        const status=card.querySelector('[role=status]'),list=card.querySelector('.pm-list');
        card.querySelector('small').textContent='Danh mục đã đồng bộ · Chỉ áp dụng tại '+c.st+' · '+c.pos+' trên máy này';
        const toggles=new Map();
        let busy=false;
        const selected=()=>[...toggles].filter(([,t])=>t.checked).map(([id])=>id);
        function update(message){
            const ids=selected();
            const dirty=[...toggles].some(([id,t])=>t.checked!==saved.includes(id));
            for(const [id,t] of toggles){
                t.disabled=busy||!c.canSave;
                t.previousElementSibling.textContent=t.checked?'Đang bật':'Đang tắt';
            }
            card.querySelector('strong').textContent=ids.length+' / '+c.methods.length+' đang bật';
            undo.disabled=save.disabled=busy||!dirty||!c.canSave;
            status.textContent=message||(!c.canSave?'Bạn chỉ có quyền xem.':dirty?'Có thay đổi chưa lưu.':ids.length?'Chỉ phương thức đang bật sẽ hiện khi thanh toán.':'Chưa bật phương thức thanh toán nào.');
        }
        if(!c.methods.length)list.textContent='Chưa có phương thức đang hoạt động trong dữ liệu đã đồng bộ.';
        for(const m of c.methods){
            const label=row('label','pm-method');
            const title=row('div','');
            title.append(row('b','',m.name),row('small','',m.id));
            const t=row('input','');t.type='checkbox';t.setAttribute('role','switch');
            t.setAttribute('aria-label',m.name);t.disabled=true;
            t.checked=m.active&&saved.includes(m.id);
            if(m.active)toggles.set(m.id,t);
            t.onchange=()=>update();
            label.append(title,row('span','',''),t);
            list.append(label);
        }
        undo.onclick=()=>{for(const [id,t] of toggles)t.checked=saved.includes(id);update()};
        save.onclick=async()=>{
            if(busy||!c.canSave)return;
            busy=true;update('Đang lưu…');
            let message;
            try{
                const now=await catalog(true);
                if(!card.isConnected)return;
                if(!now.canSave||now.nv!==c.nv||now.st!==c.st||now.pos!==c.pos||
                    JSON.stringify(now.methods)!==JSON.stringify(c.methods)){
                    failure(card,Error('Phiên, quyền hoặc danh mục đã thay đổi. Vui lòng tải lại.'),()=>settings(host));return;
                }
                saved=await local(c,merge(saved,toggles,selected()));
                message='Đã lưu trên '+c.pos+'.';
            }catch(e){message='Chưa lưu được. '+e.message}
            finally{busy=false;if(save.isConnected)update(message)}
        };
        update();
    }catch(e){failure(card,e,()=>settings(host))}
}
const keys=['TIENMAT','COD','CHUYENKHOAN','DIEMTHUONG','MOMO'];
const rank=id=>keys.includes(id)?keys.indexOf(id):99;
const money=n=>n.toLocaleString('vi-VN')+' ₫';
function balance(total,points,amounts){
    let other=0;
    for(const [id,value] of amounts)if(id!=='TIENMAT')other+=value;
    const cash=amounts.get('TIENMAT')||0;
    const due=Math.max(0,total-other);
    const left=Math.max(0,due-cash);
    const available=Math.max(0,points-(amounts.get('DIEMTHUONG')||0)/200);
    return {paid:other+cash,left,change:Math.max(0,cash-due),available,
        max:100*Math.floor(Math.min(available/100,left/20000))};
}
function addAmount(total,points,amounts,id,n){
    if(id==='MOMO'||!keys.includes(id))throw Error('Phương thức chưa được hỗ trợ.');
    const b=balance(total,points,amounts);
    if(!Number.isSafeInteger(n)||n<=0)throw Error('Nhập số nguyên lớn hơn 0.');
    if(id==='DIEMTHUONG'){
        if(n%100||n>b.max)throw Error('Chỉ dùng bội số 100, tối đa '+b.max+' điểm.');
        n*=200;
    }
    if(!b.left)throw Error('Đơn đã đủ tiền.');
    if(id!=='TIENMAT'&&n>b.left)throw Error('Số tiền không được vượt quá '+money(b.left)+'.');
    if(!Number.isSafeInteger(b.paid+n))throw Error('Số tiền quá lớn.');
    if((amounts.get(id)||0)+n>999999999999)throw Error('Số tiền vượt giới hạn thanh toán.');
    amounts.set(id,(amounts.get(id)||0)+n);
    return n;
}

// Mỗi lần thêm là một phần tử riêng, kể cả khi trùng cả phương thức và số tiền.
// Chỉ cộng gộp khi hiển thị tổng hoặc gửi phần Payments cho BO.
const removable = id => ['TIENMAT','COD','DIEMTHUONG'].includes(id);
const names = {TIENMAT:'Tiền mặt',COD:'Thanh toán khi nhận hàng',CHUYENKHOAN:'Chuyển khoản',
    DIEMTHUONG:'Điểm thưởng',MOMO:'Ví điện tử MoMo'};
function groupPayments(parts){
    const sums=new Map();
    for(const [id,value] of parts){
        const sum=(sums.get(id)||0)+value;
        if(!keys.includes(id)||!Number.isSafeInteger(value)||value<=0||!Number.isSafeInteger(sum)||
           (id==='DIEMTHUONG' && value%20000!==0))throw Error('Dữ liệu thanh toán chưa hợp lệ. Cần đối soát.');
        sums.set(id,sum);
    }
    return sums;
}
function makeLedger(order,save){
    // Đọc được cả parts của đơn v13 đang chờ đối soát.
    let parts=order.tender?.parts??order.paymentLines??[];
    function replace(next){
        if(order.tender)throw Error('Đơn đang chờ BO xác nhận.');
        const before=order.paymentLines;
        order.paymentLines=next;
        try{save()}catch(e){order.paymentLines=before;throw e}
        parts=next;
    }
    return {
        get rows(){return parts},
        get sums(){return groupPayments(parts)},
        add(total,points,id,n){
            const amount=addAmount(total,points,groupPayments(parts),id,n);
            replace([...parts,[id,amount]]);
        },
        remove(index){
            const part=parts[index];
            if(!part||!removable(part[0]))throw Error('Không thể xóa khoản thanh toán trực tuyến.');
            replace(parts.filter((_,i)=>i!==index));
        }
    };
}
function describe(title,id,value){
    return title+(id==='DIEMTHUONG'?' ('+(value/200).toLocaleString('vi-VN')+' điểm)':'');
}
function drawAmounts(methods,ledger,b,onRemove){
    const history=$('pmHistory'),summary=$('payLines');
    const sums=ledger.sums, rows=ledger.rows;
    const titles=new Map(methods.map(m=>[m.id,m.name]));
    const title=(id,n)=>describe(titles.get(id)||names[id]||id,id,n);
    history.replaceChildren();
    history.hidden=!rows.length;
    if(rows.length){
        const top=row('div','pm-history-head');
        top.append(row('h3','','Các khoản đã thêm'),row('span','pm-count',rows.length+' khoản'));
        const table=row('table','pm-history-table');
        const thead=row('thead',''),head=row('tr','');
        for(const text of ['Lần','Phương thức thanh toán','Số tiền','Thao tác']){
            const th=row('th','',text);th.scope='col';head.append(th);
        }
        thead.append(head);
        const body=row('tbody','');
        rows.forEach(([id,value],i)=>{
            const tr=row('tr',''),action=row('td',''),label=title(id,value);
            if(onRemove&&removable(id)){
                const del=row('button','pm-remove');
                del.type='button';
                del.title='Xóa lần '+(i+1)+' · '+label+' · '+money(value);
                del.setAttribute('aria-label',del.title);
                del.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7"/></svg>';
                del.onclick=()=>{if(!history.inert && ledger.rows===rows)onRemove(i,id)};
                action.append(del);
            }else{
                const lock=row('span','pm-locked');
                lock.title=removable(id)?'Đang đối soát với BO':'Không thể xóa khoản thanh toán trực tuyến';
                lock.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3m-4 4v3"/></svg>';
                lock.append(row('span','','Đã khóa'));action.append(lock);
            }
            tr.append(row('td','',String(i+1)),row('td','',label),row('td','',money(value)),action);
            body.append(tr);
        });
        table.append(thead,body);
        const wrap=row('div','pm-history-scroll');wrap.append(table);
        history.append(top,wrap);
        wrap.scrollTop=wrap.scrollHeight;
    }
    summary.replaceChildren();
    function line(label,n,cls=''){
        const item=row('div','pm-line '+cls);
        item.append(row('span','',label),row('b','',money(n)));summary.append(item);
    }
    if(!sums.size)summary.append(row('small','muted','Chưa thêm khoản thanh toán.'));
    for(const id of keys)if(sums.has(id))line(title(id,sums.get(id)),sums.get(id));
    line('Tổng tiền thanh toán',b.paid,'pm-sum');
    line('Tiền còn lại',b.left,'pm-due');
    line('Tiền thừa',b.change,'pm-change');
}

let ticket=0, shortcuts=new Map();
function flow(shift,order,total,valid,done,save,seq,ledger){
    const final=$('pmFinish'),notice=$('pmNotice'),panel=$('payEditor');
    let working=false,checking=false,refresh;
    const live=()=>ticket===seq&&valid();
    const id=()=> 'HD'+crypto.randomUUID().replaceAll('-','').slice(0,18).toUpperCase();
    function persist(state){
        const old=order.tender;
        if(state)order.tender={id:old?.id||id(),state,parts:ledger.rows};
        else{
            order.paymentLines=ledger.rows;
            delete order.tender;
        }
        try{save()}catch(e){if(old)order.tender=old;else delete order.tender;throw e}
        $('sBack').disabled=!!state;
    }
    async function send(mode){
        const token=document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        if(!token)throw Error('Thiếu mã xác thực phiên.');
        const response=await fetch('/api/pos/shift/checkout/'+mode,{method:'POST',credentials:'same-origin',
          headers:{'Content-Type':'application/json',RequestVerificationToken:token,'X-POS-UUID':window.miniMartDeviceUUID||''},
          body:JSON.stringify({id:order.tender.id,maCa:shift.maCa,maKH:order.maKH||'KHVLMINIMART',note:order.note,
          items:order.items.map(({id,qty,price})=>({id,qty,price})),payments:Object.fromEntries(ledger.sums),
          paymentLines:ledger.rows.map(([id,amount])=>({id,amount}))})});
        const data=await response.json().catch(()=>null);
        if(!data)throw Error('BO chưa trả về dữ liệu. Không thu tiền lại.');
        if(!response.ok)throw Object.assign(Error(data.message||'Không thể xác nhận giao dịch.'),{rejected:response.status===400&&data.rejected===true});
        if(data.id!==order.tender.id)throw Error('Sai mã giao dịch.');
        return data;
    }
    function retry(text,fn,label='Kiểm tra lại'){
        notice.textContent=text+' ';
        const button=row('button','',label);button.type='button';button.onclick=fn;notice.append(button);
    }
    async function process(mode){
        if(!live()||checking)return;
        if(!window.POSOrders?.store){notice.textContent='Chưa tải được DonHangPOS.js. Hãy tải lại màn hình.';return}
        if(mode==='finish' && balance(total,0,ledger.sums).left>0)return;
        checking=true;working=true;final.disabled=true;
        try{
            if(mode!=='status')persist('finishing');
            $('paymentOptions').inert=true;$('pmHistory').inert=true;shortcuts.clear();
            panel.inert=true;notice.textContent='Đang xác minh giao dịch…';
            const result=await send(mode);
            if(!live())return;
            if(result.state==='done'){
                try{
                    await window.POSOrders.store(shift,result);
                    if(live())done(result.id,result);
                }catch(e){
                    if(live())retry('BO đã lưu '+result.id+'. Chưa cập nhật được máy POS. '+e.message+
                        ' Không thu tiền lần nữa.',()=>process('status'));
                }
                return;
            }
            if(result.state==='missing'){
                retry('BO chưa ghi nhận đơn '+order.tender.id+'.',()=>process('finish'),'Gửi lại cùng mã');return;
            }
            throw Error('Cần đối soát.');
        }catch(e){
            if(!live())return;
            if(!order.tender){
                working=false;refresh();notice.textContent='Không lưu được mã giao dịch. '+e.message;
            }else if(e.rejected&&mode!=='status'){
                try{persist(null)}catch(err){retry(err.message,()=>process('status'));return}
                working=false;refresh();notice.textContent=e.message;
            }else retry('Đơn '+order.tender.id+'. '+e.message,()=>process('status'));
        }finally{checking=false}
    }
    return {
        bind(redraw,b,block=false){
            if(working)return;
            refresh=redraw;
            $('paymentOptions').inert=$('pmHistory').inert=panel.inert=!!order.tender;
            $('sBack').disabled=!!order.tender;
            final.disabled=working||block||b.left>0||!ledger.rows.length||!valid()||!!order.tender;
            final.onclick=()=>{if(!final.disabled&&!working)process('finish')};
        },
        resume(){if(order.tender)process('status')},
    };
}
function renderPayment(methods,total,points,valid,session,ledger){
    const box=$('paymentOptions'), panel=$('payEditor');
    const drafts=new Map();
    let current;
    methods.sort((a,b)=>rank(a.id)-rank(b.id));
    function show(focus=false){
        box.replaceChildren();panel.replaceChildren();shortcuts.clear();
        const amounts=ledger.sums;
        const b=balance(total,points,amounts);
        drawAmounts(methods,ledger,b,(index,id)=>{
            if(!valid()||panel.inert)return;
            try{
                ledger.remove(index);
                current=methods.find(m=>m.id===id);
                $('pmNotice').textContent='';
                show(true);
            }catch(e){$('pmNotice').textContent=e.message}
        });
        // Chuyển màn hình, đổi cài đặt hoặc thay đổi số dư không được làm mất khoản đã thêm.
        const issue=(amounts.get('DIEMTHUONG')||0)>points*200?'Không đủ điểm. Hãy xóa dòng điểm thưởng và nhập lại.':
            b.paid-(amounts.get('TIENMAT')||0)>total?'Tổng khoản ngoài tiền mặt vượt giá trị đơn. Kiểm tra lại các dòng.':
            [...amounts.keys()].some(id=>!methods.some(m=>m.id===id))?'Có phương thức đã tắt. Kiểm tra Cấu hình POS và đối soát khoản đã nhận.':
            amounts.has('MOMO')?'Cần đối soát giao dịch MoMo với BO.':'';
        session.bind(show,b,!!issue);
        if(issue){panel.append(row('p','text-danger',issue));return}
        if(!methods.length){box.textContent='Chưa có phương thức khả dụng. Kiểm tra Cấu hình POS.';return}
        const disabled=m=>!b.left||(m.id==='DIEMTHUONG'&&!b.max);
        if(!current||disabled(current))current=methods.find(m=>!disabled(m));
        for(const m of methods){
            const btn=row('button','pm-tile'),key=rank(m.id)<5?'F'+(rank(m.id)+2):'';
            btn.type='button';btn.disabled=disabled(m);btn.setAttribute('aria-pressed',String(m===current));
            btn.append(row('kbd','',key||'—'),row('span','',m.name));
            if(btn.disabled)btn.title=b.left?'Cần ít nhất 100 điểm và còn lại từ 20.000 ₫':'Đã đủ tiền';
            btn.onclick=()=>{current=m;show(true)};
            if(key)shortcuts.set(key,btn);
            box.append(btn);
        }
        if(!current){panel.textContent=b.left?'Không đủ điểm. Chọn phương thức khác trong Cấu hình POS.':'Đã nhập đủ tiền cho đơn hàng.';return}
        const id=current.id, reward=id==='DIEMTHUONG';
        const form=row('form','pm-entry'),input=row('input',''),label=row('label','',reward?'Số điểm sử dụng':'Số tiền thanh toán');
        label.htmlFor=input.id='pmValue';input.inputMode='numeric';input.autocomplete='off';input.placeholder='0';
        input.value=drafts.get(id)||'';
        const hint=row('div','pm-hint'),error=row('div','text-danger');error.setAttribute('role','alert');
        const add=row('button','s-primary',id==='MOMO'?'Tạo mã QR':'Thêm thanh toán');
        add.type='submit';
        if(id==='MOMO'){
            add.disabled=true;
            error.textContent='MoMo chưa được tích hợp. Vui lòng chọn phương thức khác để thanh toán.';
        }
        form.append(row('h3','',current.name));
        if(reward){
            form.append(row('div','muted','Khả dụng: '+b.available+' điểm · 100 điểm = 20.000 ₫'));
            const group=row('div','pm-presets');
            for(const v of [100,200,500,1000,'Toàn bộ']){
                const n=v==='Toàn bộ'?b.max:v;
                const btn=row('button','',String(v));btn.type='button';btn.disabled=n>b.max;
                btn.onclick=()=>{input.value=String(n);input.oninput();input.focus()};
                group.append(btn);
            }
            form.append(group);
        }
        input.oninput=()=>{
            drafts.set(id,input.value);if(id!=='MOMO')error.textContent='';
            const n=Number(input.value);
            hint.textContent=/^\d+$/.test(input.value)&&Number.isSafeInteger(n)?(reward?'Số tiền thanh toán: ':'')+money(reward?n*200:n):'';
        };
        const field=row('div','pm-field');field.append(input,row('b','',reward?'điểm':'₫'));
        const group=row('div','pm-input-row');group.append(field,add);
        form.append(label,group,hint,error);
        form.onsubmit=e=>{
            e.preventDefault();
            if(id==='MOMO'||panel.inert||!valid())return;
            try{
                if(!valid())throw Error('Phiên hoặc đơn hàng đã thay đổi.');
                const n=/^\d+$/.test(input.value)?Number(input.value):NaN;
                ledger.add(total,points,id,n);drafts.delete(id);
                $('pmNotice').textContent='';show(true);
            }catch(err){error.textContent=err.message;input.select()}
        };
        panel.append(form);input.oninput();if(focus){input.focus();input.select()}
    }
    show();
}
async function checkout(shift,order,total,valid,done,save){
    const summary=$('paySummary');
    if(!summary||!$('payLines')||!$('payEditor')||!order||typeof valid!=='function'){
        $('paymentOptions').textContent='Giao diện chưa đồng bộ. Cập nhật _BanHang.cshtml và BanHang.js rồi tải lại POS.';
        return;
    }
    if(!$('pmNotice')){
        const notice=row('div','');notice.id='pmNotice';notice.setAttribute('role','status');summary.append(notice);
    }
    if(!$('pmFinish')){
        const button=row('button','s-primary s-pay','THANH TOÁN');
        button.id='pmFinish';button.type='button';summary.append(button);
    }
    $('pmFinish').disabled=true;$('pmNotice').textContent='';$('sBack').disabled=!!order.tender;
    $('paymentOptions').inert=false;
    const seq=++ticket,box=$('paymentOptions');
    shortcuts.clear();$('payEditor').replaceChildren();$('payLines').replaceChildren();
    if(!$('pmHistory')){
        const history=row('section','');history.id='pmHistory';
        history.setAttribute('aria-label','Các khoản đã thêm');$('sCheckout').append(history);
    }
    $('pmHistory').replaceChildren();$('pmHistory').hidden=true;
    const ledger=makeLedger(order,save);
    box.textContent='Đang tải phương thức thanh toán…';
    try{
        const c=await catalog(false);
        if(c.st!==shift.maST||c.pos!==shift.maPOS||c.nv!==shift.maNV)throw Error('Phiên POS đã thay đổi.');
        const methods=enabled(c.methods,await local(c)).filter(m=>keys.includes(m.id));
        if(ticket!==seq)return;
        if(!valid())throw Error('Phiên POS hoặc đơn hàng đã thay đổi.');
        if(order.tender){
            // Đối soát kể cả khi cấu hình PTTT đã đổi. Không sửa các khoản đã gửi.
            const session=flow(shift,order,total,valid,done,save,seq,ledger);
            box.textContent='Đang kiểm tra đơn '+order.tender.id+'…';
            const b=balance(total,0,ledger.sums);
            drawAmounts(c.methods,ledger,b,null);
            session.bind(()=>checkout(shift,order,total,valid,done,save),b);
            session.resume();return;
        }
        let points=0;
        if(order.customer && order.customer.MaKH!=='KHVLMINIMART'){
            points=await window.POSOrders.points(shift,order.customer.MaKH);
            if(ticket!==seq||!valid())return;
            order.customer.DiemKhaDung=points;save();
        }
        const session=flow(shift,order,total,valid,done,save,seq,ledger);
        renderPayment(methods,total,points,valid,session,ledger);
        session.resume();
    }catch(e){if(ticket===seq)failure(box,e,()=>checkout(shift,order,total,valid,done,save))}
}
function hotkey(key){shortcuts.get(key)?.click()}
const host=$('screenNghiepVu'), menu=$('menuCauHinhPOS');
function mount(){
    if(!host.hidden && menu.classList.contains('is-active') && !host.querySelector('.pm-card'))settings(host);
}
window.POSPayments={checkout,hotkey};
if(!host||!menu)return;
const observer=new MutationObserver(mount);
observer.observe(host,{childList:true,attributes:true,attributeFilter:['hidden']});
observer.observe(menu,{attributes:true,attributeFilter:['class']});
mount();
})();
