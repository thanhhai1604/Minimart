(() => {
    'use strict';
    const $ = id => document.getElementById(id);
    const db = window.POSIndexedDB;
    const api = '/api/pos/shift/';
    const guest = 'KHVLMINIMART';
    const tables = ['CABANHANG','HOADON','CHITIETHOADON','CHITIETTHANHTOAN',
        'KHACHHANG','SANPHAMTONKHO','TRAHANG','CHITIETTRAHANG'];
    const same = (s, c) => !!s && !!c && s.maCa === c.MaCa && s.maNV === c.MaNV &&
        s.maST === c.MaST && s.maPOS === c.MaPOS;
    const active = () => window.POSMainScreen?.layTrangThaiCa?.()?.caBanHang;
    const format = n => Number(n || 0).toLocaleString('vi-VN') + ' ₫';
    const date = text => text ? text.slice(0,10).split('-').reverse().join('/') + ' ' + text.slice(11,19) : '—';
    const escape = text => String(text ?? '').replaceAll('&','&amp;').replaceAll('<','&lt;')
        .replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
    const labels = ['Chờ thu COD','Hoàn thành','Đã trả một phần','Đã trả toàn bộ','Đã hủy'];
    const badge = n => '<span class="od-badge od-state-'+Number(n)+'">'+(labels[n] || 'Chưa xác định')+'</span>';
    const nameOf = (h,customers) => h.MaKH === guest || !h.MaKH ? 'Khách hàng vãng lai' :
        (customers.get(h.MaKH)?.TenKH || h.MaKH);
    async function request(path, body) {
        const headers = { Accept:'application/json','X-POS-UUID':window.miniMartDeviceUUID || '' };
        if (body) {
            const token = document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
            if (!token) throw Error('Thiếu mã xác thực phiên POS.');
            headers.RequestVerificationToken = token;
            headers['Content-Type'] = 'application/json';
        }
        const response = await fetch(api+path,{
            method:body?'POST':'GET',credentials:'same-origin',cache:'no-store',headers,
            body:body?JSON.stringify(body):undefined
        });
        const data = await response.json().catch(()=>null);
        if (!response.ok || !data) {
            const message = response.status===401 ? 'Phiên đăng nhập POS đã hết hạn.' :
                response.status===403 ? 'Không có quyền hoặc ca đang mở đã thay đổi.' : 'Chưa nhận được kết quả từ BO.';
            throw Object.assign(Error(data?.message || message),{rejected:response.status===400 || response.status===403});
        }
        return data;
    }
    async function points(shift,id) {
        const data = await request('customer-points?'+new URLSearchParams({maCa:shift.maCa,maKH:id}));
        if (data.id!==id || !Number.isInteger(data.points)) throw Error('Không đọc được số dư điểm từ BO.');
        return Math.max(0,data.points);
    }

    // Chỉ ghi bản ghi đã được BO xác nhận. Không đưa lại vào hàng đợi offline.
    // Hoàn tất sau khi cả tám object store cùng commit.
    async function store(shift,data) {
        if (data.state!=='done' || tables.some(t=>!Array.isArray(data[t])) ||
            data.CABANHANG.length!==1 || !same(shift,data.CABANHANG[0]) ||
            data.HOADON.some(h=>h.MaCa!==shift.maCa) ||
            data.SANPHAMTONKHO.some(s=>s.MaST!==shift.maST) ||
            (data.id && (data.HOADON.length!==1 || data.HOADON[0].MaHD!==data.id)))
            throw Error('Dữ liệu đơn hàng không khớp với ca bán hàng.');
        const ids = new Set(data.HOADON.map(h=>h.MaHD));
        const returns = new Set(data.TRAHANG.map(r=>r.MaTH));
        if (['CHITIETHOADON','CHITIETTHANHTOAN','TRAHANG'].some(t=>data[t].some(l=>!ids.has(l.MaHD))) ||
            data.CHITIETTRAHANG.some(l=>!returns.has(l.MaTH))) throw Error('Chi tiết hóa đơn không khớp.');
        const connection = await db.khoiTao();
        await new Promise((resolve,reject)=>{
            const tx = connection.transaction(['THONGTINDONGBO',...tables],'readwrite');
            let reason;
            const fail = err => {reason=err;try{tx.abort()}catch{}};
            tx.onabort = ()=>reject(reason || tx.error || Error('Không ghi được IndexedDB.'));
            tx.oncomplete = ()=>resolve();
            const read = tx.objectStore('THONGTINDONGBO').get('DULIEUNEN');
            read.onsuccess = ()=>{
                try {
                    const meta = read.result;
                    if (!meta?.DaDongBoLanDau || meta.MaST!==shift.maST || meta.MaPOS!==shift.maPOS ||
                        !meta.UUID || String(meta.UUID).toLowerCase()!==String(window.miniMartDeviceUUID).toLowerCase())
                        throw Error('Dữ liệu cục bộ không thuộc máy POS này.');
                    for (const table of tables) {
                        const target = tx.objectStore(table);
                        for (const value of data[table]) {
                            if (table!=='KHACHHANG') {target.put(value);continue}
                            // Giữ số điện thoại, email và địa chỉ đã đồng bộ.
                            const previous = target.get(value.MaKH);
                            previous.onsuccess = ()=>{
                                try{target.put({...previous.result,...value})}catch(e){fail(e)}
                            };
                        }
                    }
                } catch(e) {fail(e)}
            };
        });
    }
    window.POSOrders = Object.freeze({store,points});

    const host = $('screenNghiepVu'), menu = $('menuDonHang');
    if (!host || !menu) return;
    const onScreen = () => !host.hidden && !menu.hidden && menu.classList.contains('is-active')
        && !$('posContentBody')?.classList.contains('sale-mode');
    let generation = 0;
    let modal;
    function mount() {
        if (!onScreen()) {
            generation++;
            if (modal?.open) modal.close();
            host.querySelector('.od-orders')?.remove();
            return;
        }
        if (host.querySelector('.od-orders')) return;
        const page = document.createElement('section');
        page.className = 'od-page od-orders';
        page.innerHTML = `
          <header><div><h3>Đơn hàng trong ca</h3><small></small></div>
            <button class="btn btn-outline-success" type="button" data-reload>↻ Làm mới</button></header>
          <div class="od-tools">
            <input type="search" class="form-control" placeholder="Tìm mã đơn, tên hoặc mã khách hàng" aria-label="Tìm đơn hàng">
            <select class="form-select" aria-label="Trạng thái đơn hàng"><option value="">Tất cả trạng thái</option>
              ${labels.map((s,i)=>'<option value="'+i+'">'+s+'</option>').join('')}</select>
          </div>
          <div role="status" class="od-message"></div>
          <div class="od-scroll"><table><thead><tr><th>Mã đơn hàng</th><th>Thời gian lập</th>
            <th>Khách hàng</th><th class="text-end">Tổng tiền</th><th>Trạng thái</th><th></th>
          </tr></thead><tbody></tbody></table></div>
          <footer><small></small><div><button class="btn btn-light" data-prev>Trước</button>
             <button class="btn btn-light" data-next>Sau</button></div></footer>`;
        host.replaceChildren(page);
        const find = selector=>page.querySelector(selector);
        const reload = find('[data-reload]'), message = find('[role=status]');
        const search = find('input'), filter = find('select'), tbody = find('tbody');
        const prev = find('[data-prev]'), next = find('[data-next]');
        let list=[], customers=new Map(), offset=0, receipt, shift, busy=false;
        const size = 15;

        function show() {
            const q = search.value.trim().toLocaleLowerCase('vi');
            const rows = list.filter(h=> (!filter.value || h.TrangThai===+filter.value) &&
                [h.MaHD,nameOf(h,customers),h.MaKH===guest?'':h.MaKH].join(' ').toLocaleLowerCase('vi').includes(q));
            if (offset>=rows.length) offset=0;
            const slice = rows.slice(offset,offset+size);
            tbody.innerHTML = slice.map((h,i)=>`<tr><td><b>${escape(h.MaHD)}</b></td><td>${escape(date(h.NgayLap))}</td>
              <td>${escape(nameOf(h,customers))}</td><td class="text-end fw-bold">${format(h.TongTienDonHang)}</td>
              <td>${badge(h.TrangThai)}</td><td><button class="btn btn-sm btn-outline-success" type="button"
              data-open="${i}" ${!receipt || busy?'disabled':''}>Chi tiết</button></td></tr>`).join('') ||
                '<tr><td colspan="6" class="text-center text-muted p-4">Không có đơn hàng phù hợp.</td></tr>';
            find('footer small').textContent = rows.length ? (offset+1)+' – '+(offset+slice.length)+' / '+rows.length+' đơn' : '0 đơn';
            prev.disabled=!offset; next.disabled=offset+size>=rows.length;
            tbody.querySelectorAll('[data-open]').forEach(b=>b.onclick=()=>details(slice[+b.dataset.open]));
        }
        search.oninput=filter.onchange=()=>{offset=0;show()};
        prev.onclick=()=>{offset=Math.max(0,offset-size);show()};
        next.onclick=()=>{offset+=size;show()};
        async function load(text='') {
            const seq=++generation;
            const current=()=>seq===generation && page.isConnected && onScreen();
            reload.disabled=busy=true;
            receipt=null;
            shift=active();
            list=[]; customers.clear(); show();
            message.classList.remove('text-danger');
            if (!shift?.maCa || !window.POSMainScreen.coTheBanHang()) {
                message.textContent='Cần ca bán hàng đang mở của bạn trên POS này.';
                reload.disabled=busy=false;return;
            }
            find('header small').textContent=shift.maCa+' · '+shift.maPOS;
            message.textContent='Đang cập nhật từ BO…';
            try {
                const data=await request('orders?'+new URLSearchParams({maCa:shift.maCa}));
                if(!current())return;
                if(!same(active(),data.CABANHANG[0]))throw Error('Ca bán hàng đã thay đổi.');
                await store(shift,data);
                const saved=await db.timTheoIndex('HOADON','MaCa',shift.maCa);
                if(!current())return;
                const allowed=new Set(data.HOADON.map(h=>h.MaHD));
                list=saved.filter(h=>allowed.has(h.MaHD)).sort((a,b)=>
                    String(b.NgayLap).localeCompare(String(a.NgayLap))||b.MaHD.localeCompare(a.MaHD));
                receipt=data;
                customers=new Map(data.KHACHHANG.map(k=>[k.MaKH,k]));
                message.textContent=text;
            } catch(err) {
                if(current()){message.textContent=err.message;message.classList.add('text-danger')}
            } finally {
                if(current()){reload.disabled=busy=false;show()}
            }
        }
        reload.onclick=()=>load();
        load();

        async function details(h) {
            if (busy || !receipt || modal?.open) return;
            const seq=generation, data=receipt, id=h.MaHD;
            const lines=data.CHITIETHOADON.filter(l=>l.MaHD===id);
            const payments=data.CHITIETTHANHTOAN.filter(l=>l.MaHD===id);
            const reward=data.rewards.find(r=>r.MaHD===id);
            const refunds=data.TRAHANG.filter(t=>t.MaHD===id);
            const returned=new Map();
            for(const t of refunds)for(const l of data.CHITIETTRAHANG.filter(x=>x.MaTH===t.MaTH))
                returned.set(l.MaSP,(returned.get(l.MaSP)||0)+l.SoLuongTra);
            const canCancel=reward && h.TrangThai===1 && !refunds.length;
            const canReturn=reward && data.canReturn && [1,2].includes(h.TrangThai);
            let products,methods;
            try {
                products=await Promise.all(lines.map(l=>db.lay('SANPHAM',l.MaSP)));
                methods=await Promise.all(payments.map(p=>db.lay('PTTHANHTOAN',p.MaPTTT)));
            } catch(err){message.textContent=err.message;return}
            if(seq!==generation||!onScreen()||modal?.open)return;
            const popup=document.createElement('dialog');
            modal=popup; popup.className='od-dialog';popup.setAttribute('aria-labelledby','od-title');
            document.body.append(popup);
            popup.onclose=()=>{popup.remove();if(modal===popup)modal=null};
            const field=(title,value)=>'<div class="od-field"><span>'+escape(title)+'</span><b>'+escape(value)+'</b></div>';
            const actions=(action,label,cls)=>`<button type="button" class="btn ${cls}" data-action="${action}">${label}</button>`;
            const button=key=>popup.querySelector('[data-action="'+key+'"]');
            function view(mode) {
                const cancel=mode==='cancel', returning=mode==='return';
                popup.classList.toggle('od-wide',!cancel);
                const cod=h.TrangThai===0;
                const due=cod?payments.find(p=>p.MaPTTT==='COD')?.SoTienThanhToan||0:0;
                const paid=payments.reduce((sum,p)=>sum+p.SoTienThanhToan,0)-due;
                const title=cancel?'Xác nhận hủy đơn đã bán':returning?'Trả hàng':'Chi tiết đơn hàng';
                popup.innerHTML=`<form autocomplete="off">
                    <header class="${cancel?'od-risk':''}"><h3 id="od-title">${title}</h3>
                    <button type="button" aria-label="Đóng" data-action="close">×</button></header>
                    <section><div class="od-head"><b>${escape(id)}</b>${badge(h.TrangThai)}</div>
                    ${field('Thời gian lập',date(h.NgayLap))}
                    <div class="od-items${returning?' od-return':''}">
                        <div class="od-cols" aria-hidden="true"><span>Sản phẩm</span><span>SL mua</span>
                            <span>Đơn giá</span><span>Thành tiền</span>${returning?'<span>SL trả</span>':''}</div>
                        ${lines.map((l,i)=>{
                            const count=returned.get(l.MaSP)||0, max=l.SoLuongMua-count;
                            const name=l.TenSP||products[i]?.TenSP||'Sản phẩm';
                            const upc=l.UPC||products[i]?.UPC||'—';
                            const promo=Number.isFinite(l.GiaGoc)&&l.GiaGoc>l.DonGiaBan;
                            const tag=promo?'<span class="badge bg-warning text-dark me-1 pos-promo">Khuyến Mãi</span>':'';
                            const price=promo?`<del class="pos-old-price">${format(l.GiaGoc)}</del><strong class="pos-sale-price">${format(l.DonGiaBan)}</strong>`:format(l.DonGiaBan);
                            return `<div class="od-item">
                                <div class="od-product">${tag}<b>${escape(name)}</b><small>UPC ${escape(upc)}</small>
                                ${promo&&l.GiaGocThamChieu?'<small>Giá gốc tham chiếu từ BO</small>':''}</div>
                                <div class="od-qty"><span class="od-caption">SL mua </span>${Number(l.SoLuongMua)}
                                    ${count?'<small>Đã trả '+count+'</small>':''}</div>
                                <div class="od-price"><span class="od-caption">Đơn giá </span>${price}</div>
                                <b class="od-sum"><span class="od-caption">Thành tiền </span>${format(l.ThanhTien)}</b>
                                ${returning?`<label><span class="od-caption">SL trả </span><input class="form-control" data-index="${i}" type="number"
                                aria-label="Số lượng trả ${escape(name)}" min="0" max="${max}" value="0" required ${max===0?'disabled':''}></label>`:''}</div>`;
                        }).join('')}
                    </div>
                    ${field('Tổng tiền',format(h.TongTienDonHang))}
                    <details class="od-methods">
                        <summary>Thanh toán<strong>${format(paid)}</strong></summary>
                        ${payments.map((p,i)=>cod&&p.MaPTTT==='COD'?'':field(methods[i]?.TenPTTT||p.MaPTTT,format(p.SoTienThanhToan))).join('')}
                        ${paid===0?'<small>Chưa thu tiền tại quầy.</small>':''}
                    </details>
                    ${cod?field('Cần thu khi giao',format(due)):''}
                    ${field('Tiền thừa',format(cod?Math.max(0,paid+due-h.TongTienDonHang):h.TienThua))}
                    ${refunds.length?field('Đã trả hàng',format(refunds.reduce((a,t)=>a+t.TongTienTra,0))):''}
                    ${h.MaKH&&h.MaKH!==guest?`<div class="od-member"><h4>Thông tin khách hàng</h4>
                        ${field('Khách hàng',nameOf(h,customers))}
                        ${reward?field('Điểm sử dụng',reward.DiemTru)+field('Điểm tích lũy',reward.DiemCong):''}</div>`:''}
                    ${h.GhiChu?field('Ghi chú',h.GhiChu):''}
                    ${h.TrangThai===0?'<p class="od-warning">Chờ BO xác nhận thu tiền hoặc hủy đơn COD.</p>':''}
                    ${cancel?`<p class="od-warning">Hủy đơn sẽ hoàn tồn kho, hoàn điểm đã dùng và thu hồi điểm đã cộng. Kiểm tra việc hoàn tiền cho khách trước khi xác nhận.</p>
                    <fieldset><legend>Nhân viên khác xác nhận hủy đơn</legend>
                    <label>Tên đăng nhập<input name="user" class="form-control" required autocomplete="off"></label>
                    <label>Mật khẩu<input name="password" type="password" class="form-control" required autocomplete="new-password"></label></fieldset>`:''}
                    ${returning?`<label>Lý do trả hàng<textarea name="reason" class="form-control" rows="2" required></textarea></label>
                    <div class="od-field"><b>Tiền hoàn cho khách</b><b data-refund></b></div>
                    ${h.MaKH===guest?'':'<div class="od-field"><span>Điểm tích lũy của đơn sau khi trả</span><b data-remaining></b></div>'}`:''}
                    <div role="alert" class="text-danger"></div></section>
                    <footer>${actions('back',mode?'Quay lại':'Đóng','btn-secondary')}
                    ${mode?`<button class="btn ${cancel?'btn-danger':'btn-success'}" type="submit">${cancel?'Xác nhận hủy':'Xác nhận trả hàng'}</button>`:
                     actions('print','In hóa đơn','btn-outline-success')+(canCancel?actions('cancel','Hủy đơn','btn-outline-danger'):'')+(canReturn?actions('return','Trả hàng','btn-success'):'')}</footer></form>`;
                button('close').onclick=()=>popup.close();
                button('back').onclick=()=>mode?view(''):popup.close();
                if (button('cancel')) button('cancel').onclick=()=>view('cancel');
                if (button('return')) button('return').onclick=()=>view('return');
                const form=popup.querySelector('form'), error=popup.querySelector('[role=alert]');
                if(button('print')) button('print').onclick=async e=>{
                    const btn=e.currentTarget;
                    btn.disabled=true;
                    error.textContent='';
                    try{
                        if(!window.POSK80?.inHoaDon)throw Error('Chưa tải được chức năng in hóa đơn.');
                        await window.POSK80.inHoaDon({...data,id},{items:[]},shift,
                            ()=>popup.open&&btn.isConnected&&seq===generation,true);
                    }catch(err){error.textContent='Không in được hóa đơn. '+err.message}
                    finally{btn.disabled=false}
                };
                const inputs=[...form.querySelectorAll('[data-index]')];
                function selected(){
                    return inputs.filter(i=>i.valueAsNumber>0).map(i=>({
                        maSP:lines[+i.dataset.index].MaSP,soLuong:i.valueAsNumber
                    }));
                }
                if(returning){
                    form.oninput=()=>{
                        const total=inputs.reduce((sum,input)=>{
                            const l=lines[+input.dataset.index],prev=returned.get(l.MaSP)||0;
                            return sum+Math.round(l.ThanhTien*(prev+(input.valueAsNumber||0))/l.SoLuongMua)
                                -Math.round(l.ThanhTien*prev/l.SoLuongMua);
                        },0);
                        const valid=inputs.every(i=>i.validity.valid);
                        form.querySelector('[data-refund]').textContent=valid?format(total):'—';
                        const remaining=form.querySelector('[data-remaining]');
                        if(remaining){
                            const eligible=Math.max(0,h.TongTienDonHang-reward.DaTra-total-reward.DiemTru*200);
                            remaining.textContent=valid?String(Math.floor(eligible/10000)):'—';
                        }
                    };
                    form.oninput();
                }
                popup.oncancel=e=>{if(busy)e.preventDefault()};
                form.onsubmit=async e=>{
                    e.preventDefault();
                    if(!mode||busy||seq!==generation)return;
                    const body={maCa:shift.maCa,maHD:id};
                    if(cancel){
                        body.xacNhan={tenDN:form.elements.user.value.trim(),matKhau:form.elements.password.value};
                        form.elements.password.value='';
                    }else{
                        body.items=selected();body.lyDo=form.elements.reason.value.trim();
                        if(!body.lyDo||!body.items.length){error.textContent='Chọn số lượng trả và nhập lý do.';return}
                        body.maTH='TH'+crypto.randomUUID().replaceAll('-','').slice(0,18).toUpperCase();
                    }
                    busy=true;form.inert=true;error.textContent='';
                    try{
                        const result=await request('orders/'+mode,body);
                        if(seq!==generation)return;
                        if(result.id!==id)throw Error('Sai mã đơn hàng.');
                        await store(shift,result);
                        popup.close();
                        await load(cancel?'Đã hủy đơn '+id+'.':'Đã lưu phiếu trả hàng '+body.maTH+'.');
                    }catch(err){
                        if(seq!==generation)return;
                        if(err.rejected){form.inert=false;busy=false;error.textContent=err.message}
                        else{
                            popup.close();
                            await load('Cần đối soát '+(body.maTH||id)+' với BO trước khi thực hiện lại. '+err.message);
                        }
                    }
                };
            }
            view('');popup.showModal();
        }
    }
    const observer=new MutationObserver(mount);
    observer.observe(host,{childList:true,attributes:true,attributeFilter:['hidden']});
    observer.observe(menu,{attributes:true,attributeFilter:['class','hidden']});
    if ($('posContentBody')) observer.observe($('posContentBody'),{attributes:true,attributeFilter:['class']});
    mount();
})();
