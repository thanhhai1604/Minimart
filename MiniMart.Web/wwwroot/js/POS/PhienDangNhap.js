(function () {
    'use strict';
    /* ==========================================
       1. KHAI BÁO CẤU HÌNH
       ========================================== */
    const CAU_HINH = Object.freeze({
        API_PHIEN_DANG_NHAP: '/api/pos/auth/session',
        API_DANG_XUAT: '/api/pos/auth/logout',
        API_CA_HIEN_TAI: '/api/pos/shift/current',
        THOI_GIAN_TIMEOUT: 10000
    });
    /* ==========================================
       2. KHAI BÁO MÃ QUYỀN POS
       ========================================== */
    const QUYEN = Object.freeze({
        POS: 'POS',
        BAN_HANG: 'POS_BANHANG',
        DOANH_THU: 'POS_DOANHTHU',
        CA_BAN_HANG: 'POS_BH_CABANHANG',
        QUAN_LY_CA: 'POS_BH_QUANLYCA',
        BO_SUNG_TIEN_DAU_CA: 'POS_BH_BOSUNGTIENDAUCA',
        HUY_TIEN_DAU_CA: 'POS_BH_HUYTIENDAUCA',
        TRA_HANG: 'POS_BH_TRAHANG',
        LUU_DON_HANG: 'POS_BH_LUUDONHANG',
        PHUC_HOI_DON_HANG: 'POS_BH_PHUCHOIDONLUUTAM',
        KET_CA: 'POS_KETCA',
        QUAN_LY_DU_LIEU: 'POS_DULIEU',
        CAU_HINH: 'POS_CAUHINH'
    });
    /* ==========================================
       3. KHAI BÁO QUYỀN TRUY CẬP MÀN HÌNH
       ========================================== */
    const QUYEN_MAN_HINH = new Map([
        ['doanh-thu', [QUYEN.DOANH_THU]],
        ['mo-ca', [QUYEN.BAN_HANG]],
        ['ban-hang', [QUYEN.BAN_HANG]],
        ['tien-dau-ca', [QUYEN.CA_BAN_HANG]],
        ['ca-ban-hang', [QUYEN.CA_BAN_HANG]],
        ['don-hang', [QUYEN.BAN_HANG]],
        ['tra-hang', [QUYEN.TRA_HANG]],
        ['don-hang-luu-tam', [
            QUYEN.LUU_DON_HANG,
            QUYEN.PHUC_HOI_DON_HANG
        ]],
        ['quan-ly-du-lieu', [QUYEN.QUAN_LY_DU_LIEU]],
        ['cau-hinh-pos', [QUYEN.CAU_HINH]]
    ]);
    /* ==========================================
       4. QUẢN LÝ TRẠNG THÁI PHIÊN
       ========================================== */
    const trangThai = {
        phien: taoPhienMacDinh(),
        danhSachQuyen: new Set(),
        dangKhoiTao: false,
        dangDangXuat: false,
        daKhoiTao: false
    };
    /* ==========================================
       5. KHỞI TẠO PHIÊN MẶC ĐỊNH
       ========================================== */
    function taoPhienMacDinh() {
        return {
            hopLe: false,
            cheDo: '',
            maNV: '',
            tenNV: '',
            tenDN: '',
            maVaiTro: '',
            tenVaiTro: '',
            maST: '',
            tenST: '',
            maPOS: '',
            tenPOS: '',
            uuid: '',
            phienBanUngDung: ''
        };
    }
    /* ==========================================
       6. HÀM TIỆN ÍCH
       ========================================== */
    function chuanHoaChuoi(giaTri = '') {
        return String(giaTri ?? '').trim();
    }
    function chuanHoaUUID(giaTri = '') {
        return chuanHoaChuoi(giaTri).toLowerCase();
    }
    function laUUIDHopLe(uuid = '') {
        return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(uuid) &&
            uuid !== '00000000-0000-0000-0000-000000000000';
    }
    function xoaPhienTrongBoNho() {
        trangThai.phien = taoPhienMacDinh();
        trangThai.danhSachQuyen.clear();
        trangThai.daKhoiTao = false;
    }
    /* ==========================================
       7. TRUY XUẤT MODULE INDEXEDDB
       ========================================== */
    function layModuleIndexedDB() {
        const module = Reflect.get(
            window,
            'POSIndexedDB'
        );
        if (
            !module ||
            typeof module.khoiTao !== 'function' ||
            typeof module.layTatCa !== 'function' ||
            typeof module.layThongTinDongBo !== 'function'
        ) {
            throw new Error(
                'Module cơ sở dữ liệu cục bộ chưa sẵn sàng.'
            );
        }
        return module;
    }
    /* ==========================================
       8. TRUY XUẤT MODULE KẾT NỐI
       ========================================== */
    function layModuleKetNoi() {
        const module = Reflect.get(
            window,
            'POSKetNoi'
        );
        if (
            !module ||
            typeof module.kiemTra !== 'function' ||
            typeof module.laOnline !== 'function'
        ) {
            throw new Error(
                'Module kiểm tra kết nối chưa sẵn sàng.'
            );
        }
        return module;
    }
    /* ==========================================
       9. LẤY UUID CỦA THIẾT BỊ
       ========================================== */
    function layUUIDThietBi() {
        const uuid = chuanHoaUUID(
            Reflect.get(
                window,
                'miniMartDeviceUUID'
            )
        );
        if (!laUUIDHopLe(uuid)) {
            throw new Error(
                'Không xác định được UUID của thiết bị POS.'
            );
        }
        return uuid;
    }
    /* ==========================================
       10. LẤY ANTIFORGERY TOKEN
       ========================================== */
    function layAntiforgeryToken() {
        const input = document.querySelector(
            'input[name="__RequestVerificationToken"]'
        );
        if (!(input instanceof HTMLInputElement)) {
            return '';
        }
        return chuanHoaChuoi(input.value);
    }
    /* ==========================================
       11. GỬI YÊU CẦU API
       ========================================== */
    async function guiYeuCauAPI(
        url = '',
        method = 'GET'
    ) {
        const controller = new AbortController();
        const timeout = window.setTimeout(
            () => controller.abort(),
            CAU_HINH.THOI_GIAN_TIMEOUT
        );
        try {
            const headers = new Headers({
                'Accept': 'application/json',
                'X-POS-UUID': layUUIDThietBi()
            });
            if (method !== 'GET') {
                const token = layAntiforgeryToken();
                if (token) {
                    headers.set(
                        'RequestVerificationToken',
                        token
                    );
                }
            }
            const response = await fetch(url, {
                method,
                headers,
                credentials: 'same-origin',
                cache: 'no-store',
                signal: controller.signal
            });
            if (!response.ok) {
                throw new Error(
                    `Yêu cầu POS thất bại (HTTP ${response.status}).`
                );
            }
            return await response.json();
        } finally {
            window.clearTimeout(timeout);
        }
    }
    /* ==========================================
       12. KIỂM TRA KẾT NỐI MÁY CHỦ
       ========================================== */
    async function kiemTraKetNoi() {
        try {
            const moduleDongBo = Reflect.get(
                window,
                'POSDongBo'
            );
            if (!moduleDongBo) {
                throw new Error(
                    'Cần nạp DongBo.js trước khi kiểm tra kết nối.'
                );
            }
            const moduleKetNoi = layModuleKetNoi();
            await moduleKetNoi.kiemTra();
            return moduleKetNoi.laOnline() === true;
        } catch (loi) {
            console.warn(
                '[POS PhienDangNhap] Không thể kiểm tra kết nối.',
                loi
            );
            return false;
        }
    }
    /* ==========================================
       13. LẤY PHIÊN ĐĂNG NHẬP ONLINE
       ========================================== */
    async function layPhienOnline() {
        const ketQua = await guiYeuCauAPI(
            CAU_HINH.API_PHIEN_DANG_NHAP
        );
        if (
            !ketQua ||
            ketQua.hopLe !== true
        ) {
            throw new Error(
                'Phiên đăng nhập Online không hợp lệ hoặc đã hết hạn.'
            );
        }
        return ketQua;
    }
    /* ==========================================
       14. GỬI YÊU CẦU XÁC THỰC ĐẾN WINDOWS POS
       ========================================== */
    async function guiYeuCauNative(
        loai = '',
        loaiPhanHoi = ''
    ) {
        const chromeAPI = Reflect.get(
            window,
            'chrome'
        );
        const webview = chromeAPI?.webview;
        if (
            !webview ||
            typeof webview.postMessage !== 'function'
        ) {
            throw new Error(
                'Không tìm thấy kết nối với ứng dụng Windows POS.'
            );
        }
        const maYeuCau = crypto.randomUUID();
        const uuid = layUUIDThietBi();
        return new Promise((resolve, reject) => {
            const timeout = window.setTimeout(() => {
                webview.removeEventListener(
                    'message',
                    xuLyPhanHoi
                );
                reject(
                    new Error(
                        'Ứng dụng Windows POS không phản hồi.'
                    )
                );
            }, CAU_HINH.THOI_GIAN_TIMEOUT);
            function xuLyPhanHoi(event = new MessageEvent('message')) {
                let duLieu = event.data;
                if (typeof duLieu === 'string') {
                    try {
                        duLieu = JSON.parse(duLieu);
                    } catch {
                        return;
                    }
                }
                if (
                    !duLieu ||
                    duLieu.loai !== loaiPhanHoi ||
                    duLieu.maYeuCau !== maYeuCau
                ) {
                    return;
                }
                window.clearTimeout(timeout);
                webview.removeEventListener(
                    'message',
                    xuLyPhanHoi
                );
                if (duLieu.thanhCong !== true) {
                    reject(
                        new Error(
                            duLieu.thongBao ||
                            'Không thể xác thực phiên đăng nhập POS.'
                        )
                    );
                    return;
                }
                resolve(duLieu);
            }
            webview.addEventListener(
                'message',
                xuLyPhanHoi
            );
            try {
                webview.postMessage({
                    loai,
                    maYeuCau,
                    uuid
                });
            } catch (loi) {
                window.clearTimeout(timeout);
                webview.removeEventListener(
                    'message',
                    xuLyPhanHoi
                );
                reject(loi);
            }
        });
    }
    /* ==========================================
       15. LẤY PHIÊN ĐĂNG NHẬP OFFLINE
       ========================================== */
    async function layPhienOffline() {
        const ketQua = await guiYeuCauNative(
            'LAY_PHIEN_DANG_NHAP_POS',
            'KET_QUA_PHIEN_DANG_NHAP_POS'
        );
        const phien = Reflect.get(
            Object(ketQua),
            'phien'
        );
        if (
            !phien ||
            phien.hopLe !== true
        ) {
            throw new Error(
                'Phiên đăng nhập Offline không hợp lệ hoặc đã hết hạn.'
            );
        }
        return phien;
    }
    /* ==========================================
       16. CHUẨN HÓA THÔNG TIN PHIÊN
       ========================================== */
    function chuanHoaPhien(
        duLieu = taoPhienMacDinh()
    ) {
        const phien = {
            hopLe: duLieu.hopLe === true,
            cheDo: chuanHoaChuoi(duLieu.cheDo).toUpperCase(),
            maNV: chuanHoaChuoi(duLieu.maNV),
            tenNV: chuanHoaChuoi(duLieu.tenNV),
            tenDN: chuanHoaChuoi(duLieu.tenDN),
            maVaiTro: chuanHoaChuoi(duLieu.maVaiTro),
            tenVaiTro: chuanHoaChuoi(duLieu.tenVaiTro),
            maST: chuanHoaChuoi(duLieu.maST),
            tenST: chuanHoaChuoi(duLieu.tenST),
            maPOS: chuanHoaChuoi(duLieu.maPOS),
            tenPOS: chuanHoaChuoi(duLieu.tenPOS),
            uuid: chuanHoaUUID(duLieu.uuid),
            phienBanUngDung: chuanHoaChuoi(
                duLieu.phienBanUngDung
            )
        };
        if (
            !phien.hopLe ||
            !phien.maNV ||
            !phien.maST ||
            !phien.maPOS ||
            !phien.maVaiTro ||
            !laUUIDHopLe(phien.uuid) ||
            !['ONLINE', 'OFFLINE'].includes(phien.cheDo)
        ) {
            throw new Error(
                'Thông tin phiên đăng nhập POS không đầy đủ.'
            );
        }
        if (
            phien.uuid !== layUUIDThietBi()
        ) {
            throw new Error(
                'Phiên đăng nhập không thuộc thiết bị POS hiện tại.'
            );
        }
        return phien;
    }
    /* ==========================================
       17. KIỂM TRA DỮ LIỆU ĐỒNG BỘ
       ========================================== */
    async function kiemTraDuLieuDongBo(
        phien = taoPhienMacDinh()
    ) {
        const db = layModuleIndexedDB();
        const thongTin = await db.layThongTinDongBo();
        if (
            !thongTin ||
            thongTin.DaDongBoLanDau !== true
        ) {
            throw new Error(
                'Máy POS chưa hoàn tất đồng bộ dữ liệu lần đầu.'
            );
        }
        if (
            chuanHoaChuoi(thongTin.MaST) !== phien.maST ||
            chuanHoaChuoi(thongTin.MaPOS) !== phien.maPOS ||
            chuanHoaUUID(thongTin.UUID) !== phien.uuid
        ) {
            throw new Error(
                'Dữ liệu cục bộ không thuộc máy POS hiện tại.'
            );
        }
        return true;
    }
    /* ==========================================
       18. KIỂM TRA NHÂN VIÊN TRONG INDEXEDDB
       ========================================== */
    async function kiemTraNhanVien(
        phien = taoPhienMacDinh()
    ) {
        const db = layModuleIndexedDB();
        const danhSach = await db.layTatCa('NHANVIEN');
        if (!Array.isArray(danhSach)) {
            throw new Error(
                'Không thể truy xuất dữ liệu nhân viên.'
            );
        }
        const nhanVien = danhSach.find(
            item =>
                chuanHoaChuoi(item.MaNV) === phien.maNV
        );
        if (!nhanVien) {
            throw new Error(
                'Không tìm thấy nhân viên trong dữ liệu cục bộ.'
            );
        }
        if (
            chuanHoaChuoi(nhanVien.MaVaiTro) !== phien.maVaiTro
        ) {
            throw new Error(
                'Thông tin vai trò nhân viên không đồng nhất.'
            );
        }
        const maSTNhanVien = chuanHoaChuoi(
            nhanVien.MaST
        );
        if (
            maSTNhanVien &&
            maSTNhanVien !== phien.maST
        ) {
            throw new Error(
                'Nhân viên không thuộc phạm vi siêu thị hiện tại.'
            );
        }
        return nhanVien;
    }
    /* ==========================================
       19. TẢI DANH SÁCH QUYỀN TỪ INDEXEDDB
       ========================================== */
    async function taiDanhSachQuyen(
        maVaiTro = ''
    ) {
        const db = layModuleIndexedDB();
        const [
            danhSachPhanQuyen,
            danhSachVaiTroPhanQuyen
        ] = await Promise.all([
            db.layTatCa('PHANQUYEN'),
            db.layTatCa('VAITRO_PHANQUYEN')
        ]);
        if (
            !Array.isArray(danhSachPhanQuyen) ||
            !Array.isArray(danhSachVaiTroPhanQuyen)
        ) {
            throw new Error(
                'Không thể truy xuất dữ liệu phân quyền.'
            );
        }
        const quyenDuocCap = new Set(
            danhSachVaiTroPhanQuyen
                .filter(
                    item =>
                        chuanHoaChuoi(item.MaVaiTro) === maVaiTro
                )
                .map(
                    item => chuanHoaChuoi(item.MaPQ)
                )
        );
        const quyenHopLe = new Set(
            danhSachPhanQuyen
                .map(
                    item => chuanHoaChuoi(item.MaPQ)
                )
                .filter(
                    maPQ =>
                        (
                            maPQ === 'POS' ||
                            maPQ.startsWith('POS_')
                        ) &&
                        quyenDuocCap.has(maPQ)
                )
        );
        trangThai.danhSachQuyen = quyenHopLe;
        if (
            !trangThai.danhSachQuyen.has(QUYEN.POS)
        ) {
            throw new Error(
                'Tài khoản không có quyền truy cập POS.'
            );
        }
    }
    /* ==========================================
       20. KIỂM TRA QUYỀN CỦA NHÂN VIÊN
       ========================================== */
    function coQuyen(maPQ = '') {
        /* 20.1. Kiểm tra trạng thái phiên */
        if (
            !trangThai.daKhoiTao ||
            !trangThai.phien.hopLe ||
            trangThai.dangDangXuat
        ) {
            return false;
        }
        /* 20.2. Kiểm tra quyền truy cập POS */
        if (
            !trangThai.danhSachQuyen.has(QUYEN.POS)
        ) {
            return false;
        }
        const maQuyen = chuanHoaChuoi(maPQ);
        /* 20.3. Kiểm tra quyền cha bán hàng */
        if (maQuyen.startsWith('POS_BH_')) {
            if (
                !trangThai.danhSachQuyen.has(
                    QUYEN.BAN_HANG
                )
            ) {
                return false;
            }
        }
        /* 20.4. Kiểm tra quyền quản lý ca */
        /* Phải có quyền xem ca bán hàng trước */
        if (maQuyen === QUYEN.QUAN_LY_CA) {
            if (
                !trangThai.danhSachQuyen.has(
                    QUYEN.CA_BAN_HANG
                )
            ) {
                return false;
            }
        }
        /* 20.5. Kiểm tra quyền cha cấu hình */
        if (maQuyen.startsWith('POS_CH_')) {
            if (
                !trangThai.danhSachQuyen.has(
                    QUYEN.CAU_HINH
                )
            ) {
                return false;
            }
        }
        /* 20.6. Kiểm tra quyền cha quản lý dữ liệu */
        if (maQuyen.startsWith('POS_DL_')) {
            if (
                !trangThai.danhSachQuyen.has(
                    QUYEN.QUAN_LY_DU_LIEU
                )
            ) {
                return false;
            }
        }
        /* 20.7. Trả kết quả kiểm tra quyền */
        return trangThai.danhSachQuyen.has(
            maQuyen
        );
    }
    /* ==========================================
       21. KIỂM TRA QUYỀN TRUY CẬP MÀN HÌNH
       ========================================== */
    function coQuyenManHinh(
        tenManHinh = ''
    ) {
        if (!coQuyen(QUYEN.BAN_HANG)) {
            return false;
        }
        const danhSachQuyen = QUYEN_MAN_HINH.get(
            tenManHinh
        );
        if (!danhSachQuyen) {
            return false;
        }
        return danhSachQuyen.some(
            maPQ => coQuyen(maPQ)
        );
    }
    /* ==========================================
       22. LẤY DANH SÁCH QUYỀN
       ========================================== */
    function layDanhSachQuyen() {
        if (
            !trangThai.daKhoiTao ||
            !trangThai.phien.hopLe
        ) {
            return [];
        }
        return Array.from(
            trangThai.danhSachQuyen
        ).filter(
            maPQ => coQuyen(maPQ)
        );
    }
    /* ==========================================
       23. LẤY THÔNG TIN PHIÊN HIỆN TẠI
       ========================================== */
    function layPhien() {
        if (
            !trangThai.daKhoiTao ||
            !trangThai.phien.hopLe
        ) {
            return null;
        }
        return Object.freeze({
            ...trangThai.phien
        });
    }
    /* ==========================================
       24. KIỂM TRA PHIÊN ĐĂNG NHẬP
       ========================================== */
    function daDangNhap() {
        return (
            trangThai.daKhoiTao &&
            trangThai.phien.hopLe &&
            !trangThai.dangDangXuat
        );
    }
    /* ==========================================
       25. KIỂM TRA CHẾ ĐỘ ĐĂNG NHẬP
       ========================================== */
    function laPhienOnline() {
        return (
            daDangNhap() &&
            trangThai.phien.cheDo === 'ONLINE'
        );
    }
    function laPhienOffline() {
        return (
            daDangNhap() &&
            trangThai.phien.cheDo === 'OFFLINE'
        );
    }
    /* ==========================================
       26. KIỂM TRA CA BÁN HÀNG
       ========================================== */
    /* 26.1. Kiểm tra phiên và chế độ hoạt động */
    async function kiemTraCaBanHang() {
        if (!daDangNhap()) {
            throw new Error(
                'Phiên đăng nhập POS không hợp lệ.'
            );
        }
        /* Online: Luôn lấy trạng thái ca từ Server */
        if (laPhienOnline()) {
            return await kiemTraCaBanHangOnline();
        }
        /* Offline: Giữ nguyên nghiệp vụ hiện tại */
        if (laPhienOffline()) {
            return await kiemTraCaBanHangOffline();
        }
        throw new Error(
            'Không xác định được chế độ kiểm tra ca bán hàng.'
        );
    }
    /* 26.2. Cập nhật quyền bán hàng từ Server */
    function capNhatQuyenCaBanHang(permissions) {
        if (
            !permissions ||
            typeof permissions !== 'object'
        ) {
            throw new Error(
                'Server không trả về thông tin phân quyền bán hàng.'
            );
        }
        const danhSachQuyen = [
            [
                QUYEN.BAN_HANG,
                permissions.canSell
            ],
            [
                QUYEN.CA_BAN_HANG,
                permissions.canViewShifts
            ],
            [
                QUYEN.QUAN_LY_CA,
                permissions.canManageShifts
            ],
            [
                QUYEN.BO_SUNG_TIEN_DAU_CA,
                permissions.canSupplementInitialCash
            ],
            [
                QUYEN.HUY_TIEN_DAU_CA,
                permissions.canCancelInitialCash
            ],
            [
                QUYEN.LUU_DON_HANG,
                permissions.canHoldOrder
            ],
            [
                QUYEN.PHUC_HOI_DON_HANG,
                permissions.canRestoreHeldOrder
            ],
            [
                QUYEN.TRA_HANG,
                permissions.canReturn
            ]
        ];
        /* Kiểm tra đầy đủ dữ liệu trước khi cập nhật */
        if (
            danhSachQuyen.some(
                item => typeof item[1] !== 'boolean'
            )
        ) {
            throw new Error(
                'Thông tin phân quyền bán hàng từ Server không đầy đủ.'
            );
        }
        /* Cập nhật quyền mới nhất vào bộ nhớ phiên */
        danhSachQuyen.forEach(([maQuyen, duocCap]) => {
            if (duocCap === true) {
                trangThai.danhSachQuyen.add(maQuyen);
            } else {
                trangThai.danhSachQuyen.delete(maQuyen);
            }
        });
    }
    /* 26.3. Kiểm tra ca bán hàng Online */
    async function kiemTraCaBanHangOnline() {
        const phien = trangThai.phien;
        /* Gọi API kiểm tra ca hiện tại */
        const ketQua = await guiYeuCauAPI(
            CAU_HINH.API_CA_HIEN_TAI
        );
        /* Không sử dụng kết quả nếu phiên đã thay đổi */
        if (
            !daDangNhap() ||
            !laPhienOnline() ||
            trangThai.phien !== phien
        ) {
            throw new Error(
                'Phiên đăng nhập đã thay đổi trong quá trình kiểm tra ca.'
            );
        }
        /* Kiểm tra kết quả trả về từ Server */
        if (
            !ketQua ||
            ketQua.success !== true
        ) {
            throw new Error(
                ketQua?.message ||
                'Không thể kiểm tra ca bán hàng từ Server.'
            );
        }
        /* Cập nhật quyền từ Server */
        capNhatQuyenCaBanHang(
            ketQua.permissions
        );
        const shiftStatus = chuanHoaChuoi(
            ketQua.shiftStatus
        ).toUpperCase();
        /* 26.3.1. Tài khoản không có quyền bán hàng */
        if (
            shiftStatus === 'NO_PERMISSION' ||
            !coQuyen(QUYEN.BAN_HANG)
        ) {
            return {
                trangThai: 'KHONG_CO_QUYEN',
                caBanHang: null,
                permissions: ketQua.permissions
            };
        }
        /* 26.3.2. Máy POS chưa có ca đang mở */
        if (shiftStatus === 'NO_SHIFT') {
            if (ketQua.shift != null) {
                throw new Error(
                    'Thông tin ca bán hàng từ Server không đồng nhất.'
                );
            }
            return {
                trangThai: 'CHUA_MO_CA',
                caBanHang: null,
                permissions: ketQua.permissions
            };
        }
        /* 26.3.3. Kiểm tra trạng thái ca hợp lệ */
        if (
            shiftStatus !== 'ACTIVE_SHIFT' &&
            shiftStatus !== 'SHIFT_CONFLICT'
        ) {
            throw new Error(
                ketQua.message ||
                'Trạng thái ca bán hàng không hợp lệ.'
            );
        }
        const ca = ketQua.shift;
        if (
            !ca ||
            typeof ca !== 'object'
        ) {
            throw new Error(
                'Server không trả về thông tin ca bán hàng.'
            );
        }
        /* 26.3.4. Chuẩn hóa thông tin ca bán hàng */
        const caBanHang = {
            maCa: chuanHoaChuoi(ca.maCa),
            maNV: chuanHoaChuoi(ca.maNV),
            tenNV: chuanHoaChuoi(
                ca.hoTen || ca.maNV
            ),
            maST: chuanHoaChuoi(ca.maST),
            maPOS: chuanHoaChuoi(ca.maPOS),
            thoiGianMoCa: chuanHoaChuoi(
                ca.thoiGianMo
            ),
            trangThai: Number(ca.trangThai)
        };
        /* 26.3.5. Kiểm tra dữ liệu ca bán hàng */
        if (
            !caBanHang.maCa ||
            !caBanHang.maNV ||
            !caBanHang.thoiGianMoCa ||
            caBanHang.maST !== phien.maST ||
            caBanHang.maPOS !== phien.maPOS ||
            caBanHang.trangThai !== 1
        ) {
            throw new Error(
                'Thông tin ca bán hàng không thuộc POS hiện tại hoặc không hợp lệ.'
            );
        }
        /* 26.3.6. Ca đang mở thuộc nhân viên hiện tại */
        if (shiftStatus === 'ACTIVE_SHIFT') {
            if (caBanHang.maNV !== phien.maNV) {
                throw new Error(
                    'Thông tin nhân viên của ca bán hàng không đồng nhất.'
                );
            }
            /* Bổ sung thông tin tài chính của ca */
            Object.assign(caBanHang, {
                tienDauCa: Number(ca.tienDauCa),
                tienBoSung: Number(ca.tienBoSung),
                tongTienCap: Number(ca.tongTienCap),
                tongTienHuy: Number(ca.tongTienHuy),
                soLanBoSung: Number(ca.soLanBoSung),
                soLanHuy: Number(ca.soLanHuy)
            });
            const danhSachGiaTri = [
                caBanHang.tienDauCa,
                caBanHang.tienBoSung,
                caBanHang.tongTienCap,
                caBanHang.tongTienHuy,
                caBanHang.soLanBoSung,
                caBanHang.soLanHuy
            ];
            if (
                danhSachGiaTri.some(
                    giaTri =>
                        !Number.isFinite(giaTri) ||
                        giaTri < 0
                )
            ) {
                throw new Error(
                    'Thông tin tiền đầu ca từ Server không hợp lệ.'
                );
            }
            return {
                trangThai: 'CA_CUA_MINH',
                caBanHang,
                permissions: ketQua.permissions
            };
        }
        /* 26.3.7. Ca đang mở thuộc nhân viên khác */
        if (caBanHang.maNV === phien.maNV) {
            throw new Error(
                'Trạng thái xung đột ca bán hàng không hợp lệ.'
            );
        }
        return {
            trangThai: 'CA_NGUOI_KHAC',
            caBanHang,
            permissions: ketQua.permissions
        };
    }
    /* 26.4. Kiểm tra ca bán hàng Offline */
    /* Giữ nguyên cách kiểm tra từ IndexedDB */
    async function kiemTraCaBanHangOffline() {
        if (!coQuyen(QUYEN.BAN_HANG)) {
            throw new Error(
                'Tài khoản không có quyền bán hàng.'
            );
        }
        const phien = trangThai.phien;
        const db = layModuleIndexedDB();
        const danhSachCa = await db.layTatCa(
            'CABANHANG'
        );
        if (!Array.isArray(danhSachCa)) {
            throw new Error(
                'Không thể truy xuất dữ liệu ca bán hàng.'
            );
        }
        const danhSachCaDangMo = danhSachCa.filter(
            item =>
                chuanHoaChuoi(item.MaST) === phien.maST &&
                chuanHoaChuoi(item.MaPOS) === phien.maPOS &&
                Number(item.TrangThai) === 1
        );
        if (danhSachCaDangMo.length > 1) {
            throw new Error(
                'Máy POS đang có nhiều ca bán hàng hoạt động. Vui lòng kiểm tra dữ liệu.'
            );
        }
        /* 26.4.1. Máy POS chưa có ca bán hàng */
        if (danhSachCaDangMo.length === 0) {
            return {
                trangThai: 'CHUA_MO_CA',
                caBanHang: null
            };
        }
        const ca = danhSachCaDangMo[0];
        const danhSachNhanVien = await db.layTatCa(
            'NHANVIEN'
        );
        if (!Array.isArray(danhSachNhanVien)) {
            throw new Error(
                'Không thể truy xuất nhân viên của ca bán hàng.'
            );
        }
        const nhanVien = danhSachNhanVien.find(
            item =>
                chuanHoaChuoi(item.MaNV) ===
                chuanHoaChuoi(ca.MaNV)
        );
        const caBanHang = {
            maCa: chuanHoaChuoi(ca.MaCa),
            maNV: chuanHoaChuoi(ca.MaNV),
            tenNV: chuanHoaChuoi(
                nhanVien?.TenNV || ca.MaNV
            ),
            maST: chuanHoaChuoi(ca.MaST),
            maPOS: chuanHoaChuoi(ca.MaPOS),
            thoiGianMoCa: chuanHoaChuoi(
                ca.ThoiGianMo
            )
        };
        /* 26.4.2. Ca bán hàng thuộc nhân viên hiện tại */
        if (
            caBanHang.maNV === phien.maNV
        ) {
            return {
                trangThai: 'CA_CUA_MINH',
                caBanHang
            };
        }
        /* 26.4.3. Ca bán hàng thuộc nhân viên khác */
        return {
            trangThai: 'CA_NGUOI_KHAC',
            caBanHang
        };
    }
    /* ==========================================
       27. XÁC ĐỊNH CHẾ ĐỘ PHIÊN TỪ WINDOWS POS
       ========================================== */
    async function layCheDoPhien() {
        const ketQua = await guiYeuCauNative(
            'LAY_CHE_DO_PHIEN_POS',
            'KET_QUA_CHE_DO_PHIEN_POS'
        );
        const cheDo = chuanHoaChuoi(
            Reflect.get(
                Object(ketQua),
                'cheDo'
            )
        ).toUpperCase();
        if (
            cheDo !== 'ONLINE' &&
            cheDo !== 'OFFLINE'
        ) {
            throw new Error(
                'Không xác định được chế độ phiên đăng nhập.'
            );
        }
        return cheDo;
    }
    /* ==========================================
       28. LẤY PHIÊN BẢN ỨNG DỤNG WINDOWS POS
       ========================================== */
    async function layPhienBanUngDung() {
        try {
            const ketQua = await guiYeuCauNative(
                'LAY_PHIEN_BAN_POS',
                'KET_QUA_PHIEN_BAN_POS'
            );
            return chuanHoaChuoi(
                Reflect.get(
                    Object(ketQua),
                    'phienBan'
                )
            );
        } catch {
            return '';
        }
    }
    /* ==========================================
       29. KHỞI TẠO PHIÊN ĐĂNG NHẬP
       ========================================== */
    async function khoiTao() {
        if (
            trangThai.dangKhoiTao ||
            trangThai.dangDangXuat
        ) {
            throw new Error(
                'Phiên đăng nhập POS đang được xử lý.'
            );
        }
        trangThai.dangKhoiTao = true;
        xoaPhienTrongBoNho();
        try {
            /* 29.1. Kiểm tra thiết bị */
            layUUIDThietBi();
            /* 29.2. Khởi tạo IndexedDB */
            const db = layModuleIndexedDB();
            await db.khoiTao();
            /* 29.3. Xác định chế độ đăng nhập */
            const cheDo = await layCheDoPhien();
            /* 29.4. Lấy phiên đã được xác thực */
            const duLieuPhien = cheDo === 'ONLINE'
                ? await layPhienOnline()
                : await layPhienOffline();
            const phien = chuanHoaPhien(
                duLieuPhien
            );
            if (phien.cheDo !== cheDo) {
                throw new Error(
                    'Chế độ phiên đăng nhập không đồng nhất.'
                );
            }
            /* 29.5. Kiểm tra phạm vi dữ liệu */
            await kiemTraDuLieuDongBo(phien);
            /* 29.6. Kiểm tra thông tin nhân viên */
            await kiemTraNhanVien(phien);
            /* 29.7. Tải quyền của vai trò */
            await taiDanhSachQuyen(
                phien.maVaiTro
            );
            /* 29.8. Lấy phiên bản ứng dụng */
            phien.phienBanUngDung =
                await layPhienBanUngDung();
            /* 29.9. Hoàn tất khởi tạo phiên */
            trangThai.phien = phien;
            trangThai.daKhoiTao = true;
            /* 29.10. Cập nhật quyền bán hàng Online */
            if (phien.cheDo === 'ONLINE') {
                const ketQua = await guiYeuCauAPI(
                    CAU_HINH.API_CA_HIEN_TAI
                );
                if (
                    !ketQua ||
                    ketQua.success !== true
                ) {
                    throw new Error(
                        ketQua?.message ||
                        'Không thể xác minh quyền bán hàng từ Server.'
                    );
                }
                capNhatQuyenCaBanHang(
                    ketQua.permissions
                );
            }
            console.info(
                '[POS PhienDangNhap] Khởi tạo phiên thành công.'
            );
            return layPhien();
        } catch (loi) {
            xoaPhienTrongBoNho();
            console.error(
                '[POS PhienDangNhap] Khởi tạo phiên thất bại.',
                loi
            );
            throw loi;
        } finally {
            trangThai.dangKhoiTao = false;
        }
    }
    /* ==========================================
       30. KẾT THÚC PHIÊN ONLINE
       ========================================== */
    async function dangXuatOnline() {
        await guiYeuCauAPI(
            CAU_HINH.API_DANG_XUAT,
            'POST'
        );
        return true;
    }
    /* ==========================================
       31. KẾT THÚC PHIÊN TRONG WINDOWS POS
       ========================================== */
    async function dangXuatNative() {
        await guiYeuCauNative(
            'DANG_XUAT_PHIEN_POS',
            'KET_QUA_DANG_XUAT_PHIEN_POS'
        );
        return true;
    }
    /* ==========================================
       32. XỬ LÝ ĐĂNG XUẤT ONLINE VÀ OFFLINE
       ========================================== */
    async function dangXuat() {
        if (
            trangThai.dangDangXuat ||
            trangThai.dangKhoiTao
        ) {
            return false;
        }
        trangThai.dangDangXuat = true;
        try {
            const cheDo = trangThai.phien.cheDo ||
                await layCheDoPhien();
            if (cheDo === 'ONLINE') {
                const online = await kiemTraKetNoi();
                if (online) {
                    await dangXuatOnline();
                }
            }
            /* Windows POS chịu trách nhiệm kết thúc
               phiên Native và xóa cookie phiên POS. */
            await dangXuatNative();
            xoaPhienTrongBoNho();
            console.info(
                '[POS PhienDangNhap] Đăng xuất thành công.'
            );
            return true;
        } catch (loi) {
            xoaPhienTrongBoNho();
            console.error(
                '[POS PhienDangNhap] Đăng xuất thất bại.',
                loi
            );
            throw loi;
        } finally {
            trangThai.dangDangXuat = false;
        }
    }
    /* ==========================================
       33. PUBLIC API
       ========================================== */
    Reflect.set(
        window,
        'POSPhienDangNhap',
        Object.freeze({
            khoiTao,
            layPhien,
            daDangNhap,
            laPhienOnline,
            laPhienOffline,
            coQuyen,
            coQuyenManHinh,
            layDanhSachQuyen,
            kiemTraKetNoi,
            kiemTraCaBanHang,
            dangXuat
        })
    );
})();