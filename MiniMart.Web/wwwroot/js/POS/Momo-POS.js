(() => {
    "use strict";

    const API_BASE = "/api/pos/shift/momo";
    const POLL_INTERVAL_MS = 3000;
    const REQUEST_TYPES = [
        { value: "captureWallet", label: "Ví MoMo (captureWallet)" },
        { value: "payWithMethod", label: "Chọn phương thức trên MoMo (payWithMethod)" },
        { value: "payWithATM", label: "Thẻ ATM nội địa (payWithATM)" },
        { value: "payWithCC", label: "Thẻ quốc tế (payWithCC)" }
    ];

    let currentOrderId = null;
    let renderedQrOrderId = null;
    let activeQrObjectUrl = null;
    let qrAbortController = null;
    let pollTimer = null;
    let countdownTimer = null;
    let pollInFlight = false;
    let expiresAtMs = 0;
    let callbacks = {};

    let configObserver = null;
    let fallbackTimer = null;
    let reattachRaf = 0;
    let mountSeq = 0;

    let cancelConfirmResolver = null;
    let cancelConfirmKeyHandler = null;

    const el = (id) => document.getElementById(id);

    function formatMoney(n) {
        const num = Number(n);
        if (!Number.isFinite(num)) return "0 ₫";
        return `${Math.round(num).toLocaleString("vi-VN")} ₫`;
    }

    function getAntiforgeryToken() {
        return (
            document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value ||
            document.querySelector('input[name="__RequestVerificationToken"]')?.value ||
            ""
        );
    }

    function getHeaders(includeJson = false) {
        const headers = {
            Accept: "application/json",
            "X-POS-UUID": window.miniMartDeviceUUID || ""
        };
        if (includeJson) {
            headers["Content-Type"] = "application/json";
            const token = getAntiforgeryToken();
            if (!token) {
                throw new Error("Thiếu mã xác thực phiên (__RequestVerificationToken).");
            }
            headers.RequestVerificationToken = token;
        }
        return headers;
    }

    function safeHttpUrl(raw) {
        if (!raw || typeof raw !== "string") return "";
        try {
            const parsed = new URL(raw.trim());
            if (parsed.protocol === "https:" || parsed.protocol === "http:") {
                return parsed.href;
            }
        } catch {
            // Bỏ qua URL không hợp lệ hoặc giao thức lạ (vd: momo://)
        }
        return "";
    }

    function maskDefaultMessage(status) {
        switch (status) {
            case "DANG_CHO":
                return "Đang chờ khách hàng thanh toán qua MoMo...";
            case "DA_THU_TIEN":
                return "Đã thu tiền MoMo nhưng chờ đối soát kho/điểm. Không hủy chờ.";
            case "HOAN_TAT":
                return "Thanh toán hoàn tất. Đang đồng bộ hóa đơn...";
            case "THAT_BAI":
                return "Giao dịch đã hủy hoặc thất bại.";
            default:
                return "Đang kiểm tra trạng thái giao dịch...";
        }
    }

    function stopTimers() {
        if (pollTimer) {
            clearTimeout(pollTimer);
            pollTimer = null;
        }
        if (countdownTimer) {
            clearInterval(countdownTimer);
            countdownTimer = null;
        }
        pollInFlight = false;
    }

    function revokeQrObjectUrl() {
        if (qrAbortController) {
            qrAbortController.abort();
            qrAbortController = null;
        }
        if (activeQrObjectUrl) {
            URL.revokeObjectURL(activeQrObjectUrl);
            activeQrObjectUrl = null;
        }
        renderedQrOrderId = null;
    }

    function ensureMoMoStyles() {
        if (el("momoUiStyles")) return;
        const style = document.createElement("style");
        style.id = "momoUiStyles";
        style.textContent = `
            /* ===== POPUP XÁC NHẬN HỦY CHỜ MOMO ===== */
            .momo-confirm-backdrop {
                position: fixed;
                inset: 0;
                z-index: 2147483100;
                display: flex;
                align-items: center;
                justify-content: center;
                padding: 16px;
                background: rgba(15, 23, 42, 0.56);
                backdrop-filter: blur(2px);
            }
            .momo-confirm-backdrop[hidden] {
                display: none !important;
            }
            .momo-confirm-dialog {
                width: min(440px, 100%);
                background: #ffffff;
                border-radius: 14px;
                box-shadow: 0 24px 48px -12px rgba(15, 23, 42, 0.28);
                border: 1px solid #e2e8f0;
                overflow: hidden;
                font-family: inherit;
                animation: momoConfirmPop 0.16s ease-out;
            }
            @keyframes momoConfirmPop {
                from { opacity: 0; transform: translateY(8px) scale(0.98); }
                to { opacity: 1; transform: translateY(0) scale(1); }
            }
            .momo-confirm-header {
                display: flex;
                align-items: center;
                justify-content: space-between;
                gap: 12px;
                padding: 14px 18px;
                background: #fef2f2;
                border-bottom: 1px solid #fee2e2;
            }
            .momo-confirm-title-wrap {
                display: flex;
                align-items: center;
                gap: 10px;
                min-width: 0;
            }
            .momo-confirm-icon {
                width: 30px;
                height: 30px;
                border-radius: 999px;
                background: #fee2e2;
                color: #dc2626;
                display: inline-flex;
                align-items: center;
                justify-content: center;
                flex-shrink: 0;
            }
            .momo-confirm-title {
                margin: 0;
                font-size: 15px;
                font-weight: 700;
                color: #7f1d1d;
                line-height: 1.3;
            }
            .momo-confirm-close {
                width: 30px;
                height: 30px;
                border: 0;
                border-radius: 8px;
                background: transparent;
                color: #991b1b;
                display: inline-flex;
                align-items: center;
                justify-content: center;
                cursor: pointer;
                flex-shrink: 0;
                transition: background 0.15s ease;
            }
            .momo-confirm-close:hover {
                background: #fee2e2;
            }
            .momo-confirm-body {
                padding: 18px 20px 16px;
                color: #334155;
                font-size: 13.5px;
                line-height: 1.5;
            }
            .momo-confirm-lead {
                margin: 0 0 12px;
                color: #0f172a;
                font-weight: 500;
            }
            .momo-confirm-order-box {
                display: flex;
                align-items: center;
                justify-content: space-between;
                gap: 10px;
                padding: 9px 12px;
                margin-bottom: 12px;
                border-radius: 8px;
                background: #f8fafc;
                border: 1px solid #e2e8f0;
                font-size: 13px;
            }
            .momo-confirm-order-box span {
                color: #64748b;
            }
            .momo-confirm-order-box strong {
                color: #0f172a;
                font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
                font-size: 12.5px;
                word-break: break-all;
            }
            .momo-confirm-warn {
                margin: 0;
                padding: 9px 12px;
                border-radius: 8px;
                background: #fffbeb;
                border: 1px solid #fde68a;
                color: #92400e;
                font-size: 12.5px;
                line-height: 1.45;
            }
            .momo-confirm-footer {
                display: flex;
                align-items: center;
                justify-content: flex-end;
                gap: 8px;
                padding: 12px 18px;
                background: #f8fafc;
                border-top: 1px solid #e2e8f0;
            }
            .momo-confirm-btn-keep,
            .momo-confirm-btn-danger {
                height: 36px;
                padding: 0 16px;
                border-radius: 8px;
                font-size: 13px;
                font-weight: 600;
                cursor: pointer;
                transition: background 0.15s ease, border-color 0.15s ease, filter 0.15s ease;
            }
            .momo-confirm-btn-keep {
                background: #ffffff;
                border: 1px solid #cbd5e1;
                color: #334155;
            }
            .momo-confirm-btn-keep:hover,
            .momo-confirm-btn-keep:focus-visible {
                background: #f1f5f9;
                outline: 2px solid #94a3b8;
                outline-offset: 1px;
            }
            .momo-confirm-btn-danger {
                background: #dc2626;
                border: 1px solid #dc2626;
                color: #ffffff;
            }
            .momo-confirm-btn-danger:hover {
                background: #b91c1c;
                border-color: #b91c1c;
            }

            /* ===== NÚT MỞ RỘNG CẤU HÌNH DƯỚI LABEL & MÃ PTTT MOMO ===== */
            .pm-momo-expand-row {
                display: block;
                width: 100%;
                flex: 0 0 100%;
                margin: 6px 0 0;
                padding: 0;
                line-height: 1;
            }
            .pm-momo-expand-btn {
                display: inline-flex;
                align-items: center;
                gap: 5px;
                height: 26px;
                padding: 0 10px 0 8px;
                border-radius: 999px;
                border: 1px solid #d1e3da;
                background: #f3f9f6;
                color: #1f5f47;
                font-size: 12px;
                font-weight: 600;
                line-height: 1;
                cursor: pointer;
                white-space: nowrap;
                margin: 0;
                transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease, box-shadow 0.15s ease, opacity 0.15s ease;
            }
            .pm-momo-expand-btn:hover:not(:disabled) {
                background: #e4f3ec;
                border-color: #7cc4a4;
                color: #0b6644;
            }
            .pm-momo-expand-btn:focus-visible:not(:disabled) {
                outline: none;
                box-shadow: 0 0 0 3px rgba(13, 138, 92, 0.16);
            }
            .pm-momo-expand-btn.is-expanded:not(:disabled) {
                background: #dcf2e7;
                border-color: #54b48a;
                color: #07583a;
            }
            .pm-momo-expand-btn:disabled {
                background: #f8fafc;
                border-color: #e2e8f0;
                color: #94a3b8;
                opacity: 0.7;
                cursor: not-allowed;
            }
            .pm-momo-expand-btn .pm-momo-gear {
                width: 12.5px;
                height: 12.5px;
                opacity: 0.85;
                flex-shrink: 0;
            }
            .pm-momo-expand-btn .pm-momo-chevron {
                width: 12px;
                height: 12px;
                opacity: 0.8;
                transition: transform 0.18s ease;
                flex-shrink: 0;
            }
            .pm-momo-expand-btn.is-expanded .pm-momo-chevron {
                transform: rotate(180deg);
            }

            /* ===== DRAWER CẤU HÌNH THANH TOÁN MOMO (FULL WIDTH, KHÔNG TRÙNG CLASS BOOTSTRAP) ===== */
            .pm-momo-drawer-item {
                list-style: none;
                margin: 0;
                padding: 0;
                width: 100%;
            }
            .pm-momo-drawer-item[hidden],
            .pm-momo-drawer[hidden] {
                display: none !important;
            }
            .pm-momo-drawer {
                grid-column: 1 / -1;
                width: 100%;
                max-width: 100%;
                box-sizing: border-box;
                background: #f7faf8;
                border-top: 1px dashed #cfe0d7;
                border-bottom: 1px solid #e2e8f0;
                padding: 16px 20px 18px;
            }
            .pm-momo-drawer-head {
                display: flex;
                align-items: center;
                justify-content: space-between;
                gap: 12px;
                padding-bottom: 10px;
                margin-bottom: 14px;
                border-bottom: 1px solid #e2ebe6;
            }
            .pm-momo-drawer-title {
                margin: 0;
                font-size: 13.5px;
                font-weight: 700;
                color: #0f172a;
                line-height: 1.3;
            }
            .pm-momo-drawer .pm-momo-grid {
                display: grid;
                grid-template-columns: repeat(4, minmax(0, 1fr));
                gap: 14px 16px;
                width: 100%;
                max-width: 100%;
                box-sizing: border-box;
                align-items: start;
                margin: 0;
                padding: 0;
            }
            .pm-momo-drawer .pm-momo-field {
                display: flex;
                flex-direction: column;
                gap: 6px;
                width: 100%;
                max-width: 100%;
                min-width: 0;
                flex: none;
                box-sizing: border-box;
                margin: 0;
                padding: 0;
                font-size: 12.5px;
            }
            .pm-momo-drawer .pm-momo-field.pm-momo-col-1 {
                grid-column: span 1;
            }
            .pm-momo-drawer .pm-momo-field.pm-momo-col-2 {
                grid-column: span 2;
            }
            .pm-momo-drawer .pm-momo-field label {
                display: block;
                width: 100%;
                font-size: 12.5px;
                font-weight: 600;
                color: #334155;
                line-height: 1.35;
                margin: 0;
            }
            .pm-momo-drawer .pm-momo-field input,
            .pm-momo-drawer .pm-momo-field select {
                display: block;
                width: 100%;
                max-width: 100%;
                min-width: 0;
                box-sizing: border-box;
                height: 38px;
                padding: 6px 12px;
                border: 1px solid #cbd5e1;
                border-radius: 8px;
                background: #ffffff;
                color: #0f172a;
                font-size: 13px;
                line-height: 1.4;
                outline: none;
                margin: 0;
                transition: border-color 0.15s ease, box-shadow 0.15s ease;
            }
            .pm-momo-drawer .pm-momo-field input:focus,
            .pm-momo-drawer .pm-momo-field select:focus {
                border-color: #0d8a5c;
                box-shadow: 0 0 0 3px rgba(13, 138, 92, 0.12);
            }
            .pm-momo-drawer .pm-momo-field input:disabled,
            .pm-momo-drawer .pm-momo-field select:disabled {
                background: #f1f5f9;
                color: #64748b;
                cursor: not-allowed;
            }
            .pm-momo-drawer .pm-momo-hint {
                display: block;
                width: 100%;
                font-size: 11.5px;
                color: #64748b;
                line-height: 1.35;
            }
            .pm-momo-drawer-footer {
                display: flex;
                align-items: center;
                justify-content: space-between;
                gap: 12px;
                flex-wrap: wrap;
                margin-top: 16px;
                padding-top: 12px;
                border-top: 1px solid #e2ebe6;
            }
            .pm-momo-cfg-status {
                font-size: 12.5px;
                color: #64748b;
                flex: 1 1 200px;
            }
            .pm-momo-cfg-status.is-error {
                color: #b91c1c;
            }
            .pm-momo-cfg-actions {
                display: inline-flex;
                align-items: center;
                gap: 8px;
                margin-left: auto;
            }
            .pm-momo-btn-undo,
            .pm-momo-btn-save {
                height: 36px;
                padding: 0 14px;
                border-radius: 8px;
                font-size: 13px;
                font-weight: 600;
                cursor: pointer;
                transition: filter 0.15s ease, background 0.15s ease, opacity 0.15s ease;
            }
            .pm-momo-btn-undo {
                border: 1px solid #cbd5e1;
                background: #ffffff;
                color: #334155;
            }
            .pm-momo-btn-undo:hover:not(:disabled) {
                background: #f1f5f9;
            }
            .pm-momo-btn-save {
                border: 1px solid #0d8a5c;
                background: #0d8a5c;
                color: #ffffff;
            }
            .pm-momo-btn-save:hover:not(:disabled) {
                filter: brightness(0.93);
            }
            .pm-momo-btn-undo:disabled,
            .pm-momo-btn-save:disabled {
                opacity: 0.52;
                cursor: not-allowed;
            }
            @media (max-width: 960px) {
                .pm-momo-drawer .pm-momo-grid {
                    grid-template-columns: repeat(2, minmax(0, 1fr));
                }
                .pm-momo-drawer .pm-momo-field.pm-momo-col-1,
                .pm-momo-drawer .pm-momo-field.pm-momo-col-2 {
                    grid-column: span 1;
                }
                .pm-momo-drawer .pm-momo-field.pm-momo-col-secret {
                    grid-column: span 2;
                }
            }
            @media (max-width: 640px) {
                .pm-momo-drawer .pm-momo-grid {
                    grid-template-columns: 1fr;
                }
                .pm-momo-drawer .pm-momo-field.pm-momo-col-1,
                .pm-momo-drawer .pm-momo-field.pm-momo-col-2,
                .pm-momo-drawer .pm-momo-field.pm-momo-col-secret {
                    grid-column: span 1;
                }
            }
        `;
        document.head.appendChild(style);
    }

    // ---------------------------------------------------------
    // POPUP XÁC NHẬN HỦY CHỜ (CÓ HEADER TIÊU ĐỀ)
    // ---------------------------------------------------------
    function ensureCancelConfirmModal() {
        ensureMoMoStyles();
        let backdrop = el("momoCancelConfirmModal");
        if (!backdrop) {
            backdrop = document.createElement("div");
            backdrop.id = "momoCancelConfirmModal";
            backdrop.className = "momo-confirm-backdrop";
            backdrop.hidden = true;
            backdrop.setAttribute("role", "dialog");
            backdrop.setAttribute("aria-modal", "true");
            backdrop.setAttribute("aria-labelledby", "momoCancelConfirmTitle");
            backdrop.innerHTML = `
                <div class="momo-confirm-dialog" role="document">
                    <div class="momo-confirm-header">
                        <div class="momo-confirm-title-wrap">
                            <span class="momo-confirm-icon" aria-hidden="true">
                                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
                                    <path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0Z"/>
                                    <path d="M12 9v4"/>
                                    <path d="M12 17h.01"/>
                                </svg>
                            </span>
                            <h4 class="momo-confirm-title" id="momoCancelConfirmTitle">Xác nhận hủy chờ giao dịch MoMo</h4>
                        </div>
                        <button type="button" class="momo-confirm-close" id="btnMoMoCancelClose" aria-label="Đóng">
                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round">
                                <path d="M18 6 6 18M6 6l12 12"/>
                            </svg>
                        </button>
                    </div>
                    <div class="momo-confirm-body">
                        <p class="momo-confirm-lead">Bạn có chắc chắn muốn hủy chờ thanh toán cho giao dịch này?</p>
                        <div class="momo-confirm-order-box">
                            <span>Mã đơn hàng</span>
                            <strong id="momoCancelOrderId">—</strong>
                        </div>
                        <p class="momo-confirm-warn">
                            Chỉ hủy khi chắc chắn khách hàng chưa thanh toán. Hệ thống sẽ đối soát lại với MoMo trước khi chuyển trạng thái hủy.
                        </p>
                    </div>
                    <div class="momo-confirm-footer">
                        <button type="button" class="momo-confirm-btn-keep" id="btnMoMoCancelKeep">Không hủy</button>
                        <button type="button" class="momo-confirm-btn-danger" id="btnMoMoCancelConfirm">Xác nhận hủy chờ</button>
                    </div>
                </div>
            `;
            document.body.appendChild(backdrop);

            backdrop.addEventListener("click", (e) => {
                if (e.target === backdrop) closeCancelConfirmModal(false);
            });
            backdrop.querySelector("#btnMoMoCancelClose")?.addEventListener("click", () => closeCancelConfirmModal(false));
            backdrop.querySelector("#btnMoMoCancelKeep")?.addEventListener("click", () => closeCancelConfirmModal(false));
            backdrop.querySelector("#btnMoMoCancelConfirm")?.addEventListener("click", () => closeCancelConfirmModal(true));
        } else if (backdrop.parentElement !== document.body) {
            document.body.appendChild(backdrop);
        }
        return backdrop;
    }

    function closeCancelConfirmModal(result = false) {
        const backdrop = el("momoCancelConfirmModal");
        if (backdrop) {
            backdrop.hidden = true;
            backdrop.style.display = "none";
        }
        if (cancelConfirmKeyHandler) {
            document.removeEventListener("keydown", cancelConfirmKeyHandler);
            cancelConfirmKeyHandler = null;
        }
        if (cancelConfirmResolver) {
            const resolve = cancelConfirmResolver;
            cancelConfirmResolver = null;
            resolve(!!result);
        }
    }

    function openCancelConfirmModal(orderId) {
        closeCancelConfirmModal(false);
        const backdrop = ensureCancelConfirmModal();
        const orderEl = el("momoCancelOrderId");
        if (orderEl) orderEl.textContent = orderId || "—";

        backdrop.hidden = false;
        backdrop.style.display = "flex";

        cancelConfirmKeyHandler = (e) => {
            if (e.key === "Escape") {
                e.preventDefault();
                closeCancelConfirmModal(false);
            }
        };
        document.addEventListener("keydown", cancelConfirmKeyHandler);

        const keepBtn = el("btnMoMoCancelKeep");
        requestAnimationFrame(() => keepBtn?.focus());

        return new Promise((resolve) => {
            cancelConfirmResolver = resolve;
        });
    }

    // ---------------------------------------------------------
    // MODAL QR THANH TOÁN MOMO
    // ---------------------------------------------------------
    function ensureModal() {
        ensureMoMoStyles();
        const modal = el("momoQrModal");
        if (!modal) {
            throw new Error("Không tìm thấy #momoQrModal trong _BanHang.cshtml.");
        }
        if (modal.parentElement !== document.body) {
            document.body.appendChild(modal);
        }
        bindModalEvents();
        return modal;
    }

    function setModalStatus(text, isError = false) {
        const statusEl = el("momoQrStatus");
        if (!statusEl) return;
        statusEl.textContent = text;
        statusEl.classList.toggle("is-error", isError);
    }

    function updateCountdown() {
        const timerEl = el("momoQrTimer");
        if (!timerEl) return;
        const wrap = timerEl.closest(".momo-timer");

        if (!expiresAtMs || !Number.isFinite(expiresAtMs)) {
            timerEl.textContent = "--:--";
            wrap?.classList.remove("is-expired");
            return;
        }

        const diffSec = Math.max(0, Math.floor((expiresAtMs - Date.now()) / 1000));
        if (diffSec <= 0) {
            timerEl.textContent = "Đã hết hạn";
            wrap?.classList.add("is-expired");
            return;
        }

        const mm = String(Math.floor(diffSec / 60)).padStart(2, "0");
        const ss = String(diffSec % 60).padStart(2, "0");
        timerEl.textContent = `${mm}:${ss}`;
        wrap?.classList.remove("is-expired");
    }

    function bindModalEvents() {
        const payLink = el("momoPayUrlLink");
        if (payLink && payLink.dataset.momoBound !== "1") {
            payLink.dataset.momoBound = "1";
            payLink.addEventListener("click", (e) => {
                const url = safeHttpUrl(payLink.dataset.payUrl || payLink.href);
                if (!url) {
                    e.preventDefault();
                    return;
                }
                e.preventDefault();
                window.open(url, "_blank", "noopener,noreferrer");
            });
        }

        const copyBtn = el("btnMoMoCopyLink");
        if (copyBtn && copyBtn.dataset.momoBound !== "1") {
            copyBtn.dataset.momoBound = "1";
            copyBtn.addEventListener("click", async () => {
                const url = safeHttpUrl(copyBtn.dataset.payUrl);
                if (!url) return;
                let copied = false;
                try {
                    if (navigator.clipboard?.writeText) {
                        await navigator.clipboard.writeText(url);
                        copied = true;
                    }
                } catch {
                    copied = false;
                }
                if (!copied) {
                    const ta = document.createElement("textarea");
                    ta.value = url;
                    ta.style.cssText = "position:fixed;left:-9999px;opacity:0;";
                    document.body.appendChild(ta);
                    ta.select();
                    try {
                        copied = document.execCommand("copy");
                    } catch {
                        copied = false;
                    }
                    ta.remove();
                }
                copyBtn.textContent = copied ? "Đã sao chép" : "Không chép được";
                setTimeout(() => {
                    if (copyBtn.isConnected) copyBtn.textContent = "Sao chép link MoMo";
                }, 1800);
            });
        }

        const checkBtn = el("btnMoMoCheck");
        if (checkBtn && checkBtn.dataset.momoBound !== "1") {
            checkBtn.dataset.momoBound = "1";
            checkBtn.addEventListener("click", () => {
                if (currentOrderId) checkStatus(currentOrderId, true);
            });
        }

        const cancelBtn = el("btnMoMoCancel");
        if (cancelBtn && cancelBtn.dataset.momoBound !== "1") {
            cancelBtn.dataset.momoBound = "1";
            cancelBtn.addEventListener("click", () => {
                if (currentOrderId) cancelCurrentOrder(currentOrderId);
            });
        }
    }

    async function renderQr(qrData, orderId) {
        const box = el("momoQrCanvas");
        if (!box || !orderId) return;

        revokeQrObjectUrl();
        box.replaceChildren();

        const loading = document.createElement("div");
        loading.className = "momo-qr-note";
        loading.textContent = "Đang tạo mã QR…";
        box.appendChild(loading);

        const controller = new AbortController();
        qrAbortController = controller;

        try {
            const res = await fetch(`${API_BASE}/qr/${encodeURIComponent(orderId)}`, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store",
                signal: controller.signal,
                headers: {
                    Accept: "image/png",
                    "X-POS-UUID": window.miniMartDeviceUUID || ""
                }
            });

            if (currentOrderId !== orderId || controller.signal.aborted) return;

            if (!res.ok) {
                throw new Error(`HTTP ${res.status}`);
            }

            const contentType = (res.headers.get("content-type") || "").toLowerCase();
            if (!contentType.startsWith("image/")) {
                throw new Error("Phản hồi không phải ảnh PNG (kiểm tra lại phiên đăng nhập).");
            }

            const blob = await res.blob();
            if (currentOrderId !== orderId || controller.signal.aborted) return;

            activeQrObjectUrl = URL.createObjectURL(blob);
            renderedQrOrderId = orderId;

            const img = document.createElement("img");
            img.alt = "Mã QR thanh toán MoMo";
            img.src = activeQrObjectUrl;
            box.replaceChildren(img);
        } catch (err) {
            if (err?.name === "AbortError" || currentOrderId !== orderId) return;

            const note = document.createElement("div");
            note.className = "momo-qr-note is-error";
            note.textContent = qrData
                ? `Không tải được ảnh QR (${err.message}). Kiểm tra endpoint /momo/qr/${orderId} hoặc bấm "Sao chép link MoMo".`
                : `Chưa tải được ảnh QR (${err.message}). Bấm "Mở trang thanh toán MoMo" hoặc "Sao chép link MoMo".`;
            box.replaceChildren(note);
        } finally {
            if (qrAbortController === controller) {
                qrAbortController = null;
            }
        }
    }

    function updatePayLinks(payUrl) {
        const payHref = safeHttpUrl(payUrl);
        const link = el("momoPayUrlLink");
        const copyBtn = el("btnMoMoCopyLink");
        if (link) {
            link.hidden = !payHref;
            link.href = payHref || "#";
            link.dataset.payUrl = payHref || "";
        }
        if (copyBtn) {
            copyBtn.hidden = !payHref;
            copyBtn.dataset.payUrl = payHref || "";
            copyBtn.textContent = "Sao chép link MoMo";
        }
    }

    function showModal(info) {
        const modal = ensureModal();
        const orderId = String(info.orderId || info.id || "").trim();
        const isSameRenderedOrder = currentOrderId === orderId && renderedQrOrderId === orderId;
        currentOrderId = orderId;

        const amountEl = el("momoQrAmount");
        if (amountEl) amountEl.textContent = formatMoney(info.amount);

        const orderEl = el("momoQrOrderId");
        if (orderEl) orderEl.textContent = orderId || "—";

        const status = info.status || info.state || "DANG_CHO";
        setModalStatus(maskDefaultMessage(status), status === "DA_THU_TIEN" || status === "THAT_BAI");

        const parsedExp = Date.parse(info.expiresAtUtc || "");
        expiresAtMs = Number.isFinite(parsedExp) ? parsedExp : 0;

        const cancelBtn = el("btnMoMoCancel");
        if (cancelBtn) cancelBtn.disabled = status === "DA_THU_TIEN";

        const checkBtn = el("btnMoMoCheck");
        if (checkBtn) checkBtn.disabled = false;

        updatePayLinks(info.payUrl);

        if (status === "DA_THU_TIEN") {
            const timerEl = el("momoQrTimer");
            if (timerEl) {
                timerEl.textContent = "Chờ đối soát";
                timerEl.closest(".momo-timer")?.classList.add("is-expired");
            }
        } else {
            updateCountdown();
            if (!countdownTimer) {
                countdownTimer = setInterval(updateCountdown, 1000);
            }
        }

        modal.hidden = false;
        modal.removeAttribute("hidden");
        modal.style.position = "fixed";
        modal.style.inset = "0";
        modal.style.zIndex = "2147483000";
        modal.style.display = "flex";
        modal.style.alignItems = "center";
        modal.style.justifyContent = "center";
        modal.style.visibility = "visible";
        modal.style.opacity = "1";

        if (!isSameRenderedOrder) {
            renderQr(info.qrData, orderId);
        }
    }

    function closeModal() {
        closeCancelConfirmModal(false);
        stopTimers();
        revokeQrObjectUrl();
        currentOrderId = null;
        expiresAtMs = 0;
        const modal = el("momoQrModal");
        if (modal) {
            modal.hidden = true;
            modal.setAttribute("hidden", "");
            modal.style.display = "none";
        }
    }

    function scheduleNextPoll(orderId) {
        if (pollTimer) clearTimeout(pollTimer);
        if (!currentOrderId || currentOrderId !== orderId) return;
        pollTimer = setTimeout(() => checkStatus(orderId, false), POLL_INTERVAL_MS);
    }

    async function checkStatus(orderId, isManual = false) {
        if (!orderId || currentOrderId !== orderId || pollInFlight) return;
        pollInFlight = true;

        const checkBtn = el("btnMoMoCheck");
        if (isManual && checkBtn) {
            checkBtn.disabled = true;
            setModalStatus("Đang kiểm tra trạng thái với MoMo...");
        }

        try {
            const res = await fetch(`${API_BASE}/status/${encodeURIComponent(orderId)}`, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store",
                headers: getHeaders(false)
            });
            const data = await res.json().catch(() => null);

            if (currentOrderId !== orderId) return;

            if (res.status === 401 || res.status === 403) {
                stopTimers();
                setModalStatus("Phiên POS hết hạn hoặc không có quyền kiểm tra đơn này.", true);
                return;
            }

            if (!res.ok || !data) {
                setModalStatus(data?.message || `Chưa đồng bộ được trạng thái (HTTP ${res.status}).`, true);
                scheduleNextPoll(orderId);
                return;
            }

            if (data.state === "done" || data.status === "HOAN_TAT") {
                const cb = callbacks.onCompleted;
                closeModal();
                if (typeof cb === "function") await cb(data);
                return;
            }

            if (data.status === "THAT_BAI") {
                const cb = callbacks.onFailed;
                closeModal();
                if (typeof cb === "function") cb(data);
                return;
            }

            if (data.status === "DA_THU_TIEN") {
                closeCancelConfirmModal(false);
                stopTimers();
                const cancelBtn = el("btnMoMoCancel");
                if (cancelBtn) cancelBtn.disabled = true;
                setModalStatus(maskDefaultMessage("DA_THU_TIEN"), true);
                const timerEl = el("momoQrTimer");
                if (timerEl) {
                    timerEl.textContent = "Chờ đối soát";
                    timerEl.closest(".momo-timer")?.classList.add("is-expired");
                }
                return;
            }

            if (data.payUrl) updatePayLinks(data.payUrl);
            const parsedExp = Date.parse(data.expiresAtUtc || "");
            if (Number.isFinite(parsedExp)) expiresAtMs = parsedExp;

            setModalStatus(maskDefaultMessage("DANG_CHO"), false);
            if (!renderedQrOrderId && !qrAbortController) {
                renderQr(data.qrData, orderId);
            }
            scheduleNextPoll(orderId);
        } catch (err) {
            if (currentOrderId !== orderId) return;
            setModalStatus(`Mất kết nối tạm thời (${err.message}). Đang thử lại...`, true);
            scheduleNextPoll(orderId);
        } finally {
            pollInFlight = false;
            if (isManual && checkBtn && checkBtn.isConnected) {
                checkBtn.disabled = false;
            }
        }
    }

    async function cancelCurrentOrder(orderId) {
        if (!orderId || currentOrderId !== orderId) return;
        const confirmed = await openCancelConfirmModal(orderId);
        if (!confirmed || currentOrderId !== orderId) return;

        const cancelBtn = el("btnMoMoCancel");
        const checkBtn = el("btnMoMoCheck");
        if (cancelBtn) cancelBtn.disabled = true;
        if (checkBtn) checkBtn.disabled = true;
        stopTimers();
        setModalStatus("Đang kiểm tra với MoMo trước khi hủy...");

        try {
            const res = await fetch(`${API_BASE}/cancel`, {
                method: "POST",
                credentials: "same-origin",
                cache: "no-store",
                headers: getHeaders(true),
                body: JSON.stringify({ orderId })
            });
            const data = await res.json().catch(() => null);

            if (currentOrderId !== orderId) return;

            if (data?.state === "done") {
                const cb = callbacks.onCompleted;
                closeModal();
                if (typeof cb === "function") await cb(data);
                return;
            }

            if (res.status === 409 && data?.status === "HOAN_TAT") {
                setModalStatus("Khách đã thanh toán MoMo. Đang đồng bộ hóa đơn...");
                await checkStatus(orderId, true);
                return;
            }

            if (res.status === 409 && data?.status === "DA_THU_TIEN") {
                setModalStatus(data.message || maskDefaultMessage("DA_THU_TIEN"), true);
                if (checkBtn) checkBtn.disabled = false;
                return;
            }

            if (res.ok && data?.status === "THAT_BAI") {
                const cb = callbacks.onCancelled;
                closeModal();
                if (typeof cb === "function") cb(data);
                return;
            }

            setModalStatus(data?.message || `Không hủy được giao dịch (HTTP ${res.status}).`, true);
            if (cancelBtn) cancelBtn.disabled = false;
            if (checkBtn) checkBtn.disabled = false;
            scheduleNextPoll(orderId);
        } catch (err) {
            if (currentOrderId !== orderId) return;
            setModalStatus(`Lỗi kết nối khi hủy: ${err.message}`, true);
            if (cancelBtn) cancelBtn.disabled = false;
            if (checkBtn) checkBtn.disabled = false;
            scheduleNextPoll(orderId);
        }
    }

    async function startPayment(payload, cbs) {
        callbacks = cbs || {};
        stopTimers();
        revokeQrObjectUrl();

        let res;
        let data;
        try {
            res = await fetch(`${API_BASE}/create`, {
                method: "POST",
                credentials: "same-origin",
                cache: "no-store",
                headers: getHeaders(true),
                body: JSON.stringify(payload)
            });
            data = await res.json().catch(() => null);
        } catch (err) {
            return {
                ok: false,
                rejected: false,
                message: `Lỗi mạng khi tạo giao dịch MoMo: ${err.message}`
            };
        }

        if (!res.ok || !data) {
            const rejected =
                (res.status === 400 && data?.rejected === true) ||
                (res.status === 409 && data?.code === "WALLET_PENDING") ||
                res.status === 401 ||
                res.status === 403;
            return {
                ok: false,
                rejected,
                data,
                message: data?.message || `Không tạo được giao dịch MoMo (HTTP ${res.status}).`
            };
        }

        if (data.state === "done" || data.status === "HOAN_TAT") {
            const cb = callbacks.onCompleted;
            closeModal();
            if (typeof cb === "function") await cb(data);
            return { ok: true, completed: true, data };
        }

        showModal(data);
        scheduleNextPoll(data.orderId || data.id);
        return { ok: true, data };
    }

    async function resumePayment(orderId, cbs) {
        callbacks = cbs || {};
        stopTimers();

        const cleanId = String(orderId || "").trim().toUpperCase();
        if (!cleanId) throw new Error("Thiếu mã giao dịch MoMo.");

        const res = await fetch(`${API_BASE}/status/${encodeURIComponent(cleanId)}`, {
            method: "GET",
            credentials: "same-origin",
            cache: "no-store",
            headers: getHeaders(false)
        });
        const data = await res.json().catch(() => null);

        if (!res.ok || !data) {
            throw new Error(data?.message || `Không tra cứu được giao dịch ${cleanId} (HTTP ${res.status}).`);
        }

        if (data.state === "done" || data.status === "HOAN_TAT") {
            const cb = callbacks.onCompleted;
            closeModal();
            if (typeof cb === "function") await cb(data);
            return;
        }

        if (data.status === "THAT_BAI") {
            const cb = callbacks.onFailed;
            closeModal();
            if (typeof cb === "function") cb(data);
            return;
        }

        showModal(data);
        if (data.status === "DANG_CHO") {
            scheduleNextPoll(cleanId);
        }
    }

    // ---------------------------------------------------------
    // CẤU HÌNH THANH TOÁN MOMO LỒNG TRONG CARD "PHƯƠNG THỨC THANH TOÁN"
    // ---------------------------------------------------------
    function queryRowToggles(container) {
        return Array.from(container.querySelectorAll('input[type="checkbox"], [role="switch"]'))
            .filter((node) => !node.closest(".pm-momo-drawer, .pm-online-card"));
    }

    function isToggleOn(toggle) {
        if (!toggle) return false;
        if (toggle.matches('input[type="checkbox"]')) return !!toggle.checked;
        return toggle.getAttribute("aria-checked") === "true";
    }

    function findMoMoRow(root) {
        const cards = [];
        if (root instanceof Element) {
            if (root.matches(".pm-card:not(.pm-online-card)")) cards.push(root);
            root.querySelectorAll(".pm-card:not(.pm-online-card)").forEach((c) => {
                if (!cards.includes(c)) cards.push(c);
            });
        }
        document.querySelectorAll(".pm-card:not(.pm-online-card)").forEach((c) => {
            if (!cards.includes(c)) cards.push(c);
        });

        const scopes = cards.length > 0 ? cards : (root instanceof Element ? [root] : [document.body]);

        for (const scope of scopes) {
            const walker = document.createTreeWalker(scope, NodeFilter.SHOW_ELEMENT);
            let node;
            while ((node = walker.nextNode())) {
                if (node.closest(".pm-momo-drawer, .pm-online-card, .pm-momo-expand-row, #btnMoMoExpand")) continue;
                if (node.children.length > 0) continue;
                if (node.textContent.trim().toUpperCase() !== "MOMO") continue;

                let curr = node.parentElement;
                while (curr && curr !== scope) {
                    const toggles = queryRowToggles(curr);
                    if (toggles.length === 1) {
                        const text = curr.textContent.toUpperCase();
                        if (!text.includes("CHUYENKHOAN") && !text.includes("TIENMAT")) {
                            return { card: scope, row: curr, toggle: toggles[0], codeEl: node };
                        }
                        break;
                    }
                    if (toggles.length > 1) break;
                    curr = curr.parentElement;
                }
            }
        }
        return null;
    }

    function insertExpandButtonUnderCode(row, codeEl, expandRow) {
        const parent = codeEl?.parentElement;
        if (parent && parent !== row) {
            const parentStyle = getComputedStyle(parent);
            if (parentStyle.display.includes("flex") && parentStyle.flexDirection.startsWith("row")) {
                parent.style.flexWrap = "wrap";
            }
            codeEl.after(expandRow);
            return;
        }
        if (codeEl) {
            codeEl.after(expandRow);
            return;
        }
        row.appendChild(expandRow);
    }

    function insertDrawerAfterRow(row, drawer) {
        if (row.tagName === "LI") {
            let liWrap = drawer.closest(".pm-momo-drawer-item");
            if (!liWrap) {
                liWrap = document.createElement("li");
                liWrap.className = "pm-momo-drawer-item";
                liWrap.appendChild(drawer);
            }
            row.after(liWrap);
            return liWrap;
        }
        row.after(drawer);
        return drawer;
    }

    async function mountConfigPanel(host) {
        if (!host) return;
        ensureMoMoStyles();

        const mySeq = ++mountSeq;
        if (configObserver) {
            configObserver.disconnect();
            configObserver = null;
        }
        if (fallbackTimer) {
            clearTimeout(fallbackTimer);
            fallbackTimer = null;
        }
        if (reattachRaf) {
            cancelAnimationFrame(reattachRaf);
            reattachRaf = 0;
        }

        host.querySelector(".pm-online-card")?.remove();

        let cfg;
        try {
            const res = await fetch(`${API_BASE}/config`, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store",
                headers: getHeaders(false)
            });
            cfg = await res.json().catch(() => null);
            if (mySeq !== mountSeq || !host.isConnected) return;

            if (res.status === 403) return;
            if (!res.ok || !cfg?.success) {
                throw new Error(cfg?.message || `HTTP ${res.status}`);
            }
        } catch (err) {
            if (mySeq !== mountSeq || !host.isConnected) return;
            const errCard = document.createElement("section");
            errCard.className = "pm-card pm-online-card";
            errCard.style.padding = "14px 18px";
            const p = document.createElement("p");
            p.className = "text-danger mb-2";
            p.style.margin = "0 0 8px";
            p.textContent = `Không tải được cấu hình MoMo: ${err.message}`;
            const retry = document.createElement("button");
            retry.type = "button";
            retry.className = "pm-momo-btn-undo";
            retry.textContent = "Thử lại";
            retry.onclick = () => {
                errCard.remove();
                mountConfigPanel(host);
            };
            errCard.append(p, retry);
            host.appendChild(errCard);
            return;
        }

        const defaultReturn = `${location.origin}/api/pos/shift/momo-return`;
        let saved = { ...cfg };
        let busy = false;
        let expanded = false;
        let lastUiExpanded = null;
        let lastUiEnabled = null;
        let currentCard = null;
        let currentRow = null;
        let currentToggle = null;
        let drawerHostEl = null;
        let fallbackCard = null;

        // Nút mở rộng / thu gọn đặt ngay dưới tên và mã PTTT MOMO
        const expandRow = document.createElement("div");
        expandRow.className = "pm-momo-expand-row";

        const expandBtn = document.createElement("button");
        expandBtn.type = "button";
        expandBtn.id = "btnMoMoExpand";
        expandBtn.className = "pm-momo-expand-btn";
        expandBtn.setAttribute("aria-expanded", "false");
        expandBtn.setAttribute("aria-controls", "momoInlineDrawer");
        expandBtn.innerHTML = `
            <svg class="pm-momo-gear" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <circle cx="12" cy="12" r="3"/>
                <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09a1.65 1.65 0 0 0-1-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09a1.65 1.65 0 0 0 1.51-1 1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33h.01a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51h.01a1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82v.01a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>
            </svg>
            <span class="pm-momo-expand-label">Cấu hình</span>
            <svg class="pm-momo-chevron" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <path d="m6 9 6 6 6-6"/>
            </svg>
        `;
        expandRow.appendChild(expandBtn);
        const expandLabelEl = expandBtn.querySelector(".pm-momo-expand-label");

        // Panel cấu hình thanh toán Momo (Hàng 1: 25%/25%/50%, Hàng 2–4: 50%/50%)
        const drawer = document.createElement("div");
        drawer.id = "momoInlineDrawer";
        drawer.className = "pm-momo-drawer";
        drawer.hidden = true;
        drawer.innerHTML = `
            <div class="pm-momo-drawer-head">
                <h4 class="pm-momo-drawer-title">Cấu hình thanh toán Momo</h4>
            </div>
            <div class="pm-momo-grid">
                <div class="pm-momo-field pm-momo-col-1">
                    <label for="momoCfgPartner">PartnerCode</label>
                    <input id="momoCfgPartner" type="text" autocomplete="off" />
                </div>
                <div class="pm-momo-field pm-momo-col-1">
                    <label for="momoCfgAccess">AccessKey</label>
                    <input id="momoCfgAccess" type="text" autocomplete="off" />
                </div>
                <div class="pm-momo-field pm-momo-col-2 pm-momo-col-secret">
                    <label for="momoCfgSecret">SecretKey</label>
                    <input id="momoCfgSecret" type="password" autocomplete="new-password" />
                    <span class="pm-momo-hint" id="momoCfgSecretHint"></span>
                </div>

                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgCreateUrl">CreateEndpoint</label>
                    <input id="momoCfgCreateUrl" type="url" placeholder="https://test-payment.momo.vn/v2/gateway/api/create" />
                </div>
                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgQueryUrl">QueryEndpoint</label>
                    <input id="momoCfgQueryUrl" type="url" placeholder="https://test-payment.momo.vn/v2/gateway/api/query" />
                </div>

                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgRedirectUrl">RedirectUrl</label>
                    <input id="momoCfgRedirectUrl" type="url" placeholder="${defaultReturn}" />
                </div>
                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgIpnUrl">IpnUrl</label>
                    <input id="momoCfgIpnUrl" type="url" placeholder="https://<domain-tunnel>/api/pos/shift/momo-ipn" />
                </div>

                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgReqType">RequestType</label>
                    <select id="momoCfgReqType"></select>
                </div>
                <div class="pm-momo-field pm-momo-col-2">
                    <label for="momoCfgTimeout">Thời gian chờ QR (phút, 2–30)</label>
                    <input id="momoCfgTimeout" type="number" min="2" max="30" step="1" />
                </div>
            </div>
            <div class="pm-momo-drawer-footer">
                <span class="pm-momo-cfg-status" id="momoCfgStatus" role="status"></span>
                <div class="pm-momo-cfg-actions">
                    <button class="pm-momo-btn-undo" id="btnMoMoCfgUndo" type="button">Hoàn tác</button>
                    <button class="pm-momo-btn-save" id="btnMoMoCfgSave" type="button">Lưu cấu hình MoMo</button>
                </div>
            </div>
        `;

        const reqTypeSelect = drawer.querySelector("#momoCfgReqType");
        for (const opt of REQUEST_TYPES) {
            const o = document.createElement("option");
            o.value = opt.value;
            o.textContent = opt.label;
            reqTypeSelect.appendChild(o);
        }

        const fPartner = drawer.querySelector("#momoCfgPartner");
        const fAccess = drawer.querySelector("#momoCfgAccess");
        const fSecret = drawer.querySelector("#momoCfgSecret");
        const fCreate = drawer.querySelector("#momoCfgCreateUrl");
        const fQuery = drawer.querySelector("#momoCfgQueryUrl");
        const fRedirect = drawer.querySelector("#momoCfgRedirectUrl");
        const fIpn = drawer.querySelector("#momoCfgIpnUrl");
        const fTimeout = drawer.querySelector("#momoCfgTimeout");
        const fSecretHint = drawer.querySelector("#momoCfgSecretHint");
        const statusEl = drawer.querySelector("#momoCfgStatus");
        const undoBtn = drawer.querySelector("#btnMoMoCfgUndo");
        const saveBtn = drawer.querySelector("#btnMoMoCfgSave");

        const allInputs = [fPartner, fAccess, fSecret, fCreate, fQuery, fRedirect, fIpn, reqTypeSelect, fTimeout];

        function disconnectObserver() {
            if (configObserver) configObserver.disconnect();
        }

        function connectObserver() {
            if (!configObserver || !host.isConnected || mySeq !== mountSeq) return;
            configObserver.takeRecords();
            configObserver.observe(host, {
                childList: true,
                subtree: true,
                attributes: true,
                attributeFilter: ["checked", "aria-checked"]
            });
        }

        function fillForm() {
            if (saved.requestType && !REQUEST_TYPES.some((x) => x.value === saved.requestType)) {
                const extra = document.createElement("option");
                extra.value = saved.requestType;
                extra.textContent = saved.requestType;
                reqTypeSelect.appendChild(extra);
            }
            fPartner.value = saved.partnerCode || "";
            fAccess.value = saved.accessKey || "";
            fSecret.value = "";
            fSecret.placeholder = saved.hasSecretKey
                ? `Đã lưu (${saved.secretKeyMask}) — để trống để giữ nguyên`
                : "Nhập SecretKey";
            fSecretHint.textContent = saved.hasSecretKey
                ? "Để trống SecretKey nếu không muốn thay đổi."
                : "Bắt buộc nhập SecretKey cho lần lưu đầu tiên.";
            fCreate.value = saved.createEndpoint || "https://test-payment.momo.vn/v2/gateway/api/create";
            fQuery.value = saved.queryEndpoint || "https://test-payment.momo.vn/v2/gateway/api/query";
            fRedirect.value = saved.redirectUrl || defaultReturn;
            fIpn.value = saved.ipnUrl || "";
            reqTypeSelect.value = saved.requestType || "captureWallet";
            fTimeout.value = String(saved.timeoutMinutes || 10);
        }

        function isDirty() {
            return (
                fPartner.value.trim() !== (saved.partnerCode || "") ||
                fAccess.value.trim() !== (saved.accessKey || "") ||
                fSecret.value.trim().length > 0 ||
                fCreate.value.trim() !== (saved.createEndpoint || "") ||
                fQuery.value.trim() !== (saved.queryEndpoint || "") ||
                fRedirect.value.trim() !== (saved.redirectUrl || "") ||
                fIpn.value.trim() !== (saved.ipnUrl || "") ||
                reqTypeSelect.value !== (saved.requestType || "captureWallet") ||
                Number(fTimeout.value) !== Number(saved.timeoutMinutes || 10)
            );
        }

        function refreshState(msg, isError = false) {
            const canSave = !!saved.canSave;
            const dirty = isDirty();
            for (const input of allInputs) {
                input.disabled = busy || !canSave;
            }
            undoBtn.disabled = busy || !canSave || !dirty;
            saveBtn.disabled = busy || !canSave || !dirty;
            statusEl.classList.toggle("is-error", !!isError);
            statusEl.textContent =
                msg ||
                (!canSave
                    ? "Bạn chỉ có quyền xem cấu hình."
                    : dirty
                        ? "Có thay đổi chưa lưu."
                        : "Cấu hình đang đồng bộ với máy chủ.");
        }

        function setExpanded(next, force = false) {
            const momoRowEnabled = currentToggle ? isToggleOn(currentToggle) : true;
            const nextExpanded = momoRowEnabled ? !!next : false;

            if (!force && lastUiExpanded === nextExpanded && lastUiEnabled === momoRowEnabled) {
                return;
            }

            expanded = nextExpanded;
            lastUiExpanded = nextExpanded;
            lastUiEnabled = momoRowEnabled;

            disconnectObserver();
            try {
                if (drawer.hidden !== !expanded) drawer.hidden = !expanded;
                if (drawerHostEl && drawerHostEl !== drawer && drawerHostEl.hidden !== !expanded) {
                    drawerHostEl.hidden = !expanded;
                }
                if (expandBtn.disabled !== !momoRowEnabled) {
                    expandBtn.disabled = !momoRowEnabled;
                }
                const ariaVal = String(expanded);
                if (expandBtn.getAttribute("aria-expanded") !== ariaVal) {
                    expandBtn.setAttribute("aria-expanded", ariaVal);
                }
                expandBtn.classList.toggle("is-expanded", expanded);

                const nextTitle = momoRowEnabled
                    ? (expanded ? "Thu gọn cấu hình MoMo" : "Mở rộng cấu hình MoMo")
                    : "Bật phương thức Ví điện tử Momo để cấu hình";
                if (expandBtn.title !== nextTitle) {
                    expandBtn.title = nextTitle;
                }

                const nextLabel = expanded ? "Thu gọn" : "Cấu hình";
                if (expandLabelEl && expandLabelEl.textContent !== nextLabel) {
                    expandLabelEl.textContent = nextLabel;
                }
            } finally {
                connectObserver();
            }
        }

        function syncToggleState() {
            if (!currentToggle) return;
            setExpanded(isToggleOn(currentToggle) ? expanded : false);
        }

        expandBtn.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            if (expandBtn.disabled) return;
            setExpanded(!expanded);
        });

        for (const input of allInputs) {
            input.addEventListener("input", () => refreshState());
            input.addEventListener("change", () => refreshState());
        }

        undoBtn.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            fillForm();
            refreshState("Đã hoàn tác thay đổi.");
        });

        saveBtn.addEventListener("click", async (e) => {
            e.preventDefault();
            e.stopPropagation();
            if (busy || !saved.canSave) return;
            busy = true;
            refreshState("Đang lưu cấu hình MoMo…");
            let msg = "";
            let isErr = false;
            try {
                const body = {
                    enabled: currentToggle ? isToggleOn(currentToggle) : !!saved.enabled,
                    partnerCode: fPartner.value.trim(),
                    accessKey: fAccess.value.trim(),
                    secretKey: fSecret.value.trim() || null,
                    createEndpoint: fCreate.value.trim(),
                    queryEndpoint: fQuery.value.trim(),
                    redirectUrl: fRedirect.value.trim(),
                    ipnUrl: fIpn.value.trim(),
                    requestType: reqTypeSelect.value,
                    timeoutMinutes: Number(fTimeout.value) || 10
                };
                const r = await fetch(`${API_BASE}/config`, {
                    method: "PUT",
                    credentials: "same-origin",
                    cache: "no-store",
                    headers: getHeaders(true),
                    body: JSON.stringify(body)
                });
                const out = await r.json().catch(() => null);
                if (!drawer.isConnected) return;
                if (!r.ok || !out?.success) {
                    isErr = true;
                    msg = out?.message || `Lưu thất bại (HTTP ${r.status}).`;
                } else {
                    saved = { ...saved, ...out };
                    fillForm();
                    msg = out.message || "Đã lưu cấu hình MoMo.";
                }
            } catch (err) {
                isErr = true;
                msg = `Lỗi kết nối: ${err.message}`;
            } finally {
                busy = false;
                if (drawer.isConnected) refreshState(msg, isErr);
            }
        });

        function attachToMoMoRow(found) {
            if (!found) return false;

            if (fallbackTimer) {
                clearTimeout(fallbackTimer);
                fallbackTimer = null;
            }
            if (fallbackCard) {
                disconnectObserver();
                fallbackCard.remove();
                fallbackCard = null;
                connectObserver();
            }

            if (
                currentRow === found.row &&
                currentToggle === found.toggle &&
                expandRow.isConnected &&
                drawer.isConnected
            ) {
                syncToggleState();
                return true;
            }

            disconnectObserver();
            try {
                currentCard = found.card;
                currentRow = found.row;
                currentToggle = found.toggle;

                found.card.querySelectorAll(".pm-momo-expand-row").forEach((w) => {
                    if (w !== expandRow) w.remove();
                });
                found.card.querySelectorAll("#btnMoMoExpand").forEach((b) => {
                    if (b !== expandBtn) b.remove();
                });
                found.card.querySelectorAll("#momoInlineDrawer").forEach((d) => {
                    if (d !== drawer) d.remove();
                });

                insertExpandButtonUnderCode(currentRow, found.codeEl, expandRow);
                drawerHostEl = insertDrawerAfterRow(currentRow, drawer);

                if (currentToggle.dataset.momoToggleBound !== "1") {
                    currentToggle.dataset.momoToggleBound = "1";
                    currentToggle.addEventListener("change", syncToggleState);
                    currentToggle.addEventListener("input", syncToggleState);
                }
                if (currentCard.dataset.momoCardBound !== "1") {
                    currentCard.dataset.momoCardBound = "1";
                    currentCard.addEventListener("click", (e) => {
                        if (e.target.closest(".pm-momo-drawer, .pm-momo-expand-row, #btnMoMoExpand")) return;
                        setTimeout(syncToggleState, 0);
                        setTimeout(syncToggleState, 120);
                    });
                }

                lastUiExpanded = null;
                lastUiEnabled = null;
                setExpanded(isToggleOn(currentToggle) ? expanded : false, true);
            } finally {
                connectObserver();
            }
            return true;
        }

        function mountFallbackCard() {
            if (currentRow || fallbackCard || !host.isConnected || mySeq !== mountSeq) return;
            disconnectObserver();
            try {
                fallbackCard = document.createElement("section");
                fallbackCard.className = "pm-card pm-online-card";
                const head = document.createElement("header");
                head.style.display = "flex";
                head.style.alignItems = "center";
                head.style.justifyContent = "space-between";
                head.innerHTML = "<h3>Cấu hình thanh toán Momo</h3>";
                head.appendChild(expandBtn);
                fallbackCard.append(head, drawer);
                drawerHostEl = drawer;
                host.appendChild(fallbackCard);
                lastUiExpanded = null;
                lastUiEnabled = null;
                setExpanded(false, true);
            } finally {
                connectObserver();
            }
        }

        configObserver = new MutationObserver((mutations) => {
            if (mySeq !== mountSeq || !host.isConnected) {
                disconnectObserver();
                return;
            }

            const attachedAndAlive =
                !!currentRow &&
                !!currentToggle &&
                currentRow.isConnected &&
                currentToggle.isConnected &&
                expandRow.isConnected &&
                drawer.isConnected;

            let needsToggleSync = false;
            let needsReattach = false;

            for (const m of mutations) {
                const targetEl = m.target instanceof Element ? m.target : m.target?.parentElement;
                if (targetEl && (drawer.contains(targetEl) || expandRow.contains(targetEl))) {
                    continue;
                }
                if (m.type === "attributes") {
                    if (targetEl && (targetEl === currentToggle || (currentToggle && targetEl.contains(currentToggle)))) {
                        needsToggleSync = true;
                    }
                } else if (m.type === "childList") {
                    if (!attachedAndAlive) {
                        needsReattach = true;
                    } else if (targetEl && currentRow.contains(targetEl)) {
                        needsToggleSync = true;
                    }
                }
            }

            if (needsToggleSync) {
                syncToggleState();
            }

            if (needsReattach && !reattachRaf) {
                reattachRaf = requestAnimationFrame(() => {
                    reattachRaf = 0;
                    if (mySeq !== mountSeq || !host.isConnected) return;
                    const found = findMoMoRow(host);
                    if (found) attachToMoMoRow(found);
                });
            }
        });

        fillForm();
        refreshState();

        if (!attachToMoMoRow(findMoMoRow(host))) {
            fallbackTimer = setTimeout(mountFallbackCard, 2000);
            connectObserver();
        }
    }

    window.MoMoPOS = {
        mountConfigPanel,
        startPayment,
        resumePayment,
        closeModal
    };
})();