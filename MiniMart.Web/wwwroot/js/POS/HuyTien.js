(() => {
    "use strict";

    // ==================================================
    // HỦY TIỀN ĐẦU CA / BỔ SUNG
    // ==================================================
    // Nối modal #modalHuyTien (MainScreen.cshtml) với API
    // POST /api/pos/shift/initial-cash/cancel.
    // Mở bằng: window.POSHuyTien.mo({ maCa, maTDC, loai, thoiGianCap, nguoiCap,
    //                                 nguoiNhan, soTien, tongTienCap, tienMat })
    // Khi thành công phát sự kiện "pos:huytien-xong" (detail.maCa).
    // Người xác nhận phải có quyền hủy tiền và KHÁC người thao tác, người mở ca
    // (server kiểm tra lại toàn bộ).

    const byId = id => document.getElementById(id);
    const modalEl = byId("modalHuyTien");
    if (!modalEl || !window.bootstrap) return;

    const modal = window.bootstrap.Modal.getOrCreateInstance(modalEl);
    const form = byId("formHuyTien");
    const alertBox = byId("alertHuyTien");
    const nutXacNhan = byId("btnXacNhanHuyTien");
    if (!form || !nutXacNhan) return;

    const o = {
        maTDC: byId("txtHuyTienMaTDC"),
        maCa: byId("txtHuyTienMaCa"),
        loai: byId("txtHuyTienLoai"),
        thoiGian: byId("txtHuyTienThoiGianCap"),
        nguoiCap: byId("txtHuyTienNguoiCap"),
        nguoiNhan: byId("txtHuyTienNguoiNhan"),
        tongHienTai: byId("txtHuyTienTongTienHienTai"),
        soTien: byId("txtHuyTienSoTien"),
        tongSau: byId("txtHuyTienTongTienSau"),
        soDuMatSau: byId("txtHuyTienSoDuTienMatSau"),
        nhomCanhBao: byId("groupHuyTienSoDuKhongHopLe"),
        canhBao: byId("txtHuyTienCanhBaoSoDu"),
        lyDo: byId("txtHuyTienLyDo"),
        nhomXacNhan: byId("groupXacNhanHuyTien"),
        nhomTrucTiep: byId("groupHuyTienXacNhanTrucTiep"),
        tenDN: byId("txtHuyTienTenDNXacNhan"),
        matKhau: byId("txtHuyTienMatKhauXacNhan"),
        hienMatKhau: byId("btnHienMatKhauHuyTien"),
        spinner: byId("spinnerHuyTien"),
        chuNut: byId("txtBtnXacNhanHuyTien")
    };

    const tien = so => Number(so || 0).toLocaleString("vi-VN") + " ₫";
    // Ô có thể là <input> hoặc thẻ chữ, nên đặt giá trị theo loại phần tử.
    const dat = (el, text) => {
        if (!el) return;
        if ("value" in el) el.value = text; else el.textContent = text;
    };

    let dangGui = false;
    let duocPhepHuy = true;

    function hienLoi(thongBao) {
        if (!alertBox) return;
        alertBox.textContent = thongBao;
        alertBox.hidden = false;
    }

    function anLoi() {
        if (!alertBox) return;
        alertBox.hidden = true;
        alertBox.textContent = "";
    }

    function capNhatNut() {
        nutXacNhan.disabled = dangGui || !duocPhepHuy;
        if (o.spinner) o.spinner.hidden = !dangGui;
        if (o.chuNut) o.chuNut.textContent = dangGui ? "Đang xử lý..." : "Xác nhận hủy";
        [o.lyDo, o.tenDN, o.matKhau].forEach(x => { if (x) x.disabled = dangGui; });
    }

    function datTrangThaiGui(dang) {
        dangGui = dang;
        capNhatNut();
    }

    function xoaForm() {
        form.reset();
        if (o.matKhau) {
            o.matKhau.value = "";
            o.matKhau.type = "password";
        }
        if (o.nhomCanhBao) o.nhomCanhBao.hidden = true;
        duocPhepHuy = true;
        anLoi();
    }

    function mo(thongTin) {
        const t = thongTin || {};
        if (!t.maCa || !t.maTDC) return;
        xoaForm();
        const soTien = Number(t.soTien) || 0;
        const tongCap = Number(t.tongTienCap) || 0;
        const tienMat = Number(t.tienMat) || 0;
        dat(o.maTDC, t.maTDC);
        dat(o.maCa, t.maCa);
        dat(o.loai, t.loai || "");
        dat(o.thoiGian, t.thoiGianCap || "");
        dat(o.nguoiCap, t.nguoiCap || "");
        dat(o.nguoiNhan, t.nguoiNhan || "");
        dat(o.tongHienTai, tien(tongCap));
        dat(o.soTien, tien(soTien));
        dat(o.tongSau, tien(tongCap - soTien));
        const soDuSau = tienMat - soTien;
        dat(o.soDuMatSau, tien(soDuSau));
        // Hủy làm tiền mặt trong quầy âm thì server cũng từ chối, chặn sớm ở đây.
        duocPhepHuy = soDuSau >= 0;
        if (o.nhomCanhBao) o.nhomCanhBao.hidden = duocPhepHuy;
        if (!duocPhepHuy) dat(o.canhBao,
            "Không thể hủy vì tiền mặt trong quầy sau khi hủy sẽ âm (" + tien(soDuSau) + ").");
        // Người xác nhận phải là nhân viên khác, nên luôn dùng ô nhập tài khoản.
        if (o.nhomXacNhan) o.nhomXacNhan.hidden = false;
        if (o.nhomTrucTiep) o.nhomTrucTiep.hidden = true;
        datTrangThaiGui(false);
        modal.show();
        modalEl.addEventListener("shown.bs.modal", () => o.lyDo?.focus(), { once: true });
    }

    async function gui() {
        if (dangGui || !duocPhepHuy) return;
        anLoi();

        const maCa = String(o.maCa?.value || "").trim();
        const maTDC = String(o.maTDC?.value || "").trim();
        const lyDoHuy = String(o.lyDo?.value || "").trim();
        const tenDN = String(o.tenDN?.value || "").trim();
        const matKhau = String(o.matKhau?.value || "");

        if (!maCa || !maTDC) return hienLoi("Thiếu thông tin giao dịch cần hủy.");
        if (!lyDoHuy) return hienLoi("Vui lòng nhập lý do hủy tiền.");
        if (!tenDN || !matKhau) return hienLoi("Vui lòng nhập tài khoản và mật khẩu của người xác nhận.");
        if (!byId("posConnection")?.classList.contains("is-online"))
            return hienLoi("Cần kết nối trực tuyến để hủy tiền.");

        const token = document.querySelector(
            '#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        if (!token) return hienLoi("Thiếu mã bảo vệ phiên làm việc. Vui lòng tải lại trang.");

        datTrangThaiGui(true);
        try {
            const res = await fetch("/api/pos/shift/initial-cash/cancel", {
                method: "POST",
                credentials: "same-origin",
                cache: "no-store",
                headers: {
                    "Accept": "application/json",
                    "Content-Type": "application/json",
                    "RequestVerificationToken": token,
                    "X-POS-UUID": window.miniMartDeviceUUID || ""
                },
                body: JSON.stringify({ maCa, maTDC, lyDoHuy, xacNhan: { tenDN, matKhau } })
            });
            if (res.status === 401) {
                location.replace("/POSClient/Login");
                return;
            }
            let data = null;
            try { data = await res.json(); } catch { data = null; }
            if (!res.ok || !data || data.success === false) {
                hienLoi(data?.message || "Không hủy được giao dịch. Vui lòng thử lại.");
                if (o.matKhau) o.matKhau.value = "";
                return;
            }
            // Mở khóa trước khi đóng, nếu không handler "hide.bs.modal" sẽ chặn việc đóng.
            datTrangThaiGui(false);
            xoaForm();
            // Chỉ mở lại chi tiết ca sau khi modal đã đóng hẳn để hai popup không chồng nhau.
            modalEl.addEventListener("hidden.bs.modal", () => {
                document.dispatchEvent(new CustomEvent("pos:huytien-xong", { detail: { maCa } }));
            }, { once: true });
            modal.hide();
        } catch (e) {
            hienLoi(e instanceof TypeError
                ? "Không thể kết nối máy chủ. Vui lòng kiểm tra mạng và thử lại."
                : "Không thực hiện được thao tác. Vui lòng thử lại.");
            if (o.matKhau) o.matKhau.value = "";
        } finally {
            datTrangThaiGui(false);
        }
    }

    nutXacNhan.addEventListener("click", e => {
        e.preventDefault();
        gui();
    });

    form.addEventListener("submit", e => {
        e.preventDefault();
        gui();
    });

    o.hienMatKhau?.addEventListener("click", () => {
        if (o.matKhau) o.matKhau.type = o.matKhau.type === "password" ? "text" : "password";
    });

    // Không cho đóng khi đang gửi; xóa dữ liệu nhạy cảm mỗi lần đóng.
    modalEl.addEventListener("hide.bs.modal", e => {
        if (dangGui) e.preventDefault();
    });
    modalEl.addEventListener("hidden.bs.modal", xoaForm);

    window.POSHuyTien = Object.freeze({ mo });
})();
