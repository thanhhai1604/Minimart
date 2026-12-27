(() => {
    'use strict';
    const $ = id => document.getElementById(id);
    const host = $('screenNghiepVu'), content = $('posContentBody');
    if (!host || !content) return;
    // MainScreen vẫn giữ tham chiếu tới nút cũ khi khởi tạo.
    const cashMenu = $('menuTienDauCa');
    if (cashMenu) {
        cashMenu.disabled = true;
        cashMenu.closest('li')?.setAttribute('hidden', '');
    }

    const html = value => String(value ?? '').replace(/[&<>"']/g, c =>
        ({'&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;'}[c]));
    const num = value => Number(value ?? 0).toLocaleString('vi-VN',{maximumFractionDigits:3});
    const money = value => value == null ? '—' : num(value) + ' ₫';
    const time = value => {
        if (!value) return '—';
        const d = new Date(value);
        return Number.isFinite(+d) ? d.toLocaleString('vi-VN',{day:'2-digit',month:'2-digit',year:'numeric',hour:'2-digit',minute:'2-digit',second:'2-digit',timeZone:'Asia/Ho_Chi_Minh'}) : '—';
    };
    const field = (label,value) => `<div class="od-field"><span>${html(label)}</span><b>${html(value ?? '—')}</b></div>`;
    const status = ca => `<span class="nv-status ${ca.trangThai === 1 ? 'nv-open':''}">${ca.trangThai === 1 ? 'Đang mở':'Đã đóng'}</span>`;
    const button = (key,label,style='outline-success') =>
        `<button type="button" class="btn btn-${style}" data-nv="${key}">${label}</button>`;
    const message = e => e instanceof TypeError ? 'Không thể kết nối hoặc đọc dữ liệu POS. Vui lòng thử lại.' :
        e instanceof DOMException || e instanceof SyntaxError ? 'Không thể đọc dữ liệu của quầy. Vui lòng thử lại.' :
        e.message || 'Không thực hiện được thao tác.';
    const pages = {menuCaBanHang:page=>historyPage(page,true),menuTraHang:page=>historyPage(page,false),
        menuDonHangLuuTam:heldPage,menuQuanLyDuLieu:dataPage};
    let view, modal, syncing=false;
    function mount(){
        const menu=Object.keys(pages).map($).find(b=>b && !b.hidden && b.classList.contains('is-active'));
        const elsewhere=['menuDonHang','menuCauHinhPOS'].some(k=>$(k)?.classList.contains('is-active'));
        const id = !elsewhere && !host.hidden && !content.classList.contains('sale-mode') && menu?.id;
        if(view && view.id===id && view.page.parentNode===host)return;
        if(view){
            view.controller.abort();
            if(!syncing)modal?.close();
            view.page.remove();
            view=null;
        }
        if(!id)return;
        const page=document.createElement('section');
        page.className='od-page nv-page';
        view={id,page,controller:new AbortController()};
        host.replaceChildren(page);
        pages[id](page);
    }
    const observer=new MutationObserver(mount);
    observer.observe(host,{childList:true,attributes:true,attributeFilter:['hidden']});
    for(const el of [content,$('menuDonHang'),$('menuCauHinhPOS'),...Object.keys(pages).map($)].filter(Boolean))
        observer.observe(el,{attributes:true,attributeFilter:['class','hidden']});

    async function get(path){
        const r=await fetch('/api/pos/shift/'+path,{credentials:'same-origin',cache:'no-store',
            signal:view.controller.signal,headers:{Accept:'application/json','X-POS-UUID':window.miniMartDeviceUUID||''}});
        if(r.status===401||r.redirected)throw Error('Phiên POS đã hết hạn. Vui lòng đăng nhập lại.');
        if(r.status===403)throw Error('Tài khoản không có quyền xem dữ liệu này.');
        const data=await r.json().catch(()=>null);
        if(!r.ok||!data||data.success===false)
            throw Error(data?.message || 'Không tải được dữ liệu từ BO. Vui lòng thử lại.');
        return data;
    }
    function dialog(title,body,actions=''){
        if(modal?.open)modal.close();
        const box=document.createElement('dialog');
        modal=box;
        box.className='od-dialog nv-dialog';
        box.setAttribute('aria-label',title);
        box.innerHTML=`<header><h3>${html(title)}</h3><button type="button" aria-label="Đóng" data-nv="x">×</button></header>
            <section>${body}</section><div class="nv-error" role="alert"></div>
            <footer>${button('close','Đóng','secondary')}<div>${actions}</div></footer>`;
        box.querySelector('[data-nv=x]').onclick=box.querySelector('[data-nv=close]').onclick=()=>box.close();
        box.addEventListener('close',()=>{if(modal===box)modal=null;box.remove()},{once:true});
        document.body.append(box);box.showModal();
        return box;
    }
    function wirePrint(box,key,action){
        const b=box.querySelector(`[data-nv="${key}"]`);
        b.onclick=async()=>{
            const error=box.querySelector('.nv-error');
            error.textContent='';b.disabled=true;
            try{
                if(!window.POSK80)throw Error('Chưa tải được chức năng in hóa đơn.');
                await action(()=>box.open);
            }catch(e){error.textContent=message(e)}
            finally{b.disabled=false}
        };
    }
    function frame(page,title,sub,extra=''){
        page.innerHTML=`<header><div><h3>${html(title)}</h3><small>${html(sub)}</small></div>
            <div class="nv-controls">${button('refresh','Làm mới')}${extra}</div></header>
            <div class="nv-error" role="alert"></div><div class="nv-body"></div>`;
        return {error:page.querySelector('.nv-error'),body:page.querySelector('.nv-body'),
            refresh:page.querySelector('[data-nv=refresh]')};
    }
    function table(headings){
        return `<div class="od-scroll"><table><thead><tr>${headings.map(h=>`<th scope="col">${h}</th>`).join('')}</tr></thead><tbody></tbody></table></div>`;
    }
    function historyPage(page,ca){
        const {body,error,refresh}=frame(page,ca?'Danh sách ca bán hàng':'Danh sách phiếu trả hàng',
            ca?'Xem số tiền đầu ca, bán hàng, trả hàng và số dư từng ca.':'Mỗi lần trả hàng có một mã phiếu riêng.');
        const heads=ca?['Mã ca','Quầy / Thu ngân','Thời gian mở','Đơn hàng','Tiền cuối ca','Trạng thái','']:
            ['Mã phiếu trả','Hóa đơn gốc','Thời gian trả','Quầy / Nhân viên','Tiền hoàn',''];
        body.innerHTML=`<form class="od-tools nv-filters">
            ${ca?'':'<input class="form-control" type="search" name="tuKhoa" aria-label="Từ khóa" maxlength="100" placeholder="Mã phiếu trả hoặc mã hóa đơn gốc">'}
            <label>Từ ngày <input class="form-control" type="date" name="tuNgay"></label>
            <label>Đến ngày <input class="form-control" type="date" name="denNgay"></label>
            ${ca?'<select class="form-select" name="trangThai" aria-label="Trạng thái"><option value="">Tất cả trạng thái</option><option value="1">Đang mở</option><option value="0">Đã đóng</option></select>':''}
            <button type="submit" class="btn btn-success">Tìm kiếm</button>${button('clear','Xóa bộ lọc','outline-secondary')}</form>
            ${table(heads)}<footer><span aria-live="polite"></span><div class="nv-controls">${button('prev','Trước')}${button('next','Sau')}</div></footer>`;
        const form=body.querySelector('form'), rows=body.querySelector('tbody'), count=body.querySelector('footer span');
        const getButton=key=>body.querySelector(`[data-nv="${key}"]`);
        const prev=getButton('prev'),next=getButton('next');
        let current=1, seq=0, filters=new URLSearchParams();
        function choices(key,label,options){
            if(form.elements.namedItem(key))return;
            const select=document.createElement('select');
            select.className='form-select';select.name=key;select.setAttribute('aria-label',label);
            select.add(new Option(label,''));
            for(const o of options)select.add(new Option(o[key]+' · '+(o.hoTen||o.tenPOS||''),o[key]));
            form.querySelector('[type=submit]').before(select);
        }
        function notice(text){
            rows.innerHTML=`<tr><td class="nv-empty" colspan="${heads.length}">${html(text)}</td></tr>`;
        }
        async function load(n){
            const id=++seq;
            error.textContent=count.textContent='';
            refresh.disabled=prev.disabled=next.disabled=true;
            notice('Đang tải dữ liệu…');
            const params=new URLSearchParams(filters);
            params.set('trang',String(n));if(ca)params.set('soDong','15');
            try{
                const d=await get((ca?'list':'phieu-tra-hang')+'?'+params);
                if(!page.isConnected||seq!==id)return;
                if(ca){
                    if(!d.gioiHanNhanVien)choices('maNV','Tất cả nhân viên',d.danhSachNhanVien);
                    if(!d.gioiHanPOS)choices('maPOS','Tất cả quầy',d.danhSachPOS);
                }
                const data=ca?d.danhSachCaBanHang:d.phieu, total=ca?d.tongSoCa:d.tong;
                current=d.trang;
                const start=(current-1)*d.soDong;
                count.textContent=`${total?start+1:0} – ${start+data.length} / ${num(total)} ${ca?'ca':'phiếu'}`;
                prev.disabled=current<=1;next.disabled=start+data.length>=total;
                if(!data.length)return notice('Không có dữ liệu phù hợp.');
                rows.innerHTML=data.map((r,i)=>`<tr>${ca?
                    `<td><b>${html(r.maCa)}</b></td><td>${html(r.maPOS)}<small>${html(r.hoTen||r.maNV)}</small></td>
                     <td>${time(r.thoiGianMo)}</td><td>${num(r.tongSoDonHang)}</td><td><b>${money(r.tienCuoiCaThucTe)}</b></td><td>${status(r)}</td>`:
                    `<td><b>${html(r.maTH)}</b></td><td>${html(r.maHD)}</td><td>${time(r.ngayTra)}</td>
                     <td>${html(r.maPOS)}<small>${html(r.maNV)}</small></td><td><b>${money(r.tongTienTra)}</b></td>`}
                     <td>${button(i,'Chi tiết')}</td></tr>`).join('');
                rows.querySelectorAll('button').forEach(b=>b.onclick=async()=>{
                    const r=data[Number(b.dataset.nv)];
                    b.disabled=true;error.textContent='';
                    try{
                        const d=await get((ca?'details/':'phieu-tra-hang/')+encodeURIComponent(ca?r.maCa:r.maTH));
                        if(page.isConnected&&seq===id&&!modal?.open)(ca?showShift:showReturn)(d);
                    }catch(e){if(id===seq)error.textContent=message(e)}
                    finally{b.disabled=false}
                });
            }catch(e){if(seq===id){notice('Chưa tải được danh sách.');error.textContent=message(e)}}
            finally{if(seq===id)refresh.disabled=false}
        }
        form.onsubmit=e=>{
            e.preventDefault();
            const params=new URLSearchParams();
            for(const [k,v] of new FormData(form))if(v.trim())params.set(k,v.trim());
            if(params.has('tuNgay')&&params.has('denNgay')&&params.get('tuNgay')>params.get('denNgay')){
                error.textContent='Từ ngày phải trước hoặc bằng đến ngày.';return;
            }
            filters=params;load(1);
        };
        getButton('clear').onclick=()=>{form.reset();form.requestSubmit()};
        prev.onclick=()=>load(current-1);next.onclick=()=>load(current+1);
        refresh.onclick=()=>load(current);load(1);
    }

    function showShift(d, moLichSu = false){
        const c=d.chiTietCa, f=d.taiChinh;
        const ds=d.danhSachCapTien||[];
        const logs=ds.map(l=>`<div class="nv-cash-row${l.trangThai===1?'':' nv-cash-off'}" data-tt="${l.trangThai===1?1:0}"><div>
            <div><b>${html(l.tenLoai)}</b> · ${html(l.tenTrangThai)}<small>${time(l.thoiGian)} · ${html(l.tenNVCapTien||l.maNVCapTien)}</small>
            ${l.ghiChu?`<small>${html(l.ghiChu)}</small>`:''}
            ${l.thoiGianHuy?`<small>Hủy lúc ${time(l.thoiGianHuy)} · ${html(l.tenNVHuy||l.maNVHuy)} · ${html(l.lyDoHuy)}</small>`:''}</div></div>
            <div class="nv-cash-side"><b>${money(l.soTien)}</b>${l.canCancel?`<button type="button" class="btn btn-sm btn-outline-danger" data-huy="${html(l.maTDC)}">Hủy</button>`:''}</div></div>`).join('');

        // Chỉ hiện nút khi đây là ca đang mở của chính người đang đăng nhập.
        const trangThaiCa = window.POSMainScreen?.layTrangThaiCa?.();
        const caCuaMinh = c.trangThai === 1 && trangThaiCa?.trangThai === 'CA_CUA_MINH'
            && trangThaiCa.caBanHang?.maCa === c.maCa;
        const hanhDong = caCuaMinh
            ? button('bosung','Bổ sung tiền','success') + button('dongca','Đóng ca','danger') : '';

        const box = dialog('Chi tiết ca bán hàng',`<div class="od-head"><b>${html(c.maCa)}</b>${status(c)}</div>
            ${field('Siêu thị',c.tenST||c.maST)}${field('Quầy',c.maPOS+' · '+c.tenPOS)}${field('Thu ngân',c.hoTen||c.maNV)}
            ${field('Mở ca',time(c.thoiGianMo))}${field('Đóng ca',time(c.thoiGianDong))}
            <div class="nv-metrics">${metric('Đơn hàng',num(c.tongSoDonHang))}${metric('Đã thanh toán',num(c.soDonDaThanhToan))}${metric('Phiếu trả',num(c.tongSoPhieuTraHang))}</div>
            <div class="nv-split"><div>
            ${field('Tiền đầu ca',money(f.tienDauCa))}${field('Tiền bổ sung',money(f.tienBoSung))}
            ${field('Tiền hủy',money(f.tongTienHuy))}${field('Tổng tiền cấp',money(f.tongTienCap))}</div><div>
            ${field('Tiền bán hàng',money(f.tienBanHang))}${field('Tiền trả hàng',money(f.tienTraHang))}
            ${field('Thanh toán online',money(f.tienThanhToanOnline))}${field('Tiền mặt trong quầy',money(f.tienMat))}</div></div>
            <div class="nv-total">${field('Tiền cuối ca',money(f.tienCuoiCa))}</div>
            ${d.canhBaoSoDu||f.loiTienDauCa?`<p class="nv-warning">${html(d.canhBaoSoDu||f.loiTienDauCa)}</p>`:''}
            <details class="nv-cash"><summary>Lịch sử cấp và hủy tiền (${num(ds.length)})</summary>
            <div class="nv-cash-tools"><div class="nv-cash-tabs" role="group" aria-label="Lọc lịch sử cấp và hủy tiền">
                <button type="button" class="is-active" data-loc="all" aria-pressed="true">Tất cả (${num(ds.length)})</button>
                <button type="button" data-loc="1" aria-pressed="false">Có hiệu lực (${num(ds.filter(x=>x.trangThai===1).length)})</button>
                <button type="button" data-loc="0" aria-pressed="false">Đã hủy (${num(ds.filter(x=>x.trangThai!==1).length)})</button>
            </div></div>
            <div class="od-items nv-cash-list">${logs||'Chưa có giao dịch.'}</div>
            <p class="nv-cash-empty" data-nv="lsRong" hidden>Không có giao dịch phù hợp.</p></details>`, hanhDong);

        const baoLoi = text => { const e = box.querySelector('.nv-error'); if (e) e.textContent = text; };
        const dangOnline = () => document.getElementById('posConnection')?.classList.contains('is-online');

        // Lịch sử cấp tiền: lọc theo trạng thái, tối đa 5 dòng rồi cuộn riêng.
        const chiTiet = box.querySelector('details.nv-cash');
        const cacNutLoc = [...box.querySelectorAll('[data-loc]')];
        let boLoc = 'all';
        const rong = box.querySelector('[data-nv=lsRong]');
        const danhSach = box.querySelector('.nv-cash-list');
        const dongLichSu = () => [...danhSach.querySelectorAll('.nv-cash-row')];
        const vuaKhung = () => {
            danhSach.style.maxHeight = '';
            const hien = dongLichSu().filter(r => !r.hidden);
            if (hien.length > 5) {
                const dong5 = hien[4].getBoundingClientRect().bottom;
                danhSach.style.maxHeight = Math.ceil(dong5 - danhSach.getBoundingClientRect().top + 2) + 'px';
            }
        };
        const apDungLoc = () => {
            let soDong = 0;
            dongLichSu().forEach(r => {
                r.hidden = boLoc !== 'all' && r.dataset.tt !== boLoc;
                if (!r.hidden) soDong++;
            });
            cacNutLoc.forEach(n => {
                const dangChon = n.dataset.loc === boLoc;
                n.classList.toggle('is-active', dangChon);
                n.setAttribute('aria-pressed', String(dangChon));
            });
            if (rong) rong.hidden = soDong > 0 || ds.length === 0;
            if (chiTiet.open) vuaKhung();
        };
        cacNutLoc.forEach(n => n.addEventListener('click', () => {
            boLoc = n.dataset.loc;
            apDungLoc();
        }));
        chiTiet.addEventListener('toggle', () => { if (chiTiet.open) vuaKhung(); });
        apDungLoc();
        if (moLichSu && ds.length) { chiTiet.open = true; vuaKhung(); }

        danhSach.addEventListener('click', e => {
            const nut = e.target.closest('[data-huy]');
            if (!nut) return;
            const l = ds.find(x => x.maTDC === nut.dataset.huy);
            if (!l) return;
            if (!dangOnline()) return baoLoi('Cần kết nối trực tuyến để hủy tiền.');
            if (!window.POSHuyTien) return baoLoi('Chưa tải được chức năng hủy tiền.');
            box.close();
            window.POSHuyTien.mo({
                maCa: c.maCa,
                maTDC: l.maTDC,
                loai: l.tenLoai,
                thoiGianCap: time(l.thoiGian),
                nguoiCap: l.tenNVCapTien || l.maNVCapTien,
                nguoiNhan: l.tenNVNhanTien || l.maNVNhanTien || c.hoTen || c.maNV,
                soTien: l.soTien,
                tongTienCap: f.tongTienCap,
                tienMat: f.tienMat
            });
        });

        box.querySelector('[data-nv=dongca]')?.addEventListener('click', () => {
            if (!dangOnline()) return baoLoi('Cần kết nối trực tuyến để đóng ca.');
            box.close();
            document.getElementById('menuDongCa')?.click();
        });
        box.querySelector('[data-nv=bosung]')?.addEventListener('click', () => {
            if (!dangOnline()) return baoLoi('Cần kết nối trực tuyến để bổ sung tiền.');
            if (!window.POSBoSungTien) return baoLoi('Chưa tải được chức năng bổ sung tiền.');
            box.close();
            window.POSBoSungTien.mo({
                maCa: c.maCa,
                nguoiNhan: c.hoTen || c.maNV,
                tongTienCap: f.tongTienCap
            });
        });
    }

    // Sau khi bổ sung hoặc hủy tiền thành công, mở lại chi tiết ca với số liệu mới
    // và giữ phần lịch sử ở trạng thái đang mở.
    ['pos:bosungtien-xong', 'pos:huytien-xong'].forEach(ten =>
        document.addEventListener(ten, async e => {
            try { showShift(await get('details/' + encodeURIComponent(e.detail.maCa)), true); }
            catch { /* người dùng có thể bấm "Làm mới" ở danh sách */ }
        }));

    function item(name,upc,price,qty,sum,original,note){
        const promo=Number(original)>Number(price);
        return `<div><div>${promo?'<span class="nv-promo">Khuyến Mãi</span> ':''}<b>${html(name)}</b>
            <small>UPC ${html(upc||'—')}${note?' · '+html(note):''}</small></div>
            <div class="nv-numbers"><div>${promo?`<del>${money(original)}</del>`:''}
            ${num(qty)} × ${money(price)}</div><b>${money(sum)}</b></div></div>`;
    }
    function showReturn(info){
        const d=info.donGoc;
        const t=d.TRAHANG.find(x=>x.MaTH===info.maTH && x.MaHD===d.id);
        const lines=d.CHITIETTRAHANG.filter(x=>x.MaTH===info.maTH);
        const bill=d.HOADON.find(x=>x.MaHD===d.id);
        const ca=d.CABANHANG.find(x=>x.MaCa===bill?.MaCa);
        if(!t||!bill||!ca||!lines.length)throw Error('Phiếu trả thiếu dữ liệu hóa đơn gốc hoặc chi tiết hàng trả.');
        const originals=d.CHITIETHOADON.filter(x=>x.MaHD===d.id);
        const products=new Map(originals.map(x=>[x.MaSP,x]));
        const rows=lines.map(x=>{
            const l=products.get(x.MaSP);
            return item(l?.TenSP||x.MaSP,l?.UPC,x.DonGiaTra,x.SoLuongTra,x.ThanhTienTra,
                l?.GiaGoc>l?.DonGiaBan?l.GiaGoc:null,x.GhiChu);
        }).join('');
        const box=dialog('Chi tiết phiếu trả hàng',`<div class="od-head"><b>${html(t.MaTH)}</b><span>${time(t.NgayTra)}</span></div>
            ${field('Hóa đơn gốc',d.id)}${field('Quầy / Nhân viên',info.maPOS+' · '+(info.hoTen||info.maNV))}
            ${field('Ca trả hàng',t.MaCa)}${field('Lý do trả',t.LyDoTra||'—')}
            <h4>Sản phẩm trả lần này</h4><div class="od-items">${rows}</div>
            ${t.TongTienThue?field('Đã bao gồm thuế GTGT',money(t.TongTienThue)):''}
            <div class="nv-total">${field('Tổng tiền hoàn',money(t.TongTienTra))}</div>
            <details><summary>Xem hóa đơn gốc · ${html(d.id)}</summary>
              ${field('Thời gian lập',time(bill.NgayLap))}${field('Quầy / Ca bán',ca.MaPOS+' · '+ca.MaCa)}
              ${field('Khách hàng',bill.MaKH==='KHVLMINIMART'?'Khách hàng vãng lai':d.KHACHHANG.find(k=>k.MaKH===bill.MaKH)?.TenKH||bill.MaKH)}
              <div class="od-items">${originals.map(l=>item(l.TenSP||l.MaSP,l.UPC,l.DonGiaBan,l.SoLuongMua,l.ThanhTien,l.GiaGoc)).join('')}</div>
              ${field('Tổng tiền đơn hàng',money(bill.TongTienDonHang))}
              ${field('Tổng tiền thanh toán',money(bill.TongTienThanhToan))}${field('Tiền thừa',money(bill.TienThua))}
              ${button('original','In hóa đơn gốc')}</details>`,button('print','In lại phiếu trả hàng','success'));
        wirePrint(box,'print',open=>window.POSK80.inPhieuTra(info,open));
        wirePrint(box,'original',open=>window.POSK80.inHoaDon(d,{items:[]},
            {maCa:ca.MaCa,maST:ca.MaST,maPOS:ca.MaPOS,maNV:ca.MaNV},open,true));
    }

    function heldPage(page){
        const {body,error,refresh}=frame(page,'Đơn hàng lưu tạm','Các đơn được lưu trong cửa sổ POS và ca hiện tại.');
        async function load(){
            refresh.disabled=true;error.textContent='';body.innerHTML='<p class="nv-empty">Đang tải đơn lưu tạm…</p>';
            try{
                const sales=window.MiniMartSales;
                if(!sales?.heldOrders)throw Error('Chưa tải được chức năng lưu tạm. Hãy mở lại màn hình POS.');
                const d=await sales.heldOrders(page);
                if(!page.isConnected)return;
                const can=d.canRestore&&!d.occupied;
                const reason=!d.canRestore?'Tài khoản chưa có quyền phục hồi đơn lưu tạm.':
                    d.occupied?'Hãy lưu tạm hoặc hoàn tất đơn đang bán trước khi phục hồi đơn khác.':'';
                body.innerHTML=`${reason?`<p class="nv-warning">${reason}</p>`:''}
                    ${table(['Khách hàng','Thời gian lưu','Số lượng','Ghi chú','Tổng tiền',''])}
                    <footer>${html(d.maCa)} · ${num(d.orders.length)} đơn lưu tạm</footer>`;
                const rows=body.querySelector('tbody');
                rows.innerHTML=d.orders.map((o,i)=>`<tr><td><b>${html(o.name)}</b></td><td>${time(o.time)}</td>
                    <td>${num(o.units)}</td><td class="nv-note">${html(o.note||'—')}</td><td><b>${money(o.total)}</b></td>
                    <td>${button(i,'Chi tiết')}</td></tr>`).join('')||'<tr><td colspan="6" class="nv-empty">Chưa có đơn lưu tạm trong ca này. Dùng F3 ở màn hình Bán Hàng để lưu đơn.</td></tr>';
                rows.querySelectorAll('button').forEach(b=>b.onclick=()=>{
                    const order=d.orders[Number(b.dataset.nv)];
                    const box=dialog('Chi tiết đơn lưu tạm',field('Khách hàng',order.name)+field('Lưu lúc',time(order.time))+
                        '<div class="od-items">'+order.items.map(p=>item(p.name,p.upc,p.price,p.qty,p.sum,p.originalPrice,p.note)).join('')+'</div>'+
                        field('Số lượng',num(order.units))+field('Tổng tiền',money(order.total))+(order.note?field('Ghi chú',order.note):'')+
                        (reason?`<p class="nv-warning">${reason}</p>`:''),
                        button('drop','Hủy đơn','outline-danger')+button('restore','Phục hồi','success'));
                    box.querySelector('[data-nv=restore]').disabled=!can;
                    for(const key of ['restore','drop'])box.querySelector(`[data-nv=${key}]`).onclick=async()=>{
                        box.close();
                        try{await order.open(key==='drop')}catch(e){error.textContent=message(e)}
                    };
                });
            }catch(e){body.replaceChildren();error.textContent=message(e)}
            finally{refresh.disabled=false}
        }
        refresh.onclick=load;load();
    }

    const tableNames={
        SIEUTHI:'Siêu thị',POS:'Máy POS',NHANVIEN:'Nhân viên',VAITRO:'Vai trò',PHANQUYEN:'Quyền',
        VAITRO_PHANQUYEN:'Quyền theo vai trò',DANHMUC:'Danh mục',THUE:'Thuế',SANPHAM:'Sản phẩm',
        SANPHAMTONKHO:'Tồn kho',PTTHANHTOAN:'Phương thức thanh toán',KHACHHANG:'Khách hàng',
        CABANHANG:'Ca bán hàng',TIENDAUCA:'Giao dịch tiền đầu ca',HOADON:'Hóa đơn',
        CHITIETHOADON:'Chi tiết hóa đơn',CHITIETTHANHTOAN:'Chi tiết thanh toán',TRAHANG:'Phiếu trả hàng',
        CHITIETTRAHANG:'Chi tiết trả hàng'
    };
    function metric(label,value){
        return `<div><small>${html(label)}</small><strong>${html(value)}</strong></div>`;
    }
    function terminal(){
        const auth=window.POSPhienDangNhap;
        const session=auth?.layPhien?.();
        if(!session||!auth.coQuyen('POS_DULIEU'))throw Error('Cần có phiên POS hợp lệ và quyền quản lý dữ liệu.');
        const {maST,maPOS}=session,uuid=session.uuid||window.miniMartDeviceUUID;
        if(!maST||!maPOS||!uuid)throw Error('Không xác định được siêu thị hoặc quầy đang sử dụng.');
        return {maST,maPOS,uuid};
    }
    function dataPage(page){
        const {body,error,refresh}=frame(page,'Dữ liệu trên máy POS','Cập nhật dữ liệu từ BO ngay trong phiên hiện tại.',
            button('sync','Đồng bộ dữ liệu','success'));
        const sync=page.querySelector('[data-nv=sync]');
        const db=window.POSIndexedDB, service=window.POSDongBo;
        let loading=false;
        async function load(){
            if(loading)return;
            loading=refresh.disabled=sync.disabled=true;
            error.textContent='';
            try{
                const pos=terminal();
                if(!service?.layTrangThaiDongBo||!db?.layThongKeDuLieu||!service.dongBoThuCong)
                    throw Error('Chưa tải được chức năng đồng bộ. Hãy kiểm tra IndexedDB.js và DongBo.js.');
                const [st,stats]=await Promise.all([service.layTrangThaiDongBo(),db.layThongKeDuLieu()]);
                const meta=st.thongTin;
                if(meta&&(meta.MaPOS!==pos.maPOS||meta.MaST!==pos.maST||
                    String(meta.UUID).toLowerCase()!==pos.uuid.toLowerCase()))
                    throw Error('Bộ dữ liệu thuộc quầy khác. Hãy kiểm tra cấu hình máy POS.');
                const names=Object.entries(stats.DanhSachBang);
                body.innerHTML=`<div class="nv-data">
                    <div class="nv-metrics">${metric('Lần đồng bộ gần nhất',time(st.thoiGianDongBo))}
                    ${metric('Tổng số bản ghi',num(stats.TongSoBanGhi))}${metric('Giao dịch chờ đồng bộ',num(st.soGiaoDichCho))}</div>
                    <div class="od-head"><b>${html(pos.maST)} · ${html(pos.maPOS)}</b><span>Phiên bản dữ liệu ${html(st.phienBanDuLieu)}</span></div>
                    ${st.soGiaoDichCho?'<p class="nv-warning">Còn giao dịch chờ xử lý. Hãy hoàn tất đối soát trước khi tải dữ liệu mới.</p>':''}
                    ${st.dangDongBo?'<p>Đang đồng bộ. Chọn Làm mới sau khi hoàn tất.</p>':''}
                    <div class="nv-counts">${names.map(([k,n])=>field(tableNames[k]||k,num(n))).join('')}</div></div>`;
                sync.disabled=syncing||st.dangDongBo||!!st.soGiaoDichCho;
            }catch(e){error.textContent=message(e)}
            finally{refresh.disabled=loading=false}
        }
        sync.onclick=async()=>{
            if(syncing||loading||sync.disabled)return;
            const box=dialog('Đồng bộ dữ liệu',`<div class="nv-progress"><div class="od-head">
                <b role="status">Đang chuẩn bị…</b><strong>0%</strong></div>
                <div class="nv-track" role="progressbar" aria-label="Tiến độ đồng bộ" aria-valuemin="0" aria-valuemax="100" aria-valuenow="0"><div></div></div>
                <small>Giữ cửa sổ POS mở cho tới khi đồng bộ hoàn tất.</small></div>`);
            sync.disabled=refresh.disabled=syncing=true;
            const status=box.querySelector('[role=status]'),track=box.querySelector('.nv-track');
            const lock=busy=>{
                box.querySelectorAll('button').forEach(b=>b.disabled=busy);
                box.oncancel=busy?e=>e.preventDefault():null;
                box.classList.toggle('nv-busy',busy);
            };
            lock(true);
            let percent=0, delta=false;
            function update(n,label){
                percent=Math.max(percent,Math.min(100,Math.floor(n)));
                track.setAttribute('aria-valuenow',String(percent));
                track.firstElementChild.style.width=percent+'%';
                box.querySelector('strong').textContent=percent+'%';
                status.textContent=label;
            }
            function progress(ev){
                const phases={KHOITAO:2,KETNOI:5,KIEMTRAPHIENBAN:10,KHOITAOFULLSYNC:13,CHUYENFULLSYNC:13,LUUDULIEU:96};
                if(ev.buoc==='HOANTHANH'||ev.buoc==='THATBAI')return;
                const p=Number(ev.phanTram)||0;
                const part=phases[ev.buoc]??(15+Math.min(100,Math.max(0,p))*0.78);
                update(delta?96+part*0.03:part,ev.thongBao||'Đang cập nhật dữ liệu…');
            }
            try{
                const pos=terminal();
                if(navigator.onLine===false)throw Error('Máy POS đang ngoại tuyến. Hãy kiểm tra kết nối và thử lại.');
                if(window.MiniMartSales?.pendingCheckout?.())throw Error('Hãy hoàn tất đối soát đơn đang thanh toán trước khi đồng bộ.');
                let result=await service.dongBoThuCong(pos,progress);
                if(!result.thanhCong)throw Error(result.thongBao||'Đồng bộ chưa hoàn tất.');
                const changed=result.daTaiDuLieu;
                if(result.canDeltaSync){
                    delta=true;
                    result=await service.dongBoThuCong(pos,progress);
                    if(!result.thanhCong)throw Error(result.thongBao||'Chưa tải xong các thay đổi mới nhất.');
                }
                update(100,result.canDeltaSync?'Đã tải dữ liệu. Còn thay đổi mới, hãy đồng bộ thêm một lần.':
                    changed||result.daTaiDuLieu?'Đã đồng bộ dữ liệu thành công.':'Dữ liệu đã được cập nhật.');
            }catch(e){
                box.querySelector('.nv-error').textContent=message(e);
                status.textContent='Đồng bộ chưa hoàn tất';
                track.classList.add('nv-stopped');
            }finally{
                box.querySelector('small').hidden=true;
                syncing=false;lock(false);
                if(page.isConnected)await load();
            }
        };
        refresh.onclick=load;load();
    }
    mount();
})();
