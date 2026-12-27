(function () {
    'use strict';
    /* ==========================================
       1. KHAI BÁO CẤU HÌNH
       ========================================== */
    const CAU_HINH = Object.freeze({
        KHOA_SIDEBAR: 'MiniMart.POS.SidebarCollapsed',
        MAN_HINH_DANG_NHAP: '/POSClient/Login'
    });
    const TRANG_THAI_CA = Object.freeze({
        CHUA_XAC_DINH: 'CHUA_XAC_DINH',
        KHONG_CO_QUYEN: 'KHONG_CO_QUYEN',
        CHUA_MO_CA: 'CHUA_MO_CA',
        CA_CUA_MINH: 'CA_CUA_MINH',
        CA_NGUOI_KHAC: 'CA_NGUOI_KHAC'
    });
    /* ==========================================
       2. KHAI BÁO DANH SÁCH MÀN HÌNH
       ========================================== */
    const DANH_SACH_MAN_HINH = Object.freeze([
        {
            id: 'menuDoanhThu',
            manHinh: 'doanh-thu',
            tieuDe: 'Doanh Thu Bán Hàng',
            moTa: 'Theo dõi doanh thu bán hàng trên máy POS.'
        },
        {
            id: 'menuMoCa',
            manHinh: 'mo-ca',
            tieuDe: 'Mở Ca Bán Hàng',
            moTa: 'Khởi tạo ca bán hàng mới trên máy POS.'
        },
        {
            id: 'menuMoCa',
            manHinh: 'ban-hang',
            tieuDe: 'Bán Hàng',
            moTa: 'Thực hiện nghiệp vụ bán hàng trên máy POS.'
        },
        {
            id: 'menuTienDauCa',
            manHinh: 'tien-dau-ca',
            tieuDe: 'Quản Lý Tiền Đầu Ca',
            moTa: 'Quản lý số tiền mặt đầu ca bán hàng.'
        },
        {
            id: 'menuCaBanHang',
            manHinh: 'ca-ban-hang',
            tieuDe: 'Ca Bán Hàng',
            moTa: 'Tra cứu và quản lý danh sách ca bán hàng.'
        },
        {
            id: 'menuDonHang',
            manHinh: 'don-hang',
            tieuDe: 'Đơn Hàng',
            moTa: 'Tra cứu và quản lý đơn hàng bán tại POS.'
        },
        {
            id: 'menuTraHang',
            manHinh: 'tra-hang',
            tieuDe: 'Phiếu Trả Hàng',
            moTa: 'Tra cứu và quản lý phiếu trả hàng.'
        },
        {
            id: 'menuDonHangLuuTam',
            manHinh: 'don-hang-luu-tam',
            tieuDe: 'Đơn Hàng Lưu Tạm',
            moTa: 'Quản lý các đơn hàng chưa hoàn tất thanh toán.'
        },
        {
            id: 'menuQuanLyDuLieu',
            manHinh: 'quan-ly-du-lieu',
            tieuDe: 'Quản Lý Dữ Liệu',
            moTa: 'Quản lý dữ liệu được lưu trữ trên máy POS.'
        },
        {
            id: 'menuCauHinhPOS',
            manHinh: 'cau-hinh-pos',
            tieuDe: 'Cấu Hình POS',
            moTa: 'Quản lý thông tin cấu hình máy POS.'
        }
    ]);
    /* ==========================================
       3. QUẢN LÝ TRẠNG THÁI MÀN HÌNH
       ========================================== */
    const trangThai = {
        phienDangNhap: null,
        manHinhHienTai: null,
        trangThaiCa: TRANG_THAI_CA.CHUA_XAC_DINH,
        caBanHang: null,
        permissions: null,
        dangKiemTraCa: false,
        dangKhoiTao: false,
        daDangKySuKien: false,
        dangDangXuat: false,
        dangTheoDoiKetNoi: false,
        trangThaiKetNoi: 'checking',
        khoaNghiepVu: true,
        modalTaiKhoan: null,
        modalDangXuat: null
    };
    /* ==========================================
       4. KHAI BÁO CÁC HTML ELEMENT
       ========================================== */
    function layPhanTu(id = '') {
        const phanTu = document.getElementById(id);
        if (!(phanTu instanceof HTMLElement)) {
            throw new Error(`Không tìm thấy phần tử HTML: ${id}`);
        }
        return phanTu;
    }
    function layInput(id = '') {
        const phanTu = document.getElementById(id);
        if (!(phanTu instanceof HTMLInputElement)) {
            throw new Error(`Không tìm thấy trường nhập liệu: ${id}`);
        }
        return phanTu;
    }
    function laySVG(id = '') {
        const phanTu = document.getElementById(id);
        if (!(phanTu instanceof SVGElement)) {
            throw new Error(`Không tìm thấy phần tử SVG: ${id}`);
        }
        return phanTu;
    }
    const giaoDien = {
        posApp: layPhanTu('posApp'),
        posSidebar: layPhanTu('posSidebar'),
        posSidebarMenu: layPhanTu('posSidebarMenu'),
        btnToggleSidebar: layPhanTu('btnToggleSidebar'),
        txtTenST: layPhanTu('txtTenST'),
        txtMaPOS: layPhanTu('txtMaPOS'),
        posConnection: layPhanTu('posConnection'),
        txtConnectionStatus: layPhanTu('txtConnectionStatus'),
        posAccount: layPhanTu('posAccount'),
        btnAccount: layPhanTu('btnAccount'),
        accountDropdown: layPhanTu('accountDropdown'),
        txtTenNV: layPhanTu('txtTenNV'),
        txtTenVaiTro: layPhanTu('txtTenVaiTro'),
        btnThongTinTaiKhoan: layPhanTu('btnThongTinTaiKhoan'),
        btnDangXuat: layPhanTu('btnDangXuat'),
        txtAppVersion: layPhanTu('txtAppVersion'),
        menuMoCa: layPhanTu('menuMoCa'),
        txtMenuMoCa: layPhanTu('txtMenuMoCa'),
        iconMenuMoCa: laySVG('iconMenuMoCa'),
        menuCaBanHang: layPhanTu('menuCaBanHang'),
        menuTienDauCa: layPhanTu('menuTienDauCa'),
        posContentHeader: layPhanTu('posContentHeader'),
        txtContentTitle: layPhanTu('txtContentTitle'),
        txtContentDescription: layPhanTu('txtContentDescription'),
        posContentActions: layPhanTu('posContentActions'),
        posContentBody: layPhanTu('posContentBody'),
        screenWelcome: layPhanTu('screenWelcome'),
        txtWelcomeMessage: layPhanTu('txtWelcomeMessage'),
        screenKhongCoQuyen: layPhanTu('screenKhongCoQuyen'),
        screenCaNguoiKhac: layPhanTu('screenCaNguoiKhac'),
        screenNghiepVu: layPhanTu('screenNghiepVu'),
        txtMaCaNguoiKhac: layPhanTu('txtMaCaNguoiKhac'),
        txtTenNVCaNguoiKhac: layPhanTu('txtTenNVCaNguoiKhac'),
        txtThoiGianMoCaNguoiKhac: layPhanTu('txtThoiGianMoCaNguoiKhac'),
        btnDangXuatKhongCoQuyen: layPhanTu('btnDangXuatKhongCoQuyen'),
        btnDangXuatCaNguoiKhac: layPhanTu('btnDangXuatCaNguoiKhac'),
        posLoadingOverlay: layPhanTu('posLoadingOverlay'),
        txtLoadingMessage: layPhanTu('txtLoadingMessage'),
        posStartupError: layPhanTu('posStartupError'),
        txtStartupError: layPhanTu('txtStartupError'),
        btnThuLaiKhoiTao: layPhanTu('btnThuLaiKhoiTao'),
        btnDangXuatKhoiTao: layPhanTu('btnDangXuatKhoiTao'),
        modalThongTinTaiKhoan: layPhanTu('modalThongTinTaiKhoan'),
        txtThongTinMaNV: layInput('txtThongTinMaNV'),
        txtThongTinTenNV: layInput('txtThongTinTenNV'),
        txtThongTinTenDN: layInput('txtThongTinTenDN'),
        txtThongTinVaiTro: layInput('txtThongTinVaiTro'),
        txtThongTinSieuThi: layInput('txtThongTinSieuThi'),
        txtThongTinPOS: layInput('txtThongTinPOS'),
        modalDangXuat: layPhanTu('modalDangXuat'),
        txtCanhBaoDangXuat: layPhanTu('txtCanhBaoDangXuat'),
        btnXacNhanDangXuat: layPhanTu('btnXacNhanDangXuat')
    };
    /* ==========================================
       5. HÀM TIỆN ÍCH DÙNG CHUNG
       ========================================== */
    function chuanHoaChuoi(giaTri = '', macDinh = '---') {
        const noiDung = String(giaTri ?? '').trim();
        return noiDung || macDinh;
    }
    function hienThiPhanTu(phanTu = giaoDien.posApp) {
        phanTu.hidden = false;
    }
    function anPhanTu(phanTu = giaoDien.posApp) {
        phanTu.hidden = true;
    }
    function ganNoiDung(phanTu = giaoDien.txtContentTitle, noiDung = '') {
        phanTu.textContent = noiDung;
    }
    function dinhDangThoiGian(giaTri = '') {
        if (!giaTri) {
            return '---';
        }
        const ngayGio = new Date(giaTri);
        if (Number.isNaN(ngayGio.getTime())) {
            return '---';
        }
        return ngayGio.toLocaleString('vi-VN', {
            timeZone: 'Asia/Ho_Chi_Minh',
            hour12: false,
            day: '2-digit',
            month: '2-digit',
            year: 'numeric',
            hour: '2-digit',
            minute: '2-digit',
            second: '2-digit'
        });
    }
    function layThongBaoLoi(loi = new Error()) {
        if (loi instanceof Error && loi.message) {
            return loi.message;
        }
        return 'Đã xảy ra lỗi không xác định.';
    }
    /* 5.1. Định dạng mã và tên POS */
    function dinhDangTenPOS(maPOS = '', tenPOS = '') {
        const ma = chuanHoaChuoi(maPOS);
        const ten = chuanHoaChuoi(tenPOS, '');
        if (!ten || ten === '---' || ten === ma) {
            return ma;
        }
        return `${ma} - [${ten}]`;
    }
    /* 5.2. Kiểm tra phiên đăng nhập Online */
    function laPhienOnline() {
        return trangThai.phienDangNhap?.cheDo === 'ONLINE';
    }
    /* 5.3. Kiểm tra ca bán hàng của nhân viên hiện tại */
    function coCaCuaMinh() {
        return (
            trangThai.trangThaiCa === TRANG_THAI_CA.CA_CUA_MINH &&
            trangThai.caBanHang !== null &&
            trangThai.caBanHang.maNV === trangThai.phienDangNhap?.maNV
        );
    }
    /* 5.4. Xóa trạng thái ca bán hàng */
    function xoaTrangThaiCa() {
        trangThai.trangThaiCa = TRANG_THAI_CA.CHUA_XAC_DINH;
        trangThai.caBanHang = null;
        trangThai.permissions = null;
    }
    /* ==========================================
       6. QUẢN LÝ LOADING OVERLAY
       ========================================== */
    function hienThiLoading(thongBao = 'Đang xử lý...') {
        ganNoiDung(giaoDien.txtLoadingMessage, thongBao);
        hienThiPhanTu(giaoDien.posLoadingOverlay);
    }
    function anLoading() {
        anPhanTu(giaoDien.posLoadingOverlay);
    }
    /* ==========================================
       7. QUẢN LÝ LỖI KHỞI TẠO
       ========================================== */
    function hienThiLoiKhoiTao(
        thongBao = 'Không thể khởi tạo màn hình POS.'
    ) {
        trangThai.khoaNghiepVu = true;
        xoaTrangThaiCa();
        dungTheoDoiKetNoi();
        anTatCaMenu();
        dongDropdownTaiKhoan();
        anLoading();
        anPhanTu(giaoDien.posApp);
        ganNoiDung(giaoDien.txtStartupError, thongBao);
        hienThiPhanTu(giaoDien.posStartupError);
    }
    function anLoiKhoiTao() {
        anPhanTu(giaoDien.posStartupError);
    }
    /* ==========================================
       8. QUẢN LÝ SIDEBAR
       ========================================== */
    function capNhatSidebar(thuGon = false) {
        giaoDien.posApp.classList.toggle(
            'is-sidebar-collapsed',
            thuGon
        );
        giaoDien.btnToggleSidebar.setAttribute(
            'aria-expanded',
            String(!thuGon)
        );
        const noiDung = thuGon
            ? 'Mở rộng menu'
            : 'Thu gọn menu';
        giaoDien.btnToggleSidebar.title = noiDung;
        giaoDien.btnToggleSidebar.setAttribute(
            'aria-label',
            noiDung
        );
    }
    function luuTrangThaiSidebar(thuGon = false) {
        try {
            localStorage.setItem(
                CAU_HINH.KHOA_SIDEBAR,
                thuGon ? '1' : '0'
            );
        } catch (loi) {
            console.warn(
                '[POS MainScreen] Không thể lưu trạng thái Sidebar.',
                loi
            );
        }
    }
    function khoiPhucSidebar() {
        try {
            const thuGon = localStorage.getItem(
                CAU_HINH.KHOA_SIDEBAR
            ) === '1';
            capNhatSidebar(thuGon);
        } catch {
            capNhatSidebar(false);
        }
    }
    function chuyenTrangThaiSidebar() {
        const dangThuGon = giaoDien.posApp.classList.contains(
            'is-sidebar-collapsed'
        );
        const thuGon = !dangThuGon;
        capNhatSidebar(thuGon);
        luuTrangThaiSidebar(thuGon);
    }
    /* ==========================================
       9. QUẢN LÝ DROPDOWN TÀI KHOẢN
       ========================================== */
    function moDropdownTaiKhoan() {
        hienThiPhanTu(giaoDien.accountDropdown);
        giaoDien.btnAccount.setAttribute(
            'aria-expanded',
            'true'
        );
    }
    function dongDropdownTaiKhoan() {
        anPhanTu(giaoDien.accountDropdown);
        giaoDien.btnAccount.setAttribute(
            'aria-expanded',
            'false'
        );
    }
    function chuyenTrangThaiDropdown() {
        if (giaoDien.accountDropdown.hidden) {
            moDropdownTaiKhoan();
        } else {
            dongDropdownTaiKhoan();
        }
    }
    /* ==========================================
       10. KHỞI TẠO BOOTSTRAP MODAL
       ========================================== */
    function khoiTaoModal() {
        const bootstrapAPI = Reflect.get(window, 'bootstrap');
        if (!bootstrapAPI || !bootstrapAPI.Modal) {
            throw new Error(
                'Không thể khởi tạo Bootstrap Modal.'
            );
        }
        trangThai.modalTaiKhoan =
            bootstrapAPI.Modal.getOrCreateInstance(
                giaoDien.modalThongTinTaiKhoan
            );
        trangThai.modalDangXuat =
            bootstrapAPI.Modal.getOrCreateInstance(
                giaoDien.modalDangXuat
            );
    }
    /* ==========================================
       11. TRUY XUẤT CÁC MODULE POS
       ========================================== */
    /* 11.1. Module quản lý phiên đăng nhập */
    function layModulePhienDangNhap() {
        const module = Reflect.get(
            window,
            'POSPhienDangNhap'
        );
        if (!module) {
            throw new Error(
                'Không tìm thấy module quản lý phiên đăng nhập POS.'
            );
        }
        return module;
    }
    /* 11.2. Module giám sát kết nối */
    function layModuleKetNoi() {
        const module = Reflect.get(
            window,
            'POSKetNoi'
        );
        if (
            !module ||
            typeof module.batDau !== 'function' ||
            typeof module.dung !== 'function' ||
            typeof module.kiemTra !== 'function' ||
            typeof module.layTrangThai !== 'function'
        ) {
            throw new Error(
                'Module giám sát kết nối POS chưa sẵn sàng.'
            );
        }
        return module;
    }
    /* ==========================================
       12. HIỂN THỊ THÔNG TIN PHIÊN ĐĂNG NHẬP
       ========================================== */
    function hienThiThongTinPhien() {
        const phien = trangThai.phienDangNhap;
        if (!phien) {
            throw new Error(
                'Không có thông tin phiên đăng nhập POS.'
            );
        }
        /* 12.1. Hiển thị tên siêu thị */
        ganNoiDung(
            giaoDien.txtTenST,
            chuanHoaChuoi(phien.tenST)
        );
        /* 12.2. Hiển thị mã POS và tên POS */
        const thongTinPOS = dinhDangTenPOS(
            phien.maPOS,
            phien.tenPOS
        );
        ganNoiDung(
            giaoDien.txtMaPOS,
            thongTinPOS
        );
        /* 12.3. Hiển thị tên nhân viên */
        ganNoiDung(
            giaoDien.txtTenNV,
            chuanHoaChuoi(phien.tenNV)
        );
        /* 12.4. Hiển thị vai trò */
        ganNoiDung(
            giaoDien.txtTenVaiTro,
            chuanHoaChuoi(phien.tenVaiTro)
        );
        /* 12.5. Hiển thị Tooltip */
        giaoDien.txtTenST.title =
            chuanHoaChuoi(phien.tenST);
        giaoDien.txtMaPOS.title =
            thongTinPOS;
        giaoDien.txtTenNV.title =
            chuanHoaChuoi(phien.tenNV);
        giaoDien.txtTenVaiTro.title =
            chuanHoaChuoi(phien.tenVaiTro);
    }
    /* ==========================================
       13. HIỂN THỊ PHIÊN BẢN ỨNG DỤNG
       ========================================== */
    function capNhatPhienBan(phienBan = '') {
        ganNoiDung(
            giaoDien.txtAppVersion,
            `Version: ${chuanHoaChuoi(phienBan)}`
        );
    }
    /* ==========================================
       14. POPUP THÔNG TIN TÀI KHOẢN
       ========================================== */
    function hienThiThongTinTaiKhoan() {
        const phien = trangThai.phienDangNhap;
        if (!phien) {
            return;
        }
        dongDropdownTaiKhoan();
        giaoDien.txtThongTinMaNV.value =
            chuanHoaChuoi(phien.maNV);
        giaoDien.txtThongTinTenNV.value =
            chuanHoaChuoi(phien.tenNV);
        giaoDien.txtThongTinTenDN.value =
            chuanHoaChuoi(phien.tenDN);
        giaoDien.txtThongTinVaiTro.value =
            chuanHoaChuoi(phien.tenVaiTro);
        giaoDien.txtThongTinSieuThi.value =
            chuanHoaChuoi(phien.tenST);
        giaoDien.txtThongTinPOS.value =
            dinhDangTenPOS(
                phien.maPOS,
                phien.tenPOS
            );
        trangThai.modalTaiKhoan?.show();
    }
    /* ==========================================
       15. HIỂN THỊ TRẠNG THÁI KẾT NỐI
       ========================================== */
    /* 15.1. Chuẩn hóa trạng thái kết nối */
    function chuanHoaTrangThaiKetNoi(ketNoi = 'checking') {
        const giaTri = String(
            ketNoi ?? ''
        ).trim().toUpperCase();
        switch (giaTri) {
            case 'ONLINE':
                return 'online';
            case 'OFFLINE':
                return 'offline';
            case 'DANGKETNOI':
            case 'CHECKING':
            default:
                return 'checking';
        }
    }
    /* 15.2. Hiển thị duy nhất icon tương ứng */
    function capNhatIconKetNoi(ketNoi = 'checking') {
        const danhSachIcon = [
            {
                selector: '.pos-connection-online',
                trangThai: 'online'
            },
            {
                selector: '.pos-connection-offline',
                trangThai: 'offline'
            },
            {
                selector: '.pos-connection-checking',
                trangThai: 'checking'
            }
        ];
        danhSachIcon.forEach((item) => {
            const danhSachPhanTu =
                giaoDien.posConnection.querySelectorAll(
                    item.selector
                );
            danhSachPhanTu.forEach((phanTu) => {
                if (
                    !(phanTu instanceof HTMLElement) &&
                    !(phanTu instanceof SVGElement)
                ) {
                    return;
                }
                const hienThi =
                    item.trangThai === ketNoi;
                /* Ẩn hoặc hiện icon trực tiếp trên HTML */
                phanTu.toggleAttribute(
                    'hidden',
                    !hienThi
                );
                /* Đảm bảo CSS cũ không hiển thị sai icon */
                phanTu.style.setProperty(
                    'display',
                    hienThi ? 'block' : 'none',
                    'important'
                );
                /* Icon chỉ dùng để minh họa trạng thái */
                phanTu.setAttribute(
                    'aria-hidden',
                    'true'
                );
            });
        });
    }
    /* 15.3. Cập nhật giao diện trạng thái kết nối */
    function capNhatTrangThaiKetNoi(ketNoi = 'checking') {
        const trangThaiMoi =
            chuanHoaTrangThaiKetNoi(ketNoi);
        trangThai.trangThaiKetNoi =
            trangThaiMoi;
        /* Xóa toàn bộ trạng thái kết nối cũ */
        giaoDien.posConnection.classList.remove(
            'is-online',
            'is-offline',
            'is-checking'
        );
        /* Cập nhật thuộc tính trạng thái */
        giaoDien.posConnection.setAttribute(
            'data-trang-thai',
            trangThaiMoi
        );
        giaoDien.posConnection.setAttribute(
            'role',
            'status'
        );
        giaoDien.posConnection.setAttribute(
            'aria-live',
            'polite'
        );
        /* Cập nhật nội dung và màu sắc trạng thái */
        switch (trangThaiMoi) {
            case 'online':
                giaoDien.posConnection.classList.add(
                    'is-online'
                );
                ganNoiDung(
                    giaoDien.txtConnectionStatus,
                    'Trực Tuyến'
                );
                giaoDien.posConnection.title =
                    'Đã kết nối với máy chủ.';
                break;
            case 'offline':
                giaoDien.posConnection.classList.add(
                    'is-offline'
                );
                ganNoiDung(
                    giaoDien.txtConnectionStatus,
                    'Ngoại Tuyến'
                );
                giaoDien.posConnection.title =
                    'Không thể kết nối với máy chủ.';
                break;
            default:
                giaoDien.posConnection.classList.add(
                    'is-checking'
                );
                ganNoiDung(
                    giaoDien.txtConnectionStatus,
                    'Đang kết nối...'
                );
                giaoDien.posConnection.title =
                    'Đang kiểm tra kết nối máy chủ.';
                break;
        }
        /* Chỉ hiển thị một icon tại một thời điểm */
        capNhatIconKetNoi(trangThaiMoi);
    }
    /* ==========================================
       16. KIỂM TRA KẾT NỐI MÁY CHỦ
       ========================================== */
    async function kiemTraKetNoi() {
        if (
            trangThai.dangDangXuat ||
            !trangThai.phienDangNhap ||
            !trangThai.dangTheoDoiKetNoi
        ) {
            return;
        }
        try {
            /* Sử dụng module giám sát kết nối dùng chung */
            const module = layModuleKetNoi();
            /* KetNoi.js tự quản lý request trùng lặp */
            await module.kiemTra();
            /* Không cập nhật giao diện nếu đã dừng giám sát */
            if (
                trangThai.dangDangXuat ||
                !trangThai.dangTheoDoiKetNoi ||
                !trangThai.phienDangNhap
            ) {
                return;
            }
            /* Đọc trạng thái mới nhất từ KetNoi.js */
            capNhatTrangThaiKetNoi(
                module.layTrangThai()
            );
        } catch (loi) {
            console.warn(
                '[POS MainScreen] Kiểm tra kết nối thất bại.',
                loi
            );
            if (
                trangThai.dangTheoDoiKetNoi &&
                !trangThai.dangDangXuat
            ) {
                capNhatTrangThaiKetNoi(
                    'offline'
                );
            }
        }
    }
    /* ==========================================
       17. THEO DÕI KẾT NỐI ĐỊNH KỲ
       ========================================== */
    /* 17.1. Bắt đầu giám sát kết nối */
    function batDauTheoDoiKetNoi() {
        if (
            trangThai.dangTheoDoiKetNoi ||
            trangThai.dangDangXuat ||
            !trangThai.phienDangNhap
        ) {
            return;
        }
        const module = layModuleKetNoi();
        trangThai.dangTheoDoiKetNoi = true;
        try {
            /* Hiển thị trạng thái kiểm tra ban đầu */
            capNhatTrangThaiKetNoi(
                'checking'
            );
            /* KetNoi.js tự kiểm tra mỗi 10 giây */
            module.batDau();
            /* Đồng bộ trạng thái hiện tại của module */
            capNhatTrangThaiKetNoi(
                module.layTrangThai()
            );
        } catch (loi) {
            trangThai.dangTheoDoiKetNoi = false;
            module.dung();
            throw loi;
        }
    }
    /* 17.2. Dừng giám sát kết nối */
    function dungTheoDoiKetNoi() {
        trangThai.dangTheoDoiKetNoi = false;
        const module = Reflect.get(
            window,
            'POSKetNoi'
        );
        if (
            module &&
            typeof module.dung === 'function'
        ) {
            module.dung();
        }
    }
    /* ==========================================
       18. QUẢN LÝ HIỂN THỊ MENU
       ========================================== */
    /* 18.1. Ẩn toàn bộ menu */
    function anTatCaMenu() {
        const danhSachMenu =
            giaoDien.posSidebarMenu.querySelectorAll(
                '.pos-menu-link'
            );
        danhSachMenu.forEach((menu) => {
            menu.hidden = true;
        });
    }
    /* 18.2. Kiểm tra quyền xem ca bán hàng */
    function coQuyenXemCaBanHang() {
        if (!trangThai.phienDangNhap) {
            return false;
        }
        const module = layModulePhienDangNhap();
        return (
            kiemTraQuyenBanHang() &&
            module.coQuyen('POS_BH_CABANHANG') === true
        );
    }
    /* 18.3. Kiểm tra quyền quản lý ca bán hàng */
    function coQuyenQuanLyCaBanHang() {
        if (!coQuyenXemCaBanHang()) {
            return false;
        }
        const module = layModulePhienDangNhap();
        return module.coQuyen(
            'POS_BH_QUANLYCA'
        ) === true;
    }
    /* 18.4. Kiểm tra điều kiện mở ca */
    function coTheMoCa() {
        return (
            trangThai.phienDangNhap !== null &&
            !trangThai.khoaNghiepVu &&
            !trangThai.dangDangXuat &&
            !trangThai.dangKiemTraCa &&
            kiemTraQuyenBanHang() &&
            trangThai.trangThaiCa ===
            TRANG_THAI_CA.CHUA_MO_CA
        );
    }
    /* 18.5. Kiểm tra điều kiện bán hàng */
    function coTheBanHang() {
        return (
            trangThai.phienDangNhap !== null &&
            !trangThai.khoaNghiepVu &&
            !trangThai.dangDangXuat &&
            !trangThai.dangKiemTraCa &&
            kiemTraQuyenBanHang() &&
            coCaCuaMinh()
        );
    }
    /* 18.6. Cập nhật nội dung nút nghiệp vụ chính */
    function capNhatNutNghiepVuChinh() {
        const menu = giaoDien.menuMoCa;
        let noiDung = 'MỞ CA BÁN HÀNG';
        let manHinh = 'mo-ca';
        let hanhDong = 'open-shift';
        let icon = '#icon-open-shift';
        let hienThi = false;
        /* Chưa có ca bán hàng */
        if (coTheMoCa()) {
            hienThi = true;
        }
        /* Đang có ca bán hàng của nhân viên hiện tại */
        else if (coTheBanHang()) {
            noiDung = 'BÁN HÀNG';
            manHinh = 'ban-hang';
            hanhDong = 'sales';
            icon = '#icon-sales';
            hienThi = true;
        }
        /* Cập nhật nội dung */
        ganNoiDung(
            giaoDien.txtMenuMoCa,
            noiDung
        );
        /* Cập nhật icon */
        giaoDien.iconMenuMoCa.setAttribute(
            'href',
            icon
        );
        /* Cập nhật chức năng của menu */
        menu.setAttribute(
            'data-screen',
            manHinh
        );
        menu.setAttribute(
            'data-shift-action',
            hanhDong
        );
        /* Cập nhật Tooltip */
        menu.title = noiDung;
        menu.setAttribute(
            'aria-label',
            noiDung
        );
        /* Xóa trạng thái Active cũ nếu chức năng thay đổi */
        if (trangThai.manHinhHienTai !== manHinh) {
            menu.classList.remove('is-active');
            menu.removeAttribute('aria-current');
        }
        /* Ẩn nút nếu không đủ điều kiện */
        menu.hidden = !hienThi;
    }
    /* 18.7. Kiểm tra quyền truy cập màn hình */
    function coQuyenTruyCapManHinh(tenManHinh = '') {
        if (
            !trangThai.phienDangNhap ||
            trangThai.dangDangXuat ||
            trangThai.dangKiemTraCa
        ) {
            return false;
        }
        const module = layModulePhienDangNhap();
        if (
            typeof module.coQuyenManHinh !== 'function'
        ) {
            return false;
        }
        /* Danh sách ca không yêu cầu đang có ca của mình */
        if (tenManHinh === 'ca-ban-hang') {
            if (
                trangThai.trangThaiCa ===
                TRANG_THAI_CA.CHUA_XAC_DINH ||
                trangThai.trangThaiCa ===
                TRANG_THAI_CA.KHONG_CO_QUYEN
            ) {
                return false;
            }
            return coQuyenXemCaBanHang();
        }
        /* Các chức năng còn lại bị khóa khi có ca người khác */
        if (trangThai.khoaNghiepVu) {
            return false;
        }
        /* Mở ca bán hàng */
        if (tenManHinh === 'mo-ca') {
            return coTheMoCa();
        }
        /* Bán hàng */
        if (tenManHinh === 'ban-hang') {
            return coTheBanHang();
        }
        /* Tiền đầu ca yêu cầu có ca của mình */
        if (tenManHinh === 'tien-dau-ca') {
            return (
                coCaCuaMinh() &&
                coQuyenXemCaBanHang()
            );
        }
        /* Các chức năng hiện có */
        return module.coQuyenManHinh(
            tenManHinh
        ) === true;
    }
    /* 18.8. Cập nhật menu theo phiên và trạng thái ca */
    function capNhatMenuTheoPhien() {
        anTatCaMenu();
        if (
            !trangThai.phienDangNhap ||
            trangThai.dangDangXuat ||
            trangThai.dangKiemTraCa
        ) {
            return;
        }
        const module = layModulePhienDangNhap();
        if (
            typeof module.coQuyenManHinh !== 'function'
        ) {
            throw new Error(
                'Module phân quyền menu chưa sẵn sàng.'
            );
        }
        /* Cập nhật các menu nghiệp vụ thông thường */
        DANH_SACH_MAN_HINH.forEach((item) => {
            /* Nút Mở Ca và Bán Hàng được xử lý riêng */
            if (item.id === 'menuMoCa') {
                return;
            }
            const menu = layPhanTu(item.id);
            menu.hidden = !coQuyenTruyCapManHinh(
                item.manHinh
            );
        });
        /* Cập nhật nút MỞ CA BÁN HÀNG hoặc BÁN HÀNG */
        capNhatNutNghiepVuChinh();
    }
    /* ==========================================
       19. QUẢN LÝ MENU ĐANG ĐƯỢC CHỌN
       ========================================== */
    function xoaMenuDangChon() {
        const danhSachMenu =
            giaoDien.posSidebarMenu.querySelectorAll(
                '.pos-menu-link'
            );
        danhSachMenu.forEach((menu) => {
            menu.classList.remove('is-active');
            menu.removeAttribute('aria-current');
        });
    }
    function capNhatMenuDangChon(tenManHinh = '') {
        xoaMenuDangChon();
        const danhSachMenu =
            giaoDien.posSidebarMenu.querySelectorAll(
                '[data-screen]'
            );
        danhSachMenu.forEach((menu) => {
            if (
                !menu.hidden &&
                menu.getAttribute('data-screen') ===
                tenManHinh
            ) {
                menu.classList.add('is-active');
                menu.setAttribute(
                    'aria-current',
                    'page'
                );
            }
        });
    }
    /* ==========================================
       20. ẨN TOÀN BỘ MÀN HÌNH NỘI DUNG
       ========================================== */
    function anTatCaManHinh() {
        anPhanTu(giaoDien.screenWelcome);
        anPhanTu(giaoDien.screenKhongCoQuyen);
        anPhanTu(giaoDien.screenCaNguoiKhac);
        anPhanTu(giaoDien.screenNghiepVu);
        anPhanTu(giaoDien.posContentHeader);
        giaoDien.posContentActions.replaceChildren();
        giaoDien.screenNghiepVu.replaceChildren();
        xoaMenuDangChon();
        trangThai.manHinhHienTai = null;
    }
    /* ==========================================
       21. HIỂN THỊ MÀN HÌNH CHÀO MỪNG
       ========================================== */
    function hienThiManHinhChaoMung() {
        anTatCaManHinh();
        /* 21.1. Lấy tên nhân viên từ phiên đăng nhập */
        const tenNV = chuanHoaChuoi(
            trangThai.phienDangNhap?.tenNV,
            'nhân viên'
        );
        /* 21.2. Tạo phần tử in đậm tên nhân viên */
        const tenNhanVien = document.createElement('strong');
        tenNhanVien.textContent = tenNV;
        tenNhanVien.style.fontWeight = '700';
        /* 21.3. Hiển thị lời chào an toàn */
        giaoDien.txtWelcomeMessage.replaceChildren(
            document.createTextNode('Xin chào '),
            tenNhanVien,
            document.createTextNode(
                '! Vui lòng chọn chức năng để bắt đầu.'
            )
        );
        /* 21.4. Hiển thị màn hình chào mừng */
        hienThiPhanTu(giaoDien.screenWelcome);
        trangThai.manHinhHienTai = 'welcome';
    }
    /* ==========================================
       22. HIỂN THỊ MÀN HÌNH KHÔNG CÓ QUYỀN
       ========================================== */
    function hienThiKhongCoQuyen() {
        trangThai.khoaNghiepVu = true;
        trangThai.trangThaiCa =
            TRANG_THAI_CA.KHONG_CO_QUYEN;
        trangThai.caBanHang = null;
        anTatCaMenu();
        anTatCaManHinh();
        hienThiPhanTu(
            giaoDien.screenKhongCoQuyen
        );
        trangThai.manHinhHienTai =
            'khong-co-quyen';
    }
    /* ==========================================
       23. HIỂN THỊ CA BÁN HÀNG CỦA NGƯỜI KHÁC
       ========================================== */
    function hienThiCaNguoiKhac(
        caBanHang = {
            maCa: '',
            tenNV: '',
            thoiGianMoCa: ''
        }
    ) {
        /* Khóa nghiệp vụ bán hàng */
        trangThai.khoaNghiepVu = true;
        trangThai.trangThaiCa =
            TRANG_THAI_CA.CA_NGUOI_KHAC;
        trangThai.caBanHang = caBanHang;
        anTatCaMenu();
        anTatCaManHinh();
        /* Hiển thị thông tin ca đang hoạt động */
        ganNoiDung(
            giaoDien.txtMaCaNguoiKhac,
            chuanHoaChuoi(caBanHang.maCa)
        );
        ganNoiDung(
            giaoDien.txtTenNVCaNguoiKhac,
            chuanHoaChuoi(caBanHang.tenNV)
        );
        ganNoiDung(
            giaoDien.txtThoiGianMoCaNguoiKhac,
            dinhDangThoiGian(
                caBanHang.thoiGianMoCa
            )
        );
        hienThiPhanTu(
            giaoDien.screenCaNguoiKhac
        );
        trangThai.manHinhHienTai =
            'ca-nguoi-khac';
        /* Vẫn cho phép truy cập danh sách ca nếu có quyền */
        capNhatMenuTheoPhien();
    }
    /* ==========================================
       24. HIỂN THỊ TIÊU ĐỀ CHỨC NĂNG
       ========================================== */
    function hienThiTieuDe(tieuDe = '', moTa = '') {
        ganNoiDung(
            giaoDien.txtContentTitle,
            tieuDe
        );
        ganNoiDung(
            giaoDien.txtContentDescription,
            moTa
        );
        giaoDien.txtContentDescription.hidden =
            !moTa;
        hienThiPhanTu(
            giaoDien.posContentHeader
        );
    }
    /* ==========================================
       25. HIỂN THỊ CHỨC NĂNG CHƯA TRIỂN KHAI
       ========================================== */
    function hienThiChucNangChoPhatTrien(tieuDe = '') {
        const panel = document.createElement('div');
        panel.className = 'pos-content-panel';
        const heading = document.createElement('h4');
        heading.className = 'text-success fw-bold mb-3';
        heading.textContent = tieuDe;
        const thongBao = document.createElement('p');
        thongBao.className = 'text-secondary mb-0';
        thongBao.textContent =
            'Chức năng này chưa được triển khai.';
        panel.append(
            heading,
            thongBao
        );
        giaoDien.screenNghiepVu.replaceChildren(
            panel
        );
    }
    /* ==========================================
       26. ĐIỀU HƯỚNG MÀN HÌNH NGHIỆP VỤ
       ========================================== */
    /* 26.1. Xử lý yêu cầu mở ca bán hàng */
    function moPopupMoCa() {
        if (
            !coTheMoCa() ||
            trangThai.dangKhoiTao
        ) {
            return false;
        }
        /* Popup mở ca sẽ được triển khai tại Step 10.07 */
        const modalMoCa =
            document.getElementById('modalMoCa');
        const bootstrapAPI =
            Reflect.get(window, 'bootstrap');
        if (
            modalMoCa instanceof HTMLElement &&
            bootstrapAPI?.Modal
        ) {
            bootstrapAPI.Modal.getOrCreateInstance(
                modalMoCa
            ).show();
            return true;
        }
        /* Hiển thị chức năng chờ phát triển khi chưa có popup */
        anTatCaManHinh();
        hienThiTieuDe(
            'Mở Ca Bán Hàng',
            'Khởi tạo ca bán hàng mới trên máy POS.'
        );
        hienThiPhanTu(
            giaoDien.screenNghiepVu
        );
        trangThai.manHinhHienTai = 'mo-ca';
        capNhatMenuDangChon('mo-ca');
        hienThiChucNangChoPhatTrien(
            'Mở Ca Bán Hàng'
        );
        return true;
    }
    /* 26.2. Điều hướng màn hình nghiệp vụ */
    function moManHinh(tenManHinh = '') {
        if (
            !trangThai.phienDangNhap ||
            trangThai.dangDangXuat ||
            trangThai.dangKhoiTao ||
            trangThai.dangKiemTraCa
        ) {
            return false;
        }
        const manHinh =
            DANH_SACH_MAN_HINH.find(
                (item) =>
                    item.manHinh === tenManHinh
            );
        if (!manHinh) {
            console.warn(
                '[POS MainScreen] Màn hình không tồn tại:',
                tenManHinh
            );
            return false;
        }
        /* Kiểm tra quyền và trạng thái ca bán hàng */
        if (!coQuyenTruyCapManHinh(tenManHinh)) {
            return false;
        }
        /* Kiểm tra trạng thái menu */
        const menu = layPhanTu(manHinh.id);
        if (
            menu.hidden ||
            menu.disabled ||
            menu.getAttribute('data-screen') !== tenManHinh
        ) {
            return false;
        }
        /* Mở ca sử dụng popup thay vì chuyển màn hình */
        if (tenManHinh === 'mo-ca') {
            return moPopupMoCa();
        }
        /* Hiển thị màn hình nghiệp vụ */
        anTatCaManHinh();
        hienThiTieuDe(
            manHinh.tieuDe,
            manHinh.moTa
        );
        capNhatMenuDangChon(tenManHinh);
        hienThiPhanTu(
            giaoDien.screenNghiepVu
        );
        trangThai.manHinhHienTai =
            tenManHinh;
        /* Các màn hình nghiệp vụ sẽ được triển khai ở bước tiếp theo */
        hienThiChucNangChoPhatTrien(
            manHinh.tieuDe
        );
        giaoDien.posContentBody.scrollTop = 0;
        return true;
    }
    /* ==========================================
       27. KIỂM TRA QUYỀN BÁN HÀNG
       ========================================== */
    function kiemTraQuyenBanHang() {
        const module = layModulePhienDangNhap();
        if (
            typeof module.coQuyen !== 'function'
        ) {
            throw new Error(
                'Module kiểm tra quyền POS chưa sẵn sàng.'
            );
        }
        return module.coQuyen(
            'POS_BANHANG'
        ) === true;
    }
    /* ==========================================
       28. KIỂM TRA TRẠNG THÁI CA BÁN HÀNG
       ========================================== */
    /* 28.1. Kiểm tra dữ liệu ca bán hàng */
    function kiemTraDuLieuCa(
        caBanHang,
        laCaCuaMinh = true
    ) {
        const phien = trangThai.phienDangNhap;
        if (
            !phien ||
            !caBanHang ||
            !caBanHang.maCa ||
            !caBanHang.maNV ||
            caBanHang.maST !== phien.maST ||
            caBanHang.maPOS !== phien.maPOS ||
            Number(caBanHang.trangThai) !== 1
        ) {
            throw new Error(
                'Thông tin ca bán hàng không hợp lệ.'
            );
        }
        if (
            laCaCuaMinh &&
            caBanHang.maNV !== phien.maNV
        ) {
            throw new Error(
                'Ca bán hàng không thuộc nhân viên hiện tại.'
            );
        }
        if (
            !laCaCuaMinh &&
            caBanHang.maNV === phien.maNV
        ) {
            throw new Error(
                'Trạng thái ca bán hàng không nhất quán.'
            );
        }
    }
    /* 28.2. Áp dụng trạng thái ca bán hàng */
    function apDungTrangThaiCa(
        ketQua,
        giuManHinhHienTai = false
    ) {
        const manHinhCu = trangThai.manHinhHienTai;
        trangThai.permissions =
            ketQua.permissions ?? null;
        trangThai.trangThaiCa =
            ketQua.trangThai;
        trangThai.caBanHang =
            ketQua.caBanHang ?? null;
        switch (ketQua.trangThai) {
            /* Không có quyền bán hàng */
            case TRANG_THAI_CA.KHONG_CO_QUYEN:
                hienThiKhongCoQuyen();
                break;
            /* POS chưa có ca bán hàng */
            case TRANG_THAI_CA.CHUA_MO_CA:
                if (ketQua.caBanHang != null) {
                    throw new Error(
                        'Dữ liệu ca bán hàng không nhất quán.'
                    );
                }
                trangThai.caBanHang = null;
                trangThai.khoaNghiepVu = false;
                capNhatMenuTheoPhien();
                if (
                    !giuManHinhHienTai ||
                    !manHinhCu ||
                    manHinhCu === 'ban-hang' ||
                    manHinhCu === 'mo-ca' ||
                    !coQuyenTruyCapManHinh(manHinhCu)
                ) {
                    hienThiManHinhChaoMung();
                }
                break;
            /* POS đang có ca của nhân viên hiện tại */
            case TRANG_THAI_CA.CA_CUA_MINH:
                kiemTraDuLieuCa(
                    ketQua.caBanHang,
                    true
                );
                trangThai.khoaNghiepVu = false;
                capNhatMenuTheoPhien();
                if (
                    !giuManHinhHienTai ||
                    !manHinhCu ||
                    manHinhCu === 'mo-ca' ||
                    !coQuyenTruyCapManHinh(manHinhCu)
                ) {
                    hienThiManHinhChaoMung();
                }
                break;
            /* POS đang có ca của nhân viên khác */
            case TRANG_THAI_CA.CA_NGUOI_KHAC:
                kiemTraDuLieuCa(
                    ketQua.caBanHang,
                    false
                );
                trangThai.khoaNghiepVu = true;
                if (
                    giuManHinhHienTai &&
                    manHinhCu === 'ca-ban-hang' &&
                    coQuyenXemCaBanHang()
                ) {
                    capNhatMenuTheoPhien();
                } else {
                    hienThiCaNguoiKhac(
                        ketQua.caBanHang
                    );
                }
                break;
            default:
                throw new Error(
                    'Không xác định được trạng thái ca bán hàng.'
                );
        }
    }
    /* 28.3. Kiểm tra trạng thái ca thông qua PhienDangNhap.js */
    async function kiemTraCaBanHang(
        giuManHinhHienTai = false
    ) {
        if (
            !trangThai.phienDangNhap ||
            trangThai.dangDangXuat ||
            trangThai.dangKiemTraCa
        ) {
            return false;
        }
        const module = layModulePhienDangNhap();
        if (
            typeof module.kiemTraCaBanHang !== 'function'
        ) {
            throw new Error(
                'Module kiểm tra ca bán hàng chưa sẵn sàng.'
            );
        }
        const phienHienTai =
            trangThai.phienDangNhap;
        trangThai.dangKiemTraCa = true;
        anTatCaMenu();
        try {
            /* Online sử dụng API Server thông qua PhienDangNhap.js */
            /* Offline tiếp tục sử dụng cơ chế hiện có */
            const ketQua =
                await module.kiemTraCaBanHang();
            /* Không áp dụng kết quả nếu phiên đăng nhập đã thay đổi */
            if (
                trangThai.dangDangXuat ||
                trangThai.phienDangNhap !== phienHienTai
            ) {
                return false;
            }
            if (!ketQua) {
                throw new Error(
                    'Không nhận được trạng thái ca bán hàng.'
                );
            }
            /* Phiên Online phải nhận được quyền từ Server */
            if (
                laPhienOnline() &&
                (
                    !ketQua.permissions ||
                    typeof ketQua.permissions.canSell !== 'boolean' ||
                    typeof ketQua.permissions.canViewShifts !== 'boolean' ||
                    typeof ketQua.permissions.canManageShifts !== 'boolean'
                )
            ) {
                throw new Error(
                    'Không nhận được thông tin phân quyền ca bán hàng từ máy chủ.'
                );
            }
            /* Hoàn thành kiểm tra trước khi cập nhật menu */
            trangThai.dangKiemTraCa = false;
            apDungTrangThaiCa(
                ketQua,
                giuManHinhHienTai
            );
            return true;
        } catch (loi) {
            if (
                trangThai.phienDangNhap === phienHienTai &&
                !trangThai.dangDangXuat
            ) {
                trangThai.khoaNghiepVu = true;
                xoaTrangThaiCa();
                anTatCaMenu();
                anTatCaManHinh();
            }
            throw loi;
        } finally {
            trangThai.dangKiemTraCa = false;
        }
    }
    /* 28.4. Làm mới trạng thái ca sau khi thực hiện nghiệp vụ */
    async function lamMoiTrangThaiCa() {
        if (
            !trangThai.phienDangNhap ||
            trangThai.dangDangXuat ||
            trangThai.dangKhoiTao ||
            trangThai.dangKiemTraCa
        ) {
            return false;
        }
        try {
            return await kiemTraCaBanHang(true);
        } catch (loi) {
            console.error(
                '[POS MainScreen] Không thể cập nhật trạng thái ca.',
                loi
            );
            hienThiLoiKhoiTao(
                layThongBaoLoi(loi)
            );
            return false;
        }
    }
    /* 28.5. Truy xuất trạng thái ca bán hàng hiện tại */
    function layTrangThaiCa() {
        return {
            trangThai: trangThai.trangThaiCa,
            caBanHang: trangThai.caBanHang
                ? { ...trangThai.caBanHang }
                : null,
            permissions: trangThai.permissions
                ? { ...trangThai.permissions }
                : null
        };
    }
    /* ==========================================
       29. POPUP XÁC NHẬN ĐĂNG XUẤT
       ========================================== */
    function hienThiXacNhanDangXuat() {
        if (trangThai.dangDangXuat) {
            return;
        }
        dongDropdownTaiKhoan();
        ganNoiDung(
            giaoDien.txtCanhBaoDangXuat,
            ''
        );
        anPhanTu(
            giaoDien.txtCanhBaoDangXuat
        );
        trangThai.modalDangXuat?.show();
    }
    /* ==========================================
       30. XỬ LÝ ĐĂNG XUẤT
       ========================================== */
    async function dangXuat() {
        if (
            trangThai.dangDangXuat ||
            trangThai.dangKhoiTao
        ) {
            return;
        }
        trangThai.dangDangXuat = true;
        try {
            trangThai.modalDangXuat?.hide();
            trangThai.modalTaiKhoan?.hide();
            dongDropdownTaiKhoan();
            dungTheoDoiKetNoi();
            hienThiLoading(
                'Đang đăng xuất...'
            );
            const module =
                layModulePhienDangNhap();
            if (
                typeof module.dangXuat !== 'function'
            ) {
                throw new Error(
                    'Module đăng xuất chưa sẵn sàng.'
                );
            }
            const ketQua = await module.dangXuat();
            if (ketQua !== true) {
                throw new Error(
                    'Không thể kết thúc phiên đăng nhập POS.'
                );
            }
            /* Xóa thông tin phiên đăng nhập */
            trangThai.phienDangNhap = null;
            trangThai.khoaNghiepVu = true;
            trangThai.manHinhHienTai = null;
            /* Xóa thông tin ca bán hàng khỏi bộ nhớ */
            xoaTrangThaiCa();
            anTatCaMenu();
            anTatCaManHinh();
            anPhanTu(giaoDien.posApp);
            window.location.replace(
                CAU_HINH.MAN_HINH_DANG_NHAP
            );
        } catch (loi) {
            console.error(
                '[POS MainScreen] Đăng xuất thất bại.',
                loi
            );
            hienThiLoiKhoiTao(
                loi instanceof Error
                    ? layThongBaoLoi(loi)
                    : 'Không thể đăng xuất khỏi POS.'
            );
        } finally {
            trangThai.dangDangXuat = false;
        }
    }
    /* ==========================================
       31. ĐĂNG KÝ SỰ KIỆN SIDEBAR
       ========================================== */
    function dangKySuKienSidebar() {
        giaoDien.btnToggleSidebar.addEventListener(
            'click',
            chuyenTrangThaiSidebar
        );
        giaoDien.posSidebarMenu.addEventListener(
            'click',
            (event) => {
                const target = event.target;
                if (!(target instanceof Element)) {
                    return;
                }
                const menu = target.closest(
                    '[data-screen]'
                );
                if (
                    !(menu instanceof HTMLButtonElement)
                ) {
                    return;
                }
                if (
                    menu.disabled ||
                    menu.hidden ||
                    trangThai.dangDangXuat ||
                    trangThai.dangKhoiTao ||
                    trangThai.dangKiemTraCa
                ) {
                    return;
                }
                /* Đọc data-screen hiện tại của menu */
                /* menuMoCa có thể là mo-ca hoặc ban-hang */
                const tenManHinh =
                    menu.getAttribute('data-screen');
                if (tenManHinh) {
                    moManHinh(tenManHinh);
                }
            }
        );
    }
    /* ==========================================
       32. ĐĂNG KÝ SỰ KIỆN TÀI KHOẢN
       ========================================== */
    function dangKySuKienTaiKhoan() {
        giaoDien.btnAccount.addEventListener(
            'click',
            (event) => {
                event.stopPropagation();
                chuyenTrangThaiDropdown();
            }
        );
        giaoDien.btnThongTinTaiKhoan.addEventListener(
            'click',
            hienThiThongTinTaiKhoan
        );
        giaoDien.btnDangXuat.addEventListener(
            'click',
            hienThiXacNhanDangXuat
        );
        document.addEventListener(
            'click',
            (event) => {
                const target = event.target;
                if (!(target instanceof Node)) {
                    return;
                }
                if (
                    !giaoDien.posAccount.contains(target)
                ) {
                    dongDropdownTaiKhoan();
                }
            }
        );
        document.addEventListener(
            'keydown',
            (event) => {
                if (event.key === 'Escape') {
                    dongDropdownTaiKhoan();
                }
            }
        );
    }
    /* ==========================================
       33. ĐĂNG KÝ SỰ KIỆN ĐĂNG XUẤT
       ========================================== */
    function dangKySuKienDangXuat() {
        giaoDien.btnXacNhanDangXuat.addEventListener(
            'click',
            () => {
                void dangXuat();
            }
        );
        giaoDien.btnDangXuatKhongCoQuyen.addEventListener(
            'click',
            () => {
                void dangXuat();
            }
        );
        giaoDien.btnDangXuatCaNguoiKhac.addEventListener(
            'click',
            () => {
                void dangXuat();
            }
        );
        giaoDien.btnDangXuatKhoiTao.addEventListener(
            'click',
            () => {
                void dangXuat();
            }
        );
    }
    /* ==========================================
       34. ĐĂNG KÝ SỰ KIỆN KẾT NỐI
       ========================================== */
    function dangKySuKienKetNoi() {
        /* 34.1. Nhận trạng thái kết nối từ KetNoi.js */
        window.addEventListener(
            'pos:ketnoi',
            (event) => {
                if (
                    !trangThai.dangTheoDoiKetNoi ||
                    trangThai.dangDangXuat ||
                    !trangThai.phienDangNhap
                ) {
                    return;
                }
                if (!(event instanceof CustomEvent)) {
                    return;
                }
                const thongTin = event.detail;
                if (
                    !thongTin ||
                    typeof thongTin.trangThai !== 'string'
                ) {
                    return;
                }
                /* Cập nhật icon và nội dung trạng thái */
                capNhatTrangThaiKetNoi(
                    thongTin.trangThai
                );
            }
        );
        /* 34.2. Ghi nhận khi mất kết nối máy chủ */
        window.addEventListener(
            'pos:matketnoi',
            () => {
                if (
                    !trangThai.dangTheoDoiKetNoi ||
                    trangThai.dangDangXuat
                ) {
                    return;
                }
                console.warn(
                    '[POS MainScreen] Đã mất kết nối máy chủ.'
                );
            }
        );
        /* 34.3. Ghi nhận khi kết nối được phục hồi */
        window.addEventListener(
            'pos:khoiphucketnoi',
            () => {
                if (
                    !trangThai.dangTheoDoiKetNoi ||
                    trangThai.dangDangXuat
                ) {
                    return;
                }
                console.info(
                    '[POS MainScreen] Đã phục hồi kết nối máy chủ.'
                );
                /* Không tải lại trang */
                /* Không đăng xuất người dùng */
                /* Không thay đổi phiên đăng nhập */
                /* Không tự động xóa dữ liệu cục bộ */
            }
        );
        /* 34.4. Dừng giám sát khi rời trang */
        window.addEventListener(
            'pagehide',
            dungTheoDoiKetNoi
        );
        /* 34.5. Khôi phục giám sát khi quay lại trang */
        window.addEventListener(
            'pageshow',
            (event) => {
                if (
                    event.persisted &&
                    trangThai.phienDangNhap &&
                    !trangThai.dangDangXuat &&
                    !trangThai.dangKhoiTao &&
                    !giaoDien.posApp.hidden
                ) {
                    try {
                        batDauTheoDoiKetNoi();
                    } catch (loi) {
                        console.error(
                            '[POS MainScreen] Không thể khôi phục giám sát kết nối.',
                            loi
                        );
                        capNhatTrangThaiKetNoi(
                            'offline'
                        );
                    }
                }
            }
        );
        /* 34.6. Sự kiện online, offline và visibilitychange */
        /* Được quản lý tập trung trong KetNoi.js */
        /* MainScreen không tạo bộ đếm kết nối riêng */
    }
    /* ==========================================
       35. ĐĂNG KÝ TOÀN BỘ SỰ KIỆN
       ========================================== */
    function dangKySuKien() {
        if (trangThai.daDangKySuKien) {
            return;
        }
        dangKySuKienSidebar();
        dangKySuKienTaiKhoan();
        dangKySuKienDangXuat();
        dangKySuKienKetNoi();
        giaoDien.btnThuLaiKhoiTao.addEventListener(
            'click',
            () => {
                void khoiTao();
            }
        );
        trangThai.daDangKySuKien = true;
    }
    /* ==========================================
       36. KHỞI TẠO MÀN HÌNH CHÍNH POS
       ========================================== */
    async function khoiTao() {
        if (
            trangThai.dangKhoiTao ||
            trangThai.dangDangXuat ||
            trangThai.dangKiemTraCa
        ) {
            return;
        }
        trangThai.dangKhoiTao = true;
        trangThai.khoaNghiepVu = true;
        trangThai.phienDangNhap = null;
        /* Xóa trạng thái ca bán hàng cũ */
        xoaTrangThaiCa();
        try {
            dungTheoDoiKetNoi();
            anLoiKhoiTao();
            anTatCaMenu();
            anTatCaManHinh();
            anPhanTu(giaoDien.posApp);
            dangKySuKien();
            hienThiLoading(
                'Đang khởi tạo màn hình POS...'
            );
            /* 36.1. Khởi tạo giao diện */
            khoiTaoModal();
            khoiPhucSidebar();
            capNhatTrangThaiKetNoi(
                'checking'
            );
            /* 36.2. Khởi tạo cơ sở dữ liệu cục bộ */
            ganNoiDung(
                giaoDien.txtLoadingMessage,
                'Đang khởi tạo cơ sở dữ liệu cục bộ...'
            );
            const indexedDBModule = Reflect.get(
                window,
                'POSIndexedDB'
            );
            if (
                !indexedDBModule ||
                typeof indexedDBModule.khoiTao !== 'function'
            ) {
                throw new Error(
                    'Không thể khởi tạo cơ sở dữ liệu cục bộ.'
                );
            }
            await indexedDBModule.khoiTao();
            /* 36.3. Kiểm tra phiên đăng nhập */
            ganNoiDung(
                giaoDien.txtLoadingMessage,
                'Đang kiểm tra phiên đăng nhập...'
            );
            const module =
                layModulePhienDangNhap();
            if (
                typeof module.khoiTao !== 'function'
            ) {
                throw new Error(
                    'Module quản lý phiên đăng nhập chưa sẵn sàng.'
                );
            }
            const phien = await module.khoiTao();
            if (
                !phien ||
                phien.hopLe !== true ||
                !phien.maNV ||
                !phien.maST ||
                !phien.maPOS ||
                !phien.uuid
            ) {
                throw new Error(
                    'Phiên đăng nhập POS không hợp lệ hoặc đã hết hạn.'
                );
            }
            trangThai.phienDangNhap = phien;
            /* 36.4. Hiển thị thông tin nhân viên và POS */
            hienThiThongTinPhien();
            capNhatPhienBan(
                phien.phienBanUngDung
            );
            /* 36.5. Kiểm tra quyền bán hàng */
            ganNoiDung(
                giaoDien.txtLoadingMessage,
                'Đang kiểm tra quyền bán hàng...'
            );
            if (!kiemTraQuyenBanHang()) {
                hienThiKhongCoQuyen();
            } else {
                /* 36.6. Kiểm tra ca bán hàng */
                ganNoiDung(
                    giaoDien.txtLoadingMessage,
                    'Đang kiểm tra ca bán hàng...'
                );
                await kiemTraCaBanHang();
            }
            /* 36.7. Hiển thị màn hình chính */
            hienThiPhanTu(
                giaoDien.posApp
            );
            anLoading();
            /* 36.8. Theo dõi kết nối máy chủ */
            batDauTheoDoiKetNoi();
            console.info(
                '[POS MainScreen] Khởi tạo thành công.'
            );
        } catch (loi) {
            console.error(
                '[POS MainScreen] Khởi tạo thất bại.',
                loi
            );
            hienThiLoiKhoiTao(
                loi instanceof Error
                    ? layThongBaoLoi(loi)
                    : 'Không thể khởi tạo màn hình POS.'
            );
        } finally {
            trangThai.dangKhoiTao = false;
        }
    }
    /* ==========================================
       37. PUBLIC API
       ========================================== */
    Reflect.set(
        window,
        'POSMainScreen',
        Object.freeze({
            khoiTao,
            moManHinh,
            dangXuat,
            kiemTraKetNoi,
            capNhatPhienBan,
            layTrangThaiCa,
            lamMoiTrangThaiCa,
            coQuyenXemCaBanHang,
            coQuyenQuanLyCaBanHang,
            coTheMoCa,
            coTheBanHang,
            moPopupMoCa
        })
    );
    /* ==========================================
       38. TỰ ĐỘNG KHỞI TẠO
       ========================================== */
    if (document.readyState === 'loading') {
        document.addEventListener(
            'DOMContentLoaded',
            () => {
                void khoiTao();
            },
            { once: true }
        );
    } else {
        void khoiTao();
    }
})();