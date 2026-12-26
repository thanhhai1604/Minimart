(() => {
    "use strict";
    const byId = id => document.getElementById(id);
    const main = window.POSMainScreen;
    const menu = byId("menuMoCa");
    const close = byId("menuDongCa");
    const dialog = byId("modalDongCa");
    const modal = bootstrap.Modal.getOrCreateInstance(dialog);
    const submit = byId("btnDongCaConfirm");
    const cancel = byId("btnDongCaBack");
    const message = byId("dongCaError");
    let selected = null;
    let preview = null;
    async function showSummary(id) {
        const res = await fetch("/api/pos/shift/close-preview/" + encodeURIComponent(id), {
            credentials: "same-origin", cache: "no-store",
            headers: { "Accept": "application/json", "X-POS-UUID": window.miniMartDeviceUUID || "" }
        });
        if (res.status === 401) return location.replace("/POSClient/Login");
        const data = await res.json();
        if (!res.ok || !data.success || data.maCa !== id || !data.preview)
            throw new Error(data.message || "Không tải được thông tin ca.");
        if (current() !== id || !enabled()) throw new Error("Trạng thái ca đã thay đổi.");
        const f = data.taiChinh;
        const raw = data.thoiGianMo;
        const time = new Date(/(Z|[+-]\d\d:\d\d)$/i.test(raw) ? raw : raw + "+07:00");
        const zone = { timeZone: "Asia/Ho_Chi_Minh" };
        const opened = time.toLocaleDateString("en-GB", zone) + " " + time.toLocaleTimeString("en-GB", zone);
        const fields = { Store: data.tenST, POS: data.tenPOS, Staff: data.hoTen,
            Opened: opened, Count: data.tongSoDonHang };
        const amounts = { Initial: f.tienDauCa, Extra: f.tienBoSung, Cancelled: f.tongTienHuy,
            Total: f.tongTienCap, Sales: f.tienBanHang, Returns: f.tienTraHang,
            End: f.tienCuoiCa, Online: f.tienThanhToanOnline, Cash: f.tienMat };
        for (const [key, value] of Object.entries(amounts)) {
            if (!Number.isFinite(value)) throw new Error("Thiếu số liệu tài chính của ca.");
            fields[key] = value.toLocaleString("vi-VN") + " ₫";
        }
        for (const [key, value] of Object.entries(fields)) byId("dc" + key).textContent = value;
        byId("dongCaCode").textContent = id;
        selected = id;
        preview = data.preview;
        uncertain = f.duLieuTaiChinhHopLe !== true;
        message.hidden = !uncertain;
        message.textContent = uncertain ? f.loiTienDauCa || "Số dư không hợp lệ. Vui lòng đối soát trước khi đóng ca." : "";
        modal.show();
    }
    let busy = false;
    let uncertain = false;

    const list = byId("posSidebarMenu");
    const rows = Array.from(list.querySelectorAll("li[data-group]"));

    function current() {
        const state = main?.layTrangThaiCa?.();
        return state?.trangThai === "CA_CUA_MINH" && state.caBanHang?.thoiGianDong == null
            ? state.caBanHang?.maCa || null : null;
    }

    function enabled() {
        const online = byId("posConnection").classList.contains("is-online");
        return online && !menu.disabled && main?.coTheBanHang?.() === true;
    }

    function render() {
        const id = current();
        const title = id ? "Bán Hàng" : "Mở Ca";
        if (byId("txtMenuMoCa").textContent !== title) byId("txtMenuMoCa").textContent = title;
        menu.title = title;
        menu.setAttribute("aria-label", title);
        const hide = menu.hidden || menu.classList.contains("d-none") || menu.closest("li").hidden;
        // MainScreen có thể ẩn cả button lẫn thẻ li trong lúc tải quyền.
        const holder = byId("itemDongCa");
        if (holder.hidden !== hide) holder.hidden = hide;
        if (close.hidden !== hide) close.hidden = hide;
        close.classList.toggle("d-none", hide);
        const locked = hide || busy || !id || !enabled();
        if (close.disabled !== locked) close.disabled = locked;
        submit.disabled = locked || selected !== id || uncertain;
        cancel.disabled = busy;

        let previous = null;
        for (const row of rows) {
            const button = row.querySelector("button");
            const visible = !row.hidden && !button.hidden && !button.classList.contains("d-none");
            row.classList.toggle("pos-empty", !visible);
            row.classList.toggle("pos-group-start", visible && previous !== null && row.dataset.group !== previous);
            if (visible) previous = row.dataset.group;
        }
    }

    const observer = new MutationObserver(render);
    observer.observe(list, {
        attributes: true, attributeFilter: ["disabled", "hidden", "data-screen", "data-shift-action"],
        childList: true, subtree: true, characterData: true
    });
    observer.observe(byId("posConnection"), { attributes: true, attributeFilter: ["class"] });
    window.addEventListener("pos:mainscreenready", render);
    window.addEventListener("pos:ketnoi", () => queueMicrotask(render));
    dialog.addEventListener("hide.bs.modal", e => {
        if (busy) e.preventDefault();
    });
    close.addEventListener("click", async () => {
        if (busy || !enabled()) return;
        const id = current();
        busy = true;
        render();
        try {
            const refreshed = await main.lamMoiTrangThaiCa(false);
            if (refreshed === false) throw new Error("Chưa cập nhật được ca bán hàng.");
            if (!id || current() !== id || !enabled()) {
                location.reload();
                return;
            }
            await showSummary(id);
        } catch (error) {
            window.dispatchEvent(new CustomEvent('pos:dialog-error',{detail:error.message}));
        } finally {
            busy = false;
            render();
        }
    });

    submit.addEventListener("click", async () => {
        if (busy || uncertain || !selected || selected !== current() || !enabled()) return;
        const token = document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        busy = true;
        render();
        try {
            if (!token) throw new Error("Thiếu mã xác thực. Vui lòng tải lại trang.");
            const response = await fetch("/api/pos/shift/close", {
                method: "POST",
                credentials: "same-origin",
                cache: "no-store",
                headers: {
                    "Content-Type": "application/json",
                    "Accept": "application/json",
                    "RequestVerificationToken": token,
                    "X-POS-UUID": window.miniMartDeviceUUID || ""
                },
                body: JSON.stringify({ maCa: selected, preview })
            });
            if (response.status === 401) {
                location.replace("/POSClient/Login");
                return;
            }
            const data = await response.json();
            if (!response.ok || !data.success) {
                throw new Error(data.message || "Không thể đóng ca. Vui lòng kiểm tra lại trạng thái ca.");
            }
            location.reload();
        } catch (error) {
            busy = false;
            uncertain = true;
            message.textContent = error instanceof TypeError || error instanceof SyntaxError
                ? "Chưa xác định kết quả. Tải lại trang để kiểm tra ca trước khi thử lại."
                : error.message;
            message.hidden = false;
            render();
        }
    });
    render();
})();
