// In từ kết quả BO đã lưu. Không gửi lại giao dịch và không thay đổi số dư điểm.
(() => {
    'use strict';
    const so = n => Number(n).toLocaleString('vi-VN', {maximumFractionDigits: 3});
    const tien = n => so(n) + ' ₫';
    const esc = v => String(v ?? '').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
    const dong = (trai, phai, lop = '') => '<div class="dong ' + lop + '"><span>' +
        esc(trai) + '</span><span>' + esc(phai) + '</span></div>';
    const tyLe = n => n > 0 && n < 1 ? Math.round(n * 10000) / 100 : Number(n || 0);

    // Code 128 B cho mã HD của POS. Hai bên chừa vùng trắng 10 mô-đun.
    function maVach(id) {
        if (!/^(?:HD|TH)[A-F0-9]{18}$/.test(id)) return '';
        const mau = ('212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 ' +
            '112232 122132 122231 113222 123122 123221 223211 221132 221231 213212 223112 312131 ' +
            '311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 ' +
            '112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 ' +
            '313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 ' +
            '314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 ' +
            '122411 142112 142211 241211 221114 413111 241112 134111 111242 121142 121241 114212 ' +
            '124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 ' +
            '114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112').split(' ');
        const codes = [104, ...Array.from(id, c => c.charCodeAt(0) - 32)];
        codes.push(codes.reduce((sum, c, i) => sum + c * (i || 1), 0) % 103, 106);
        let x = 10, bars = '';
        for (const c of codes) {
            Array.from(mau[c], Number).forEach((width, i) => {
                if (i % 2 === 0) bars += 'M' + x + ' 0h' + width + 'v40h-' + width + 'z';
                x += width;
            });
        }
        return '<svg class="barcode" viewBox="0 0 ' + (x+10) +
            ' 40" preserveAspectRatio="none" shape-rendering="crispEdges"><path d="' + bars + '"/></svg>';
    }
    const css = [
        '*{box-sizing:border-box}html,body{margin:0;background:white;color:black}',
        'main{width:70mm;margin:0 auto;padding:3mm 0 4mm;font:9pt/1.32 "IBM Plex Sans","Segoe UI",Arial,sans-serif;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}',
        'header,footer{text-align:center}header{font-size:8.5pt}header b{display:block;text-transform:uppercase;font-size:9pt;margin:1mm 0 .4mm}',
        '.logo{display:flex;align-items:center;justify-content:center;gap:1mm;font:bold italic 21pt Arial,sans-serif;letter-spacing:-.4mm}',
        '.logo svg{width:14mm;height:10mm}h1{border-top:.3mm solid;margin:2mm 0 1mm;padding-top:1.3mm;font-size:13pt}',
        '.dong{display:flex;justify-content:space-between;gap:1.4mm;align-items:baseline;margin:.6mm 0;break-inside:avoid}',
        '.dong span:last-child{text-align:right}.dam,.gia span:last-child,.quay span:last-child{font-weight:700}',
        '.nhan{font-size:8.3pt;font-weight:700;padding:1.2mm 0;border-top:1px dashed;border-bottom:1px solid;margin-top:1.6mm}',
        'article,footer,.khach,.tongket{break-inside:avoid}article{margin:1.65mm 0}article .dong{margin:0}',
        '.km{display:inline-block;padding:.15mm .7mm;border:.28mm solid;border-radius:.65mm;margin-right:1mm;font:bold 7.2pt Arial,sans-serif;white-space:nowrap}',
        '.upc del{font-weight:600;text-decoration:line-through;text-decoration-thickness:.35mm;white-space:nowrap}.upc{display:flex;flex-wrap:wrap;justify-content:space-between;column-gap:.5mm}',
        '.upc{font-size:8.3pt}.gia{font-size:8.9pt}.gia span:last-child{font-size:9.5pt;white-space:nowrap}',
        '.tong{font:bold 12pt/1.35 "IBM Plex Sans","Segoe UI",Arial,sans-serif}.tong span:last-child{font-size:14pt}',
        'section{margin-top:1.6mm;border-top:1px dashed;padding-top:1mm}.thue{font-size:8.4pt;border-top:1.2px solid}',
        '.thua{font-size:11pt;font-weight:700;margin-top:1.1mm}.khach .dong span:first-child{flex:none}',
        'footer{border-top:1.2px solid;margin-top:1.7mm;padding-top:2.8mm;font-size:8.3pt}',
        'footer b{display:block;font-size:9pt;margin:2.3mm 0 .4mm}.barcode{display:block;width:100%;height:11mm;margin-bottom:.7mm}'
    ].join('\n');
    const logo = '<div class="logo"><svg viewBox="0 0 60 40" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round">' +
        '<path d="M8 7h8l6 21h25l6-16H18M1 15h10M4 21h9M8 27h7M27 20h15M27 34h15M44 7l1-5M50 7l4-4M55 10l4-1"/>' +
        '<circle cx="25" cy="34" r="3"/><circle cx="45" cy="34" r="3"/></svg>MiniMart</div>';

    async function taoMau(receipt, cart, shift, inLai) {
        const id = receipt.id;
        const hd = receipt.HOADON.find(h => h.MaHD === id);
        if (!hd || !id || hd.MaCa !== shift.maCa || !(inLai?[0,1,2,3,4]:[0,1]).includes(hd.TrangThai))
            throw Error('Không thể in hóa đơn ở trạng thái hiện tại.');
        const db = window.POSIndexedDB;
        const loc = ds => ds.filter(x => x.MaHD === id);
        const kh = hd.MaKH && hd.MaKH.trim().toUpperCase() !== 'KHVLMINIMART' ? hd.MaKH : null;
        const cod = hd.TrangThai === 0;
        const diem = loc(receipt.rewards)[0];
        const ct = loc(receipt.CHITIETHOADON);
        const pt = loc(receipt.CHITIETTHANHTOAN);
        const gio = new Map(cart.items.map(p => [p.id, p]));
        const [st, nv, member, methods, sp] = await Promise.all([
            db.lay('SIEUTHI', shift.maST), shift.hoTen ? null : db.lay('NHANVIEN',shift.maNV),
            kh ? db.lay('KHACHHANG',kh) : null, db.layTatCa('PTTHANHTOAN'),
            Promise.all(ct.map(l => gio.get(l.MaSP)?.upc ? null : db.lay('SANPHAM',l.MaSP)))
        ]);
        const date = hd.NgayLap.slice(0,10).split('-').reverse().join('/') + '  ' + hd.NgayLap.slice(11,16);
        let html = '<header>' + logo + '<b>' + esc(st?.TenST || shift.maST) + '</b>' +
            '<div>' + esc(st?.DiaChi || 'Chưa có địa chỉ siêu thị') + '</div>' +
            '<div>Điện thoại: ' + esc(st?.SoDT || '—') + '</div><h1>HÓA ĐƠN BÁN HÀNG</h1>' +
            (inLai ? '<b>Bản in lại' + (['','',' · Đã trả một phần',' · Đã trả toàn bộ',' · Đã hủy'][hd.TrangThai]) + '</b>' : '') +
            (cod ? '<b>COD · Chờ thu tiền</b>' : '') + '</header>' +
            dong(date, 'Quầy ' + shift.maPOS, 'quay') + dong('Thu ngân', shift.hoTen || nv?.HoTen || shift.maNV) +
            dong('SẢN PHẨM','THÀNH TIỀN','nhan');
        let sl = 0;
        const thue = new Map();
        ct.forEach((l, i) => {
            const item = gio.get(l.MaSP);
            const ten = l.TenSP || item?.name || sp[i]?.TenSP || l.MaSP;
            const dvt = item?.unit || sp[i]?.DonViTinh || '';
            const vat = tyLe(l.ThueSuat);
            sl += item?.kg || /^(kg|kilogram|ký|kí)$/i.test(dvt) ? 1 : l.SoLuongMua;
            thue.set(vat, (thue.get(vat) || 0) + Math.round((l.TienThue || 0) * 100));
            const goc = l.GiaGoc ?? item?.originalPrice;
            const km = Number.isFinite(goc) && goc > l.DonGiaBan;
            html += '<article><div>' + (km ? '<span class="km">Khuyến Mãi</span>' : '') +
                '<b>' + esc(ten) + '</b></div><div class="upc"><span>UPC ' +
                esc(l.UPC || item?.upc || sp[i]?.UPC || '—') + ' – VAT ' + so(vat) + '%</span>' +
                (km ? '<span>' + (l.GiaGocThamChieu?'Tham chiếu ':'') + '<del>' + tien(goc) + '</del></span>' : '') + '</div>' +
                dong(tien(l.DonGiaBan) + ' × ' + so(l.SoLuongMua) + ' ' + dvt, tien(l.ThanhTien),km?'gia dam':'gia') + '</article>';
        });
        html += '<section class="tongket">' + dong('Tổng số lượng', so(sl), 'quay') +
            dong('TỔNG CỘNG', tien(hd.TongTienDonHang), 'tong') + '</section>';
        if (hd.TongTienThue > 0) {
            html += '<section class="thue">' + dong('Đã bao gồm thuế GTGT', tien(Math.round(hd.TongTienThue)), 'dam');
            for (const [rate, value] of [...thue].sort((a,b) => a[0]-b[0]))
                if (value > 0) html += dong('Thuế GTGT ' + so(rate) + '%', tien(Math.round(value/100)));
            html += '</section>';
        }
        const tenPT = new Map(methods.map(p => [p.MaPTTT,p.TenPTTT]));
        const soTien = ma => pt.find(p => p.MaPTTT === ma)?.SoTienThanhToan || 0;
        html += '<section class="tongket">';
        for (const p of pt) {
            if (cod && p.MaPTTT === 'COD') continue;
            html += dong(tenPT.get(p.MaPTTT) || p.MaPTTT, tien(p.SoTienThanhToan));
        }
        const daNhan = cod ? pt.reduce((s,p) => s+p.SoTienThanhToan,0)-soTien('COD') : hd.TongTienThanhToan;
        html += dong('Tổng tiền thanh toán', tien(daNhan), 'dam');
        if (cod) html += dong('Cần thu khi giao', tien(soTien('COD')), 'dam');
        html += dong('TIỀN THỪA', tien(cod ? Math.max(0,daNhan+soTien('COD')-hd.TongTienDonHang) : hd.TienThua), 'thua') + '</section>';
        if (kh) {
            const khBO = receipt.KHACHHANG.find(x => x.MaKH === kh);
            const khGio = cart.customer?.MaKH === kh ? cart.customer : null;
            const doi = soTien('DIEMTHUONG');
            // Chỉ in điểm phát sinh trên hóa đơn. Ưu tiên kết quả đối soát từ BO.
            const cong = cod ? 0 : (diem?.DiemCong ?? Math.floor(Math.max(0, hd.TongTienDonHang - doi)/10000));
            html += '<section class="khach">' +
                dong('Khách hàng:', khBO?.TenKH || khGio?.TenKH || member?.TenKH || '—','quay') +
                dong('Điện thoại:', khBO?.SoDT || khGio?.SoDT || member?.SoDT || '—') +
                dong('Điểm sử dụng:', so(diem?.DiemTru ?? doi/200)) +
                dong('Điểm tích lũy:', so(cong), 'dam') + '</section>';
        }
        html += '<footer>' + maVach(id) + esc(id) + '<b>Cảm ơn Quý khách và hẹn gặp lại!</b>' +
            'Vui lòng giữ hóa đơn để đổi trả hàng.</footer>';
        return '<!doctype html><html lang="vi"><head><meta charset="utf-8"><title>MiniMart ' + esc(id) +
            '</title><style>' + css + '</style></head><body><main>' + html + '</main></body></html>';
    }

    async function inHoaDon(receipt, cart, shift, conMo, inLai = false) {
        const html = await taoMau(receipt, cart, shift, inLai);
        return inGiay(html, 'In hóa đơn', conMo);
    }

    async function inPhieuTra(data, conMo) {
        const d = data.donGoc;
        const phieu = d.TRAHANG.find(t => t.MaTH === data.maTH && t.MaHD === d.id);
        const ct = d.CHITIETTRAHANG.filter(t => t.MaTH === data.maTH);
        if (!phieu || !ct.length) throw Error('Không có chi tiết phiếu trả hàng để in.');
        const st = await window.POSIndexedDB.lay('SIEUTHI', data.maST);
        const items = new Map(d.CHITIETHOADON.filter(l => l.MaHD === d.id).map(l => [l.MaSP,l]));
        const ngay = phieu.NgayTra;
        let html = '<header>' + logo + '<b>' + esc(st?.TenST || data.maST) + '</b>' +
            '<div>' + esc(st?.DiaChi || '') + '</div><div>Điện thoại: ' + esc(st?.SoDT || '—') +
            '</div><h1>PHIẾU TRẢ HÀNG</h1><b>Bản in lại</b></header>' +
            dong('Mã phiếu',phieu.MaTH,'quay') + dong('Hóa đơn gốc',phieu.MaHD,'quay') +
            dong(ngay ? ngay.slice(0,10).split('-').reverse().join('/') + ' ' + ngay.slice(11,16) : '—', 'Quầy ' + data.maPOS) +
            dong('Nhân viên', data.hoTen || data.maNV) + dong('SẢN PHẨM TRẢ','TIỀN HOÀN','nhan');
        for (const t of ct) {
            const sp = items.get(t.MaSP);
            html += '<article><b>' + esc(sp?.TenSP || t.MaSP) + '</b><div class="upc">UPC ' +
                esc(sp?.UPC || '—') + ' – VAT ' + so(tyLe(t.ThueSuat)) + '%</div>' +
                dong(tien(t.DonGiaTra) + ' × ' + so(t.SoLuongTra),tien(t.ThanhTienTra),'gia') + '</article>';
        }
        html += '<section class="tongket">' + dong('TỔNG HOÀN',tien(phieu.TongTienTra),'tong') +
            dong('Đã gồm thuế GTGT',tien(Math.round(phieu.TongTienThue || 0))) +
            (phieu.LyDoTra ? '<div>Lý do: ' + esc(phieu.LyDoTra) + '</div>' : '') +
            '</section><footer>' + maVach(data.maTH) + esc(data.maTH) + '<b>Cảm ơn Quý khách!</b></footer>';
        return inGiay('<!doctype html><html lang="vi"><meta charset="utf-8"><title>Phiếu trả hàng ' +
            esc(data.maTH) + '</title><style>' + css + '</style><body><main>' + html + '</main></body></html>',
            'In phiếu trả hàng', conMo);
    }

    async function inGiay(html, title, conMo) {
        if (!conMo()) return;
        const frame = document.createElement('iframe');
        frame.title = title;
        frame.style.cssText = 'position:fixed;left:-200vw;top:0;width:80mm;height:1px;border:none';
        try {
            await new Promise((resolve,reject) => {
                frame.onload = resolve;
                frame.onerror = () => reject(Error('Không mở được trang in.'));
                frame.srcdoc = html;
                document.body.append(frame);
            });
            const win = frame.contentWindow, doc = win.document;
            await doc.fonts.ready;
            if (!conMo()) { frame.remove(); return; }
            const h = Math.ceil(doc.querySelector('main').getBoundingClientRect().height * 25.4 / 96) + 1;
            const page = doc.createElement('style');
            page.textContent = '@page{size:80mm ' + h + 'mm;margin:0}';
            doc.head.append(page);
            win.addEventListener('afterprint', () => frame.remove(), {once:true});
            win.print();
            setTimeout(() => frame.remove(), 120000);
        } catch (e) {
            frame.remove();
            throw e;
        }
    }
    window.POSK80 = {inHoaDon, inPhieuTra};
})();
