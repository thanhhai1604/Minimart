// Chỉ xử lý form mở ca. Giữ nguyên các thao tác khác của MainScreen.
(() => {
    "use strict";
    const el = id => document.getElementById(id);
    const modal = el("modalMoCa");
    const form = el("formMoCa");
    const money = el("txtMoCaTienDauCa");
    const note = el("txtMoCaGhiChu");
    const confirm = el("btnXacNhanMoCa");
    const error = el("alertMoCa");
    let busy = false;
    let reloadRequired = false;

    function showError(message) {
        error.textContent = message;
        error.hidden = !message;
        error.classList.toggle("d-none", !message);
        error.style.removeProperty("display");
    }

    function fill() {
        const fields = [
            ["txtTenST", "txtMoCaTenST"],
            ["txtMaPOS", "txtMoCaMaPOS"],
            ["txtTenNV", "txtMoCaTenNV"]
        ];
        let ready = true;
        for (const [source, target] of fields) {
            const text = el(source)?.textContent.trim() || "";
            const input = el(target);
            input.readOnly = true;
            input.value = input.defaultValue = /^[-—–]*$/.test(text) ? "" : text;
            if (!input.value) ready = false;
        }
        return ready;
    }

    function amount() {
        const raw = money.value.trim();
        if (!/^(?:\d+|\d{1,3}(?:\.\d{3})+)$/.test(raw)) return null;
        const n = Number(raw.replaceAll(".", ""));
        return Number.isSafeInteger(n) && n >= 0 ? n : null;
    }

    function update() {
        confirm.disabled = busy || reloadRequired || !fill() ||
            amount() === null || !window.POSMainScreen?.coTheMoCa?.();
        money.readOnly = note.readOnly = busy;
        el("btnHuyBoMoCa").disabled = el("btnDongPopupMoCa").disabled = busy;
        el("spinnerMoCa").hidden = !busy;
        el("spinnerMoCa").classList.toggle("d-none", !busy);
        el("spinnerMoCa").style.removeProperty("display");
    }

    modal.addEventListener("show.bs.modal", () => {
        note.value = "";
        money.value = "0";
        showError(reloadRequired ? "Tải lại trang để kiểm tra ca trước khi thử lại." : "");
        update();
    });
    modal.addEventListener("shown.bs.modal", () => {
        update();
        if (!fill()) showError("Thiếu thông tin đăng nhập hoặc máy POS. Vui lòng đăng nhập lại.");
        money.select();
    });
    modal.addEventListener("hide.bs.modal", e => {
        if (busy) e.preventDefault();
    });
    money.addEventListener("input", update);
    window.addEventListener("pos:ketnoi", () => {
        if (modal.classList.contains("show")) queueMicrotask(update);
    });

    // Một lần xác nhận chỉ gửi một POST, kể cả khi MainScreen đã gắn submit.
    form.addEventListener("submit", async e => {
        e.preventDefault();
        e.stopImmediatePropagation();
        update();
        if (confirm.disabled) return;
        const token = document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        if (!token) return showError("Thiếu mã xác thực. Vui lòng tải lại trang.");
        busy = true;
        update();
        showError("");
        try {
            const res = await fetch("/api/pos/shift/open", {
                method: "POST", credentials: "same-origin", cache: "no-store",
                headers: {
                    "Content-Type": "application/json", Accept: "application/json",
                    RequestVerificationToken: token,
                    "X-POS-UUID": window.miniMartDeviceUUID || ""
                },
                body: JSON.stringify({ tienDauCa: amount(), ghiChu: note.value.trim() || null })
            });
            if (res.status === 401) return location.replace("/POSClient/Login");
            if (res.status >= 500) throw new Error();
            const data = await res.json();
            if (res.ok && data.success === true) return location.reload();
            busy = false;
            showError(data.message || Object.values(data.errors || {}).flat().join(" ") ||
                "Không thể mở ca. Vui lòng tải lại trang.");
        } catch {
            busy = false;
            reloadRequired = true;
            showError("Chưa xác định kết quả. Hãy tải lại trang để kiểm tra ca trước khi thử lại.");
        } finally {
            update();
        }
    }, true);
})();
