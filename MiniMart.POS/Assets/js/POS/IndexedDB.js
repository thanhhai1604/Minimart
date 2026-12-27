/* MiniMart POS - IndexedDB, Full Sync, Delta Sync và hàng đợi giao dịch.
   Không lưu mật khẩu, Password Hash hoặc token xác thực. */
(() => {
    'use strict';
    // ==================================================
    // 1. CẤU HÌNH DATABASE
    // ==================================================
    const TEN_DB = 'MiniMartPOSDB';
    const PHIEN_BAN = 2;
    const CAU_TRUC = {
        SIEUTHI: 'MaST',
        VAITRO: 'MaVaiTro',
        PHANQUYEN: 'MaPQ',
        VAITRO_PHANQUYEN: ['MaVaiTro', 'MaPQ'],
        POS: ['MaST', 'MaPOS'],
        NHANVIEN: 'MaNV',
        CABANHANG: 'MaCa',
        TIENDAUCA: 'MaTDC',
        KHACHHANG: 'MaKH',
        DANHMUC: 'MaDM',
        THUE: 'MaThue',
        SANPHAM: 'MaSP',
        PTTHANHTOAN: 'MaPTTT',
        HOADON: 'MaHD',
        SANPHAMTONKHO: ['MaST', 'MaSP'],
        CHITIETHOADON: ['MaHD', 'MaSP'],
        CHITIETTHANHTOAN: ['MaHD', 'MaPTTT'],
        TRAHANG: 'MaTH',
        CHITIETTRAHANG: ['MaTH', 'MaSP'],
        THONGTINDONGBO: 'Khoa',
        HANGDOIDONGBO: 'MaGiaoDich'
    };
    // ==================================================
    // 2. CẤU HÌNH INDEX
    // ==================================================
    const INDEX = {
        NHANVIEN: ['TenDN', 'MaVaiTro'],
        SANPHAM: ['UPC', 'TenSP', 'MaDM'],
        SANPHAMTONKHO: ['MaST', 'MaSP'],
        CABANHANG: ['MaNV', 'TrangThai'],
        TIENDAUCA: ['MaCa', 'Loai', 'TrangThai'],
        HOADON: ['MaCa', 'MaKH'],
        CHITIETHOADON: ['MaHD'],
        CHITIETTHANHTOAN: ['MaHD'],
        TRAHANG: ['MaHD'],
        CHITIETTRAHANG: ['MaTH'],
        HANGDOIDONGBO: [
            'TrangThaiDongBo',
            'ThoiGianPhatSinh'
        ]
    };
    // ==================================================
    // 3. DANH SÁCH BẢNG VÀ TRẠNG THÁI ĐỒNG BỘ
    // ==================================================
    const BANG_NEN = [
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
    const BANG_NGHIEP_VU = [
        'CABANHANG',
        'HOADON',
        'CHITIETHOADON',
        'CHITIETTHANHTOAN',
        'TRAHANG',
        'CHITIETTRAHANG',
        'SANPHAMTONKHO'
    ];
    const TRANG_THAI = [
        'CHODONGBO',
        'DANGDONGBO',
        'DADONGBO',
        'THATBAI',
        'XUNGDOT'
    ];
    const LOAI_GIAO_DICH = [
        'MOCA',
        'BANHANG',
        'TRAHANG',
        'DONGCA'
    ];
    const LOAI_THAY_DOI = [
        'INSERT',
        'UPDATE',
        'DELETE'
    ];
    let ketNoi;

    // Giữ lỗi kỹ thuật trong cause, chỉ đưa thông báo tiếng Việt lên giao diện.
    function loiMoDuLieu(loi) {
        let thongBao;
        switch (loi?.name) {
            case 'VersionError':
                thongBao = 'Dữ liệu trên máy đã được nâng cấp. Vui lòng cập nhật MiniMart POS rồi mở lại ứng dụng. Không xóa dữ liệu trên máy.';
                break;
            case 'QuotaExceededError':
                thongBao = 'Máy không đủ dung lượng để mở dữ liệu POS. Vui lòng giải phóng dung lượng và thử lại.';
                break;
            case 'SecurityError':
            case 'NotAllowedError':
                thongBao = 'POS chưa được phép truy cập bộ nhớ trên máy. Vui lòng kiểm tra quyền lưu trữ.';
                break;
            default:
                thongBao = 'Không thể mở dữ liệu trên máy POS. Vui lòng đóng các cửa sổ POS khác rồi thử lại.';
        }
        return new Error(thongBao, { cause: loi });
    }

    // ==================================================
    // 4. KHỞI TẠO INDEXEDDB
    // ==================================================
    function khoiTao() {
        if (ketNoi) return ketNoi;
        ketNoi = new Promise((resolve, reject) => {
            let yc;
            let biChan = false;
            try {
                yc = indexedDB.open(TEN_DB, PHIEN_BAN);
            } catch (loi) {
                reject(loiMoDuLieu(loi));
                return;
            }
            yc.onupgradeneeded = () => {
                // Yêu cầu cũ đã báo bận. Không nâng cấp ngầm sau khi người dùng thử lại.
                if (biChan) {
                    yc.transaction.abort();
                    return;
                }
                const db = yc.result;
                for (const [ten, keyPath] of Object.entries(CAU_TRUC)) {
                    const store = db.objectStoreNames.contains(ten)
                        ? yc.transaction.objectStore(ten)
                        : db.createObjectStore(ten, { keyPath });
                    for (const cot of INDEX[ten] || []) {
                        if (!store.indexNames.contains(cot)) {
                            store.createIndex(cot, cot, {
                                unique: false
                            });
                        }
                    }
                }
            };
            yc.onerror = () => reject(loiMoDuLieu(yc.error));
            yc.onblocked = () => {
                biChan = true;
                reject(new Error('Cửa sổ POS khác đang sử dụng dữ liệu. Hãy đóng cửa sổ đó rồi đăng nhập lại.'));
            };
            yc.onsuccess = () => {
                const db = yc.result;
                if (biChan) {
                    db.close();
                    return;
                }
                db.onversionchange = () => {
                    db.close();
                    ketNoi = undefined;
                };
                db.onclose = () => {
                    ketNoi = undefined;
                };
                if (Object.keys(CAU_TRUC).some(
                    ten => !db.objectStoreNames.contains(ten)
                )) {
                    db.close();
                    reject(new Error(
                        'Dữ liệu trên máy thiếu bảng cần thiết. Vui lòng liên hệ quản trị viên và giữ nguyên dữ liệu trên máy.'
                    ));
                    return;
                }
                resolve(db);
            };
        }).catch(loi => {
            ketNoi = undefined;
            throw loi;
        });
        return ketNoi;
    }
    // ==================================================
    // 5. QUẢN LÝ TRANSACTION
    // ==================================================
    // Chỉ trả kết quả thành công sau khi transaction commit.
    async function giaoDich(bang, cheDo, xuLy) {
        const db = await khoiTao();
        return new Promise((resolve, reject) => {
            const tx = db.transaction(bang, cheDo);
            let ketQua;
            let loi;
            const thatBai = e => {
                loi = e;
                try {
                    tx.abort();
                } catch { }
            };
            tx.oncomplete = () => resolve(ketQua);
            tx.onabort = () => reject(
                loi ||
                tx.error ||
                new Error('Giao dịch IndexedDB bị hủy.')
            );
            try {
                xuLy(
                    tx,
                    kq => {
                        ketQua = kq;
                    },
                    thatBai
                );
            } catch (e) {
                thatBai(e);
            }
        });
    }
    // ==================================================
    // 6. ĐỌC DỮ LIỆU
    // ==================================================
    function doc(ten, taoYeuCau) {
        kiemTraTenBang(ten);
        return giaoDich(
            [ten],
            'readonly',
            (tx, traVe) => {
                const yc = taoYeuCau(tx.objectStore(ten));
                yc.onsuccess = () => traVe(yc.result);
            }
        );
    }
    const lay = (ten, khoa) =>
        doc(ten, s => s.get(khoa));
    const layTatCa = ten =>
        doc(ten, s => s.getAll());
    const demBanGhi = ten =>
        doc(ten, s => s.count());
    const timTheoIndex = (ten, index, giaTri) =>
        doc(ten, s => s.index(index).getAll(giaTri));
    // ==================================================
    // 7. KIỂM TRA DỮ LIỆU
    // ==================================================
    // 7.1. Kiểm tra tên bảng.
    function kiemTraTenBang(ten) {
        if (!Object.prototype.hasOwnProperty.call(CAU_TRUC, ten)) {
            throw new Error('Bảng không hợp lệ: ' + ten);
        }
    }
    // 7.2. Kiểm tra bảng đồng bộ.
    function kiemTraBangDongBo(ten) {
        if (!BANG_NEN.includes(ten)) {
            throw new Error('Bảng đồng bộ không hợp lệ: ' + ten);
        }
    }
    // 7.3. Kiểm tra bản ghi và khóa chính.
    function kiemTraBanGhi(ten, dong) {
        kiemTraTenBang(ten);
        if (!dong ||
            typeof dong !== 'object' ||
            Array.isArray(dong)) {
            throw new Error('Bản ghi không hợp lệ: ' + ten);
        }
        for (const khoa of [].concat(CAU_TRUC[ten])) {
            if (typeof dong[khoa] !== 'string' ||
                !dong[khoa].trim()) {
                throw new Error('Thiếu khóa ' + ten + '.' + khoa);
            }
        }
        // Không lưu thông tin xác thực vào IndexedDB.
        if (ten === 'NHANVIEN' &&
            Object.keys(dong).some(k =>
                /matkhau|password|hash|token|dulieukiemchung|salt|mabam/i.test(k)
            )) {
            throw new Error(
                'Không được lưu thông tin xác thực nhân viên.'
            );
        }
    }
    // 7.4. Lấy khóa chính của bản ghi.
    function layKhoaChinh(ten, dong) {
        kiemTraBanGhi(ten, dong);
        const cauTruc = CAU_TRUC[ten];
        return Array.isArray(cauTruc)
            ? cauTruc.map(k => dong[k])
            : dong[cauTruc];
    }
    // 7.5. Kiểm tra phiên bản dữ liệu.
    function kiemTraPhienBan(phienBan) {
        if (!Number.isSafeInteger(phienBan) ||
            phienBan < 0) {
            throw new Error('Phiên bản dữ liệu không hợp lệ.');
        }
    }
    // 7.6. Kiểm tra thông tin đồng bộ.
    function kiemTraThongTinDongBo(t) {
        if (!t ||
            t.phienBanCauTruc !== PHIEN_BAN ||
            typeof t.uuid !== 'string' ||
            !t.uuid.trim() ||
            typeof t.maST !== 'string' ||
            !t.maST.trim() ||
            typeof t.maPOS !== 'string' ||
            !t.maPOS.trim()) {
            throw new Error('Thông tin đồng bộ không hợp lệ.');
        }
        kiemTraPhienBan(t.phienBanDuLieu);
        kiemTraPhienBan(t.phienBanToiThieu);
        if (t.phienBanToiThieu > t.phienBanDuLieu) {
            throw new Error('Phiên bản tối thiểu không hợp lệ.');
        }
        const ngay = new Date(t.thoiGianMayChu);
        if (!Number.isFinite(ngay.getTime())) {
            throw new Error('Thời gian Server không hợp lệ.');
        }
    }
    // 7.7. Đối chiếu thông tin thiết bị POS.
    function cungThietBi(meta, t) {
        return meta &&
            meta.MaST === t.maST &&
            meta.MaPOS === t.maPOS &&
            String(meta.UUID).toLowerCase() ===
            String(t.uuid).toLowerCase();
    }
    // 7.8. Kiểm tra dữ liệu POS.
    function kiemTraDuLieuPOS(danhSachPOS, t) {
        if (!Array.isArray(danhSachPOS) ||
            danhSachPOS.length !== 1 ||
            danhSachPOS[0].MaST !== t.maST ||
            danhSachPOS[0].MaPOS !== t.maPOS ||
            String(danhSachPOS[0].UUID).toLowerCase() !==
            t.uuid.toLowerCase() ||
            danhSachPOS[0].TrangThaiSuDung !== 1) {
            throw new Error(
                'Dữ liệu POS không khớp hoặc thiết bị đã ngừng hoạt động.'
            );
        }
    }
    // ==================================================
    // 8. THÊM, CẬP NHẬT VÀ XÓA BẢN GHI
    // ==================================================
    // 8.1. Thêm hoặc cập nhật bản ghi.
    function luu(ten, dong) {
        kiemTraTenBang(ten);
        if (['HANGDOIDONGBO', 'THONGTINDONGBO'].includes(ten)) {
            throw new Error('Dùng hàm quản lý đồng bộ chuyên biệt.');
        }
        kiemTraBanGhi(ten, dong);
        return giaoDich(
            [ten],
            'readwrite',
            tx => {
                tx.objectStore(ten).put(dong);
            }
        );
    }
    // 8.2. Xóa bản ghi theo khóa chính.
    function xoa(ten, khoa) {
        kiemTraTenBang(ten);
        if (['HANGDOIDONGBO', 'THONGTINDONGBO'].includes(ten)) {
            throw new Error(
                'Không được xóa dữ liệu quản lý đồng bộ trực tiếp.'
            );
        }
        return giaoDich(
            [ten],
            'readwrite',
            tx => {
                tx.objectStore(ten).delete(khoa);
            }
        );
    }
    // ==================================================
    // 9. QUẢN LÝ THÔNG TIN ĐỒNG BỘ
    // ==================================================
    // 9.1. Lấy thông tin đồng bộ hiện tại.
    const layThongTinDongBo = () =>
        lay('THONGTINDONGBO', 'DULIEUNEN');
    // 9.2. Lấy phiên bản dữ liệu cục bộ.
    async function layPhienBanDuLieu() {
        const meta = await layThongTinDongBo();
        return Number.isSafeInteger(meta?.PhienBanDuLieu) &&
            meta.PhienBanDuLieu >= 0
            ? meta.PhienBanDuLieu
            : 0;
    }
    // 9.3. Kiểm tra đã đồng bộ lần đầu hay chưa.
    async function daDongBoLanDau() {
        const meta = await layThongTinDongBo();
        return meta?.DaDongBoLanDau === true &&
            meta.PhienBanCauTruc === PHIEN_BAN &&
            Number.isSafeInteger(meta.PhienBanDuLieu) &&
            meta.PhienBanDuLieu >= 0;
    }
    // 9.4. Tạo thông tin đồng bộ.
    function taoThongTinDongBo(
        t,
        phienBan,
        loaiDongBo,
        metaCu = null
    ) {
        kiemTraThongTinDongBo(t);
        kiemTraPhienBan(phienBan);
        const ngay = new Date(t.thoiGianMayChu);
        const ngayVN = new Date(
            ngay.getTime() + 7 * 3600000
        ).toISOString().slice(0, 10);
        return {
            Khoa: 'DULIEUNEN',
            UUID: t.uuid,
            MaST: t.maST,
            MaPOS: t.maPOS,
            PhienBanCauTruc: PHIEN_BAN,
            PhienBanDuLieu: phienBan,
            PhienBanToiThieu: t.phienBanToiThieu,
            DaDongBoLanDau: true,
            LoaiDongBoCuoi: loaiDongBo,
            NgayDongBo: ngayVN,
            ThoiGianDongBo: t.thoiGianMayChu,
            ThoiGianFullSync: loaiDongBo === 'FULL'
                ? t.thoiGianMayChu
                : metaCu?.ThoiGianFullSync || null,
            ThoiGianDeltaSync: loaiDongBo === 'DELTA'
                ? t.thoiGianMayChu
                : metaCu?.ThoiGianDeltaSync || null
        };
    }
    // ==================================================
    // 10. KIỂM TRA DỮ LIỆU CHỜ ĐỒNG BỘ
    // ==================================================
    // 10.1. Lấy danh sách giao dịch chưa đồng bộ.
    async function layGiaoDichCho() {
        const danhSach = await layTatCa('HANGDOIDONGBO');
        return danhSach
            .filter(x => x.TrangThaiDongBo !== 'DADONGBO')
            .sort((a, b) =>
                String(a.ThoiGianPhatSinh).localeCompare(
                    String(b.ThoiGianPhatSinh)
                )
            );
    }
    // 10.2. Kiểm tra còn giao dịch chờ đồng bộ.
    async function coGiaoDichCho() {
        return (await layGiaoDichCho()).length > 0;
    }
    // ==================================================
    // 11. FULL SYNC
    // ==================================================
    // Chỉ ghi dữ liệu sau khi tải đủ 19 bảng.
    // Không xóa hàng đợi giao dịch Offline.
    // Không ghi đè dữ liệu thuộc POS khác.
    async function luuFullSync(
        thongTin,
        duLieu,
        phienBanMucTieu
    ) {
        kiemTraThongTinDongBo(thongTin);
        kiemTraPhienBan(phienBanMucTieu);
        if (phienBanMucTieu > thongTin.phienBanDuLieu ||
            phienBanMucTieu < thongTin.phienBanToiThieu) {
            throw new Error('Phiên bản Full Sync không hợp lệ.');
        }
        if (!duLieu ||
            typeof duLieu !== 'object' ||
            Array.isArray(duLieu)) {
            throw new Error('Dữ liệu Full Sync không hợp lệ.');
        }
        // 11.1. Kiểm tra đầy đủ 19 bảng.
        for (const ten of BANG_NEN) {
            if (!Array.isArray(duLieu[ten])) {
                throw new Error('Thiếu dữ liệu bảng ' + ten);
            }
            const danhSachKhoa = new Set();
            for (const dong of duLieu[ten]) {
                kiemTraBanGhi(ten, dong);
                const khoa = JSON.stringify(
                    layKhoaChinh(ten, dong)
                );
                if (danhSachKhoa.has(khoa)) {
                    throw new Error(
                        'Trùng khóa chính trong bảng ' + ten
                    );
                }
                danhSachKhoa.add(khoa);
            }
        }
        kiemTraDuLieuPOS(duLieu.POS, thongTin);
        const bang = [
            ...BANG_NEN,
            'THONGTINDONGBO',
            'HANGDOIDONGBO'
        ];
        // 11.2. Ghi toàn bộ dữ liệu trong cùng transaction.
        return giaoDich(
            bang,
            'readwrite',
            (tx, traVe, thatBai) => {
                const yc = tx
                    .objectStore('HANGDOIDONGBO')
                    .getAll();
                yc.onsuccess = () => {
                    try {
                        // Không ghi đè khi còn giao dịch chưa đồng bộ.
                        if (yc.result.some(
                            x => x.TrangThaiDongBo !== 'DADONGBO'
                        )) {
                            throw new Error(
                                'Còn giao dịch chưa đồng bộ. Giữ nguyên dữ liệu cục bộ.'
                            );
                        }
                        const metaStore = tx.objectStore(
                            'THONGTINDONGBO'
                        );
                        const ycMeta = metaStore.get('DULIEUNEN');
                        ycMeta.onsuccess = () => {
                            try {
                                const metaCu = ycMeta.result;
                                if (metaCu &&
                                    !cungThietBi(metaCu, thongTin)) {
                                    throw new Error(
                                        'Dữ liệu thuộc POS khác.'
                                    );
                                }
                                if (metaCu?.DaDongBoLanDau === true &&
                                    metaCu.PhienBanDuLieu > phienBanMucTieu) {
                                    throw new Error(
                                        'Không được ghi đè bằng phiên bản dữ liệu cũ hơn.'
                                    );
                                }
                                // 11.3. Thay thế dữ liệu 19 bảng.
                                for (const ten of BANG_NEN) {
                                    const store = tx.objectStore(ten);
                                    store.clear();
                                    for (const dong of duLieu[ten]) {
                                        store.put(dong);
                                    }
                                }
                                // 11.4. Cập nhật thông tin Full Sync.
                                const metaMoi = taoThongTinDongBo(
                                    thongTin,
                                    phienBanMucTieu,
                                    'FULL',
                                    metaCu
                                );
                                metaStore.put(metaMoi);
                                traVe(metaMoi);
                            } catch (e) {
                                thatBai(e);
                            }
                        };
                    } catch (e) {
                        thatBai(e);
                    }
                };
            }
        );
    }
    // ==================================================
    // 12. TƯƠNG THÍCH API ĐỒNG BỘ CŨ
    // ==================================================
    async function luuDuLieuNen(phanHoi) {
        if (!phanHoi?.thongTin ||
            !phanHoi?.duLieu) {
            throw new Error('Phản hồi đồng bộ không hợp lệ.');
        }
        return luuFullSync(
            phanHoi.thongTin,
            phanHoi.duLieu,
            phanHoi.thongTin.phienBanDuLieu
        );
    }
    // ==================================================
    // 13. KIỂM TRA BẢN GHI DELTA SYNC
    // ==================================================
    function kiemTraThayDoi(x) {
        if (!x || typeof x !== 'object') {
            throw new Error('Bản ghi thay đổi không hợp lệ.');
        }
        kiemTraPhienBan(x.phienBan);
        kiemTraBangDongBo(x.tenBang);
        if (!LOAI_THAY_DOI.includes(x.loaiThayDoi)) {
            throw new Error('Loại thay đổi không hợp lệ.');
        }
        if (!x.khoaChinh ||
            typeof x.khoaChinh !== 'object' ||
            Array.isArray(x.khoaChinh)) {
            throw new Error('Khóa chính Delta Sync không hợp lệ.');
        }
        const khoa = layKhoaChinh(
            x.tenBang,
            x.khoaChinh
        );
        if (x.loaiThayDoi !== 'DELETE') {
            kiemTraBanGhi(x.tenBang, x.duLieu);
            const khoaDuLieu = layKhoaChinh(
                x.tenBang,
                x.duLieu
            );
            if (JSON.stringify(khoa) !==
                JSON.stringify(khoaDuLieu)) {
                throw new Error(
                    'Khóa chính không khớp dữ liệu thay đổi.'
                );
            }
        }
        return khoa;
    }
    // ==================================================
    // 14. DELTA SYNC
    // ==================================================
    // INSERT: Thêm bản ghi.
    // UPDATE: Cập nhật bản ghi.
    // DELETE: Xóa bản ghi.
    // Dữ liệu và phiên bản được cập nhật cùng transaction.
    async function luuDeltaSync(phanHoi) {
        if (!phanHoi ||
            phanHoi.thanhCong !== true ||
            phanHoi.canDongBoToanBo === true) {
            throw new Error('Phản hồi Delta Sync không hợp lệ.');
        }
        const t = phanHoi.thongTin;
        const batDau = phanHoi.phienBanBatDau;
        const mucTieu = phanHoi.phienBanMucTieu;
        const tiepTheo = phanHoi.phienBanTiepTheo;
        const danhSach = phanHoi.danhSachThayDoi;
        // 14.1. Kiểm tra phiên bản.
        kiemTraThongTinDongBo(t);
        kiemTraPhienBan(batDau);
        kiemTraPhienBan(mucTieu);
        kiemTraPhienBan(tiepTheo);
        if (tiepTheo < batDau ||
            tiepTheo > mucTieu ||
            mucTieu > t.phienBanDuLieu ||
            batDau < t.phienBanToiThieu) {
            throw new Error(
                'Khoảng phiên bản Delta Sync không hợp lệ.'
            );
        }
        if (phanHoi.conDuLieu === true &&
            tiepTheo <= batDau) {
            throw new Error(
                'Delta Sync không tiến tới phiên bản tiếp theo.'
            );
        }
        if (phanHoi.conDuLieu === false &&
            tiepTheo !== mucTieu) {
            throw new Error(
                'Delta Sync chưa đạt phiên bản mục tiêu.'
            );
        }
        if (!Array.isArray(danhSach) ||
            danhSach.length !== phanHoi.soLuongThayDoi) {
            throw new Error('Danh sách thay đổi không hợp lệ.');
        }
        // 14.2. Kiểm tra thứ tự thay đổi.
        let phienBanTruoc = batDau;
        const thayDoi = danhSach.map(x => {
            const khoa = kiemTraThayDoi(x);
            if (x.phienBan <= phienBanTruoc ||
                x.phienBan > tiepTheo) {
                throw new Error(
                    'Thứ tự phiên bản thay đổi không hợp lệ.'
                );
            }
            phienBanTruoc = x.phienBan;
            return {
                ...x,
                khoa
            };
        });
        const bang = [...new Set([
            'POS',
            'THONGTINDONGBO',
            'HANGDOIDONGBO',
            ...thayDoi.map(x => x.tenBang)
        ])];
        // 14.3. Bắt đầu transaction Delta Sync.
        return giaoDich(
            bang,
            'readwrite',
            (tx, traVe, thatBai) => {
                const ycCho = tx
                    .objectStore('HANGDOIDONGBO')
                    .getAll();
                ycCho.onsuccess = () => {
                    try {
                        if (ycCho.result.some(
                            x => x.TrangThaiDongBo !== 'DADONGBO'
                        )) {
                            throw new Error(
                                'Còn giao dịch chưa đồng bộ. Chưa thể cập nhật dữ liệu.'
                            );
                        }
                        const metaStore = tx.objectStore(
                            'THONGTINDONGBO'
                        );
                        const ycMeta = metaStore.get('DULIEUNEN');
                        ycMeta.onsuccess = () => {
                            try {
                                const metaCu = ycMeta.result;
                                if (!metaCu ||
                                    metaCu.DaDongBoLanDau !== true ||
                                    metaCu.PhienBanCauTruc !== PHIEN_BAN) {
                                    throw new Error(
                                        'POS chưa thực hiện Full Sync.'
                                    );
                                }
                                if (!cungThietBi(metaCu, t)) {
                                    throw new Error(
                                        'Dữ liệu Delta Sync thuộc POS khác.'
                                    );
                                }
                                if (metaCu.PhienBanDuLieu !== batDau) {
                                    throw new Error(
                                        'Phiên bản cục bộ không khớp phiên bản bắt đầu.'
                                    );
                                }
                                // 14.4. Áp dụng các thay đổi.
                                for (const x of thayDoi) {
                                    const store = tx.objectStore(
                                        x.tenBang
                                    );
                                    switch (x.loaiThayDoi) {
                                        case 'INSERT':
                                        case 'UPDATE':
                                            store.put(x.duLieu);
                                            break;
                                        case 'DELETE':
                                            store.delete(x.khoa);
                                            break;
                                    }
                                }
                                // 14.5. Kiểm tra thiết bị.
                                const ycPOS = tx
                                    .objectStore('POS')
                                    .getAll();
                                ycPOS.onsuccess = () => {
                                    try {
                                        kiemTraDuLieuPOS(
                                            ycPOS.result,
                                            t
                                        );
                                        // 14.6. Cập nhật phiên bản.
                                        const metaMoi = taoThongTinDongBo(
                                            t,
                                            tiepTheo,
                                            'DELTA',
                                            metaCu
                                        );
                                        metaStore.put(metaMoi);
                                        traVe(metaMoi);
                                    } catch (e) {
                                        thatBai(e);
                                    }
                                };
                            } catch (e) {
                                thatBai(e);
                            }
                        };
                    } catch (e) {
                        thatBai(e);
                    }
                };
            }
        );
    }
    // ==================================================
    // 15. LẤY THỐNG KÊ DỮ LIỆU CỤC BỘ
    // ==================================================
    async function layThongKeDuLieu() {
        return giaoDich(
            BANG_NEN,
            'readonly',
            (tx, traVe) => {
                const thongKe = {};
                let conLai = BANG_NEN.length;
                for (const ten of BANG_NEN) {
                    const yc = tx
                        .objectStore(ten)
                        .count();
                    yc.onsuccess = () => {
                        thongKe[ten] = yc.result;
                        if (--conLai === 0) {
                            traVe({
                                TongSoBang: BANG_NEN.length,
                                TongSoBanGhi: Object
                                    .values(thongKe)
                                    .reduce((a, b) => a + b, 0),
                                DanhSachBang: thongKe
                            });
                        }
                    };
                }
            }
        );
    }
    // ==================================================
    // 16. THÊM GIAO DỊCH OFFLINE
    // ==================================================
    // Ghi dữ liệu nghiệp vụ và hàng đợi cùng transaction.
    // Không ghi đè mã giao dịch đã tồn tại.
    function themGiaoDich(gd, thayDoi = []) {
        kiemTraBanGhi('HANGDOIDONGBO', gd);
        if (!LOAI_GIAO_DICH.includes(gd.LoaiGiaoDich)) {
            throw new Error('Loại giao dịch không hợp lệ.');
        }
        for (const k of [
            'MaThamChieu',
            'MaNV',
            'MaST',
            'MaPOS',
            'ThoiGianPhatSinh'
        ]) {
            if (typeof gd[k] !== 'string' ||
                !gd[k].trim()) {
                throw new Error('Thiếu ' + k);
            }
        }
        if (!Number.isFinite(
            new Date(gd.ThoiGianPhatSinh).getTime()
        )) {
            throw new Error(
                'Thời gian phát sinh giao dịch không hợp lệ.'
            );
        }
        if (!Array.isArray(thayDoi)) {
            throw new Error(
                'Dữ liệu thay đổi nghiệp vụ không hợp lệ.'
            );
        }
        for (const x of thayDoi) {
            if (!BANG_NGHIEP_VU.includes(x.Bang)) {
                throw new Error('Bảng nghiệp vụ không hợp lệ.');
            }
            kiemTraBanGhi(x.Bang, x.DuLieu);
        }
        const bang = [...new Set([
            'HANGDOIDONGBO',
            'THONGTINDONGBO',
            ...thayDoi.map(x => x.Bang)
        ])];
        return giaoDich(
            bang,
            'readwrite',
            (tx, traVe, thatBai) => {
                const yc = tx
                    .objectStore('THONGTINDONGBO')
                    .get('DULIEUNEN');
                yc.onsuccess = () => {
                    try {
                        const meta = yc.result;
                        if (!meta ||
                            meta.DaDongBoLanDau !== true ||
                            meta.PhienBanCauTruc !== PHIEN_BAN ||
                            meta.MaST !== gd.MaST ||
                            meta.MaPOS !== gd.MaPOS) {
                            throw new Error(
                                'POS chưa có dữ liệu nền phù hợp.'
                            );
                        }
                        if (gd.UUID &&
                            String(gd.UUID).toLowerCase() !==
                            String(meta.UUID).toLowerCase()) {
                            throw new Error(
                                'UUID giao dịch không khớp thiết bị.'
                            );
                        }
                        // 16.1. Thêm giao dịch vào hàng đợi.
                        tx.objectStore('HANGDOIDONGBO').add({
                            ...gd,
                            UUID: meta.UUID,
                            TrangThaiDongBo: 'CHODONGBO',
                            SoLanThu: 0,
                            ThongBaoLoi: '',
                            ThoiGianThuCuoi: null,
                            ThoiGianDongBo: null
                        });
                        // 16.2. Cập nhật dữ liệu nghiệp vụ.
                        for (const x of thayDoi) {
                            tx.objectStore(x.Bang).put(x.DuLieu);
                        }
                        traVe(gd.MaGiaoDich);
                    } catch (e) {
                        thatBai(e);
                    }
                };
            }
        );
    }
    // ==================================================
    // 17. CẬP NHẬT TRẠNG THÁI GIAO DỊCH
    // ==================================================
    function capNhatTrangThai(
        ma,
        trangThai,
        thongBao = ''
    ) {
        if (!TRANG_THAI.includes(trangThai)) {
            throw new Error('Trạng thái không hợp lệ.');
        }
        return giaoDich(
            ['HANGDOIDONGBO'],
            'readwrite',
            (tx, traVe, thatBai) => {
                const store = tx.objectStore('HANGDOIDONGBO');
                const yc = store.get(ma);
                yc.onsuccess = () => {
                    try {
                        const gd = yc.result;
                        if (!gd ||
                            gd.TrangThaiDongBo === 'DADONGBO') {
                            throw new Error(
                                'Không thể cập nhật giao dịch.'
                            );
                        }
                        gd.TrangThaiDongBo = trangThai;
                        gd.ThongBaoLoi = thongBao;
                        if (trangThai === 'DANGDONGBO') {
                            gd.SoLanThu = (gd.SoLanThu || 0) + 1;
                            gd.ThoiGianThuCuoi =
                                new Date().toISOString();
                        }
                        if (trangThai === 'DADONGBO') {
                            gd.ThoiGianDongBo =
                                new Date().toISOString();
                            gd.ThongBaoLoi = '';
                        }
                        store.put(gd);
                        traVe(gd);
                    } catch (e) {
                        thatBai(e);
                    }
                };
            }
        );
    }
    // ==================================================
    // 18. KHÔI PHỤC GIAO DỊCH ĐANG ĐỒNG BỘ
    // ==================================================
    // Sử dụng khi POS bị đóng đột ngột.
    // Giữ nguyên MaGiaoDich để chống trùng lặp.
    function khoiPhucGiaoDichCho() {
        return giaoDich(
            ['HANGDOIDONGBO'],
            'readwrite',
            (tx, traVe) => {
                const store = tx.objectStore('HANGDOIDONGBO');
                const yc = store.openCursor();
                let soLuong = 0;
                yc.onsuccess = () => {
                    const cursor = yc.result;
                    if (!cursor) {
                        traVe(soLuong);
                        return;
                    }
                    const gd = cursor.value;
                    if (gd.TrangThaiDongBo === 'DANGDONGBO') {
                        gd.TrangThaiDongBo = 'CHODONGBO';
                        gd.ThongBaoLoi =
                            'Khôi phục giao dịch chưa hoàn thành.';
                        cursor.update(gd);
                        soLuong++;
                    }
                    cursor.continue();
                };
            }
        );
    }
    // ==================================================
    // 19. XÓA DỮ LIỆU CỤC BỘ AN TOÀN
    // ==================================================
    // Chức năng sử dụng khi chuyển đổi cấu hình POS.
    // Chỉ gọi sau khi MainForm và Backend xác thực thành công
    // tài khoản có quyền POS_DL_XOADULIEUCUCBO.
    //
    // Không xóa database.
    // Không xóa cấu trúc Object Store.
    // Không xóa Cache hoặc Service Worker.
    // Không xóa cấu hình thiết bị POS.
    // Không xóa khi còn giao dịch chưa đồng bộ.
    // Kiểm tra và xóa trong cùng một transaction.
    async function xoaDuLieuCucBo(posCuDaXacThuc) {
        // 19.1. Kiểm tra phạm vi POS đã được xác thực.
        if (!posCuDaXacThuc ||
            typeof posCuDaXacThuc.maST !== 'string' ||
            !posCuDaXacThuc.maST.trim() ||
            typeof posCuDaXacThuc.maPOS !== 'string' ||
            !posCuDaXacThuc.maPOS.trim() ||
            typeof posCuDaXacThuc.uuid !== 'string' ||
            !posCuDaXacThuc.uuid.trim()) {
            throw Object.assign(
                new Error(
                    'Chưa xác định được phạm vi POS cần xóa!'
                ),
                {
                    maLoi: 'POSCUKHONGHOPLE'
                }
            );
        }
        // 19.2. Sao chép phạm vi POS để đối chiếu.
        const phamViPOS = Object.freeze({
            maST: posCuDaXacThuc.maST,
            maPOS: posCuDaXacThuc.maPOS,
            uuid: posCuDaXacThuc.uuid
        });
        // 19.3. Kiểm tra UUID thiết bị hiện tại.
        const uuidThietBi = window.miniMartDeviceUUID;
        if (typeof uuidThietBi !== 'string' ||
            uuidThietBi.toLowerCase() !==
            phamViPOS.uuid.toLowerCase()) {
            throw Object.assign(
                new Error(
                    'UUID của POS cũ không khớp thiết bị hiện tại!'
                ),
                {
                    maLoi: 'THIETBIKHONGHOPLE'
                }
            );
        }
        // 19.4. Lấy danh sách toàn bộ 21 Object Store.
        const danhSachBang = Object.keys(CAU_TRUC);
        // 19.5. Khởi tạo transaction.
        // Toàn bộ thao tác phải thành công hoặc bị hủy.
        return giaoDich(
            danhSachBang,
            'readwrite',
            (tx, traVe, thatBai) => {
                const hangDoi = tx.objectStore('HANGDOIDONGBO');
                const ycHangDoi = hangDoi.getAll();
                ycHangDoi.onsuccess = () => {
                    try {
                        // 19.6. Kiểm tra giao dịch chưa đồng bộ.
                        const giaoDichCho = ycHangDoi.result.filter(
                            x => x.TrangThaiDongBo !== 'DADONGBO'
                        );
                        if (giaoDichCho.length > 0) {
                            throw Object.assign(
                                new Error(
                                    'Còn giao dịch chưa đồng bộ. ' +
                                    'Không thể xóa dữ liệu cục bộ!'
                                ),
                                {
                                    maLoi: 'CONGIAODICHCHO',
                                    soGiaoDichCho: giaoDichCho.length
                                }
                            );
                        }
                        // 19.7. Đọc thông tin POS cũ.
                        const metaStore = tx.objectStore(
                            'THONGTINDONGBO'
                        );
                        const ycMeta = metaStore.get('DULIEUNEN');
                        ycMeta.onsuccess = () => {
                            try {
                                const metaCu = ycMeta.result;
                                if (!metaCu) {
                                    throw Object.assign(
                                        new Error(
                                            'Không tìm thấy thông tin dữ liệu POS cũ!'
                                        ),
                                        {
                                            maLoi: 'KHONGCODULIEUNEN'
                                        }
                                    );
                                }
                                // 19.8. Đối chiếu phạm vi POS.
                                // Kiểm tra bên trong transaction
                                // để tránh xóa nhầm dữ liệu.
                                if (!cungThietBi(metaCu, phamViPOS)) {
                                    throw Object.assign(
                                        new Error(
                                            'Dữ liệu cục bộ đã thay đổi. ' +
                                            'Vui lòng thực hiện xác thực lại!'
                                        ),
                                        {
                                            maLoi: 'DULIEUCUCBOTHAYDOI'
                                        }
                                    );
                                }
                                // 19.9. Kiểm tra lại UUID thiết bị.
                                if (typeof window.miniMartDeviceUUID !== 'string' ||
                                    window.miniMartDeviceUUID.toLowerCase() !==
                                    phamViPOS.uuid.toLowerCase()) {
                                    throw Object.assign(
                                        new Error(
                                            'Thiết bị POS đã thay đổi!'
                                        ),
                                        {
                                            maLoi: 'THIETBITHAYDOI'
                                        }
                                    );
                                }
                                // 19.10. Xóa dữ liệu trong 21 Object Store.
                                // Không xóa database hoặc cấu trúc bảng.
                                for (const ten of danhSachBang) {
                                    tx.objectStore(ten).clear();
                                }
                                // 19.11. Chuẩn bị kết quả.
                                // Chỉ trả về sau khi transaction commit.
                                traVe({
                                    thanhCong: true,
                                    maLoi: 'OK',
                                    thongBao:
                                        'Đã xóa dữ liệu cục bộ thành công.',
                                    soBangDaXoa: danhSachBang.length,
                                    posCu: {
                                        maST: metaCu.MaST,
                                        maPOS: metaCu.MaPOS,
                                        uuid: metaCu.UUID
                                    }
                                });
                            } catch (e) {
                                // Hủy transaction nếu xảy ra lỗi.
                                thatBai(e);
                            }
                        };
                    } catch (e) {
                        // Giữ nguyên dữ liệu nếu không đủ điều kiện.
                        thatBai(e);
                    }
                };
            }
        );
    }
    // ==================================================
    // 20. PUBLIC API
    // ==================================================
    window.POSIndexedDB = Object.freeze({
        // 20.1. Quản lý IndexedDB.
        phienBanCauTruc: PHIEN_BAN,
        khoiTao,
        lay,
        layTatCa,
        demBanGhi,
        timTheoIndex,
        luu,
        xoa,
        // 20.2. Quản lý phiên bản.
        layThongTinDongBo,
        layPhienBanDuLieu,
        daDongBoLanDau,
        layThongKeDuLieu,
        // 20.3. Full Sync và Delta Sync.
        luuDuLieuNen,
        luuFullSync,
        luuDeltaSync,
        // 20.4. Hàng đợi giao dịch Offline.
        layGiaoDichCho,
        coGiaoDichCho,
        themGiaoDich,
        capNhatTrangThai,
        khoiPhucGiaoDichCho,
        // 20.5. Xóa dữ liệu cục bộ.
        xoaDuLieuCucBo
    });
})();
