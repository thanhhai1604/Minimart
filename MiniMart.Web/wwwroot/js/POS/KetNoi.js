/* MiniMart POS - Giám sát kết nối Server và Database */
(() => {
    'use strict';
    // ==================================================
    // 1. KHAI BÁO CẤU HÌNH VÀ TRẠNG THÁI
    // ==================================================
    const CHU_KY = 10000;
    const TRANG_THAI = Object.freeze({
        DANG_KET_NOI: 'DANGKETNOI',
        ONLINE: 'ONLINE',
        OFFLINE: 'OFFLINE'
    });
    let trangThai = TRANG_THAI.DANG_KET_NOI;
    let henGio = null;
    let dangChay = false;
    let yeuCau = null;
    let phien = 0;
    let lanKiemTra = null;
    // ==================================================
    // 2. CẬP NHẬT TRẠNG THÁI KẾT NỐI
    // ==================================================
    function capNhat(moi, thongTin = null) {
        const cu = trangThai;
        trangThai = moi;
        lanKiemTra = new Date().toISOString();
        const detail = {
            trangThai: moi,
            trangThaiTruoc: cu,
            lanKiemTra,
            thongTin
        };
        // Thông báo trạng thái kết nối cho các màn hình POS.
        window.dispatchEvent(
            new CustomEvent('pos:ketnoi', { detail })
        );
        // Thông báo khi máy chủ hoạt động trở lại.
        if (
            cu === TRANG_THAI.OFFLINE &&
            moi === TRANG_THAI.ONLINE
        ) {
            window.dispatchEvent(
                new CustomEvent('pos:khoiphucketnoi', { detail })
            );
        }
        // Thông báo khi máy chủ mất kết nối.
        if (
            cu === TRANG_THAI.ONLINE &&
            moi === TRANG_THAI.OFFLINE
        ) {
            window.dispatchEvent(
                new CustomEvent('pos:matketnoi', { detail })
            );
        }
        return detail;
    }
    // ==================================================
    // 3. KIỂM TRA KẾT NỐI SERVER VÀ DATABASE
    // ==================================================
    function kiemTra() {
        // Không tạo request trùng lặp trong cùng phiên.
        if (yeuCau) {
            return yeuCau;
        }
        const hienTai = phien;
        const request = Promise.resolve()
            .then(async () => {
                try {
                    // Bỏ qua yêu cầu thuộc phiên giám sát cũ.
                    if (hienTai !== phien) {
                        return null;
                    }
                    // Kiểm tra trạng thái kết nối mạng.
                    if (navigator.onLine === false) {
                        return capNhat(TRANG_THAI.OFFLINE, {
                            maLoi: 'MATKETNOIMANG',
                            thongBao: 'Thiết bị không có kết nối mạng.'
                        });
                    }
                    // Kiểm tra module đồng bộ dữ liệu.
                    if (
                        !window.POSDongBo ||
                        typeof window.POSDongBo.kiemTraKetNoi !== 'function'
                    ) {
                        throw new Error(
                            'Chưa nạp module kiểm tra kết nối DongBo.js.'
                        );
                    }
                    // Kiểm tra kết nối thực tế đến Server và Database.
                    const kq =
                        await window.POSDongBo.kiemTraKetNoi();
                    // Không sử dụng kết quả của phiên kiểm tra cũ.
                    if (hienTai !== phien) {
                        return null;
                    }
                    // Kiểm tra kết quả trả về từ máy chủ.
                    if (!kq || kq.thanhCong !== true) {
                        return capNhat(TRANG_THAI.OFFLINE, {
                            maLoi: kq?.maLoi || 'SERVERKHONGSANSANG',
                            thongBao:
                                kq?.thongBao ||
                                'Máy chủ hoặc cơ sở dữ liệu chưa sẵn sàng.'
                        });
                    }
                    // Server và Database đang hoạt động.
                    return capNhat(TRANG_THAI.ONLINE, kq);
                } catch (loi) {
                    // Bỏ qua lỗi của phiên kiểm tra cũ.
                    if (hienTai !== phien) {
                        return null;
                    }
                    // Chuyển trạng thái sang Offline.
                    return capNhat(TRANG_THAI.OFFLINE, {
                        maLoi: loi?.maLoi || 'LOIKETNOI',
                        thongBao:
                            loi instanceof Error
                                ? loi.message
                                : 'Không thể kết nối máy chủ.'
                    });
                }
            })
            .finally(() => {
                // Chỉ giải phóng request đang được quản lý.
                // Không làm ảnh hưởng request của phiên mới.
                if (yeuCau === request) {
                    yeuCau = null;
                }
            });
        yeuCau = request;
        return request;
    }
    // ==================================================
    // 4. TỰ ĐỘNG KIỂM TRA KẾT NỐI MỖI 10 GIÂY
    // ==================================================
    async function lapLich() {
        if (!dangChay) {
            return;
        }
        const hienTai = phien;
        clearTimeout(henGio);
        henGio = null;
        try {
            await kiemTra();
        } finally {
            // Chỉ tiếp tục giám sát nếu phiên hiện tại còn hoạt động.
            if (dangChay && hienTai === phien) {
                clearTimeout(henGio);
                henGio = setTimeout(
                    lapLich,
                    CHU_KY
                );
            }
        }
    }
    // ==================================================
    // 5. KIỂM TRA KẾT NỐI NGAY LẬP TỨC
    // ==================================================
    function kiemTraNgay() {
        if (!dangChay) {
            return;
        }
        clearTimeout(henGio);
        henGio = null;
        void lapLich();
    }
    // ==================================================
    // 6. XỬ LÝ KHI THIẾT BỊ MẤT KẾT NỐI MẠNG
    // ==================================================
    function khiMatMang() {
        if (!dangChay) {
            return;
        }
        // Vô hiệu hóa kết quả kiểm tra đang thực hiện.
        phien++;
        yeuCau = null;
        clearTimeout(henGio);
        henGio = null;
        // Hiển thị Offline ngay lập tức.
        capNhat(TRANG_THAI.OFFLINE, {
            maLoi: 'MATKETNOIMANG',
            thongBao: 'Thiết bị đã mất kết nối mạng.'
        });
        // Tiếp tục giám sát để phát hiện kết nối phục hồi.
        henGio = setTimeout(
            lapLich,
            CHU_KY
        );
    }
    // ==================================================
    // 7. XỬ LÝ KHI THIẾT BỊ CÓ KẾT NỐI MẠNG TRỞ LẠI
    // ==================================================
    function khiCoMang() {
        if (!dangChay) {
            return;
        }
        // Không chuyển Online chỉ dựa vào sự kiện có mạng.
        // Phải kiểm tra Server và Database trước.
        phien++;
        yeuCau = null;
        kiemTraNgay();
    }
    // ==================================================
    // 8. KIỂM TRA KHI NGƯỜI DÙNG QUAY LẠI MÀN HÌNH
    // ==================================================
    function khiHienThiManHinh() {
        if (
            dangChay &&
            document.visibilityState === 'visible'
        ) {
            kiemTraNgay();
        }
    }
    // ==================================================
    // 9. BẮT ĐẦU GIÁM SÁT KẾT NỐI
    // ==================================================
    function batDau() {
        // Không khởi tạo nhiều bộ giám sát cùng lúc.
        if (dangChay) {
            return;
        }
        if (
            !window.POSDongBo ||
            typeof window.POSDongBo.kiemTraKetNoi !== 'function'
        ) {
            throw new Error(
                'Cần nạp DongBo.js trước KetNoi.js.'
            );
        }
        dangChay = true;
        phien++;
        yeuCau = null;
        clearTimeout(henGio);
        henGio = null;
        // Đăng ký sự kiện thay đổi kết nối mạng.
        window.addEventListener(
            'online',
            khiCoMang
        );
        window.addEventListener(
            'offline',
            khiMatMang
        );
        document.addEventListener(
            'visibilitychange',
            khiHienThiManHinh
        );
        // Hiển thị trạng thái đang kiểm tra kết nối.
        capNhat(TRANG_THAI.DANG_KET_NOI, {
            thongBao: 'Đang kiểm tra kết nối máy chủ.'
        });
        // Kiểm tra ngay khi bắt đầu giám sát.
        void lapLich();
    }
    // ==================================================
    // 10. DỪNG GIÁM SÁT KẾT NỐI
    // ==================================================
    function dung() {
        dangChay = false;
        // Vô hiệu hóa các kết quả kiểm tra chưa hoàn thành.
        phien++;
        yeuCau = null;
        // Hủy lịch kiểm tra định kỳ.
        clearTimeout(henGio);
        henGio = null;
        // Hủy đăng ký các sự kiện.
        window.removeEventListener(
            'online',
            khiCoMang
        );
        window.removeEventListener(
            'offline',
            khiMatMang
        );
        document.removeEventListener(
            'visibilitychange',
            khiHienThiManHinh
        );
    }
    // ==================================================
    // 11. LẤY THÔNG TIN TRẠNG THÁI KẾT NỐI
    // ==================================================
    function layTrangThai() {
        return trangThai;
    }
    function layLanKiemTra() {
        return lanKiemTra;
    }
    function laOnline() {
        return trangThai === TRANG_THAI.ONLINE;
    }
    function laOffline() {
        return trangThai === TRANG_THAI.OFFLINE;
    }
    function dangKiemTra() {
        return yeuCau !== null;
    }
    function dangGiamSat() {
        return dangChay;
    }
    // ==================================================
    // 12. PUBLIC API
    // ==================================================
    window.POSKetNoi = Object.freeze({
        batDau,
        dung,
        kiemTra,
        layTrangThai,
        layLanKiemTra,
        laOnline,
        laOffline,
        dangKiemTra,
        dangGiamSat
    });
})();