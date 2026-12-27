/* MiniMart POS - Kiểm tra phiên bản,
   Full Sync, Delta Sync và xóa dữ liệu cục bộ. */
(() => {
    'use strict';
    // ==================================================
    // 1. CẤU HÌNH ĐỒNG BỘ
    // ==================================================
    const API = '/api/pos/dongbo';
    const PHIEN_BAN_CAU_TRUC = 2;
    const KICH_THUOC_FULL_SYNC = 5000;
    const KICH_THUOC_DELTA_SYNC = 1000;
    const TIMEOUT_API = 15000;
    const TIMEOUT_DONG_BO = 120000;
    const BANG_DONG_BO = [
        'SIEUTHI',
        'POS',
        'NHANVIEN',
        'VAITRO',
        'PHANQUYEN',
        'VAITRO_PHANQUYEN',
        'DANHMUC',
        'THUE',
        'SANPHAM',
        'SANPHAMTONKHO',
        'PTTHANHTOAN',
        'KHACHHANG',
        'CABANHANG',
        'TIENDAUCA',
        'HOADON',
        'CHITIETHOADON',
        'CHITIETTHANHTOAN',
        'TRAHANG',
        'CHITIETTRAHANG'
    ];
    let dangDongBo = false;
    // ==================================================
    // 2. TRUY CẬP INDEXEDDB
    // ==================================================
    const db = () => {
        if (!window.POSIndexedDB) {
            throw new Error(
                'Chưa nạp IndexedDB.js.'
            );
        }
        return window.POSIndexedDB;
    };
    // ==================================================
    // 3. CÁC HÀM HỖ TRỢ
    // ==================================================
    function loi(ma, thongBao, duLieu = null) {
        return Object.assign(
            new Error(thongBao),
            {
                maLoi: ma,
                duLieu
            }
        );
    }
    function ngayVietNam(thoiGian) {
        const ms = Date.parse(thoiGian);
        if (!Number.isFinite(ms)) {
            throw loi(
                'THOIGIANKHONGHOPLE',
                'Thời gian Server không hợp lệ.'
            );
        }
        return new Date(
            ms + 7 * 3600000
        ).toISOString().slice(0, 10);
    }
    function uuidHopLe(uuid) {
        return typeof uuid === 'string' &&
            /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(uuid) &&
            !/^(0{8}(-0{4}){3}-0{12}|f{8}(-f{4}){3}-f{12})$/i.test(uuid);
    }
    function phienBanHopLe(phienBan) {
        return Number.isSafeInteger(phienBan) &&
            phienBan >= 0;
    }
    function baoTienTrinh(
        tienTrinh,
        buoc,
        thongBao,
        duLieu = {}
    ) {
        try {
            tienTrinh({
                buoc,
                thongBao,
                ...duLieu
            });
        } catch (e) {
            console.warn(e);
        }
    }
    function kiemTraPOS(pos) {
        if (!pos ||
            !uuidHopLe(pos.uuid) ||
            typeof pos.maST !== 'string' ||
            !pos.maST.trim() ||
            typeof pos.maPOS !== 'string' ||
            !pos.maPOS.trim()) {
            throw loi(
                'THIETBIKHONGHOPLE',
                'Thông tin thiết bị POS không hợp lệ.'
            );
        }
    }
    function cungPOS(meta, pos) {
        return meta &&
            meta.MaST === pos.maST &&
            meta.MaPOS === pos.maPOS &&
            String(meta.UUID).toLowerCase() ===
            pos.uuid.toLowerCase();
    }
    function kiemTraThongTinServer(t, pos) {
        if (!t || !cungPOS({
            MaST: t.maST,
            MaPOS: t.maPOS,
            UUID: t.uuid
        }, pos)) {
            throw loi(
                'KHACPOS',
                'Dữ liệu Server không khớp với POS đăng nhập.'
            );
        }
        if (t.phienBanCauTruc !== PHIEN_BAN_CAU_TRUC) {
            throw loi(
                'KHACPHIENBAN',
                'Phiên bản cấu trúc dữ liệu không tương thích.'
            );
        }
        if (!phienBanHopLe(t.phienBanDuLieu) ||
            !phienBanHopLe(t.phienBanToiThieu) ||
            t.phienBanToiThieu > t.phienBanDuLieu) {
            throw loi(
                'PHIENBANKHONGHOPLE',
                'Phiên bản dữ liệu Server không hợp lệ.'
            );
        }
        ngayVietNam(t.thoiGianMayChu);
    }
    // ==================================================
    // 4. GỌI API ĐỒNG BỘ
    // ==================================================
    async function goiAPI(
        duongDan,
        uuid = null,
        timeout = TIMEOUT_API,
        method = 'GET',
        body = null
    ) {
        const boHuy = new AbortController();
        const henGio = setTimeout(
            () => boHuy.abort(),
            timeout
        );
        try {
            const headers = {
                Accept: 'application/json'
            };
            if (uuid) {
                if (!uuidHopLe(uuid)) {
                    throw loi(
                        'UUIDKHONGHOPLE',
                        'UUID thiết bị không hợp lệ.'
                    );
                }
                headers['X-POS-UUID'] = uuid;
            }
            const tuyChon = {
                method,
                credentials: 'same-origin',
                cache: 'no-store',
                redirect: 'error',
                headers,
                signal: boHuy.signal
            };
            if (body !== null) {
                headers['Content-Type'] =
                    'application/json';
                tuyChon.body = JSON.stringify(body);
            }
            const response = await fetch(
                API + duongDan,
                tuyChon
            );
            const data = await response.json()
                .catch(() => null);
            if (!response.ok) {
                throw loi(
                    data?.maLoi || `HTTP_${response.status}`,
                    data?.thongBao ||
                    `Server trả về lỗi HTTP ${response.status}.`,
                    data
                );
            }
            if (!data ||
                typeof data !== 'object' ||
                Array.isArray(data)) {
                throw loi(
                    'PHANHOIKHONGHOPLE',
                    'Server không trả về JSON hợp lệ.'
                );
            }
            return data;
        } catch (e) {
            if (boHuy.signal.aborted) {
                throw loi(
                    'TIMEOUT',
                    'Quá thời gian chờ Server.'
                );
            }
            if (e instanceof TypeError) {
                throw loi(
                    'LOIKETNOI',
                    'Không thể kết nối API đồng bộ.'
                );
            }
            throw e;
        } finally {
            clearTimeout(henGio);
        }
    }
    function kiemTraKetQua(kq) {
        if (kq?.thanhCong !== true) {
            throw loi(
                kq?.maLoi || 'LOIDONGBO',
                kq?.thongBao ||
                'Không thể đồng bộ dữ liệu.',
                kq
            );
        }
        return kq;
    }
    // ==================================================
    // 5. KIỂM TRA KẾT NỐI SERVER
    // ==================================================
    async function kiemTraKetNoi() {
        const kq = await goiAPI('/trangthai');
        kiemTraKetQua(kq);
        return {
            ...kq,
            ngayMayChu: ngayVietNam(
                kq.thoiGianMayChu
            )
        };
    }
    // ==================================================
    // 6. ĐỌC THÔNG TIN ĐỒNG BỘ CỤC BỘ
    // ==================================================
    const layThongTinDongBo = () =>
        db().layThongTinDongBo();
    async function kiemTraGiaoDichCho() {
        if (await db().coGiaoDichCho()) {
            throw loi(
                'CONGIAODICHCHO',
                'Còn giao dịch chưa đồng bộ. ' +
                'Giữ nguyên dữ liệu cục bộ.'
            );
        }
    }
    // ==================================================
    // 7. KIỂM TRA PHIÊN BẢN DỮ LIỆU
    // ==================================================
    async function kiemTraDongBo(pos) {
        kiemTraPOS(pos);
        const meta = await layThongTinDongBo();
        // 7.1. Phát hiện dữ liệu thuộc POS cũ.
        // Sử dụng mã lỗi riêng để giao diện hiển thị
        // nút Xóa dữ liệu cục bộ.
        if (meta && !cungPOS(meta, pos)) {
            throw loi(
                'DULIEUCUCBOKHACPOS',
                'Dữ liệu cục bộ thuộc POS đã được cấu hình trước đó. ' +
                'Vui lòng xóa dữ liệu cục bộ để tiếp tục đồng bộ.',
                {
                    posCu: {
                        maST: meta.MaST,
                        maPOS: meta.MaPOS,
                        uuid: meta.UUID
                    },
                    posMoi: pos
                }
            );
        }
        // 7.2. Kiểm tra phiên bản hiện tại.
        const daDongBoLanDau =
            meta?.DaDongBoLanDau === true &&
            meta.PhienBanCauTruc === PHIEN_BAN_CAU_TRUC &&
            phienBanHopLe(meta.PhienBanDuLieu);
        const phienBanHienTai = daDongBoLanDau
            ? meta.PhienBanDuLieu
            : 0;
        // 7.3. Kiểm tra phiên bản Server.
        const kq = await goiAPI(
            '/kiemtraphienban',
            pos.uuid,
            TIMEOUT_API,
            'POST',
            {
                phienBanCauTruc: PHIEN_BAN_CAU_TRUC,
                phienBanHienTai,
                daDongBoLanDau
            }
        );
        kiemTraKetQua(kq);
        kiemTraThongTinServer(
            kq.thongTin,
            pos
        );
        return {
            thanhCong: true,
            canDongBo: kq.canDongBo === true,
            canDongBoToanBo:
                kq.canDongBoToanBo === true,
            loaiDongBo: kq.loaiDongBo || '',
            phienBanHienTai,
            phienBanMayChu:
                kq.thongTin.phienBanDuLieu,
            thongTin: meta,
            thongTinMayChu: kq.thongTin
        };
    }
    // ==================================================
    // 8. KHỞI TẠO FULL SYNC
    // ==================================================
    async function khoiTaoFullSync(pos) {
        const kq = await goiAPI(
            '/full/khoitao',
            pos.uuid,
            TIMEOUT_DONG_BO,
            'POST',
            {}
        );
        kiemTraKetQua(kq);
        kiemTraThongTinServer(
            kq.thongTin,
            pos
        );
        if (!uuidHopLe(kq.maPhienDongBo) ||
            !phienBanHopLe(kq.phienBanMucTieu) ||
            kq.phienBanMucTieu >
            kq.thongTin.phienBanDuLieu ||
            kq.phienBanMucTieu <
            kq.thongTin.phienBanToiThieu) {
            throw loi(
                'PHIENDONGBOKHONGHOPLE',
                'Phiên Full Sync không hợp lệ.'
            );
        }
        if (!Array.isArray(kq.danhSachBang) ||
            kq.danhSachBang.length !== BANG_DONG_BO.length ||
            new Set(kq.danhSachBang).size !==
            BANG_DONG_BO.length ||
            BANG_DONG_BO.some(
                ten => !kq.danhSachBang.includes(ten)
            )) {
            throw loi(
                'THIEUBANGDONGBO',
                'Danh sách 19 bảng đồng bộ không hợp lệ.'
            );
        }
        return kq;
    }
    // ==================================================
    // 9. TẢI DỮ LIỆU FULL SYNC THEO TỪNG TRANG
    // ==================================================
    async function taiBangFullSync(
        pos,
        phien,
        tenBang,
        tienTrinh,
        soBangDaTai
    ) {
        const danhSach = [];
        const danhSachConTro = new Set();
        let conTro = null;
        let conDuLieu = true;
        let soTrang = 0;
        while (conDuLieu) {
            const kq = await goiAPI(
                '/full/dulieu',
                pos.uuid,
                TIMEOUT_DONG_BO,
                'POST',
                {
                    maPhienDongBo: phien.maPhienDongBo,
                    tenBang,
                    conTro,
                    kichThuocTrang: KICH_THUOC_FULL_SYNC
                }
            );
            kiemTraKetQua(kq);
            kiemTraThongTinServer(
                kq.thongTin,
                pos
            );
            if (String(kq.maPhienDongBo).toLowerCase() !==
                phien.maPhienDongBo.toLowerCase() ||
                kq.phienBanMucTieu !== phien.phienBanMucTieu ||
                kq.tenBang !== tenBang) {
                throw loi(
                    'SAIPHIENDONGBO',
                    'Dữ liệu không thuộc phiên Full Sync hiện tại.'
                );
            }
            if (!Array.isArray(kq.duLieu) ||
                kq.duLieu.length !== kq.soLuongBanGhi ||
                kq.duLieu.length > KICH_THUOC_FULL_SYNC ||
                typeof kq.conDuLieu !== 'boolean') {
                throw loi(
                    'DULIEUKHONGHOPLE',
                    'Dữ liệu bảng ' + tenBang + ' không hợp lệ.'
                );
            }
            danhSach.push(...kq.duLieu);
            soTrang++;
            conDuLieu = kq.conDuLieu;
            if (conDuLieu) {
                const conTroMoi = kq.conTroTiepTheo;
                if (typeof conTroMoi !== 'string' ||
                    !conTroMoi.trim() ||
                    danhSachConTro.has(conTroMoi) ||
                    kq.duLieu.length === 0) {
                    throw loi(
                        'CONTROKHONGHOPLE',
                        'Con trỏ Full Sync không hợp lệ.'
                    );
                }
                danhSachConTro.add(conTroMoi);
                conTro = conTroMoi;
            }
            baoTienTrinh(
                tienTrinh,
                'FULLSYNC',
                `Đang tải ${tenBang}: ${danhSach.length} bản ghi...`,
                {
                    loaiDongBo: 'FULL',
                    tenBang,
                    soTrang,
                    soLuongBanGhi: danhSach.length,
                    soBangDaTai,
                    tongSoBang: BANG_DONG_BO.length,
                    phanTram: Math.floor(
                        soBangDaTai * 100 /
                        BANG_DONG_BO.length
                    )
                }
            );
        }
        return danhSach;
    }
    // ==================================================
    // 10. HOÀN THÀNH PHIÊN FULL SYNC
    // ==================================================
    async function hoanThanhFullSync(pos, phien) {
        const kq = await goiAPI(
            '/full/hoanthanh',
            pos.uuid,
            TIMEOUT_API,
            'POST',
            {
                maPhienDongBo: phien.maPhienDongBo,
                phienBanMucTieu: phien.phienBanMucTieu
            }
        );
        kiemTraKetQua(kq);
        kiemTraThongTinServer(
            kq.thongTin,
            pos
        );
        if (kq.phienBanDaDongBo !== phien.phienBanMucTieu) {
            throw loi(
                'SAIPHIENBAN',
                'Phiên bản Full Sync hoàn thành không hợp lệ.'
            );
        }
        return kq;
    }
    // ==================================================
    // 11. HỦY PHIÊN FULL SYNC KHI CÓ LỖI
    // ==================================================
    async function huyFullSync(pos, maPhienDongBo) {
        if (!uuidHopLe(maPhienDongBo)) {
            return;
        }
        try {
            await goiAPI(
                '/full/huy/' +
                encodeURIComponent(maPhienDongBo),
                pos.uuid,
                TIMEOUT_API,
                'DELETE'
            );
        } catch (e) {
            console.warn(
                'Không thể hủy phiên Full Sync:',
                e.message
            );
        }
    }
    // ==================================================
    // 12. TẢI TOÀN BỘ 19 BẢNG
    // ==================================================
    // Chưa thay đổi IndexedDB trong quá trình tải.
    async function taiDuLieu(
        pos,
        tienTrinh = () => { }
    ) {
        kiemTraPOS(pos);
        await kiemTraGiaoDichCho();
        let phien = null;
        let daHoanThanh = false;
        try {
            baoTienTrinh(
                tienTrinh,
                'KHOITAOFULLSYNC',
                'Đang khởi tạo phiên đồng bộ toàn bộ dữ liệu...'
            );
            phien = await khoiTaoFullSync(pos);
            const duLieu = {};
            let soBangDaTai = 0;
            for (const tenBang of phien.danhSachBang) {
                duLieu[tenBang] = await taiBangFullSync(
                    pos,
                    phien,
                    tenBang,
                    tienTrinh,
                    soBangDaTai
                );
                soBangDaTai++;
                baoTienTrinh(
                    tienTrinh,
                    'FULLSYNC',
                    `Đã tải bảng ${tenBang} ` +
                    `(${soBangDaTai}/${BANG_DONG_BO.length}).`,
                    {
                        loaiDongBo: 'FULL',
                        tenBang,
                        soBangDaTai,
                        tongSoBang: BANG_DONG_BO.length,
                        soLuongBanGhi: duLieu[tenBang].length,
                        phanTram: Math.floor(
                            soBangDaTai * 100 /
                            BANG_DONG_BO.length
                        )
                    }
                );
            }
            const kq = await hoanThanhFullSync(
                pos,
                phien
            );
            daHoanThanh = true;
            return {
                thanhCong: true,
                thongTin: kq.thongTin,
                duLieu,
                phienBanMucTieu: phien.phienBanMucTieu,
                canDeltaSync: kq.canDeltaSync === true
            };
        } finally {
            if (phien && !daHoanThanh) {
                await huyFullSync(
                    pos,
                    phien.maPhienDongBo
                );
            }
        }
    }
    // ==================================================
    // 13. THỰC HIỆN FULL SYNC
    // ==================================================
    async function fullSync(
        pos,
        tienTrinh = () => { }
    ) {
        const phanHoi = await taiDuLieu(
            pos,
            tienTrinh
        );
        baoTienTrinh(
            tienTrinh,
            'LUUDULIEU',
            'Đang lưu toàn bộ dữ liệu vào IndexedDB...',
            {
                loaiDongBo: 'FULL',
                phanTram: 100
            }
        );
        const thongTin = await db().luuFullSync(
            phanHoi.thongTin,
            phanHoi.duLieu,
            phanHoi.phienBanMucTieu
        );
        const thongKe = await db().layThongKeDuLieu();
        return {
            thanhCong: true,
            loaiDongBo: 'FULL',
            daTaiDuLieu: true,
            thongTin,
            thongKe,
            canDeltaSync: phanHoi.canDeltaSync
        };
    }
    // ==================================================
    // 14. THỰC HIỆN DELTA SYNC
    // ==================================================
    async function deltaSync(
        pos,
        phienBanHienTai,
        tienTrinh = () => { }
    ) {
        kiemTraPOS(pos);
        await kiemTraGiaoDichCho();
        if (!phienBanHopLe(phienBanHienTai)) {
            throw loi(
                'PHIENBANKHONGHOPLE',
                'Phiên bản cục bộ không hợp lệ.'
            );
        }
        const phienBanBanDau = phienBanHienTai;
        let phienBanMucTieu = null;
        let conDuLieu = true;
        let tongSoThayDoi = 0;
        let soTrang = 0;
        let thongTin = await layThongTinDongBo();
        while (conDuLieu) {
            let kq;
            try {
                kq = await goiAPI(
                    '/delta',
                    pos.uuid,
                    TIMEOUT_DONG_BO,
                    'POST',
                    {
                        phienBanHienTai,
                        phienBanMucTieu,
                        kichThuocTrang: KICH_THUOC_DELTA_SYNC
                    }
                );
            } catch (e) {
                if (e.duLieu?.canDongBoToanBo === true) {
                    return {
                        thanhCong: false,
                        canDongBoToanBo: true,
                        maLoi: e.maLoi,
                        thongBao: e.message
                    };
                }
                throw e;
            }
            if (kq.canDongBoToanBo === true) {
                return {
                    thanhCong: false,
                    canDongBoToanBo: true,
                    maLoi: kq.maLoi,
                    thongBao: kq.thongBao
                };
            }
            kiemTraKetQua(kq);
            kiemTraThongTinServer(
                kq.thongTin,
                pos
            );
            // 14.1. Kiểm tra khoảng phiên bản.
            if (!phienBanHopLe(kq.phienBanBatDau) ||
                !phienBanHopLe(kq.phienBanMucTieu) ||
                !phienBanHopLe(kq.phienBanTiepTheo) ||
                kq.phienBanBatDau !== phienBanHienTai ||
                kq.phienBanTiepTheo < phienBanHienTai ||
                kq.phienBanTiepTheo > kq.phienBanMucTieu ||
                kq.phienBanMucTieu >
                kq.thongTin.phienBanDuLieu ||
                typeof kq.conDuLieu !== 'boolean') {
                throw loi(
                    'SAIPHIENBAN',
                    'Khoảng phiên bản Delta Sync không hợp lệ.'
                );
            }
            // 14.2. Cố định phiên bản mục tiêu.
            if (phienBanMucTieu === null) {
                phienBanMucTieu = kq.phienBanMucTieu;
            } else if (
                phienBanMucTieu !== kq.phienBanMucTieu
            ) {
                throw loi(
                    'SAIPHIENBAN',
                    'Phiên bản mục tiêu Delta Sync đã thay đổi.'
                );
            }
            if (kq.conDuLieu &&
                kq.phienBanTiepTheo <= phienBanHienTai) {
                throw loi(
                    'DELTABIKET',
                    'Delta Sync không thể tiếp tục.'
                );
            }
            if (!kq.conDuLieu &&
                kq.phienBanTiepTheo !== phienBanMucTieu) {
                throw loi(
                    'DELTACHUAHOANTHANH',
                    'Delta Sync chưa đạt phiên bản mục tiêu.'
                );
            }
            if (!Array.isArray(kq.danhSachThayDoi) ||
                kq.danhSachThayDoi.length !==
                kq.soLuongThayDoi ||
                kq.danhSachThayDoi.length >
                KICH_THUOC_DELTA_SYNC) {
                throw loi(
                    'DULIEUKHONGHOPLE',
                    'Danh sách thay đổi không hợp lệ.'
                );
            }
            // 14.3. Áp dụng Delta Sync.
            thongTin = await db().luuDeltaSync(kq);
            phienBanHienTai = kq.phienBanTiepTheo;
            conDuLieu = kq.conDuLieu;
            tongSoThayDoi += kq.soLuongThayDoi;
            soTrang++;
            // 14.4. Tính tiến trình.
            const khoangPhienBan =
                phienBanMucTieu - phienBanBanDau;
            const phanTram = khoangPhienBan === 0
                ? 100
                : Math.floor(
                    (phienBanHienTai - phienBanBanDau) *
                    100 / khoangPhienBan
                );
            baoTienTrinh(
                tienTrinh,
                'DELTASYNC',
                `Đang cập nhật dữ liệu: ${tongSoThayDoi} thay đổi...`,
                {
                    loaiDongBo: 'DELTA',
                    soTrang,
                    tongSoThayDoi,
                    phienBanHienTai,
                    phienBanMucTieu,
                    phanTram
                }
            );
        }
        return {
            thanhCong: true,
            loaiDongBo: 'DELTA',
            daTaiDuLieu:
                phienBanHienTai !== phienBanBanDau,
            canDongBoToanBo: false,
            phienBanBanDau,
            phienBanMucTieu,
            tongSoThayDoi,
            thongTin
        };
    }
    // ==================================================
    // 15. LỰA CHỌN FULL SYNC HOẶC DELTA SYNC
    // ==================================================
    async function thucHienDongBo(
        pos,
        kiemTra,
        tienTrinh
    ) {
        if (!kiemTra.canDongBo &&
            !kiemTra.canDongBoToanBo) {
            return {
                thanhCong: true,
                loaiDongBo: '',
                daTaiDuLieu: false,
                thongTin: kiemTra.thongTin
            };
        }
        await kiemTraGiaoDichCho();
        // 15.1. Full Sync.
        if (kiemTra.canDongBoToanBo ||
            kiemTra.loaiDongBo === 'FULL') {
            return fullSync(pos, tienTrinh);
        }
        // 15.2. Delta Sync.
        if (kiemTra.loaiDongBo === 'DELTA') {
            const kq = await deltaSync(
                pos,
                kiemTra.phienBanHienTai,
                tienTrinh
            );
            // 15.3. Chuyển Full Sync khi cần thiết.
            if (kq.canDongBoToanBo === true) {
                baoTienTrinh(
                    tienTrinh,
                    'CHUYENFULLSYNC',
                    'Cần đồng bộ lại toàn bộ dữ liệu...'
                );
                return fullSync(pos, tienTrinh);
            }
            return kq;
        }
        throw loi(
            'LOAIDONGBOKHONGHOPLE',
            'Loại đồng bộ Server không hợp lệ.'
        );
    }
    // ==================================================
    // 16. ĐỒNG BỘ DỮ LIỆU
    // ==================================================
    async function dongBoDuLieu(pos, {
        batBuoc = false,
        tienTrinh = () => { }
    } = {}) {
        if (dangDongBo) {
            throw loi(
                'DANGDONGBO',
                'Đang đồng bộ dữ liệu.'
            );
        }
        dangDongBo = true;
        try {
            kiemTraPOS(pos);
            await db().khoiTao();
            await kiemTraKetNoi();
            const kiemTra = await kiemTraDongBo(pos);
            if (batBuoc && !kiemTra.canDongBo) {
                baoTienTrinh(
                    tienTrinh,
                    'KIEMTRAPHIENBAN',
                    'Dữ liệu cục bộ đã là phiên bản mới nhất.'
                );
            }
            const kq = await thucHienDongBo(
                pos,
                kiemTra,
                tienTrinh
            );
            return kq.thongTin;
        } finally {
            dangDongBo = false;
        }
    }
    // ==================================================
    // 17. ĐỒNG BỘ SAU KHI ĐĂNG NHẬP ONLINE
    // ==================================================
    async function dongBoSauDangNhap(
        phanHoiDangNhap,
        {
            uuid = window.miniMartDeviceUUID,
            batBuoc = false,
            tienTrinh = () => { }
        } = {}
    ) {
        if (dangDongBo) {
            return {
                thanhCong: false,
                maLoi: 'DANGDONGBO',
                thongBao: 'Đang đồng bộ dữ liệu.'
            };
        }
        dangDongBo = true;
        try {
            // 17.1. Kiểm tra kết quả đăng nhập.
            const ds = phanHoiDangNhap?.posList;
            if (phanHoiDangNhap?.success !== true ||
                !Array.isArray(ds) ||
                ds.length !== 1 ||
                !uuidHopLe(uuid)) {
                throw loi(
                    'DANGNHAPKHONGHOPLE',
                    'Cần đăng nhập Online thành công trên POS đã cấu hình.'
                );
            }
            const pos = {
                uuid,
                maST: ds[0].maST,
                maPOS: ds[0].maPOS
            };
            kiemTraPOS(pos);
            if (ds[0].trangThaiSuDung !== 1) {
                throw loi(
                    'POSNGUNGHOATDONG',
                    'Thiết bị POS đã ngừng hoạt động.'
                );
            }
            // 17.2. Khởi tạo IndexedDB.
            baoTienTrinh(
                tienTrinh,
                'KHOITAO',
                'Đang kiểm tra dữ liệu cục bộ...'
            );
            await db().khoiTao();
            // 17.3. Kiểm tra kết nối Server.
            baoTienTrinh(
                tienTrinh,
                'KETNOI',
                'Đang kiểm tra kết nối Server...'
            );
            await kiemTraKetNoi();
            // 17.4. Kiểm tra phiên bản dữ liệu.
            baoTienTrinh(
                tienTrinh,
                'KIEMTRAPHIENBAN',
                'Đang kiểm tra phiên bản dữ liệu...'
            );
            const kiemTra = await kiemTraDongBo(pos);
            // 17.5. Không tải lại nếu không có thay đổi.
            if (!kiemTra.canDongBo &&
                !kiemTra.canDongBoToanBo) {
                baoTienTrinh(
                    tienTrinh,
                    'HOANTHANH',
                    'Dữ liệu cục bộ đã là phiên bản mới nhất!',
                    { phanTram: 100 }
                );
                return {
                    thanhCong: true,
                    daTaiDuLieu: false,
                    loaiDongBo: '',
                    thongTin: kiemTra.thongTin
                };
            }
            // 17.6. Kiểm tra giao dịch chưa đồng bộ.
            await kiemTraGiaoDichCho();
            // 17.7. Thực hiện đồng bộ.
            const kq = await thucHienDongBo(
                pos,
                kiemTra,
                tienTrinh
            );
            // 17.8. Hoàn thành.
            baoTienTrinh(
                tienTrinh,
                'HOANTHANH',
                'Đồng bộ dữ liệu thành công!',
                {
                    loaiDongBo: kq.loaiDongBo,
                    phanTram: 100
                }
            );
            return kq;
        } catch (e) {
            baoTienTrinh(
                tienTrinh,
                'THATBAI',
                e.message
            );
            // Trả thêm thông tin POS cũ và POS mới
            // để giao diện hiển thị popup xác nhận.
            return {
                thanhCong: false,
                maLoi: e.maLoi || 'LOIDONGBO',
                thongBao: e.message,
                duLieu: e.duLieu ?? null
            };
        } finally {
            dangDongBo = false;
        }
    }
    // ==================================================
    // 18. ĐỒNG BỘ THỦ CÔNG
    // ==================================================
    async function dongBoThuCong(
        pos,
        tienTrinh = () => { }
    ) {
        if (dangDongBo) {
            return {
                thanhCong: false,
                maLoi: 'DANGDONGBO',
                thongBao: 'Đang đồng bộ dữ liệu.'
            };
        }
        dangDongBo = true;
        try {
            kiemTraPOS(pos);
            baoTienTrinh(
                tienTrinh,
                'KHOITAO',
                'Đang chuẩn bị đồng bộ dữ liệu...'
            );
            await db().khoiTao();
            baoTienTrinh(
                tienTrinh,
                'KETNOI',
                'Đang kiểm tra kết nối Server...'
            );
            await kiemTraKetNoi();
            baoTienTrinh(
                tienTrinh,
                'KIEMTRAPHIENBAN',
                'Đang kiểm tra dữ liệu thay đổi...'
            );
            const kiemTra = await kiemTraDongBo(pos);
            const kq = await thucHienDongBo(
                pos,
                kiemTra,
                tienTrinh
            );
            baoTienTrinh(
                tienTrinh,
                'HOANTHANH',
                kq.daTaiDuLieu
                    ? 'Đồng bộ dữ liệu thành công!'
                    : 'Không có dữ liệu mới cần đồng bộ.',
                {
                    loaiDongBo: kq.loaiDongBo,
                    phanTram: 100
                }
            );
            return kq;
        } catch (e) {
            baoTienTrinh(
                tienTrinh,
                'THATBAI',
                e.message
            );
            return {
                thanhCong: false,
                maLoi: e.maLoi || 'LOIDONGBO',
                thongBao: e.message
            };
        } finally {
            dangDongBo = false;
        }
    }
    // ==================================================
    // 19. XÓA DỮ LIỆU CỤC BỘ VÀ ĐỒNG BỘ LẠI
    // ==================================================
    //
    // Chỉ sử dụng khi chuyển cấu hình POS.
    //
    // Điều kiện:
    // - Người dùng đã xác nhận xóa.
    // - Đang đăng nhập Online.
    // - Tài khoản xác nhận hợp lệ.
    // - Tài khoản có quyền POS_DL_XOADULIEUCUCBO.
    // - POS cũ đã được giải phóng.
    // - POS cũ không còn ca bán hàng đang mở.
    // - Không còn giao dịch chưa đồng bộ.
    // - UUID dữ liệu cũ khớp UUID thiết bị.
    //
    // WinForms và Backend chịu trách nhiệm xác thực.
    // Không tự kiểm tra quyền bằng dữ liệu IndexedDB.
    // Không thay đổi Session đăng nhập hiện tại.
    // Không lưu hoặc ghi log mật khẩu xác nhận.
    async function xoaVaDongBoLai(
        phanHoiDangNhap,
        {
            daXacNhan = false,
            tenDN = '',
            matKhau = '',
            tienTrinh = () => { }
        } = {}
    ) {
        // Ngăn thực hiện nhiều yêu cầu đồng thời.
        if (dangDongBo) {
            return {
                thanhCong: false,
                daXacThucXoa: false,
                daXoaDuLieuCucBo: false,
                maLoi: 'DANGDONGBO',
                thongBao: 'Đang đồng bộ dữ liệu.'
            };
        }
        dangDongBo = true;
        // Theo dõi trạng thái xác thực và xóa dữ liệu.
        // Giao diện sử dụng các trạng thái này để quyết định
        // giữ popup xác nhận hoặc chuyển sang màn hình đồng bộ.
        let daXacThucXoa = false;
        let daXoaDuLieuCucBo = false;
        try {
            // 19.1. Kiểm tra xác nhận của người dùng.
            if (daXacNhan !== true) {
                throw loi(
                    'CHUAXACNHAN',
                    'Người dùng chưa xác nhận xóa dữ liệu.'
                );
            }
            // 19.1.1. Kiểm tra thông tin tài khoản xác nhận.
            if (typeof tenDN !== 'string' ||
                !tenDN.trim() ||
                typeof matKhau !== 'string' ||
                !matKhau.trim()) {
                throw loi(
                    'THIEUTHONGTINXACTHUC',
                    'Vui lòng nhập tên đăng nhập và mật khẩu!'
                );
            }
            if (tenDN.length > 256 ||
                matKhau.length > 1024) {
                throw loi(
                    'THONGTINXACTHUCKHONGHOPLE',
                    'Thông tin xác thực không hợp lệ!'
                );
            }
            // Chỉ chuẩn hóa tên đăng nhập.
            // Không thay đổi nội dung mật khẩu.
            tenDN = tenDN.trim();
            // 19.2. Kiểm tra môi trường Online.
            if (!navigator.onLine ||
                location.protocol !== 'https:' ||
                location.pathname !== '/POSClient/Login' ||
                window.top !== window ||
                document.body?.dataset.cheDo === 'OFFLINE' ||
                new URLSearchParams(location.search)
                    .get('mode') === 'offline') {
                throw loi(
                    'KHONGPHAIONLINE',
                    'Chỉ được xóa dữ liệu cục bộ khi đăng nhập Online.'
                );
            }
            // 19.3. Kiểm tra kết quả đăng nhập.
            const uuid = window.miniMartDeviceUUID;
            const ds = phanHoiDangNhap?.posList;
            if (phanHoiDangNhap?.success !== true ||
                !Array.isArray(ds) ||
                ds.length !== 1 ||
                !uuidHopLe(uuid)) {
                throw loi(
                    'DANGNHAPKHONGHOPLE',
                    'Cần đăng nhập Online thành công.'
                );
            }
            const pos = {
                uuid,
                maST: ds[0].maST,
                maPOS: ds[0].maPOS
            };
            kiemTraPOS(pos);
            if (ds[0].trangThaiSuDung !== 1) {
                throw loi(
                    'POSNGUNGHOATDONG',
                    'Thiết bị POS đã ngừng hoạt động.'
                );
            }
            // 19.4. Khởi tạo IndexedDB.
            baoTienTrinh(
                tienTrinh,
                'KHOITAO',
                'Đang kiểm tra dữ liệu POS cũ...'
            );
            await db().khoiTao();
            const metaCu = await layThongTinDongBo();
            if (!metaCu) {
                throw loi(
                    'KHONGCODULIEUNEN',
                    'Không tìm thấy dữ liệu POS cũ.'
                );
            }
            if (cungPOS(metaCu, pos)) {
                throw loi(
                    'CUNGPOS',
                    'Dữ liệu cục bộ đang thuộc POS hiện tại.'
                );
            }
            // 19.4.1. Kiểm tra UUID của POS cũ.
            // Chỉ cho phép chuyển cấu hình trên cùng thiết bị.
            if (!uuidHopLe(metaCu.UUID) ||
                metaCu.UUID.toLowerCase() !==
                uuid.toLowerCase()) {
                throw loi(
                    'KHACUUID',
                    'Dữ liệu cục bộ không thuộc thiết bị Windows hiện tại.'
                );
            }
            // 19.4.2. Kiểm tra thông tin POS cũ.
            if (typeof metaCu.MaST !== 'string' ||
                !metaCu.MaST.trim() ||
                typeof metaCu.MaPOS !== 'string' ||
                !metaCu.MaPOS.trim()) {
                throw loi(
                    'POSCUKHONGHOPLE',
                    'Thông tin siêu thị hoặc POS cũ không hợp lệ!'
                );
            }
            // 19.4.3. Cố định phạm vi POS cũ.
            // Sử dụng để đối chiếu trước khi xóa IndexedDB.
            const posCu = Object.freeze({
                maST: metaCu.MaST,
                maPOS: metaCu.MaPOS,
                uuid: metaCu.UUID
            });
            // 19.5. Kiểm tra kết nối Server.
            baoTienTrinh(
                tienTrinh,
                'KETNOI',
                'Đang kiểm tra kết nối Server...'
            );
            await kiemTraKetNoi();
            // 19.6. Kiểm tra hàng đợi giao dịch.
            await kiemTraGiaoDichCho();
            // 19.7. Kiểm tra các module hỗ trợ xóa.
            if (typeof db().xoaDuLieuCucBo !== 'function') {
                throw loi(
                    'THIEUCHUCNANG',
                    'IndexedDB.js chưa hỗ trợ xóa dữ liệu cục bộ.'
                );
            }
            if (typeof window.POSXacThucOffline
                ?.xoaXacThucPOSCu !== 'function') {
                throw loi(
                    'THIEUCHUCNANG',
                    'XacThucOffline.js chưa hỗ trợ xóa xác thực POS cũ.'
                );
            }
            // 19.8. Xác thực tài khoản và quyền xóa dữ liệu.
            //
            // WinForms gọi API:
            // /api/pos/dongbo/kiemtraxoacucbo
            //
            // Backend kiểm tra tài khoản, mật khẩu,
            // quyền POS_DL_XOADULIEUCUCBO và điều kiện
            // nghiệp vụ của POS cũ.
            //
            // Nếu xác thực thất bại:
            // - Không xóa dữ liệu IndexedDB.
            // - Không xóa xác thực Offline.
            // - Giữ popup xác nhận để người dùng thử lại.
            baoTienTrinh(
                tienTrinh,
                'XACTHUCXOA',
                'Đang xác thực tài khoản và quyền xóa dữ liệu...'
            );
            let kqXacThuc;
            try {
                kqXacThuc =
                    await window.POSXacThucOffline
                        .xoaXacThucPOSCu(
                            tenDN,
                            matKhau
                        );
            } finally {
                // Không tiếp tục giữ thông tin xác thực
                // trong các biến của hàm này.
                tenDN = '';
                matKhau = '';
            }
            if (kqXacThuc?.thanhCong !== true) {
                throw loi(
                    kqXacThuc?.maLoi || 'LOIXOAXACTHUC',
                    kqXacThuc?.thongBao ||
                    'Không thể xác thực quyền xóa dữ liệu cục bộ!'
                );
            }
            // 19.8.1. Xác thực thành công.
            //
            // WinForms đã xác thực với Backend và
            // hoàn thành bước xóa xác thực Offline
            // thuộc phạm vi POS cũ.
            //
            // Thông báo cho giao diện đóng popup xác nhận
            // và chuyển sang màn hình tiến trình đồng bộ.
            daXacThucXoa = true;
            baoTienTrinh(
                tienTrinh,
                'DAXACTHUCXOA',
                'Xác thực quyền xóa dữ liệu thành công!',
                {
                    daXacThucXoa: true,
                    daXoaDuLieuCucBo: false
                }
            );
            // 19.9. Kiểm tra dữ liệu không thay đổi.
            const metaHienTai =
                await layThongTinDongBo();
            if (!metaHienTai ||
                !cungPOS(metaHienTai, posCu)) {
                throw loi(
                    'DULIEUDATHAYDOI',
                    'Dữ liệu POS đã thay đổi. Không thể tiếp tục xóa.'
                );
            }
            // 19.9.1. Kiểm tra UUID thiết bị lần cuối.
            if (!uuidHopLe(window.miniMartDeviceUUID) ||
                window.miniMartDeviceUUID.toLowerCase() !==
                uuid.toLowerCase()) {
                throw loi(
                    'THIETBITHAYDOI',
                    'Thiết bị POS đã thay đổi!'
                );
            }
            // 19.9.2. Kiểm tra môi trường Online.
            if (!navigator.onLine ||
                location.protocol !== 'https:' ||
                location.pathname !== '/POSClient/Login' ||
                window.top !== window ||
                document.body?.dataset.cheDo === 'OFFLINE' ||
                new URLSearchParams(location.search)
                    .get('mode') === 'offline') {
                throw loi(
                    'KHONGPHAIONLINE',
                    'Mất kết nối hoặc môi trường POS không còn hợp lệ!'
                );
            }
            // 19.9.3. Kiểm tra lại kết nối và giao dịch chờ.
            await kiemTraKetNoi();
            await kiemTraGiaoDichCho();
            // 19.10. Xóa dữ liệu cục bộ.
            //
            // Truyền phạm vi POS cũ vào IndexedDB.js.
            // IndexedDB kiểm tra lại Metadata và hàng đợi
            // trong cùng transaction xóa.
            //
            // Không xóa cấu trúc Database.
            // Không xóa Cache hoặc Service Worker.
            // Không xóa cấu hình máy chủ và UUID thiết bị.
            baoTienTrinh(
                tienTrinh,
                'XOADULIEU',
                'Đang xóa dữ liệu cục bộ của POS cũ...',
                {
                    daXacThucXoa: true,
                    daXoaDuLieuCucBo: false
                }
            );
            const kqXoa = await db().xoaDuLieuCucBo({
                maST: posCu.maST,
                maPOS: posCu.maPOS,
                uuid: posCu.uuid
            });
            if (kqXoa?.thanhCong !== true) {
                throw loi(
                    kqXoa?.maLoi || 'LOIXOACUCBO',
                    kqXoa?.thongBao ||
                    'Không thể xóa dữ liệu cục bộ.'
                );
            }
            // 19.10.1. Xóa IndexedDB thành công.
            daXoaDuLieuCucBo = true;
            baoTienTrinh(
                tienTrinh,
                'DAXOADULIEU',
                'Đã xóa dữ liệu cục bộ của POS cũ.',
                {
                    daXacThucXoa: true,
                    daXoaDuLieuCucBo: true,
                    soBangDaXoa: kqXoa.soBangDaXoa
                }
            );
            // 19.11. Kiểm tra phiên bản POS mới.
            baoTienTrinh(
                tienTrinh,
                'KIEMTRAPHIENBAN',
                'Đang chuẩn bị đồng bộ dữ liệu POS mới...'
            );
            const kiemTra = await kiemTraDongBo(pos);
            if (!kiemTra.canDongBoToanBo) {
                throw loi(
                    'KHONGTHEFULLSYNC',
                    'Server chưa cho phép đồng bộ toàn bộ dữ liệu.'
                );
            }
            // 19.12. Thực hiện Full Sync cho POS mới.
            const kq = await fullSync(
                pos,
                tienTrinh
            );
            // 19.13. Hoàn thành.
            baoTienTrinh(
                tienTrinh,
                'HOANTHANH',
                'Đã xóa dữ liệu cũ và đồng bộ POS mới thành công!',
                {
                    loaiDongBo: 'FULL',
                    phanTram: 100,
                    daXacThucXoa: true,
                    daXoaDuLieuCucBo: true
                }
            );
            return {
                ...kq,
                daXacThucXoa: true,
                daXoaDuLieuCucBo: true
            };
        } catch (e) {
            // 19.14. Xử lý lỗi.
            //
            // Nếu chưa xác thực thành công:
            // Giữ popup xác nhận và hiển thị lỗi.
            //
            // Nếu đã xác thực thành công:
            // Hiển thị lỗi tại màn hình đồng bộ.
            //
            // Nếu IndexedDB đã bị xóa:
            // Cho phép thử lại đồng bộ dữ liệu POS mới,
            // không yêu cầu xóa dữ liệu cũ lần nữa.
            const maLoi =
                e.maLoi || 'LOIXOACUCBO';
            const thongBao =
                e.message ||
                'Không thể xóa dữ liệu cục bộ và đồng bộ lại!';
            baoTienTrinh(
                tienTrinh,
                daXacThucXoa
                    ? 'THATBAI'
                    : 'XACTHUCXOATHATBAI',
                thongBao,
                {
                    maLoi,
                    daXacThucXoa,
                    daXoaDuLieuCucBo
                }
            );
            return {
                thanhCong: false,
                maLoi,
                thongBao,
                daXacThucXoa,
                daXoaDuLieuCucBo
            };
        } finally {
            // 19.15. Giải phóng trạng thái xử lý.
            // Không lưu tài khoản hoặc mật khẩu xác nhận.
            tenDN = '';
            matKhau = '';
            dangDongBo = false;
        }
    }
    // ==================================================
    // 20. LẤY TRẠNG THÁI ĐỒNG BỘ
    // ==================================================
    async function layTrangThaiDongBo() {
        const meta = await layThongTinDongBo();
        const giaoDichCho = await db().layGiaoDichCho();
        return {
            dangDongBo,
            daDongBoLanDau:
                meta?.DaDongBoLanDau === true,
            phienBanCauTruc: PHIEN_BAN_CAU_TRUC,
            phienBanDuLieu: meta?.PhienBanDuLieu ?? 0,
            loaiDongBoCuoi: meta?.LoaiDongBoCuoi ?? '',
            thoiGianDongBo: meta?.ThoiGianDongBo ?? null,
            thoiGianFullSync: meta?.ThoiGianFullSync ?? null,
            thoiGianDeltaSync: meta?.ThoiGianDeltaSync ?? null,
            soGiaoDichCho: giaoDichCho.length,
            thongTin: meta
        };
    }
    // ==================================================
    // 21. PUBLIC API
    // ==================================================
    window.POSDongBo = Object.freeze({
        // 21.1. Kiểm tra kết nối và phiên bản.
        kiemTraKetNoi,
        kiemTraDongBo,
        // 21.2. Đồng bộ dữ liệu.
        taiDuLieu,
        dongBoDuLieu,
        dongBoSauDangNhap,
        dongBoThuCong,
        // 21.3. Xóa dữ liệu và đồng bộ lại.
        xoaVaDongBoLai,
        // 21.4. Thông tin đồng bộ.
        layThongTinDongBo,
        layTrangThaiDongBo,
        // 21.5. Trạng thái xử lý.
        dangDongBo: () => dangDongBo
    });
})();
