(() => {
    "use strict";

    // ==================================================
    // BỔ SUNG TIỀN ĐẦU CA
    // ==================================================
    // Nối modal #modalBoSungTien (MainScreen.cshtml) với API
    // POST /api/pos/shift/initial-cash/supplement.
    // Mở bằng: window.POSBoSungTien.mo({ maCa, nguoiNhan, tongTienCap })
    // Khi thành công phát sự kiện "pos:bosungtien-xong" (detail.maCa).

    const byId = id => document.getElementById(id);
    const modalEl = byId("modalBoSungTien");
    if (!modalEl || !window.bootstrap) return;

    const modal = window.bootstrap.Modal.getOrCreateInstance(modalEl);
    const form = byId("formBoSungTien");
    const alertBox = byId("alertBoSungTien");
    const maCaInput = byId("txtBoSungMaCa");
    const nguoiNhanInput = byId("txtBoSungNguoiNhan");
    const tongHienTaiInput = byId("txtBoSungTongTienHienTai");
    const soTienInput = byId("txtBoSungSoTien");
    const tongSauText = byId("txtBoSungTongTienSau");
    const ghiChuInput = byId("txtBoSungGhiChu");
    const groupXacNhan = byId("groupXacNhanBoSungTien");
    const groupTrucTiep = byId("groupBoSungXacNhanTrucTiep");
    const tenDNInput = byId("txtBoSungTenDNXacNhan");
    const matKhauInput = byId("txtBoSungMatKhauXacNhan");
    const nutHienMatKhau = byId("btnHienMatKhauBoSung");
    const nutXacNhan = byId("btnXacNhanBoSungTien");
    const spinner = byId("spinnerBoSungTien");
    const chuNutXacNhan = byId("txtBtnXacNhanBoSungTien");

    if (!form || !soTienInput || !nutXacNhan) return;

    const GIOI_HAN_SO_TIEN = 999999999999; // 999 tỉ, an toàn với số nguyên JavaScript.
    const tien = so => Number(so || 0).toLocaleString("vi-VN") + " ₫";

    let tongHienTai = 0;
    let dangGui = false;

    function docSoTien() {
        const chuoi = String(soTienInput.value || "").replace(/\D/g, "");
        return chuoi ? Number(chuoi) : 0;
    }

    function capNhatTongSau() {
        if (tongSauText) tongSauText.textContent = tien(tongHienTai + docSoTien());
    }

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

    function datTrangThaiGui(dang) {
        dangGui = dang;
        nutXacNhan.disabled = dang;
        if (spinner) spinner.hidden = !dang;
        if (chuNutXacNhan) chuNutXacNhan.textContent = dang ? "Đang xử lý..." : "Xác nhận bổ sung";
        [soTienInput, ghiChuInput, tenDNInput, matKhauInput].forEach(o => {
            if (o) o.disabled = dang;
        });
    }

    function xoaForm() {
        form.reset();
        if (soTienInput) soTienInput.value = "";
        if (matKhauInput) {
            matKhauInput.value = "";
            matKhauInput.type = "password";
        }
        anLoi();
        capNhatTongSau();
    }

    function mo(thongTin) {
        const info = thongTin || {};
        if (!info.maCa) return;
        xoaForm();
        tongHienTai = Number(info.tongTienCap) || 0;
        if (maCaInput) maCaInput.value = info.maCa;
        if (nguoiNhanInput) nguoiNhanInput.value = info.nguoiNhan || "";
        if (tongHienTaiInput) tongHienTaiInput.value = tien(tongHienTai);
        // Người xác nhận phải là nhân viên khác, nên luôn dùng ô nhập tài khoản.
        if (groupXacNhan) groupXacNhan.hidden = false;
        if (groupTrucTiep) groupTrucTiep.hidden = true;
        datTrangThaiGui(false);
        capNhatTongSau();
        modal.show();
        modalEl.addEventListener("shown.bs.modal", () => soTienInput.focus(), { once: true });
    }

    async function gui() {
        if (dangGui) return;
        anLoi();

        const maCa = String(maCaInput?.value || "").trim();
        const soTien = docSoTien();
        const tenDN = String(tenDNInput?.value || "").trim();
        const matKhau = String(matKhauInput?.value || "");

        if (!maCa) return hienLoi("Thiếu mã ca bán hàng.");
        if (soTien <= 0) return hienLoi("Vui lòng nhập số tiền bổ sung lớn hơn 0.");
        if (soTien > GIOI_HAN_SO_TIEN) return hienLoi("Số tiền bổ sung vượt quá giới hạn cho phép.");
        if (!tenDN || !matKhau) return hienLoi("Vui lòng nhập tài khoản và mật khẩu của người xác nhận.");
        if (!byId("posConnection")?.classList.contains("is-online"))
            return hienLoi("Cần kết nối trực tuyến để bổ sung tiền.");

        const token = document.querySelector(
            '#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        if (!token) return hienLoi("Thiếu mã bảo vệ phiên làm việc. Vui lòng tải lại trang.");

        datTrangThaiGui(true);
        try {
            const res = await fetch("/api/pos/shift/initial-cash/supplement", {
                method: "POST",
                credentials: "same-origin",
                cache: "no-store",
                headers: {
                    "Accept": "application/json",
                    "Content-Type": "application/json",
                    "RequestVerificationToken": token,
                    "X-POS-UUID": window.miniMartDeviceUUID || ""
                },
                body: JSON.stringify({
                    maCa,
                    soTien,
                    ghiChu: String(ghiChuInput?.value || "").trim() || null,
                    xacNhan: { tenDN, matKhau }
                })
            });
            if (res.status === 401) {
                location.replace("/POSClient/Login");
                return;
            }
            let data = null;
            try { data = await res.json(); } catch { data = null; }
            if (!res.ok || !data || data.success === false) {
                hienLoi(data?.message || "Không bổ sung được tiền. Vui lòng thử lại.");
                if (matKhauInput) matKhauInput.value = "";
                return;
            }
            // Mở khóa trước khi đóng, nếu không handler "hide.bs.modal" sẽ chặn việc đóng.
            datTrangThaiGui(false);
            xoaForm();
            // Chỉ mở lại chi tiết ca sau khi modal đã đóng hẳn để hai popup không chồng nhau.
            modalEl.addEventListener("hidden.bs.modal", () => {
                document.dispatchEvent(new CustomEvent("pos:bosungtien-xong", { detail: { maCa } }));
            }, { once: true });
            modal.hide();
        } catch (e) {
            hienLoi(e instanceof TypeError
                ? "Không thể kết nối máy chủ. Vui lòng kiểm tra mạng và thử lại."
                : "Không thực hiện được thao tác. Vui lòng thử lại.");
            if (matKhauInput) matKhauInput.value = "";
        } finally {
            datTrangThaiGui(false);
        }
    }

    soTienInput.addEventListener("input", () => {
        const n = docSoTien();
        soTienInput.value = n > 0 ? n.toLocaleString("vi-VN") : "";
        capNhatTongSau();
    });

    nutXacNhan.addEventListener("click", e => {
        e.preventDefault();
        gui();
    });

    form.addEventListener("submit", e => {
        e.preventDefault();
        gui();
    });

    nutHienMatKhau?.addEventListener("click", () => {
        if (matKhauInput) matKhauInput.type = matKhauInput.type === "password" ? "text" : "password";
    });

    // Không cho đóng khi đang gửi; xóa dữ liệu nhạy cảm mỗi lần đóng.
    modalEl.addEventListener("hide.bs.modal", e => {
        if (dangGui) e.preventDefault();
    });
    modalEl.addEventListener("hidden.bs.modal", xoaForm);

    window.POSBoSungTien = Object.freeze({ mo });
})();
