/* MiniMart POS - Cầu nối xác thực giữa WebView2 và WinForms.
   Không lưu mật khẩu hoặc Password Hash trong IndexedDB. */

(() => {
    'use strict';

    // ==================================================
    // 1. CẤU HÌNH XÁC THỰC
    // ==================================================

    const THOI_GIAN_CHO = 60000;

    let dangXuLy = false;

    // ==================================================
    // 2. KIỂM TRA UUID THIẾT BỊ
    // ==================================================

    function uuidHopLe(uuid) {

        return typeof uuid === 'string' &&
            /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(uuid) &&
            !/^(0{8}(-0{4}){3}-0{12}|f{8}(-f{4}){3}-f{12})$/i.test(uuid);
    }

    // ==================================================
    // 3. KIỂM TRA MÔI TRƯỜNG WEBVIEW2
    // ==================================================

    function layWebView() {

        const webview = window.chrome?.webview;

        if (!webview ||
            typeof webview.postMessage !== 'function' ||
            typeof webview.addEventListener !== 'function' ||
            typeof webview.removeEventListener !== 'function') {

            throw new Error(
                'Chức năng xác thực Offline chỉ hỗ trợ ứng dụng MiniMart POS!'
            );
        }

        if (window.top !== window ||
            location.protocol !== 'https:') {

            throw new Error(
                'Môi trường xác thực POS không hợp lệ!'
            );
        }

        if (location.pathname !== '/POSClient/Login') {

            throw new Error(
                'Trang xác thực POS không hợp lệ!'
            );
        }

        return webview;
    }

    // ==================================================
    // 4. KIỂM TRA THÔNG TIN ĐĂNG NHẬP
    // ==================================================

    function kiemTraThongTinDangNhap(tenDN, matKhau) {

        // 4.1. Kiểm tra thông tin bắt buộc.

        if (typeof tenDN !== 'string' ||
            !tenDN.trim() ||
            typeof matKhau !== 'string' ||
            !matKhau.trim()) {

            const loi = new Error(
                'Vui lòng nhập tên đăng nhập và mật khẩu!'
            );

            loi.maLoi = 'THIEUTHONGTINXACTHUC';

            throw loi;
        }

        // 4.2. Kiểm tra độ dài thông tin xác thực.

        if (tenDN.length > 256 ||
            matKhau.length > 1024) {

            const loi = new Error(
                'Thông tin xác thực không hợp lệ!'
            );

            loi.maLoi = 'THONGTINXACTHUCKHONGHOPLE';

            throw loi;
        }
    }

    // ==================================================
    // 5. KIỂM TRA THIẾT BỊ POS
    // ==================================================

    function layUUID() {

        const uuid = window.miniMartDeviceUUID;

        if (!uuidHopLe(uuid)) {

            throw new Error(
                'Không thể xác định UUID của thiết bị POS!'
            );
        }

        return uuid;
    }

    // ==================================================
    // 6. GỬI YÊU CẦU ĐẾN WINFORMS
    // ==================================================
    // Hỗ trợ:
    // - Lưu xác thực Online.
    // - Đăng nhập Offline.
    // - Xác thực quyền xóa dữ liệu POS cũ.
    //
    // Tất cả yêu cầu đều phải cung cấp tên đăng nhập
    // và mật khẩu hợp lệ.
    //
    // WinForms chịu trách nhiệm xác thực với Backend
    // hoặc dữ liệu DPAPI.
    //
    // JavaScript không tự quyết định quyền hạn.

    async function guiYeuCau(
        loai,
        loaiPhanHoi,
        tenDN,
        matKhau
    ) {

        // 6.1. Kiểm tra thông tin xác thực.

        kiemTraThongTinDangNhap(
            tenDN,
            matKhau
        );

        const webview = layWebView();

        const uuid = layUUID();

        // Không cho phép nhiều yêu cầu xác thực đồng thời.

        if (dangXuLy) {

            const loi = new Error(
                'Đang xử lý thông tin xác thực!'
            );

            loi.maLoi = 'DANGXACTHUC';

            throw loi;
        }

        const maYeuCau = crypto.randomUUID();

        dangXuLy = true;

        try {

            return await new Promise((resolve, reject) => {

                let henGio;

                let daHoanThanh = false;

                // 6.2. Dọn dẹp sau khi xử lý.

                function donDep() {

                    clearTimeout(henGio);

                    webview.removeEventListener(
                        'message',
                        nhanKetQua
                    );
                }

                // 6.3. Hoàn thành yêu cầu.

                function hoanThanh(thanhCong, ketQua) {

                    if (daHoanThanh) {

                        return;
                    }

                    daHoanThanh = true;

                    donDep();

                    if (thanhCong) {

                        resolve(ketQua);

                    } else {

                        reject(
                            ketQua instanceof Error
                                ? ketQua
                                : new Error(String(ketQua))
                        );
                    }
                }

                // 6.4. Tiếp nhận kết quả từ WinForms.

                function nhanKetQua(event) {

                    const kq = event.data;

                    // Chỉ nhận phản hồi đúng loại
                    // và đúng mã yêu cầu hiện tại.

                    if (!kq ||
                        typeof kq !== 'object' ||
                        kq.loai !== loaiPhanHoi ||
                        kq.maYeuCau !== maYeuCau) {

                        return;
                    }

                    // Kiểm tra thiết bị không thay đổi
                    // trong quá trình xác thực.

                    if (window.miniMartDeviceUUID !== uuid) {

                        const loi = new Error(
                            'Thiết bị POS đã thay đổi!'
                        );

                        loi.maLoi = 'THIETBITHAYDOI';

                        hoanThanh(false, loi);

                        return;
                    }

                    // Xác thực thành công.

                    if (kq.thanhCong === true) {

                        hoanThanh(true, kq);

                    } else {

                        // Giữ nguyên thông báo lỗi do
                        // WinForms hoặc Backend trả về.

                        const loi = new Error(
                            kq.thongBao ||
                            'Không thể xử lý xác thực Offline!'
                        );

                        // Giữ nguyên mã lỗi nghiệp vụ
                        // để giao diện xử lý phù hợp.

                        loi.maLoi =
                            kq.maLoi || 'LOIXACTHUC';

                        hoanThanh(false, loi);
                    }
                }

                // 6.5. Đăng ký nhận kết quả.

                webview.addEventListener(
                    'message',
                    nhanKetQua
                );

                // 6.6. Xử lý Timeout.

                henGio = setTimeout(() => {

                    const loi = new Error(
                        'Hết thời gian chờ xử lý xác thực!'
                    );

                    loi.maLoi = 'XACTHUCTIMEOUT';

                    hoanThanh(false, loi);

                }, THOI_GIAN_CHO);

                // 6.7. Gửi yêu cầu đến WinForms.

                try {

                    // Tất cả yêu cầu xác thực đều phải
                    // cung cấp tên đăng nhập và mật khẩu.
                    //
                    // Bao gồm cả yêu cầu:
                    // XOA_XAC_THUC_POS_CU.
                    //
                    // Không gửi quyền hạn từ JavaScript.
                    // Không lưu mật khẩu trong IndexedDB,
                    // LocalStorage hoặc SessionStorage.

                    const yeuCau = {

                        loai,

                        maYeuCau,

                        tenDN: tenDN.trim(),

                        matKhau

                    };

                    webview.postMessage(yeuCau);

                } catch (loi) {

                    hoanThanh(false, loi);
                }
            });

        } finally {

            dangXuLy = false;
        }
    }

    // ==================================================
    // 7. KIỂM TRA DỮ LIỆU NỀN TRONG INDEXEDDB
    // ==================================================

    async function kiemTraDuLieuOffline() {

        if (!window.POSIndexedDB) {

            throw new Error(
                'Chưa nạp IndexedDB.js!'
            );
        }

        const uuid = layUUID();

        const db = window.POSIndexedDB;

        await db.khoiTao();

        const meta = await db.layThongTinDongBo();

        // 7.1. Dữ liệu đồng bộ phải khớp với phiên bản thật của IndexedDB.
        // Không tự ghi đè phiên bản trong THONGTINDONGBO khi mới tạo thêm bảng.
        if (!Number.isInteger(db.phienBanCauTruc)) {
            throw new Error('Thư viện dữ liệu POS đã cũ. Vui lòng cập nhật ứng dụng rồi mở lại.');
        }

        if (!meta ||
            meta.DaDongBoLanDau !== true ||
            meta.PhienBanCauTruc !== db.phienBanCauTruc ||
            !Number.isSafeInteger(meta.PhienBanDuLieu) ||
            meta.PhienBanDuLieu < 0 ||
            !meta.NgayDongBo) {

            throw new Error(
                'Dữ liệu POS chưa được đồng bộ đầy đủ. Hãy kết nối máy chủ và đăng nhập trực tuyến một lần.'
            );
        }

        // 7.2. Kiểm tra thông tin thiết bị.

        if (!uuidHopLe(meta.UUID) ||
            meta.UUID.toLowerCase() !== uuid.toLowerCase() ||
            typeof meta.MaST !== 'string' ||
            !meta.MaST.trim() ||
            typeof meta.MaPOS !== 'string' ||
            !meta.MaPOS.trim()) {

            throw new Error(
                'Dữ liệu cục bộ không thuộc thiết bị POS hiện tại!'
            );
        }

        // 7.3. Kiểm tra dữ liệu POS.

        const pos = await db.lay(
            'POS',
            [meta.MaST, meta.MaPOS]
        );

        if (!pos ||
            !uuidHopLe(pos.UUID) ||
            pos.UUID.toLowerCase() !== uuid.toLowerCase() ||
            pos.TrangThaiSuDung !== 1) {

            throw new Error(
                'Thiết bị POS chưa được cấu hình hoặc đã ngừng hoạt động!'
            );
        }

        return meta;
    }

    // ==================================================
    // 8. ĐỒNG BỘ XÁC THỰC SAU KHI ĐĂNG NHẬP ONLINE
    // ==================================================
    // MainForm gọi API dongbooffline và lưu bằng DPAPI.
    // JavaScript không nhận Password Hash.

    function luuSauDangNhapOnline(tenDN, matKhau) {

        return guiYeuCau(
            'LUU_XAC_THUC_ONLINE',
            'KET_QUA_LUU_XAC_THUC_ONLINE',
            tenDN,
            matKhau
        );
    }

    // ==================================================
    // 9. KIỂM TRA KẾT QUẢ XÁC THỰC OFFLINE
    // ==================================================

    function kiemTraTaiKhoan(taiKhoan, meta, tenDN) {

        if (!taiKhoan ||
            typeof taiKhoan.maNV !== 'string' ||
            !taiKhoan.maNV.trim() ||
            typeof taiKhoan.tenDN !== 'string' ||
            taiKhoan.tenDN.trim().toUpperCase() !==
            tenDN.trim().toUpperCase() ||
            taiKhoan.maST !== meta.MaST ||
            taiKhoan.maPOS !== meta.MaPOS ||
            !uuidHopLe(taiKhoan.uuid) ||
            taiKhoan.uuid.toLowerCase() !==
            meta.UUID.toLowerCase() ||
            !Array.isArray(taiKhoan.permissions) ||
            !taiKhoan.permissions.includes('POS')) {

            throw new Error(
                'Thông tin tài khoản Offline không hợp lệ!'
            );
        }
    }

    // ==================================================
    // 10. ĐĂNG NHẬP OFFLINE
    // ==================================================

    async function dangNhapOffline(tenDN, matKhau) {

        kiemTraThongTinDangNhap(
            tenDN,
            matKhau
        );

        layWebView();

        // 10.1. Kiểm tra dữ liệu nền đã đồng bộ.

        const meta = await kiemTraDuLieuOffline();

        // 10.2. Gửi yêu cầu xác thực đến WinForms.
        // WinForms kiểm tra kết nối Server
        // và xác thực bằng DPAPI.

        const kq = await guiYeuCau(
            'DANG_NHAP_OFFLINE',
            'KET_QUA_DANG_NHAP_OFFLINE',
            tenDN,
            matKhau
        );

        // 10.3. Kiểm tra kết quả xác thực.

        kiemTraTaiKhoan(
            kq.taiKhoan,
            meta,
            tenDN
        );

        // 10.4. Kiểm tra dữ liệu nền không thay đổi
        // trong quá trình xác thực.

        const metaMoi = await kiemTraDuLieuOffline();

        if (metaMoi.PhienBanDuLieu !== meta.PhienBanDuLieu ||
            metaMoi.MaST !== meta.MaST ||
            metaMoi.MaPOS !== meta.MaPOS ||
            metaMoi.UUID.toLowerCase() !==
            meta.UUID.toLowerCase()) {

            throw new Error(
                'Dữ liệu POS đã thay đổi. Vui lòng đăng nhập lại!'
            );
        }

        // 10.5. Trả kết quả xác thực.
        // Sử dụng quyền do WinForms trả về.
        // Không lấy quyền xác thực từ IndexedDB.

        return kq;
    }

    // ==================================================
    // 11. XÁC THỰC VÀ XÓA XÁC THỰC OFFLINE CỦA POS CŨ
    // ==================================================
    //
    // Điều kiện thực hiện:
    // - Đang sử dụng ứng dụng MiniMart POS.
    // - Trang Login sử dụng HTTPS.
    // - Đang ở chế độ Online.
    // - UUID dữ liệu cũ khớp UUID thiết bị.
    // - Không còn giao dịch chưa đồng bộ.
    // - Tài khoản xác nhận hợp lệ.
    // - Tài khoản có quyền POS_DL_XOADULIEUCUCBO.
    //
    // WinForms và Backend chịu trách nhiệm kiểm tra
    // tài khoản, mật khẩu, quyền hạn và điều kiện nghiệp vụ.
    //
    // JavaScript không trực tiếp xóa file DPAPI.
    // Không thay đổi Session đăng nhập hiện tại.

    async function xoaXacThucPOSCu(tenDN, matKhau) {

        // 11.1. Kiểm tra môi trường WebView2.

        layWebView();

        const uuid = layUUID();

        // 11.2. Không cho phép xóa trong chế độ Offline.

        if (!navigator.onLine ||
            document.body?.dataset.cheDo === 'OFFLINE' ||
            new URLSearchParams(location.search)
                .get('mode') === 'offline') {

            const loi = new Error(
                'Không thể xóa xác thực POS cũ trong chế độ Offline!'
            );

            loi.maLoi = 'KHONGTHEXOAKHIOFFLINE';

            throw loi;
        }

        // 11.3. Kiểm tra thông tin tài khoản xác nhận.
        //
        // Tài khoản xác nhận có thể khác với
        // tài khoản đang đăng nhập POS hiện tại.

        kiemTraThongTinDangNhap(
            tenDN,
            matKhau
        );

        // 11.4. Kiểm tra trạng thái xử lý xác thực.

        if (dangXuLy) {

            const loi = new Error(
                'Đang xử lý thông tin xác thực!'
            );

            loi.maLoi = 'DANGXACTHUC';

            throw loi;
        }

        // 11.5. Kiểm tra IndexedDB.

        const db = window.POSIndexedDB;

        if (!db) {

            const loi = new Error(
                'Chưa nạp IndexedDB.js!'
            );

            loi.maLoi = 'CHUANAPINDEXEDDB';

            throw loi;
        }

        await db.khoiTao();

        // 11.6. Lấy thông tin đồng bộ của POS cũ.

        const meta = await db.layThongTinDongBo();

        if (!meta) {

            const loi = new Error(
                'Không tìm thấy dữ liệu POS cũ!'
            );

            loi.maLoi = 'KHONGCODULIEUPOSCU';

            throw loi;
        }

        // 11.7. Kiểm tra UUID dữ liệu POS cũ.
        // Không cho phép xóa dữ liệu của thiết bị khác.

        if (!uuidHopLe(meta.UUID) ||
            meta.UUID.toLowerCase() !== uuid.toLowerCase()) {

            const loi = new Error(
                'UUID của dữ liệu cục bộ không khớp thiết bị!'
            );

            loi.maLoi = 'THIETBIKHONGHOPLE';

            throw loi;
        }

        // 11.8. Kiểm tra thông tin siêu thị và POS cũ.

        if (typeof meta.MaST !== 'string' ||
            !meta.MaST.trim() ||
            typeof meta.MaPOS !== 'string' ||
            !meta.MaPOS.trim()) {

            const loi = new Error(
                'Thông tin siêu thị hoặc POS cũ không hợp lệ!'
            );

            loi.maLoi = 'POSCUKHONGHOPLE';

            throw loi;
        }

        // 11.9. Kiểm tra giao dịch chưa đồng bộ.
        //
        // Không cho phép xóa nếu vẫn còn giao dịch
        // đang chờ, thất bại hoặc xung đột đồng bộ.

        if (await db.coGiaoDichCho()) {

            const loi = new Error(
                'Còn giao dịch chưa đồng bộ. ' +
                'Không thể xóa xác thực POS cũ!'
            );

            loi.maLoi = 'CONGIAODICHCHO';

            throw loi;
        }

        // 11.10. Kiểm tra lại kết nối trước khi xác thực.

        if (!navigator.onLine ||
            document.body?.dataset.cheDo === 'OFFLINE' ||
            new URLSearchParams(location.search)
                .get('mode') === 'offline') {

            const loi = new Error(
                'Mất kết nối máy chủ. ' +
                'Không thể xác thực quyền xóa dữ liệu cục bộ!'
            );

            loi.maLoi = 'MATKETNOIMAYCHU';

            throw loi;
        }

        // 11.11. Gửi yêu cầu xác thực đến WinForms.
        //
        // WinForms sử dụng Session hiện tại để gọi API:
        // /api/pos/dongbo/kiemtraxoacucbo
        //
        // Backend kiểm tra:
        // - Tên đăng nhập và mật khẩu.
        // - Trạng thái tài khoản.
        // - Phạm vi quản lý siêu thị.
        // - Quyền POS_DL_XOADULIEUCUCBO.
        // - Trạng thái giải phóng POS cũ.
        // - Ca bán hàng đang mở.
        //
        // Nếu xác thực thất bại:
        // - Không xóa DPAPI.
        // - Không xóa IndexedDB.
        // - Trả mã lỗi và thông báo về giao diện.
        //
        // Nếu xác thực thành công:
        // - WinForms xóa xác thực Offline của POS cũ.
        // - DongBo.js tiếp tục kiểm tra và xóa IndexedDB.

        const ketQua = await guiYeuCau(
            'XOA_XAC_THUC_POS_CU',
            'KET_QUA_XOA_XAC_THUC_POS_CU',
            tenDN,
            matKhau
        );

        // 11.12. Kiểm tra kết quả xác thực.

        if (!ketQua ||
            ketQua.thanhCong !== true) {

            const loi = new Error(
                ketQua?.thongBao ||
                'Không thể xác thực quyền xóa dữ liệu cục bộ!'
            );

            loi.maLoi =
                ketQua?.maLoi || 'LOIXACTHUC';

            throw loi;
        }

        // 11.13. Trả kết quả thành công cho DongBo.js.
        //
        // Không lưu thông tin tài khoản xác nhận.
        // Không trả mật khẩu hoặc Password Hash.

        return ketQua;
    }

    // ==================================================
    // 12. KIỂM TRA TRẠNG THÁI XỬ LÝ
    // ==================================================

    function dangXacThuc() {

        return dangXuLy;
    }

    // ==================================================
    // 13. PUBLIC API
    // ==================================================

    // Dùng chung cho cả hai màn hình đăng nhập. Không đưa nội dung lỗi trình duyệt
    // hoặc phản hồi kỹ thuật chưa được dịch lên màn hình thu ngân.
    function thongBaoDangNhap(loi, macDinh = 'Không thể đăng nhập MiniMart POS. Vui lòng thử lại.') {
        const noiDung = (typeof loi === 'string' ? loi : loi?.message) || '';
        if (loi?.name === 'VersionError' || /requested version.*less than.*existing version/i.test(noiDung)) {
            return 'Dữ liệu trên máy đã được nâng cấp. Vui lòng cập nhật MiniMart POS và mở lại ứng dụng. Không xóa dữ liệu trên máy.';
        }
        if (loi?.name === 'QuotaExceededError') {
            return 'Máy không đủ dung lượng để lưu dữ liệu POS.';
        }
        if (loi?.name === 'AbortError' || loi?.name === 'TimeoutError') {
            return 'Yêu cầu bị gián đoạn hoặc quá thời gian chờ. Vui lòng thử lại.';
        }
        if (loi?.name === 'NetworkError' || /failed to fetch|networkerror/i.test(noiDung)) {
            return 'Không thể kết nối máy chủ MiniMart. Vui lòng kiểm tra kết nối rồi thử lại.';
        }
        if (typeof noiDung !== 'string' || noiDung.length > 400 ||
            /[\r\n<>]|(?:exception|stack trace|sqlstate|https?:\/\/)/i.test(noiDung) ||
            (typeof loi !== 'string' && loi?.name !== 'Error')) {
            return macDinh;
        }
        // Giữ thông báo nghiệp vụ tiếng Việt của ứng dụng và máy chủ.
        return /[À-ÖØ-öø-ÿĂăĐđĨĩŨũƠơƯưẠ-ỹ]/u.test(noiDung.normalize('NFC'))
            ? noiDung.trim() : macDinh;
    }

    window.POSXacThucOffline = Object.freeze({
        thongBaoDangNhap,

        // 13.1. Xác thực Online.

        luuSauDangNhapOnline,

        // 13.2. Xác thực Offline.

        dangNhapOffline,

        kiemTraDuLieuOffline,

        // 13.3. Xác thực và xóa xác thực POS cũ.

        xoaXacThucPOSCu,

        // 13.4. Trạng thái xử lý.

        dangXacThuc

    });

})();