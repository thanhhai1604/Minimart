/* ============================================================
 * MINIMART POS
 * File: MainScreen.js
 * Module: Màn hình chính POS Online
 * ============================================================ */

(() => {
    "use strict";

    // =========================================================
    // 01. CẤU HÌNH
    // =========================================================

    const API = Object.freeze({
        CURRENT_SHIFT: "/api/pos/shift/current",
        OPEN_SHIFT: "/api/pos/shift/open",
        SHIFT_LIST: "/api/pos/shift/list",
        SHIFT_DETAILS: "/api/pos/shift/details",
        SUPPLEMENT: "/api/pos/shift/initial-cash/supplement",
        CANCEL_CASH: "/api/pos/shift/initial-cash/cancel",
        LOGIN: "/POSClient/Login"
    });

    const QUYEN = Object.freeze({
        CA_BAN_HANG: "POS_BH_CABANHANG",
        QUAN_LY_CA: "POS_BH_QUANLYCA",
        BO_SUNG_TIEN: "POS_BH_BOSUNGTIENDAUCA",
        HUY_TIEN: "POS_BH_HUYTIENDAUCA"
    });

    const TRANG_THAI_CA = Object.freeze({
        CHUA_MO_CA: "CHUA_MO_CA",
        CA_CUA_MINH: "CA_CUA_MINH",
        CA_NGUOI_KHAC: "CA_NGUOI_KHAC",
        KHONG_CO_QUYEN: "KHONG_CO_QUYEN"
    });

    const STORAGE_SIDEBAR = "MiniMart.POS.SidebarCollapsed";

    const DANH_SACH_MAN_HINH = Object.freeze([
        "screenWelcome",
        "screenCaNguoiKhac",
        "screenKhongCoQuyen",
        "screenNghiepVu",
        "screenCaBanHang",
        "screenChiTietCaBanHang"
    ]);

    const THONG_TIN_MAN_HINH = Object.freeze({
        "ban-hang": {
            title: "Bán hàng",
            description: "Thực hiện giao dịch bán hàng."
        },
        "doanh-thu": {
            title: "Doanh thu",
            description: "Theo dõi doanh thu bán hàng."
        },
        "don-hang": {
            title: "Đơn hàng",
            description: "Tra cứu và quản lý đơn hàng."
        },
        "tra-hang": {
            title: "Trả hàng",
            description: "Thực hiện nghiệp vụ trả hàng."
        },
        "don-hang-luu-tam": {
            title: "Đơn hàng lưu tạm",
            description: "Quản lý các đơn hàng đang lưu tạm."
        },
        "quan-ly-du-lieu": {
            title: "Quản lý dữ liệu",
            description: "Quản lý dữ liệu của máy POS."
        },
        "cau-hinh-pos": {
            title: "Cấu hình POS",
            description: "Thiết lập thông tin máy POS."
        }
    });

    // =========================================================
    // 02. BIẾN TRẠNG THÁI
    // =========================================================

    let phien = null;

    let daKhoiTao = false;
    let dangKhoiTao = false;
    let daGanSuKien = false;
    let dangDangXuat = false;

    let trangThaiKetNoi = "DANGKETNOI";

    let manHinhHienTai = "welcome";

    let trangThaiCa = {
        trangThai: TRANG_THAI_CA.CHUA_MO_CA,
        caBanHang: null,
        permissions: {}
    };

    let danhSachCa = [];

    let chiTietCa = null;
    let giaoDichDangHuy = null;

    let trangHienTai = 1;
    let tongSoTrang = 1;
    let tongSoCa = 0;
    let soDong = 10;

    let daKhoiTaoBoLoc = false;

    let dangMoCa = false;
    let dangBoSungTien = false;
    let dangHuyTien = false;

    let dangTaiDanhSach = false;
    let dangTaiChiTiet = false;

    let lanTaiDanhSach = 0;
    let lanTaiChiTiet = 0;
    let lanTaiTrangThaiCa = 0;

    let controllerDanhSach = null;
    let controllerChiTiet = null;

    let maCaDangXem = null;

    const modalInstances = new Map();

    // =========================================================
    // 03. HÀM HỖ TRỢ DOM
    // =========================================================

    const $ = (id) => document.getElementById(id);

    function hienThi(id, visible = true) {
        const element = $(id);

        if (!element) {
            return;
        }

        element.hidden = !visible;

        element.classList.toggle("d-none", !visible);

        if (visible) {
            element.style.removeProperty("display");
        } else {
            element.style.setProperty(
                "display",
                "none",
                "important"
            );
        }
    }

    function ganText(id, value, fallback = "—") {
        const element = $(id);

        if (!element) {
            return;
        }

        const content = value === null ||
            value === undefined ||
            value === ""
            ? fallback
            : String(value);

        if (
            element instanceof HTMLInputElement ||
            element instanceof HTMLTextAreaElement ||
            element instanceof HTMLSelectElement
        ) {
            element.value = content;
        } else {
            element.textContent = content;
        }
    }

    function ganGiaTri(id, value = "") {
        const element = $(id);

        if (element) {
            element.value = value ?? "";
        }
    }

    function layGiaTri(id) {
        return $(id)?.value ?? "";
    }

    function khoa(id, disabled = true) {
        const element = $(id);

        if (!element) {
            return;
        }

        element.disabled = disabled;

        element.setAttribute(
            "aria-disabled",
            String(disabled)
        );
    }

    function ganSuKien(id, eventName, handler) {
        $(id)?.addEventListener(eventName, handler);
    }

    function ganIcon(id, iconName) {
        const element = $(id);

        if (!element) {
            return;
        }

        const use = element.matches("use")
            ? element
            : element.querySelector("use");

        if (use) {
            use.setAttribute("href", `#${iconName}`);
        }
    }

    function ganTruong(row, field, value) {
        const element = row.querySelector(
            `[data-field="${field}"]`
        );

        if (element) {
            element.textContent =
                value === null ||
                    value === undefined ||
                    value === ""
                    ? "—"
                    : String(value);
        }
    }

    function taoDongTuTemplate(templateId) {
        const template = $(templateId);

        if (!template?.content?.firstElementChild) {
            throw new Error(
                `Không tìm thấy template ${templateId}.`
            );
        }

        return template.content.firstElementChild.cloneNode(true);
    }

    function soSanhMa(a, b) {
        if (!a || !b) {
            return false;
        }

        return String(a).trim().toUpperCase() ===
            String(b).trim().toUpperCase();
    }

    // =========================================================
    // 04. ĐỊNH DẠNG TIỀN VÀ THỜI GIAN
    // =========================================================

    const moneyFormatter = new Intl.NumberFormat("vi-VN", {
        maximumFractionDigits: 2
    });

    const dateTimeFormatter = new Intl.DateTimeFormat("vi-VN", {
        timeZone: "Asia/Ho_Chi_Minh",
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
        second: "2-digit",
        hour12: false
    });

    function chuyenSo(value) {
        const number = Number(value);

        return Number.isFinite(number) ? number : 0;
    }

    function dinhDangTien(value) {
        if (value === null || value === undefined) {
            return "—";
        }

        return `${moneyFormatter.format(chuyenSo(value))} ₫`;
    }

    function dinhDangSo(value) {
        return moneyFormatter.format(chuyenSo(value));
    }

    function dinhDangThoiGian(value) {
        if (!value) {
            return "—";
        }

        let raw = String(value).trim().replace(" ", "T");

        if (
            /^\d{4}-\d{2}-\d{2}T/.test(raw) &&
            !/(Z|[+-]\d{2}:\d{2})$/i.test(raw)
        ) {
            raw += "+07:00";
        }

        const date = new Date(raw);

        if (Number.isNaN(date.getTime())) {
            return "—";
        }

        return dateTimeFormatter.format(date);
    }

    function layNgayHomNay() {
        const parts = new Intl.DateTimeFormat("en-CA", {
            timeZone: "Asia/Ho_Chi_Minh",
            year: "numeric",
            month: "2-digit",
            day: "2-digit"
        }).formatToParts(new Date());

        const get = (type) =>
            parts.find(item => item.type === type)?.value;

        return `${get("year")}-${get("month")}-${get("day")}`;
    }

    function docSoTien(id, choPhepBangKhong = false) {
        const raw = layGiaTri(id).trim();

        if (!raw) {
            throw new Error("Vui lòng nhập số tiền!");
        }

        const hopLe =
            /^\d+$/.test(raw) ||
            /^\d{1,3}(\.\d{3})+$/.test(raw);

        if (!hopLe) {
            throw new Error(
                "Số tiền phải là số nguyên hợp lệ!"
            );
        }

        const amount = Number(raw.replaceAll(".", ""));

        if (
            !Number.isSafeInteger(amount) ||
            amount < 0 ||
            (!choPhepBangKhong && amount === 0)
        ) {
            throw new Error(
                choPhepBangKhong
                    ? "Số tiền phải lớn hơn hoặc bằng 0!"
                    : "Số tiền phải lớn hơn 0!"
            );
        }

        return amount;
    }

    function dinhDangInputTien(id) {
        const element = $(id);

        if (!element || element.type === "number") {
            return;
        }

        const raw = element.value.trim();

        if (!raw) {
            return;
        }

        try {
            const amount = docSoTien(id, true);

            element.value = dinhDangSo(amount);
        } catch {
            // Giữ nguyên dữ liệu để người dùng sửa.
        }
    }

    // =========================================================
    // 05. THÔNG BÁO
    // =========================================================

    function thongBao(message, type = "success") {
        const toastElement = $("toastPOS");

        if (!toastElement || !window.bootstrap?.Toast) {
            window.alert(message);
            return;
        }

        toastElement.classList.remove(
            "is-success",
            "is-danger",
            "is-warning"
        );

        toastElement.classList.add(`is-${type}`);

        ganText(
            "txtToastPOSTitle",
            type === "success"
                ? "Thành công"
                : type === "warning"
                    ? "Cảnh báo"
                    : "Thông báo"
        );

        ganText("txtToastPOSMessage", message);

        ganIcon(
            "iconToastPOS",
            type === "success"
                ? "icon-check-circle"
                : "icon-alert-circle"
        );

        const toast = bootstrap.Toast.getOrCreateInstance(
            toastElement,
            {
                delay: 4000,
                autohide: true
            }
        );

        toast.show();
    }

    function baoLoi(message) {
        thongBao(message, "danger");
    }

    function hienCanhBao(id, message) {
        ganText(id, message, "");
        hienThi(id, Boolean(message));
    }

    function anCanhBao(id) {
        ganText(id, "", "");
        hienThi(id, false);
    }

    function layThongBaoLoi(error) {
        if (error?.name === "AbortError") {
            return "";
        }

        return error?.message ||
            "Đã xảy ra lỗi trong quá trình xử lý!";
    }

    // =========================================================
    // 06. BOOTSTRAP MODAL
    // =========================================================

    function layModal(id) {
        const element = $(id);

        if (!element) {
            throw new Error(`Không tìm thấy popup ${id}.`);
        }

        if (!window.bootstrap?.Modal) {
            throw new Error("Bootstrap Modal chưa được tải.");
        }

        if (!modalInstances.has(id)) {
            modalInstances.set(
                id,
                bootstrap.Modal.getOrCreateInstance(element)
            );
        }

        return modalInstances.get(id);
    }

    function moModal(id) {
        dongMenuTaiKhoan();
        layModal(id).show();
    }

    function dongModal(id) {
        if ($(id)) {
            layModal(id).hide();
        }
    }

    function datTrangThaiXuLy(suffix, loading) {
        hienThi(`spinner${suffix}`, loading);

        khoa(`btnXacNhan${suffix}`, loading);

        const modal = $(`modal${suffix}`);

        modal?.querySelectorAll(
            '[data-bs-dismiss="modal"]'
        ).forEach(button => {
            button.disabled = loading;
        });

        modal?.setAttribute(
            "aria-busy",
            String(loading)
        );
    }

    function dangXuLyTaiChinh() {
        return dangMoCa || dangBoSungTien || dangHuyTien;
    }

    // =========================================================
    // 07. GỌI API
    // =========================================================

    function layAntiForgeryToken() {
        return document.querySelector(
            '#posAntiforgeryToken input[name="__RequestVerificationToken"]'
        )?.value ||
            document.querySelector(
                'input[name="__RequestVerificationToken"]'
            )?.value ||
            "";
    }

    function layUUID() {
        return phien?.uuid ||
            window.miniMartDeviceUUID ||
            "";
    }

    async function goiAPI(url, options = {}) {
        const method = options.method || "GET";

        const headers = {
            "Accept": "application/json",
            "X-POS-UUID": layUUID()
        };

        if (method !== "GET") {
            const token = layAntiForgeryToken();

            if (!token) {
                throw new Error(
                    "Không tìm thấy mã xác thực. Vui lòng tải lại màn hình!"
                );
            }

            headers["Content-Type"] = "application/json";
            headers.RequestVerificationToken = token;
        }

        const config = {
            method,
            headers,
            credentials: "same-origin",
            cache: "no-store",
            signal: options.signal
        };

        if (options.body !== undefined) {
            config.body = JSON.stringify(options.body);
        }

        let response;

        try {
            response = await fetch(url, config);
        } catch (error) {
            if (error.name === "AbortError") {
                throw error;
            }

            throw new Error(
                method === "GET"
                    ? "Không thể kết nối đến máy chủ!"
                    : "Chưa xác định được kết quả giao dịch. Vui lòng làm mới dữ liệu trước khi thực hiện lại!"
            );
        }

        let data;

        try {
            data = await response.json();
        } catch {
            throw new Error(
                "Máy chủ trả về dữ liệu không hợp lệ!"
            );
        }

        if (
            response.status === 401 &&
            (
                data.code === "INVALID_SESSION" ||
                data.isTimeout === true
            )
        ) {
            window.location.replace(API.LOGIN);

            throw new Error(
                "Phiên đăng nhập đã hết hạn!"
            );
        }

        if (data.errors) {
            const messages = Object.values(data.errors)
                .flat()
                .filter(Boolean);

            if (messages.length > 0) {
                throw new Error(messages.join("\n"));
            }
        }

        if (!response.ok || data.success === false) {
            const error = new Error(
                data.message ||
                data.title ||
                `Yêu cầu thất bại (${response.status}).`
            );

            error.code = data.code;
            error.status = response.status;
            error.data = data;

            throw error;
        }

        return data;
    }

    function getAPI(url, signal) {
        return goiAPI(url, {
            method: "GET",
            signal
        });
    }

    function postAPI(url, body) {
        if (!dangTrucTuyen()) {
            throw new Error(
                "Chức năng này yêu cầu kết nối trực tuyến!"
            );
        }

        return goiAPI(url, {
            method: "POST",
            body
        });
    }

    // =========================================================
    // 08. PHÂN QUYỀN
    // =========================================================

    function coQuyen(maQuyen) {
        return window.POSPhienDangNhap
            ?.coQuyen?.(maQuyen) === true;
    }

    function coQuyenXemCaBanHang() {
        const permissions = trangThaiCa.permissions;

        return permissions.canViewShifts ??
            coQuyen(QUYEN.CA_BAN_HANG);
    }

    function coQuyenQuanLyCaBanHang() {
        if (!coQuyenXemCaBanHang()) {
            return false;
        }

        return trangThaiCa.permissions.canManageShifts ??
            coQuyen(QUYEN.QUAN_LY_CA);
    }

    function laCaCuaMinh(ca) {
        return Boolean(
            ca &&
            soSanhMa(ca.maNV, phien?.maNV)
        );
    }

    function laPOSHienTai(ca) {
        return Boolean(
            ca &&
            soSanhMa(ca.maPOS, phien?.maPOS)
        );
    }

    function cungSieuThiPOS(ca) {
        return Boolean(
            ca &&
            soSanhMa(ca.maST, phien?.maST)
        );
    }

    function coTheXemCa(ca) {
        if (!coQuyenXemCaBanHang()) {
            return false;
        }

        if (!cungSieuThiPOS(ca)) {
            return false;
        }

        if (coQuyenQuanLyCaBanHang()) {
            return true;
        }

        return laCaCuaMinh(ca) && laPOSHienTai(ca);
    }

    function caDangMo(ca) {
        return Boolean(
            ca &&
            Number(ca.trangThai) === 1 &&
            !ca.thoiGianDong
        );
    }

    function coTheMoCa() {
        return Boolean(
            dangTrucTuyen() &&
            !dangXuLyTaiChinh() &&
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CHUA_MO_CA &&
            trangThaiCa.permissions.canOpenShift === true
        );
    }

    function coTheBanHang() {
        const ca = trangThaiCa.caBanHang;

        return Boolean(
            dangTrucTuyen() &&
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CA_CUA_MINH &&
            caDangMo(ca) &&
            laCaCuaMinh(ca) &&
            laPOSHienTai(ca) &&
            cungSieuThiPOS(ca) &&
            trangThaiCa.permissions.canSell === true
        );
    }

    // =========================================================
    // 09. TRẠNG THÁI KẾT NỐI
    // =========================================================

    function dangTrucTuyen() {
        return trangThaiKetNoi === "ONLINE";
    }

    function capNhatKetNoi(status) {
        trangThaiKetNoi = String(
            status || "DANGKETNOI"
        ).toUpperCase();

        const connection = $("posConnection");

        const online = trangThaiKetNoi === "ONLINE";
        const offline = trangThaiKetNoi === "OFFLINE";

        connection?.classList.toggle(
            "is-online",
            online
        );

        connection?.classList.toggle(
            "is-offline",
            offline
        );

        connection?.classList.toggle(
            "is-checking",
            !online && !offline
        );

        if (connection) {
            connection.dataset.trangThai =
                trangThaiKetNoi.toLowerCase();
        }

        ganText(
            "txtConnectionStatus",
            online
                ? "Trực Tuyến"
                : offline
                    ? "Ngoại Tuyến"
                    : "Đang kết nối..."
        );

        const icons = [
            [".pos-connection-online", online],
            [".pos-connection-offline", offline],
            [".pos-connection-checking", !online && !offline]
        ];

        icons.forEach(([selector, visible]) => {
            document.querySelectorAll(selector)
                .forEach(element => {
                    element.hidden = !visible;

                    element.style.setProperty(
                        "display",
                        visible ? "inline-flex" : "none",
                        "important"
                    );
                });
        });

        if (phien) {
            capNhatNutCaBanHang();
            capNhatNutTaiChinh();
        }
    }

    async function kiemTraKetNoi() {
        const module = window.POSKetNoi;

        if (!module) {
            capNhatKetNoi(
                navigator.onLine ? "ONLINE" : "OFFLINE"
            );

            return dangTrucTuyen();
        }

        try {
            await module.kiemTra();

            capNhatKetNoi(module.layTrangThai());
        } catch {
            capNhatKetNoi("OFFLINE");
        }

        return dangTrucTuyen();
    }

    async function xuLyKhoiPhucKetNoi() {
        capNhatKetNoi("ONLINE");

        if (!daKhoiTao || dangXuLyTaiChinh()) {
            return;
        }

        try {
            await lamMoiTrangThaiCa(false);

            if (manHinhHienTai === "ca-ban-hang") {
                await taiDanhSachCa(trangHienTai);
            } else if (
                manHinhHienTai === "chi-tiet-ca" &&
                maCaDangXem
            ) {
                await taiChiTietCa(maCaDangXem);
            } else {
                hienThiManHinhTheoCa();
            }
        } catch (error) {
            baoLoi(layThongBaoLoi(error));
        }
    }

    // =========================================================
    // 10. SIDEBAR
    // =========================================================

    function capNhatSidebar(collapsed) {
        $("posApp")?.classList.toggle(
            "is-sidebar-collapsed",
            collapsed
        );

        const button = $("btnToggleSidebar");

        if (button) {
            button.setAttribute(
                "aria-expanded",
                String(!collapsed)
            );

            button.title = collapsed
                ? "Mở rộng menu"
                : "Thu gọn menu";
        }

        try {
            localStorage.setItem(
                STORAGE_SIDEBAR,
                collapsed ? "1" : "0"
            );
        } catch {
            // Trình duyệt không cho phép lưu LocalStorage.
        }
    }

    function khoiTaoSidebar() {
        let collapsed = false;

        try {
            collapsed =
                localStorage.getItem(STORAGE_SIDEBAR) === "1";
        } catch {
            collapsed = false;
        }

        capNhatSidebar(collapsed);
    }

    function toggleSidebar() {
        const collapsed = $("posApp")
            ?.classList.contains("is-sidebar-collapsed");

        capNhatSidebar(!collapsed);
    }

    function danhDauMenu(screen) {
        document.querySelectorAll(
            "#posSidebarMenu .pos-menu-link"
        ).forEach(button => {
            const active = button.dataset.screen === screen;

            button.classList.toggle("is-active", active);

            if (active) {
                button.setAttribute("aria-current", "page");
            } else {
                button.removeAttribute("aria-current");
            }
        });
    }

    function capNhatMenu() {
        const conflict =
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CA_NGUOI_KHAC;

        const noPermission =
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.KHONG_CO_QUYEN;

        document.querySelectorAll(
            "#posSidebarMenu .pos-menu-link[data-screen]"
        ).forEach(button => {
            const screen = button.dataset.screen;

            let visible = false;

            if (!noPermission) {
                switch (screen) {
                    case "ca-ban-hang":
                        visible = coQuyenXemCaBanHang();
                        break;

                    case "mo-ca":
                    case "ban-hang":
                        visible = !conflict && (
                            trangThaiCa.permissions.canOpenShift ||
                            trangThaiCa.permissions.canSell
                        );
                        break;

                    case "tien-dau-ca":
                        visible =
                            !conflict &&
                            coQuyenXemCaBanHang() &&
                            trangThaiCa.trangThai ===
                            TRANG_THAI_CA.CA_CUA_MINH;
                        break;

                    default:
                        visible =
                            !conflict &&
                            window.POSPhienDangNhap
                                ?.coQuyenManHinh?.(screen) === true;
                        break;
                }
            }

            button.hidden = !visible;
            button.classList.toggle("d-none", !visible);

            const parent = button.closest("li");

            if (parent) {
                parent.hidden = !visible;
            }
        });

        capNhatNutCaBanHang();
    }

    // =========================================================
    // 11. THÔNG TIN TÀI KHOẢN
    // =========================================================

    function capNhatPhienBan(version) {
        ganText(
            "txtAppVersion",
            version || phien?.phienBanUngDung || "1.0.0"
        );
    }

    function hienThiThongTinNhanVien() {
        if (!phien) {
            return;
        }

        const tenPOS = phien.tenPOS
            ? `${phien.maPOS} - ${phien.tenPOS}`
            : phien.maPOS;

        ganText("txtTenST", phien.tenST);
        ganText("txtMaPOS", tenPOS);
        ganText("txtTenNV", phien.tenNV);
        ganText("txtTenVaiTro", phien.tenVaiTro);

        ganText("txtThongTinMaNV", phien.maNV);
        ganText("txtThongTinTenNV", phien.tenNV);
        ganText("txtThongTinTenDN", phien.tenDN);
        ganText("txtThongTinVaiTro", phien.tenVaiTro);
        ganText("txtThongTinSieuThi", phien.tenST);
        ganText("txtThongTinPOS", tenPOS);

        capNhatPhienBan(phien.phienBanUngDung);

        const welcome = $("txtWelcomeMessage");

        if (welcome) {
            welcome.replaceChildren();

            const strong = document.createElement("strong");

            strong.textContent = phien.tenNV || phien.tenDN;

            welcome.append(
                document.createTextNode("Xin chào, "),
                strong,
                document.createTextNode("!")
            );
        }
    }

    function dongMenuTaiKhoan() {
        hienThi("accountDropdown", false);

        $("posAccount")?.classList.remove("is-open");

        $("btnAccount")?.setAttribute(
            "aria-expanded",
            "false"
        );
    }

    function toggleMenuTaiKhoan() {
        const menu = $("accountDropdown");

        if (!menu) {
            return;
        }

        const visible =
            menu.hidden ||
            menu.classList.contains("d-none");

        hienThi("accountDropdown", visible);

        $("posAccount")?.classList.toggle(
            "is-open",
            visible
        );

        $("btnAccount")?.setAttribute(
            "aria-expanded",
            String(visible)
        );
    }

    // =========================================================
    // 12. KIỂM TRA CA BÁN HÀNG HIỆN TẠI
    // =========================================================

    function chuanHoaTrangThaiCa(data) {
        const ca = data.shift || data.caBanHang || null;

        const status = data.shiftStatus || data.trangThai;

        let result;

        switch (status) {
            case "NO_SHIFT":
            case "CHUA_MO_CA":
                result = TRANG_THAI_CA.CHUA_MO_CA;
                break;

            case "ACTIVE_SHIFT":
            case "CA_CUA_MINH":
                result =
                    laCaCuaMinh(ca) &&
                        laPOSHienTai(ca) &&
                        cungSieuThiPOS(ca)
                        ? TRANG_THAI_CA.CA_CUA_MINH
                        : TRANG_THAI_CA.CA_NGUOI_KHAC;
                break;

            case "SHIFT_CONFLICT":
            case "OTHER_USER_SHIFT":
            case "CA_NGUOI_KHAC":
                result = TRANG_THAI_CA.CA_NGUOI_KHAC;
                break;

            case "NO_PERMISSION":
            case "KHONG_CO_QUYEN":
                result = TRANG_THAI_CA.KHONG_CO_QUYEN;
                break;

            default:
                throw new Error(
                    "Không xác định được trạng thái ca bán hàng!"
                );
        }

        return {
            trangThai: result,
            caBanHang: ca,
            permissions: data.permissions || {}
        };
    }

    function layTrangThaiCa() {
        return structuredClone(trangThaiCa);
    }

    async function lamMoiTrangThaiCa(
        capNhatManHinh = true
    ) {
        const requestId = ++lanTaiTrangThaiCa;

        const data = await getAPI(API.CURRENT_SHIFT);

        if (requestId !== lanTaiTrangThaiCa) {
            return layTrangThaiCa();
        }

        trangThaiCa = chuanHoaTrangThaiCa(data);

        capNhatMenu();
        capNhatThongTinWelcome();

        if (capNhatManHinh) {
            hienThiManHinhTheoCa();
        }

        return layTrangThaiCa();
    }

    // =========================================================
    // 13. NÚT MỞ CA / BÁN HÀNG
    // =========================================================

    function capNhatNutCaBanHang() {
        const coCa =
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CA_CUA_MINH;

        const chuaMo =
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CHUA_MO_CA;

        const menu = $("menuMoCa");

        const label = coCa
            ? "BÁN HÀNG"
            : "MỞ CA BÁN HÀNG";

        if (menu) {
            menu.dataset.screen = coCa
                ? "ban-hang"
                : "mo-ca";

            menu.dataset.shiftAction = coCa
                ? "sales"
                : "open-shift";

            menu.title = label;

            menu.setAttribute("aria-label", label);

            menu.classList.toggle("is-sales", coCa);

            menu.classList.toggle(
                "is-open-shift",
                !coCa
            );

            menu.disabled = coCa
                ? !coTheBanHang()
                : !coTheMoCa();
        }

        ganText("txtMenuMoCa", label);

        ganIcon(
            "iconMenuMoCa",
            coCa ? "icon-sales" : "icon-open-shift"
        );

        const showOpen =
            chuaMo &&
            trangThaiCa.permissions.canOpenShift === true;

        const showSales =
            coCa &&
            trangThaiCa.permissions.canSell === true;

        hienThi("btnWelcomeMoCa", showOpen);
        hienThi("btnWelcomeBanHang", showSales);

        hienThi("btnDanhSachMoCa", showOpen);
        hienThi("btnDanhSachBanHang", showSales);

        hienThi(
            "welcomeShiftActions",
            showOpen || showSales
        );

        khoa("btnWelcomeMoCa", !coTheMoCa());
        khoa("btnDanhSachMoCa", !coTheMoCa());

        khoa("btnWelcomeBanHang", !coTheBanHang());
        khoa("btnDanhSachBanHang", !coTheBanHang());

        khoa(
            "btnXacNhanMoCa",
            dangMoCa ||
            !dangTrucTuyen() ||
            !showOpen
        );
    }

    // =========================================================
    // 14. MÀN HÌNH WELCOME
    // =========================================================

    function capNhatThongTinWelcome() {
        const ca = trangThaiCa.caBanHang;

        const coCa =
            trangThaiCa.trangThai ===
            TRANG_THAI_CA.CA_CUA_MINH;

        hienThi("welcomeChuaMoCa", !coCa);

        hienThi("welcomeCaDangHoatDong", coCa);

        capNhatNutCaBanHang();

        if (!coCa || !ca) {
            return;
        }

        ganText("txtWelcomeMaCa", ca.maCa);

        ganText(
            "txtWelcomeTenNV",
            ca.hoTen || ca.tenNV || phien.tenNV
        );

        ganText(
            "txtWelcomePOS",
            ca.tenPOS || phien.tenPOS || ca.maPOS
        );

        ganText(
            "txtWelcomeThoiGianMoCa",
            dinhDangThoiGian(
                ca.thoiGianMo || ca.thoiGianMoCa
            )
        );

        ganText(
            "txtWelcomeTienDauCa",
            dinhDangTien(ca.tienDauCa)
        );

        ganText(
            "txtWelcomeTienBoSung",
            dinhDangTien(ca.tienBoSung)
        );

        ganText(
            "txtWelcomeTongTienCap",
            dinhDangTien(ca.tongTienCap)
        );
    }

    // =========================================================
    // 15. ĐIỀU HƯỚNG MÀN HÌNH
    // =========================================================

    function hienManHinh(id, name) {
        if (name !== "ca-ban-hang") {
            controllerDanhSach?.abort();
            lanTaiDanhSach++;
            dangTaiDanhSach = false;
        }

        if (name !== "chi-tiet-ca") {
            controllerChiTiet?.abort();
            lanTaiChiTiet++;
            dangTaiChiTiet = false;
        }

        DANH_SACH_MAN_HINH.forEach(screen => {
            hienThi(screen, screen === id);
        });

        manHinhHienTai = name;

        const body = $("posContentBody");

        if (body) {
            body.scrollTop = 0;
        }

        hienThi(
            "posContentHeader",
            id === "screenNghiepVu"
        );

        hienThi("posContentActions", false);

        dongMenuTaiKhoan();
    }

    function hienThiManHinhTheoCa() {
        const ca = trangThaiCa.caBanHang;

        switch (trangThaiCa.trangThai) {
            case TRANG_THAI_CA.CA_NGUOI_KHAC:

                hienManHinh(
                    "screenCaNguoiKhac",
                    "ca-nguoi-khac"
                );

                ganText("txtMaCaNguoiKhac", ca?.maCa);

                ganText(
                    "txtTenNVCaNguoiKhac",
                    ca?.hoTen || ca?.tenNV
                );

                ganText(
                    "txtThoiGianMoCaNguoiKhac",
                    dinhDangThoiGian(
                        ca?.thoiGianMo ||
                        ca?.thoiGianMoCa
                    )
                );

                danhDauMenu("");
                break;

            case TRANG_THAI_CA.KHONG_CO_QUYEN:

                hienManHinh(
                    "screenKhongCoQuyen",
                    "khong-co-quyen"
                );

                danhDauMenu("");
                break;

            default:

                hienManHinh(
                    "screenWelcome",
                    "welcome"
                );

                capNhatThongTinWelcome();

                danhDauMenu("");
                break;
        }
    }

    async function moManHinh(screen) {
        try {
            switch (screen) {
                case "welcome":

                    hienThiManHinhTheoCa();
                    return;

                case "mo-ca":

                    moPopupMoCa();
                    return;

                case "ban-hang":

                    await moManHinhBanHang();
                    return;

                case "ca-ban-hang":

                    await moDanhSachCa();
                    return;

                case "tien-dau-ca":

                    if (
                        !coQuyenXemCaBanHang() ||
                        trangThaiCa.trangThai !==
                        TRANG_THAI_CA.CA_CUA_MINH
                    ) {
                        throw new Error(
                            "Bạn chưa có ca bán hàng phù hợp!"
                        );
                    }

                    await moChiTietCa(
                        trangThaiCa.caBanHang.maCa
                    );

                    return;

                default:

                    if (
                        trangThaiCa.trangThai ===
                        TRANG_THAI_CA.CA_NGUOI_KHAC ||
                        trangThaiCa.trangThai ===
                        TRANG_THAI_CA.KHONG_CO_QUYEN
                    ) {
                        throw new Error(
                            "Bạn không thể truy cập chức năng này!"
                        );
                    }

                    if (
                        !window.POSPhienDangNhap
                            ?.coQuyenManHinh?.(screen)
                    ) {
                        throw new Error(
                            "Bạn không có quyền truy cập!"
                        );
                    }

                    const info = THONG_TIN_MAN_HINH[screen];

                    if (!info) {
                        throw new Error(
                            "Không tìm thấy màn hình!"
                        );
                    }

                    hienManHinh(
                        "screenNghiepVu",
                        screen
                    );

                    ganText("txtContentTitle", info.title);

                    ganText(
                        "txtContentDescription",
                        info.description
                    );

                    danhDauMenu(screen);
                    break;
            }
        } catch (error) {
            if (error.name !== "AbortError") {
                baoLoi(layThongBaoLoi(error));
            }
        }
    }

    async function moManHinhBanHang() {
        await lamMoiTrangThaiCa(false);

        if (!coTheBanHang()) {
            hienThiManHinhTheoCa();

            throw new Error(
                "Bạn chưa có ca bán hàng hợp lệ!"
            );
        }

        const event = new CustomEvent("pos:banhang", {
            cancelable: true,
            detail: layTrangThaiCa()
        });

        const chuaXuLy = window.dispatchEvent(event);

        if (chuaXuLy) {
            hienManHinh(
                "screenNghiepVu",
                "ban-hang"
            );

            ganText("txtContentTitle", "Bán hàng");

            ganText(
                "txtContentDescription",
                `Ca bán hàng ${trangThaiCa.caBanHang.maCa} đang hoạt động.`
            );
        }

        danhDauMenu("ban-hang");
    }

    // =========================================================
    // 16. POPUP MỞ CA
    // =========================================================

    function moPopupMoCa() {
        if (!coTheMoCa()) {
            baoLoi(
                "Không thể mở ca. Vui lòng kiểm tra quyền và trạng thái ca hiện tại!"
            );

            return;
        }

        $("formMoCa")?.reset();

        anCanhBao("alertMoCa");

        ganText("txtMoCaTenST", phien.tenST);

        ganText(
            "txtMoCaMaPOS",
            phien.tenPOS
                ? `${phien.maPOS} - ${phien.tenPOS}`
                : phien.maPOS
        );

        ganText("txtMoCaTenNV", phien.tenNV);

        ganGiaTri("txtMoCaTienDauCa", "");

        datTrangThaiXuLy("MoCa", false);

        moModal("modalMoCa");
    }

    async function xacNhanMoCa(event) {
        event?.preventDefault();

        if (dangXuLyTaiChinh()) {
            return;
        }

        anCanhBao("alertMoCa");

        if (!coTheMoCa()) {
            hienCanhBao(
                "alertMoCa",
                "Không thể mở ca tại thời điểm này!"
            );

            return;
        }

        let thanhCong = false;

        try {
            const tienDauCa = docSoTien(
                "txtMoCaTienDauCa",
                true
            );

            dangMoCa = true;

            datTrangThaiXuLy("MoCa", true);

            capNhatNutCaBanHang();

            const data = await postAPI(
                API.OPEN_SHIFT,
                {
                    tienDauCa
                }
            );

            thanhCong = true;

            if (data.shift) {
                trangThaiCa = chuanHoaTrangThaiCa({
                    ...data,
                    shiftStatus:
                        data.shiftStatus || "ACTIVE_SHIFT"
                });
            }

            thongBao(
                data.message || "Mở ca bán hàng thành công!"
            );
        } catch (error) {
            hienCanhBao(
                "alertMoCa",
                layThongBaoLoi(error)
            );
        } finally {
            dangMoCa = false;

            datTrangThaiXuLy("MoCa", false);

            capNhatNutCaBanHang();
        }

        if (!thanhCong) {
            return;
        }

        dongModal("modalMoCa");

        try {
            await lamMoiTrangThaiCa(false);

            if (manHinhHienTai === "ca-ban-hang") {
                await taiDanhSachCa(1);
            } else {
                hienThiManHinhTheoCa();
            }
        } catch {
            capNhatMenu();
            capNhatThongTinWelcome();

            thongBao(
                "Đã mở ca nhưng chưa tải lại được dữ liệu!",
                "warning"
            );
        }
    }

    // =========================================================
    // 17. KHỞI TẠO BỘ LỌC DANH SÁCH CA
    // =========================================================

    function taoOption(value, label) {
        const option = document.createElement("option");

        option.value = value ?? "";
        option.textContent = label ?? "";

        return option;
    }

    function capNhatSelect(
        id,
        items,
        valueField,
        textField,
        selectedValue,
        allLabel,
        locked = false
    ) {
        const select = $(id);

        if (!select) {
            return;
        }

        select.replaceChildren();

        if (!locked) {
            select.append(
                taoOption("", allLabel)
            );
        }

        const values = new Set();

        items.forEach(item => {
            const value = item[valueField];

            if (!value || values.has(value)) {
                return;
            }

            values.add(value);

            const label = item[textField]
                ? `${value} - ${item[textField]}`
                : value;

            select.append(taoOption(value, label));
        });

        if (
            selectedValue &&
            !values.has(selectedValue)
        ) {
            select.append(
                taoOption(selectedValue, selectedValue)
            );
        }

        select.value = selectedValue || "";
        select.disabled = locked;
    }

    function khoiTaoBoLocCa() {
        const homNay = layNgayHomNay();

        const quanLy = coQuyenQuanLyCaBanHang();

        ganGiaTri("filterCaTuNgay", homNay);
        ganGiaTri("filterCaDenNgay", homNay);

        ganGiaTri("filterCaTrangThai", "");
        ganGiaTri("filterCaMaCa", "");

        capNhatSelect(
            "filterCaMaNV",
            [{
                maNV: phien.maNV,
                hoTen: phien.tenNV
            }],
            "maNV",
            "hoTen",
            quanLy ? "" : phien.maNV,
            "Tất cả nhân viên",
            !quanLy
        );

        capNhatSelect(
            "filterCaMaPOS",
            [{
                maPOS: phien.maPOS,
                tenPOS: phien.tenPOS
            }],
            "maPOS",
            "tenPOS",
            quanLy ? "" : phien.maPOS,
            "Tất cả POS",
            !quanLy
        );

        ganText("txtDanhSachTenST", phien.tenST);
        ganText("txtDanhSachTenNV", phien.tenNV);
        ganText("txtDanhSachMaPOS", phien.maPOS);

        ganText(
            "txtPhamViCaBanHang",
            quanLy
                ? "Tất cả ca bán hàng trong siêu thị"
                : "Ca bán hàng của bạn trên POS hiện tại"
        );

        soDong =
            Number(layGiaTri("selectSoDongCa")) || 10;

        trangHienTai = 1;

        daKhoiTaoBoLoc = true;
    }

    function layBoLocCa(trang = 1) {
        const tuNgay = layGiaTri("filterCaTuNgay");

        const denNgay = layGiaTri("filterCaDenNgay");

        if (tuNgay && denNgay && tuNgay > denNgay) {
            throw new Error(
                "Ngày bắt đầu không được lớn hơn ngày kết thúc!"
            );
        }

        const quanLy = coQuyenQuanLyCaBanHang();

        const filter = {
            tuNgay,
            denNgay,
            maNV: quanLy
                ? layGiaTri("filterCaMaNV")
                : phien.maNV,

            maPOS: quanLy
                ? layGiaTri("filterCaMaPOS")
                : phien.maPOS,

            trangThai: layGiaTri("filterCaTrangThai"),

            maCa: layGiaTri("filterCaMaCa").trim(),

            trang: Math.max(1, trang),

            soDong:
                Number(layGiaTri("selectSoDongCa")) || 10
        };

        return filter;
    }

    function taoQueryString(filter) {
        const params = new URLSearchParams();

        Object.entries(filter).forEach(([key, value]) => {
            if (
                value !== null &&
                value !== undefined &&
                value !== ""
            ) {
                params.set(key, String(value));
            }
        });

        return params.toString();
    }

    function capNhatDuLieuBoLoc(data, filter) {
        const quanLy = coQuyenQuanLyCaBanHang();

        const khoaNV =
            !quanLy || data.gioiHanNhanVien === true;

        const khoaPOS =
            !quanLy || data.gioiHanPOS === true;

        const nhanVien = khoaNV
            ? [{
                maNV: phien.maNV,
                hoTen: phien.tenNV
            }]
            : data.danhSachNhanVien || [];

        const pos = khoaPOS
            ? [{
                maPOS: phien.maPOS,
                tenPOS: phien.tenPOS
            }]
            : (data.danhSachPOS || []).filter(item =>
                !item.maST ||
                soSanhMa(item.maST, phien.maST)
            );

        capNhatSelect(
            "filterCaMaNV",
            nhanVien,
            "maNV",
            "hoTen",
            khoaNV ? phien.maNV : filter.maNV,
            "Tất cả nhân viên",
            khoaNV
        );

        capNhatSelect(
            "filterCaMaPOS",
            pos,
            "maPOS",
            "tenPOS",
            khoaPOS ? phien.maPOS : filter.maPOS,
            "Tất cả POS",
            khoaPOS
        );

        ganText(
            "txtDanhSachTenST",
            data.tenST || phien.tenST
        );

        ganText(
            "txtPhamViCaBanHang",
            quanLy
                ? "Tất cả ca bán hàng trong siêu thị"
                : "Ca bán hàng của bạn trên POS hiện tại"
        );
    }

    // =========================================================
    // 18. DANH SÁCH CA BÁN HÀNG
    // =========================================================

    async function moDanhSachCa() {
        if (!coQuyenXemCaBanHang()) {
            throw new Error(
                "Bạn không có quyền xem ca bán hàng!"
            );
        }

        hienManHinh(
            "screenCaBanHang",
            "ca-ban-hang"
        );

        danhDauMenu("ca-ban-hang");

        if (!daKhoiTaoBoLoc) {
            khoiTaoBoLocCa();
        }

        capNhatNutCaBanHang();

        await taiDanhSachCa(trangHienTai);
    }

    function xoaDongDanhSachCa() {
        $("tbodyCaBanHang")
            ?.querySelectorAll("tr[data-generated]")
            .forEach(row => row.remove());
    }

    async function taiDanhSachCa(trang = 1) {
        if (!coQuyenXemCaBanHang()) {
            xoaDongDanhSachCa();

            hienCanhBao(
                "alertDanhSachCa",
                "Bạn không có quyền xem danh sách ca!"
            );

            return;
        }

        controllerDanhSach?.abort();

        controllerDanhSach = new AbortController();

        const requestId = ++lanTaiDanhSach;

        try {
            anCanhBao("alertDanhSachCa");

            if (!dangTrucTuyen()) {
                throw new Error(
                    "Vui lòng kết nối trực tuyến để xem danh sách ca!"
                );
            }

            const filter = layBoLocCa(trang);

            dangTaiDanhSach = true;

            xoaDongDanhSachCa();

            hienThi("rowCaBanHangLoading", true);
            hienThi("rowCaBanHangEmpty", false);

            khoa("btnTimKiemCa", true);
            khoa("btnLamMoiDanhSachCa", true);

            capNhatPhanTrang();

            const query = taoQueryString(filter);

            const data = await getAPI(
                `${API.SHIFT_LIST}?${query}`,
                controllerDanhSach.signal
            );

            if (
                requestId !== lanTaiDanhSach ||
                manHinhHienTai !== "ca-ban-hang"
            ) {
                return;
            }

            if (
                data.maST &&
                !soSanhMa(data.maST, phien.maST)
            ) {
                throw new Error(
                    "Dữ liệu không thuộc siêu thị của POS!"
                );
            }

            if (data.permissions) {
                trangThaiCa.permissions = {
                    ...trangThaiCa.permissions,
                    ...data.permissions
                };

                capNhatMenu();
            }

            if (!coQuyenXemCaBanHang()) {
                throw new Error(
                    "Bạn không còn quyền xem ca bán hàng!"
                );
            }

            const rows = data.danhSachCaBanHang || [];

            if (!Array.isArray(rows)) {
                throw new Error(
                    "Danh sách ca bán hàng không hợp lệ!"
                );
            }

            danhSachCa = rows.map(ca => ({
                ...ca,
                maST: ca.maST || data.maST
            }));

            if (danhSachCa.some(ca => !coTheXemCa(ca))) {
                danhSachCa = [];

                throw new Error(
                    "Máy chủ trả về dữ liệu ngoài phạm vi được phép!"
                );
            }

            trangHienTai =
                Number(data.trang) || filter.trang;

            soDong =
                Number(data.soDong) || filter.soDong;

            tongSoCa =
                Number(data.tongSoCa ?? danhSachCa.length);

            tongSoTrang = Math.max(
                1,
                Number(data.tongSoTrang) ||
                Math.ceil(tongSoCa / soDong)
            );

            capNhatDuLieuBoLoc(data, filter);

            renderDanhSachCa();

            capNhatNutCaBanHang();
        } catch (error) {
            if (
                error.name === "AbortError" ||
                requestId !== lanTaiDanhSach
            ) {
                return;
            }

            danhSachCa = [];

            tongSoCa = 0;
            tongSoTrang = 1;
            trangHienTai = 1;

            xoaDongDanhSachCa();

            ganText("txtTongSoCa", "0");

            hienCanhBao(
                "alertDanhSachCa",
                layThongBaoLoi(error)
            );
        } finally {
            if (requestId === lanTaiDanhSach) {
                dangTaiDanhSach = false;

                hienThi("rowCaBanHangLoading", false);

                khoa("btnTimKiemCa", false);
                khoa("btnLamMoiDanhSachCa", false);

                capNhatPhanTrang();
            }
        }
    }

    function renderDanhSachCa() {
        const tbody = $("tbodyCaBanHang");

        if (!tbody) {
            return;
        }

        xoaDongDanhSachCa();

        hienThi(
            "rowCaBanHangEmpty",
            danhSachCa.length === 0
        );

        ganText("txtTongSoCa", dinhDangSo(tongSoCa));

        const fragment = document.createDocumentFragment();

        danhSachCa.forEach((ca, index) => {
            const row = taoDongTuTemplate(
                "templateRowCaBanHang"
            );

            const dangMo = caDangMo(ca);

            row.dataset.generated = "true";
            row.dataset.maCa = ca.maCa;

            ganTruong(
                row,
                "stt",
                (trangHienTai - 1) * soDong + index + 1
            );

            ganTruong(row, "maCa", ca.maCa);

            ganTruong(
                row,
                "hoTen",
                ca.hoTen || ca.tenNV
            );

            ganTruong(
                row,
                "tenPOS",
                ca.tenPOS || ca.maPOS
            );

            ganTruong(
                row,
                "thoiGianMo",
                dinhDangThoiGian(ca.thoiGianMo)
            );

            ganTruong(
                row,
                "thoiGianDong",
                dinhDangThoiGian(ca.thoiGianDong)
            );

            ganTruong(
                row,
                "tongTienCap",
                dinhDangTien(ca.tongTienCap)
            );

            ganTruong(
                row,
                "tienBanHangThucTe",
                dinhDangTien(
                    ca.tienBanHangThucTe ??
                    ca.tongTienBan
                )
            );

            ganTruong(
                row,
                "tongTienTra",
                dinhDangTien(ca.tongTienTra)
            );

            ganTruong(
                row,
                "soDuTienMat",
                dinhDangTien(ca.soDuTienMat)
            );

            ganTruong(
                row,
                "tienCuoiCaThucTe",
                dangMo
                    ? "—"
                    : dinhDangTien(
                        ca.tienCuoiCaThucTe ??
                        ca.tienCuoiCa
                    )
            );

            const status = row.querySelector(
                '[data-field="trangThai"]'
            );

            if (status) {
                status.textContent = dangMo
                    ? "Đang mở"
                    : "Đã đóng";

                status.classList.add("pos-shift-status");

                status.classList.toggle(
                    "is-open",
                    dangMo
                );

                status.classList.toggle(
                    "is-closed",
                    !dangMo
                );
            }

            const button = row.querySelector(
                '[data-action="view-shift"]'
            );

            if (button) {
                button.dataset.maCa = ca.maCa;
                button.disabled = false;
            }

            fragment.append(row);
        });

        tbody.append(fragment);
    }

    // =========================================================
    // 19. PHÂN TRANG
    // =========================================================

    function capNhatPhanTrang() {
        const start = tongSoCa === 0
            ? 0
            : (trangHienTai - 1) * soDong + 1;

        const end = Math.min(
            trangHienTai * soDong,
            tongSoCa
        );

        ganText(
            "txtThongTinPhanTrangCa",
            `Hiển thị ${start} - ${end} trong ${tongSoCa} ca`
        );

        ganText(
            "txtTrangHienTaiCa",
            `${trangHienTai} / ${tongSoTrang}`
        );

        const first =
            dangTaiDanhSach || trangHienTai <= 1;

        const last =
            dangTaiDanhSach ||
            trangHienTai >= tongSoTrang;

        khoa("btnTrangDauCa", first);
        khoa("btnTrangTruocCa", first);

        khoa("btnTrangSauCa", last);
        khoa("btnTrangCuoiCa", last);
    }

    async function chuyenTrangCa(trang) {
        if (dangTaiDanhSach) {
            return;
        }

        const page = Math.max(
            1,
            Math.min(trang, tongSoTrang)
        );

        await taiDanhSachCa(page);
    }

    // =========================================================
    // 20. CHI TIẾT CA BÁN HÀNG
    // =========================================================

    async function moChiTietCa(maCa) {
        if (!coQuyenXemCaBanHang()) {
            throw new Error(
                "Bạn không có quyền xem chi tiết ca!"
            );
        }

        if (!maCa) {
            throw new Error("Mã ca không hợp lệ!");
        }

        hienManHinh(
            "screenChiTietCaBanHang",
            "chi-tiet-ca"
        );

        danhDauMenu("ca-ban-hang");

        await taiChiTietCa(maCa);
    }

    async function taiChiTietCa(maCa) {
        if (!maCa) {
            return;
        }

        controllerChiTiet?.abort();

        controllerChiTiet = new AbortController();

        const requestId = ++lanTaiChiTiet;

        maCaDangXem = maCa;

        chiTietCa = null;
        giaoDichDangHuy = null;

        dangTaiChiTiet = true;

        hienThi("loadingChiTietCa", true);
        hienThi("contentChiTietCa", false);

        anCanhBao("alertChiTietCa");
        anCanhBao("alertCanhBaoSoDu");

        khoa("btnLamMoiChiTietCa", true);
        khoa("btnBoSungTien", true);

        try {
            if (!dangTrucTuyen()) {
                throw new Error(
                    "Vui lòng kết nối trực tuyến để xem chi tiết ca!"
                );
            }

            if (!coQuyenXemCaBanHang()) {
                throw new Error(
                    "Bạn không có quyền xem chi tiết ca!"
                );
            }

            const data = await getAPI(
                `${API.SHIFT_DETAILS}/${encodeURIComponent(maCa)}`,
                controllerChiTiet.signal
            );

            if (
                requestId !== lanTaiChiTiet ||
                manHinhHienTai !== "chi-tiet-ca"
            ) {
                return;
            }

            const ca = {
                ...(data.shift || {}),
                ...(data.chiTietCa || {})
            };

            if (
                !ca.maCa ||
                !soSanhMa(ca.maCa, maCa)
            ) {
                throw new Error(
                    "Thông tin ca bán hàng không hợp lệ!"
                );
            }

            if (data.permissions) {
                trangThaiCa.permissions = {
                    ...trangThaiCa.permissions,
                    ...data.permissions
                };

                capNhatMenu();
            }

            if (!coTheXemCa(ca)) {
                throw new Error(
                    "Bạn không được phép xem ca bán hàng này!"
                );
            }

            chiTietCa = {
                ...data,
                chiTietCa: ca,
                danhSachCapTien:
                    data.danhSachCapTien || []
            };

            renderChiTietCa();

            renderLichSuCapTien();

            hienThi("contentChiTietCa", true);
        } catch (error) {
            if (
                error.name === "AbortError" ||
                requestId !== lanTaiChiTiet
            ) {
                return;
            }

            chiTietCa = null;

            hienCanhBao(
                "alertChiTietCa",
                layThongBaoLoi(error)
            );
        } finally {
            if (requestId === lanTaiChiTiet) {
                dangTaiChiTiet = false;

                hienThi("loadingChiTietCa", false);

                khoa("btnLamMoiChiTietCa", false);

                capNhatNutTaiChinh();
            }
        }
    }

    // =========================================================
    // 21. HIỂN THỊ THÔNG TIN CHI TIẾT CA
    // =========================================================

    function renderChiTietCa() {
        if (!chiTietCa) {
            return;
        }

        const ca = chiTietCa.chiTietCa;
        const tc = chiTietCa.taiChinh || {};

        const dangMo = caDangMo(ca);

        const status = dangMo
            ? "Đang mở"
            : "Đã đóng";

        ganText("txtChiTietMaCaTieuDe", ca.maCa);
        ganText("txtChiTietMaCa", ca.maCa);

        ganText(
            "txtChiTietTenST",
            ca.tenST || phien.tenST
        );

        ganText(
            "txtChiTietTenPOS",
            ca.tenPOS || ca.maPOS
        );

        ganText("txtChiTietMaNV", ca.maNV);

        ganText(
            "txtChiTietTenNV",
            ca.hoTen || ca.tenNV
        );

        ganText(
            "txtChiTietThoiGianMo",
            dinhDangThoiGian(ca.thoiGianMo)
        );

        ganText(
            "txtChiTietThoiGianDong",
            dinhDangThoiGian(ca.thoiGianDong)
        );

        ganText("txtChiTietTrangThai", status);

        ganText("badgeChiTietTrangThaiCa", status);

        const badge = $("badgeChiTietTrangThaiCa");

        badge?.classList.toggle("is-open", dangMo);

        badge?.classList.toggle("is-closed", !dangMo);

        const thongKe = {
            SoLanBoSung: ca.soLanBoSung,
            SoLanHuy: ca.soLanHuy,
            TongSoDonHang: ca.tongSoDonHang,
            SoDonDaThanhToan: ca.soDonDaThanhToan,
            TongSoPhieuTraHang: ca.tongSoPhieuTraHang,
            SoDonChenhLech: tc.soDonChenhLech
        };

        Object.entries(thongKe).forEach(([key, value]) => {
            ganText(
                `txtChiTiet${key}`,
                dinhDangSo(value)
            );
        });

        const taiChinh = {
            TongTienCap:
                tc.tongTienCap ?? ca.tongTienCap,

            TienBanHang:
                tc.tienBanHang ??
                ca.tienBanHangThucTe ??
                ca.tongTienBan,

            TienTraHang:
                tc.tienTraHang ?? ca.tongTienTra,

            SoDuTienMat:
                tc.tienMat ??
                chiTietCa.soDuTienMat ??
                ca.soDuTienMat,

            TienCuoiCa:
                tc.tienCuoiCa ??
                ca.tienCuoiCaThucTe ??
                ca.tienCuoiCa,

            TienDauCa:
                tc.tienDauCa ?? ca.tienDauCa,

            TienBoSung:
                tc.tienBoSung ?? ca.tienBoSung,

            TongTienHuy:
                tc.tongTienHuy ?? ca.tongTienHuy,

            TongTienCapHieuLuc:
                tc.tongTienCap ?? ca.tongTienCap,

            ThanhToanTienMat:
                tc.tienThanhToanTienMat,

            ThanhToanChuyenKhoan:
                tc.tienThanhToanChuyenKhoan,

            ThanhToanMomo:
                tc.tienThanhToanMomo,

            ThanhToanCOD:
                tc.tienThanhToanCOD,

            ThanhToanKhac:
                tc.tienThanhToanKhac,

            ThanhToanOnline:
                tc.tienThanhToanOnline,

            TongTienThanhToan:
                tc.tongTienThanhToan,

            TongTienThua:
                tc.tongTienThua,

            ChenhLechThanhToan:
                tc.chenhLechThanhToan
        };

        Object.entries(taiChinh).forEach(([key, value]) => {
            ganText(
                `txtChiTiet${key}`,
                dinhDangTien(value)
            );
        });

        if (dangMo) {
            ganText("txtChiTietTienCuoiCa", "—");
        }

        if (chiTietCa.canhBaoSoDu) {
            hienCanhBao(
                "alertCanhBaoSoDu",
                typeof chiTietCa.canhBaoSoDu === "string"
                    ? chiTietCa.canhBaoSoDu
                    : "Số dư tiền mặt của ca đang không hợp lệ!"
            );
        } else {
            anCanhBao("alertCanhBaoSoDu");
        }

        hienThi("btnBoSungTien", true);
    }

    // =========================================================
    // 22. LỊCH SỬ CẤP TIỀN
    // =========================================================

    function laySoDuTienMat() {
        return chuyenSo(
            chiTietCa?.taiChinh?.tienMat ??
            chiTietCa?.soDuTienMat ??
            chiTietCa?.chiTietCa?.soDuTienMat
        );
    }

    function layTongTienCap() {
        return chuyenSo(
            chiTietCa?.taiChinh?.tongTienCap ??
            chiTietCa?.chiTietCa?.tongTienCap
        );
    }

    function coTheBoSungTien() {
        const ca = chiTietCa?.chiTietCa;

        return Boolean(
            dangTrucTuyen() &&
            !dangTaiChiTiet &&
            !dangXuLyTaiChinh() &&
            caDangMo(ca) &&
            coTheXemCa(ca) &&
            chiTietCa?.canSupplement === true
        );
    }

    function coTheHuyTien(giaoDich) {
        const ca = chiTietCa?.chiTietCa;

        return Boolean(
            dangTrucTuyen() &&
            !dangTaiChiTiet &&
            !dangXuLyTaiChinh() &&
            caDangMo(ca) &&
            coTheXemCa(ca) &&
            giaoDich &&
            soSanhMa(giaoDich.maCa, ca.maCa) &&
            Number(giaoDich.trangThai) === 1 &&
            giaoDich.canCancel === true &&
            laySoDuTienMat() >=
            chuyenSo(giaoDich.soTienHieuLuc)
        );
    }

    function renderLichSuCapTien() {
        const tbody = $("tbodyLichSuCapTien");

        if (!tbody || !chiTietCa) {
            return;
        }

        tbody.querySelectorAll("tr[data-generated]")
            .forEach(row => row.remove());

        const transactions = chiTietCa.danhSachCapTien;

        hienThi(
            "rowLichSuCapTienEmpty",
            transactions.length === 0
        );

        const fragment = document.createDocumentFragment();

        let tongTien = 0;
        let tongHieuLuc = 0;

        transactions.forEach((item, index) => {
            const row = taoDongTuTemplate(
                "templateRowLichSuCapTien"
            );

            row.dataset.generated = "true";
            row.dataset.maTdc = item.maTDC;

            const hieuLuc = Number(item.trangThai) === 1;

            row.classList.toggle(
                "is-cancelled",
                !hieuLuc
            );

            tongTien += chuyenSo(item.soTien);

            tongHieuLuc += chuyenSo(
                item.soTienHieuLuc
            );

            ganTruong(row, "stt", index + 1);

            ganTruong(row, "maTDC", item.maTDC);

            ganTruong(
                row,
                "tenLoai",
                item.tenLoai ||
                (Number(item.loai) === 0
                    ? "Đầu Ca"
                    : "Bổ Sung")
            );

            ganTruong(
                row,
                "thoiGian",
                dinhDangThoiGian(item.thoiGian)
            );

            ganTruong(
                row,
                "tenNVCapTien",
                item.tenNVCapTien
            );

            ganTruong(
                row,
                "tenNVNhanTien",
                item.tenNVNhanTien
            );

            ganTruong(
                row,
                "soTien",
                dinhDangTien(item.soTien)
            );

            ganTruong(
                row,
                "soTienHieuLuc",
                dinhDangTien(item.soTienHieuLuc)
            );

            ganTruong(row, "ghiChu", item.ghiChu);

            ganTruong(
                row,
                "tenTrangThai",
                item.tenTrangThai ||
                (hieuLuc ? "Hiệu Lực" : "Đã Hủy")
            );

            ganTruong(
                row,
                "tenNVHuy",
                item.tenNVHuy
            );

            ganTruong(
                row,
                "thoiGianHuy",
                dinhDangThoiGian(item.thoiGianHuy)
            );

            ganTruong(row, "lyDoHuy", item.lyDoHuy);

            const badge = row.querySelector(
                '[data-field="tenTrangThai"]'
            );

            badge?.classList.toggle(
                "is-active",
                hieuLuc
            );

            badge?.classList.toggle(
                "is-cancelled",
                !hieuLuc
            );

            const button = row.querySelector(
                '[data-action="cancel-cash"]'
            );

            if (button) {
                button.dataset.maTdc = item.maTDC;

                button.hidden = false;

                button.classList.remove("d-none");

                button.disabled = !coTheHuyTien(item);

                button.title = !hieuLuc
                    ? "Giao dịch đã bị hủy"
                    : !caDangMo(chiTietCa.chiTietCa)
                        ? "Ca bán hàng đã đóng"
                        : "Hủy giao dịch cấp tiền";
            }

            fragment.append(row);
        });

        tbody.append(fragment);

        ganText(
            "txtTongSoGiaoDichCapTien",
            dinhDangSo(transactions.length)
        );

        ganText(
            "txtTongTienLichSuCap",
            dinhDangTien(tongTien)
        );

        ganText(
            "txtTongTienLichSuHieuLuc",
            dinhDangTien(tongHieuLuc)
        );
    }

    function capNhatNutTaiChinh() {
        khoa(
            "btnBoSungTien",
            !coTheBoSungTien()
        );

        $("tbodyLichSuCapTien")
            ?.querySelectorAll(
                '[data-action="cancel-cash"]'
            )
            .forEach(button => {
                const transaction =
                    chiTietCa?.danhSachCapTien?.find(
                        item =>
                            item.maTDC === button.dataset.maTdc
                    );

                button.disabled =
                    !coTheHuyTien(transaction);
            });

        khoa(
            "btnXacNhanBoSungTien",
            !coTheBoSungTien()
        );

        khoa(
            "btnXacNhanHuyTien",
            !coTheHuyTien(giaoDichDangHuy)
        );
    }

    // =========================================================
    // 23. XÁC NHẬN TÀI KHOẢN
    // =========================================================

    function canXacNhanTaiKhoan(loai) {
        const ca = chiTietCa?.chiTietCa;

        if (!ca) {
            return true;
        }

        // Chủ ca không được tự xác nhận giao dịch của mình.
        if (laCaCuaMinh(ca)) {
            return true;
        }

        // Chỉ cho phép xử lý trực tiếp khi người quản lý
        // đang thao tác trên ca của nhân viên khác.
        if (!coQuyenQuanLyCaBanHang()) {
            return true;
        }

        const permissions = {
            ...trangThaiCa.permissions,
            ...(chiTietCa.permissions || {})
        };

        if (loai === "BoSung") {
            const coQuyenBoSung =
                permissions.canSupplementInitialCash ??
                coQuyen(QUYEN.BO_SUNG_TIEN);

            return !(
                coQuyenBoSung === true &&
                chiTietCa.requireSupplementAuthorization === false
            );
        }

        const coQuyenHuy =
            permissions.canCancelInitialCash ??
            coQuyen(QUYEN.HUY_TIEN);

        return !(
            coQuyenHuy === true &&
            chiTietCa.requireCancelAuthorization === false
        );
    }

    function cauHinhXacNhan(loai) {
        const required = canXacNhanTaiKhoan(loai);

        const groupId = loai === "BoSung"
            ? "groupXacNhanBoSungTien"
            : "groupXacNhanHuyTien";

        hienThi(groupId, required);

        hienThi(
            `group${loai}XacNhanTrucTiep`,
            !required
        );

        ganText(
            `txt${loai}NguoiXacNhanTrucTiep`,
            phien.tenNV
        );

        const username = $(`txt${loai}TenDNXacNhan`);

        const password = $(`txt${loai}MatKhauXacNhan`);

        if (username) {
            username.value = "";
            username.disabled = !required;
            username.required = required;
        }

        if (password) {
            password.value = "";
            password.type = "password";
            password.disabled = !required;
            password.required = required;
        }
    }

    function layTaiKhoanXacNhan(loai) {
        if (!canXacNhanTaiKhoan(loai)) {
            return null;
        }

        const tenDN = layGiaTri(
            `txt${loai}TenDNXacNhan`
        ).trim();

        const matKhau = layGiaTri(
            `txt${loai}MatKhauXacNhan`
        );

        if (!tenDN) {
            throw new Error(
                "Vui lòng nhập tên đăng nhập xác nhận!"
            );
        }

        if (!matKhau) {
            throw new Error(
                "Vui lòng nhập mật khẩu xác nhận!"
            );
        }

        if (soSanhMa(tenDN, phien.tenDN)) {
            throw new Error(
                "Không được sử dụng tài khoản đang đăng nhập để tự xác nhận!"
            );
        }

        return {
            tenDN,
            matKhau
        };
    }

    function xoaTaiKhoanXacNhan(loai) {
        ganGiaTri(`txt${loai}TenDNXacNhan`, "");

        const password = $(`txt${loai}MatKhauXacNhan`);

        if (password) {
            password.value = "";
            password.type = "password";
        }

        document.querySelectorAll("[data-password-target]")
            .forEach(button => {
                const target = button.dataset.passwordTarget
                    ?.replace(/^#/, "");

                if (target === password?.id) {
                    button.setAttribute(
                        "aria-pressed",
                        "false"
                    );

                    button.querySelector("use")
                        ?.setAttribute(
                            "href",
                            "#icon-eye"
                        );
                }
            });
    }

    function toggleMatKhau(button) {
        const id = button.dataset.passwordTarget
            ?.replace(/^#/, "");

        const input = $(id);

        if (!input || input.disabled) {
            return;
        }

        const show = input.type === "password";

        input.type = show ? "text" : "password";

        button.setAttribute(
            "aria-pressed",
            String(show)
        );

        button.title = show
            ? "Ẩn mật khẩu"
            : "Hiện mật khẩu";

        button.querySelector("use")
            ?.setAttribute(
                "href",
                show ? "#icon-eye-off" : "#icon-eye"
            );
    }

    // =========================================================
    // 24. POPUP BỔ SUNG TIỀN
    // =========================================================

    function moPopupBoSungTien() {
        if (!coTheBoSungTien()) {
            baoLoi(
                "Ca bán hàng không cho phép bổ sung tiền!"
            );

            return;
        }

        const ca = chiTietCa.chiTietCa;

        $("formBoSungTien")?.reset();

        anCanhBao("alertBoSungTien");

        ganText("txtBoSungMaCa", ca.maCa);

        ganText(
            "txtBoSungNguoiNhan",
            ca.hoTen || ca.tenNV
        );

        ganText(
            "txtBoSungTongTienHienTai",
            dinhDangTien(layTongTienCap())
        );

        ganGiaTri("txtBoSungSoTien", "");
        ganGiaTri("txtBoSungGhiChu", "");

        cauHinhXacNhan("BoSung");

        capNhatTongTienSauBoSung();

        datTrangThaiXuLy("BoSungTien", false);

        moModal("modalBoSungTien");
    }

    function capNhatTongTienSauBoSung() {
        let soTien = 0;

        try {
            soTien = docSoTien(
                "txtBoSungSoTien",
                true
            );
        } catch {
            soTien = 0;
        }

        ganText(
            "txtBoSungTongTienSau",
            dinhDangTien(layTongTienCap() + soTien)
        );
    }

    async function xacNhanBoSungTien(event) {
        event?.preventDefault();

        if (dangXuLyTaiChinh()) {
            return;
        }

        anCanhBao("alertBoSungTien");

        if (!coTheBoSungTien()) {
            hienCanhBao(
                "alertBoSungTien",
                "Không thể bổ sung tiền cho ca này!"
            );

            return;
        }

        const maCa = chiTietCa.chiTietCa.maCa;

        let thanhCong = false;

        try {
            const soTien = docSoTien(
                "txtBoSungSoTien"
            );

            const ghiChu = layGiaTri(
                "txtBoSungGhiChu"
            ).trim();

            const xacNhan = layTaiKhoanXacNhan(
                "BoSung"
            );

            dangBoSungTien = true;

            datTrangThaiXuLy("BoSungTien", true);

            capNhatNutTaiChinh();

            const data = await postAPI(
                API.SUPPLEMENT,
                {
                    maCa,
                    soTien,
                    ghiChu: ghiChu || null,
                    xacNhan
                }
            );

            thanhCong = true;

            thongBao(
                data.message ||
                "Bổ sung tiền thành công!"
            );
        } catch (error) {
            hienCanhBao(
                "alertBoSungTien",
                layThongBaoLoi(error)
            );

            ganGiaTri(
                "txtBoSungMatKhauXacNhan",
                ""
            );
        } finally {
            dangBoSungTien = false;

            datTrangThaiXuLy("BoSungTien", false);

            capNhatNutTaiChinh();
        }

        if (thanhCong) {
            dongModal("modalBoSungTien");

            xoaTaiKhoanXacNhan("BoSung");

            await lamMoiSauGiaoDich(maCa);
        }
    }

    // =========================================================
    // 25. POPUP HỦY TIỀN
    // =========================================================

    function moPopupHuyTien(maTDC) {
        const item = chiTietCa?.danhSachCapTien
            ?.find(transaction =>
                transaction.maTDC === maTDC
            );

        if (!item) {
            baoLoi("Không tìm thấy giao dịch cấp tiền!");

            return;
        }

        if (!caDangMo(chiTietCa.chiTietCa)) {
            baoLoi(
                "Không được hủy tiền khi ca bán hàng đã đóng!"
            );

            return;
        }

        if (Number(item.trangThai) !== 1) {
            baoLoi("Giao dịch này đã bị hủy!");

            return;
        }

        if (!coTheHuyTien(item)) {
            baoLoi(
                "Giao dịch không đủ điều kiện để hủy!"
            );

            return;
        }

        giaoDichDangHuy = item;

        $("formHuyTien")?.reset();

        anCanhBao("alertHuyTien");

        const soTien = chuyenSo(item.soTienHieuLuc);

        const tongTienSau = layTongTienCap() - soTien;

        const soDuSau = laySoDuTienMat() - soTien;

        ganText("txtHuyTienMaTDC", item.maTDC);

        ganText("txtHuyTienMaCa", item.maCa);

        ganText(
            "txtHuyTienLoai",
            item.tenLoai ||
            (Number(item.loai) === 0
                ? "Đầu Ca"
                : "Bổ Sung")
        );

        ganText(
            "txtHuyTienThoiGianCap",
            dinhDangThoiGian(item.thoiGian)
        );

        ganText(
            "txtHuyTienNguoiCap",
            item.tenNVCapTien
        );

        ganText(
            "txtHuyTienNguoiNhan",
            item.tenNVNhanTien
        );

        ganText(
            "txtHuyTienTongTienHienTai",
            dinhDangTien(layTongTienCap())
        );

        ganText(
            "txtHuyTienSoTien",
            dinhDangTien(soTien)
        );

        ganText(
            "txtHuyTienTongTienSau",
            dinhDangTien(tongTienSau)
        );

        ganText(
            "txtHuyTienSoDuTienMatSau",
            dinhDangTien(soDuSau)
        );

        hienThi(
            "groupHuyTienSoDuKhongHopLe",
            soDuSau < 0
        );

        ganGiaTri("txtHuyTienLyDo", "");

        cauHinhXacNhan("HuyTien");

        datTrangThaiXuLy("HuyTien", false);

        khoa("btnXacNhanHuyTien", soDuSau < 0);

        moModal("modalHuyTien");
    }

    async function xacNhanHuyTien(event) {
        event?.preventDefault();

        if (dangXuLyTaiChinh()) {
            return;
        }

        anCanhBao("alertHuyTien");

        if (!coTheHuyTien(giaoDichDangHuy)) {
            hienCanhBao(
                "alertHuyTien",
                "Giao dịch không còn đủ điều kiện để hủy!"
            );

            return;
        }

        const maCa = giaoDichDangHuy.maCa;

        let thanhCong = false;

        try {
            const lyDoHuy = layGiaTri(
                "txtHuyTienLyDo"
            ).trim();

            if (!lyDoHuy) {
                throw new Error(
                    "Vui lòng nhập lý do hủy tiền!"
                );
            }

            const xacNhan = layTaiKhoanXacNhan(
                "HuyTien"
            );

            const maTDC = giaoDichDangHuy.maTDC;

            dangHuyTien = true;

            datTrangThaiXuLy("HuyTien", true);

            capNhatNutTaiChinh();

            const data = await postAPI(
                API.CANCEL_CASH,
                {
                    maCa,
                    maTDC,
                    lyDoHuy,
                    xacNhan
                }
            );

            thanhCong = true;

            thongBao(
                data.message ||
                "Hủy giao dịch cấp tiền thành công!"
            );
        } catch (error) {
            hienCanhBao(
                "alertHuyTien",
                layThongBaoLoi(error)
            );

            ganGiaTri(
                "txtHuyTienMatKhauXacNhan",
                ""
            );
        } finally {
            dangHuyTien = false;

            datTrangThaiXuLy("HuyTien", false);

            capNhatNutTaiChinh();
        }

        if (thanhCong) {
            dongModal("modalHuyTien");

            xoaTaiKhoanXacNhan("HuyTien");

            giaoDichDangHuy = null;

            await lamMoiSauGiaoDich(maCa);
        }
    }

    // =========================================================
    // 26. LÀM MỚI SAU GIAO DỊCH
    // =========================================================

    async function lamMoiSauGiaoDich(maCa) {
        const tasks = [
            lamMoiTrangThaiCa(false)
        ];

        if (
            manHinhHienTai === "chi-tiet-ca" &&
            soSanhMa(maCaDangXem, maCa)
        ) {
            tasks.push(taiChiTietCa(maCa));
        }

        if (manHinhHienTai === "ca-ban-hang") {
            tasks.push(taiDanhSachCa(trangHienTai));
        }

        const results = await Promise.allSettled(tasks);

        if (
            results.some(result =>
                result.status === "rejected"
            )
        ) {
            thongBao(
                "Giao dịch đã thành công nhưng chưa cập nhật được toàn bộ dữ liệu!",
                "warning"
            );
        }

        capNhatNutCaBanHang();
        capNhatNutTaiChinh();
    }

    // =========================================================
    // 27. ĐĂNG XUẤT
    // =========================================================

    async function dangXuat() {
        if (dangDangXuat || dangXuLyTaiChinh()) {
            return;
        }

        dangDangXuat = true;

        khoa("btnXacNhanDangXuat", true);
        khoa("btnDangXuatKhoiTao", true);

        try {
            controllerDanhSach?.abort();
            controllerChiTiet?.abort();

            xoaTaiKhoanXacNhan("BoSung");
            xoaTaiKhoanXacNhan("HuyTien");

            if (!window.POSPhienDangNhap?.dangXuat) {
                throw new Error(
                    "Không tìm thấy module đăng xuất!"
                );
            }

            const result =
                await window.POSPhienDangNhap.dangXuat();

            if (result === false) {
                throw new Error(
                    "Đăng xuất không thành công!"
                );
            }

            window.POSKetNoi?.dung?.();

            window.location.replace(API.LOGIN);
        } catch (error) {
            baoLoi(layThongBaoLoi(error));

            dangDangXuat = false;

            khoa("btnXacNhanDangXuat", false);
            khoa("btnDangXuatKhoiTao", false);
        }
    }

    // =========================================================
    // 28. ĐĂNG KÝ SỰ KIỆN MÀN HÌNH CHÍNH
    // =========================================================

    function dangKySuKienChung() {
        ganSuKien(
            "btnToggleSidebar",
            "click",
            toggleSidebar
        );

        ganSuKien("btnAccount", "click", event => {
            event.stopPropagation();

            toggleMenuTaiKhoan();
        });

        document.addEventListener("click", event => {
            if (!event.target.closest("#posAccount")) {
                dongMenuTaiKhoan();
            }

            const button = event.target.closest(
                "[data-password-target]"
            );

            if (button) {
                event.preventDefault();

                toggleMatKhau(button);
            }
        });

        document.addEventListener("keydown", event => {
            if (event.key === "Escape") {
                dongMenuTaiKhoan();
            }
        });

        ganSuKien(
            "btnThongTinTaiKhoan",
            "click",
            () => {
                hienThiThongTinNhanVien();

                moModal("modalThongTinTaiKhoan");
            }
        );

        ganSuKien("btnDangXuat", "click", () => {
            moModal("modalDangXuat");
        });

        ganSuKien(
            "btnXacNhanDangXuat",
            "click",
            dangXuat
        );

        ganSuKien(
            "btnDangXuatKhongCoQuyen",
            "click",
            dangXuat
        );

        ganSuKien(
            "btnDangXuatCaNguoiKhac",
            "click",
            dangXuat
        );

        ganSuKien(
            "btnDangXuatKhoiTao",
            "click",
            dangXuat
        );

        ganSuKien(
            "btnThuLaiKhoiTao",
            "click",
            khoiTao
        );

        ganSuKien(
            "posSidebarMenu",
            "click",
            event => {
                const button = event.target.closest(
                    ".pos-menu-link[data-screen]"
                );

                if (
                    !button ||
                    button.disabled ||
                    button.hidden
                ) {
                    return;
                }

                event.preventDefault();

                void moManHinh(button.dataset.screen);
            }
        );

        ganSuKien(
            "btnWelcomeMoCa",
            "click",
            moPopupMoCa
        );

        ganSuKien(
            "btnWelcomeBanHang",
            "click",
            () => void moManHinh("ban-hang")
        );

        ganSuKien(
            "btnDanhSachMoCa",
            "click",
            moPopupMoCa
        );

        ganSuKien(
            "btnDanhSachBanHang",
            "click",
            () => void moManHinh("ban-hang")
        );
    }

    // =========================================================
    // 29. ĐĂNG KÝ SỰ KIỆN DANH SÁCH CA
    // =========================================================

    function dangKySuKienDanhSachCa() {
        ganSuKien(
            "formLocCaBanHang",
            "submit",
            event => {
                event.preventDefault();

                void taiDanhSachCa(1);
            }
        );

        ganSuKien(
            "btnDatLaiBoLocCa",
            "click",
            event => {
                event.preventDefault();

                khoiTaoBoLocCa();

                void taiDanhSachCa(1);
            }
        );

        ganSuKien(
            "btnLamMoiDanhSachCa",
            "click",
            () => {
                void taiDanhSachCa(trangHienTai);
            }
        );

        ganSuKien(
            "selectSoDongCa",
            "change",
            () => {
                soDong = Number(
                    layGiaTri("selectSoDongCa")
                ) || 10;

                void taiDanhSachCa(1);
            }
        );

        ganSuKien(
            "btnTrangDauCa",
            "click",
            () => void chuyenTrangCa(1)
        );

        ganSuKien(
            "btnTrangTruocCa",
            "click",
            () => void chuyenTrangCa(trangHienTai - 1)
        );

        ganSuKien(
            "btnTrangSauCa",
            "click",
            () => void chuyenTrangCa(trangHienTai + 1)
        );

        ganSuKien(
            "btnTrangCuoiCa",
            "click",
            () => void chuyenTrangCa(tongSoTrang)
        );

        ganSuKien(
            "tbodyCaBanHang",
            "click",
            event => {
                const button = event.target.closest(
                    '[data-action="view-shift"]'
                );

                if (!button || button.disabled) {
                    return;
                }

                event.preventDefault();

                const maCa = button.dataset.maCa;

                const ca = danhSachCa.find(
                    item => item.maCa === maCa
                );

                if (!ca || !coTheXemCa(ca)) {
                    baoLoi(
                        "Bạn không được phép xem ca này!"
                    );

                    return;
                }

                void moChiTietCa(maCa).catch(error => {
                    baoLoi(layThongBaoLoi(error));
                });
            }
        );

        ganSuKien(
            "btnQuayLaiDanhSachCa",
            "click",
            () => void moManHinh("ca-ban-hang")
        );

        ganSuKien(
            "btnLamMoiChiTietCa",
            "click",
            () => {
                if (maCaDangXem) {
                    void taiChiTietCa(maCaDangXem);
                }
            }
        );

        ganSuKien(
            "btnBoSungTien",
            "click",
            moPopupBoSungTien
        );

        ganSuKien(
            "tbodyLichSuCapTien",
            "click",
            event => {
                const button = event.target.closest(
                    '[data-action="cancel-cash"]'
                );

                if (!button || button.disabled) {
                    return;
                }

                event.preventDefault();

                moPopupHuyTien(button.dataset.maTdc);
            }
        );
    }

    // =========================================================
    // 30. ĐĂNG KÝ SỰ KIỆN POPUP
    // =========================================================

    function ganSuKienForm(suffix, handler) {
        const form = $(`form${suffix}`);

        const button = $(`btnXacNhan${suffix}`);

        form?.addEventListener("submit", handler);

        if (
            button &&
            (
                button.type !== "submit" ||
                !form ||
                button.form !== form
            )
        ) {
            button.addEventListener("click", handler);
        }

        ganSuKien(
            `modal${suffix}`,
            "hide.bs.modal",
            event => {
                if (dangXuLyTaiChinh()) {
                    event.preventDefault();
                }
            }
        );
    }

    function dangKySuKienPopup() {
        ganSuKienForm("MoCa", xacNhanMoCa);

        ganSuKienForm(
            "BoSungTien",
            xacNhanBoSungTien
        );

        ganSuKienForm("HuyTien", xacNhanHuyTien);

        ganSuKien(
            "modalMoCa",
            "shown.bs.modal",
            () => {
                $("txtMoCaTienDauCa")?.focus();
            }
        );

        ganSuKien(
            "modalMoCa",
            "hidden.bs.modal",
            () => {
                $("formMoCa")?.reset();

                anCanhBao("alertMoCa");
            }
        );

        ganSuKien(
            "txtMoCaTienDauCa",
            "blur",
            () => {
                dinhDangInputTien("txtMoCaTienDauCa");
            }
        );

        ganSuKien(
            "modalBoSungTien",
            "shown.bs.modal",
            () => {
                $("txtBoSungSoTien")?.focus();
            }
        );

        ganSuKien(
            "modalBoSungTien",
            "hidden.bs.modal",
            () => {
                xoaTaiKhoanXacNhan("BoSung");

                $("formBoSungTien")?.reset();

                anCanhBao("alertBoSungTien");
            }
        );

        ganSuKien(
            "txtBoSungSoTien",
            "input",
            capNhatTongTienSauBoSung
        );

        ganSuKien(
            "txtBoSungSoTien",
            "blur",
            () => {
                dinhDangInputTien("txtBoSungSoTien");

                capNhatTongTienSauBoSung();
            }
        );

        ganSuKien(
            "modalHuyTien",
            "shown.bs.modal",
            () => {
                $("txtHuyTienLyDo")?.focus();
            }
        );

        ganSuKien(
            "modalHuyTien",
            "hidden.bs.modal",
            () => {
                xoaTaiKhoanXacNhan("HuyTien");

                $("formHuyTien")?.reset();

                giaoDichDangHuy = null;

                anCanhBao("alertHuyTien");
            }
        );
    }

    // =========================================================
    // 31. ĐĂNG KÝ SỰ KIỆN KẾT NỐI
    // =========================================================

    function dangKySuKienKetNoi() {
        window.addEventListener(
            "pos:ketnoi",
            event => {
                capNhatKetNoi(
                    event.detail?.trangThai ||
                    window.POSKetNoi?.layTrangThai?.()
                );
            }
        );

        window.addEventListener(
            "pos:matketnoi",
            () => {
                capNhatKetNoi("OFFLINE");
            }
        );

        window.addEventListener(
            "pos:khoiphucketnoi",
            () => {
                void xuLyKhoiPhucKetNoi();
            }
        );

        window.addEventListener("offline", () => {
            capNhatKetNoi("OFFLINE");
        });

        window.addEventListener("online", async () => {
            if (!window.POSKetNoi) {
                await xuLyKhoiPhucKetNoi();
            } else {
                await kiemTraKetNoi();
            }
        });

        window.addEventListener("pagehide", () => {
            controllerDanhSach?.abort();

            controllerChiTiet?.abort();

            window.POSKetNoi?.dung?.();

            xoaTaiKhoanXacNhan("BoSung");

            xoaTaiKhoanXacNhan("HuyTien");
        });

        window.addEventListener("pageshow", event => {
            if (event.persisted && daKhoiTao) {
                window.POSKetNoi?.batDau?.();

                void kiemTraKetNoi().then(online => {
                    if (online) {
                        void xuLyKhoiPhucKetNoi();
                    }
                });
            }
        });
    }

    function dangKyTatCaSuKien() {
        if (daGanSuKien) {
            return;
        }

        dangKySuKienChung();

        dangKySuKienDanhSachCa();

        dangKySuKienPopup();

        dangKySuKienKetNoi();

        daGanSuKien = true;
    }

    // =========================================================
    // 32. LOADING VÀ LỖI KHỞI TẠO
    // =========================================================

    function hienLoading(message) {
        ganText(
            "txtLoadingMessage",
            message || "Đang khởi tạo hệ thống..."
        );

        hienThi("posStartupError", false);

        hienThi("posLoadingOverlay", true);
    }

    function anLoading() {
        hienThi("posLoadingOverlay", false);
    }

    function hienLoiKhoiTao(message) {
        anLoading();

        hienThi("posApp", false);

        ganText(
            "txtStartupError",
            message || "Không thể khởi tạo màn hình POS!"
        );

        hienThi("posStartupError", true);

        khoa("btnThuLaiKhoiTao", false);
    }

    // =========================================================
    // 33. KHỞI TẠO MÀN HÌNH CHÍNH
    // =========================================================

    async function khoiTao() {
        if (dangKhoiTao || daKhoiTao) {
            return;
        }

        dangKhoiTao = true;

        dangKyTatCaSuKien();

        hienThi("posApp", false);

        khoa("btnThuLaiKhoiTao", true);

        try {
            hienLoading("Đang khởi tạo dữ liệu POS...");

            if (window.POSIndexedDB?.khoiTao) {
                await window.POSIndexedDB.khoiTao();
            }

            hienLoading("Đang kiểm tra phiên đăng nhập...");

            if (!window.POSPhienDangNhap?.khoiTao) {
                throw new Error(
                    "Không tìm thấy module PhienDangNhap.js!"
                );
            }

            phien = await window.POSPhienDangNhap.khoiTao();

            if (!phien || phien.hopLe !== true) {
                window.location.replace(API.LOGIN);

                return;
            }

            if (
                String(phien.cheDo || "").toUpperCase() !==
                "ONLINE"
            ) {
                throw new Error(
                    "Màn hình này đang sử dụng chế độ trực tuyến!"
                );
            }

            hienLoading("Đang tải thông tin nhân viên...");

            khoiTaoSidebar();

            dongMenuTaiKhoan();

            hienThiThongTinNhanVien();

            hienLoading("Đang kiểm tra kết nối...");

            if (window.POSKetNoi?.batDau) {
                window.POSKetNoi.batDau();
            }

            await kiemTraKetNoi();

            if (!dangTrucTuyen()) {
                throw new Error(
                    "Không thể kết nối máy chủ. Vui lòng kiểm tra kết nối mạng!"
                );
            }

            hienLoading("Đang kiểm tra ca bán hàng...");

            await lamMoiTrangThaiCa(false);

            capNhatMenu();

            hienThiManHinhTheoCa();

            hienThi("posStartupError", false);

            hienThi("posApp", true);

            anLoading();

            daKhoiTao = true;

            window.dispatchEvent(
                new CustomEvent("pos:mainscreenready", {
                    detail: {
                        maNV: phien.maNV,
                        maPOS: phien.maPOS,
                        maST: phien.maST,
                        trangThaiCa: layTrangThaiCa()
                    }
                })
            );
        } catch (error) {
            daKhoiTao = false;

            window.POSKetNoi?.dung?.();

            hienLoiKhoiTao(
                layThongBaoLoi(error)
            );
        } finally {
            dangKhoiTao = false;

            khoa("btnThuLaiKhoiTao", false);
        }
    }

    // =========================================================
    // 34. PUBLIC API
    // =========================================================

    window.POSMainScreen = Object.freeze({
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

        moPopupMoCa,

        moDanhSachCa,

        taiDanhSachCa,

        moChiTietCa,

        taiChiTietCa,

        moPopupBoSungTien,

        moPopupHuyTien,

        lamMoiSauGiaoDich
    });

    // =========================================================
    // 35. TỰ ĐỘNG KHỞI TẠO
    // =========================================================

    if (document.readyState === "loading") {
        document.addEventListener(
            "DOMContentLoaded",
            () => {
                void khoiTao();
            },
            { once: true }
        );
    } else {
        void khoiTao();
    }
})();