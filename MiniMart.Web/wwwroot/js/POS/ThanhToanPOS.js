(() => {
    'use strict';
    const $ = id => document.getElementById(id);
    const key = c => [c.st, c.pos];
    const enabled = (methods, ids) => methods.filter(m => m.active && ids.includes(m.id));
    const merge = (saved, visible, selected) => [...saved.filter(id => !visible.has(id)), ...selected];
    const row = (tag, cls, text) => {
        const e = document.createElement(tag);
        e.className = cls;
        if (text != null) e.textContent = text;
        return e;
    };
    // Kho riêng, không thuộc danh sách bảng đồng bộ hoặc xóa dữ liệu bán hàng.
    async function local(c, ids) {
        const db = await new Promise((resolve, reject) => {
            const req = indexedDB.open('MiniMart.POS.Settings', 1);
            req.onupgradeneeded = () => req.result.createObjectStore('paymentMethods');
            req.onsuccess = () => resolve(req.result);
            req.onerror = () => reject(req.error);
        });
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction('paymentMethods', ids ? 'readwrite' : 'readonly');
                const store = tx.objectStore('paymentMethods');
                const op = ids ? store.put(ids, key(c)) : store.get(key(c));
                tx.oncomplete = () => resolve(ids || op.result || []);
                tx.onabort = () => reject(tx.error || Error('Không truy cập được cấu hình máy.'));
            });
        } finally { db.close() }
    }
    async function catalog(settings) {
        const r = await fetch('/api/pos/shift/payment-methods?settings=' + settings, {
            credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json', 'X-POS-UUID': window.miniMartDeviceUUID || '' }
        });
        const data = await r.json();
        if (!r.ok || !data.success || !data.st || !data.pos || !data.nv)
            throw Error(data.message || 'Không kiểm tra được quyền POS.');
        const db = window.POSIndexedDB;
        const meta = await db.layThongTinDongBo();
        if (!meta?.DaDongBoLanDau || meta.MaST !== data.st || meta.MaPOS !== data.pos)
            throw Error('Vui lòng đăng nhập lại để đồng bộ dữ liệu của POS này.');
        const rows = await db.layTatCa('PTTHANHTOAN');
        data.methods = rows.filter(m => m.TrangThai === 1)
            .map(m => ({ id: m.MaPTTT, name: m.TenPTTT, active: true }));
        return data;
    }
    function failure(box, error, retry) {
        box.replaceChildren(row('p', 'text-danger', error.message || 'Không thể tải dữ liệu.'));
        const b = row('button', 'btn btn-outline-success', 'Thử lại');
        b.type = 'button'; b.onclick = retry; box.append(b);
    }
    async function settings(host) {
        const card = row('section', 'pm-card');
        host.replaceChildren(card);
        card.textContent = 'Đang tải phương thức thanh toán…';
        try {
            const c = await catalog(true);
            let saved = await local(c);
            if (!card.isConnected) return;
            card.innerHTML =`<header><div><h3>Phương thức thanh toán</h3><small></small></div><strong></strong></header>
        <div class="pm-list"></div><footer><span role="status"></span>
        <button class="btn btn-outline-secondary" type="button">Hoàn tác</button>
        <button class="btn btn-success" type="button">Lưu cấu hình</button></footer>`;
            const [undo, save] = card.querySelectorAll('button');
            const status = card.querySelector('[role=status]'), list = card.querySelector('.pm-list');
            card.querySelector('small').textContent = 'Danh mục đã đồng bộ · Chỉ áp dụng tại ' + c.st + ' · ' + c.pos + ' trên máy này';
            const toggles = new Map();
            let busy = false;
            const selected = () => [...toggles].filter(([, t]) => t.checked).map(([id]) => id);
            function update(message) {
                const ids = selected();
                const dirty = [...toggles].some(([id, t]) => t.checked !== saved.includes(id));
                for (const [id, t] of toggles) {
                    t.disabled = busy || !c.canSave;
                    t.previousElementSibling.textContent = t.checked ? 'Đang bật' : 'Đang tắt';
                }
                card.querySelector('strong').textContent = ids.length + ' / ' + c.methods.length + ' đang bật';
                undo.disabled = save.disabled = busy || !dirty || !c.canSave;
                status.textContent = message || (!c.canSave ? 'Bạn chỉ có quyền xem.' : dirty ? 'Có thay đổi chưa lưu.' : ids.length ? 'Chỉ phương thức đang bật sẽ hiện khi thanh toán.' : 'Chưa bật phương thức thanh toán nào.');
            }
            if (!c.methods.length) list.textContent = 'Chưa có phương thức đang hoạt động trong dữ liệu đã đồng bộ.';
            for (const m of c.methods) {
                const label = row('label', 'pm-method');
                const title = row('div', '');
                title.append(row('b', '', m.name), row('small', '', m.id));
                title.prepend(paymentIcon(m.id));
                const t = row('input', ''); t.type = 'checkbox'; t.setAttribute('role', 'switch');
                t.setAttribute('aria-label', m.name); t.disabled = true;
                t.checked = m.active && saved.includes(m.id);
                if (m.active) toggles.set(m.id, t);
                t.onchange = () => update();
                label.append(title, row('span', '', ''), t);
                list.append(label);
            }
            undo.onclick = () => { for (const [id, t] of toggles) t.checked = saved.includes(id); update() };
            save.onclick = async () => {
                if (busy || !c.canSave) return;
                busy = true; update('Đang lưu…');
                let message;
                try {
                    const now = await catalog(true);
                    if (!card.isConnected) return;
                    if (!now.canSave || now.nv !== c.nv || now.st !== c.st || now.pos !== c.pos ||
                        JSON.stringify(now.methods) !== JSON.stringify(c.methods)) {
                        failure(card, Error('Phiên, quyền hoặc danh mục đã thay đổi. Vui lòng tải lại.'), () => settings(host)); return;
                    }
                    saved = await local(c, merge(saved, toggles, selected()));
                    message = 'Đã lưu trên ' + c.pos + '.';
                } catch (e) { message = 'Chưa lưu được. ' + e.message }
                finally { busy = false; if (save.isConnected) update(message) }
            };
            update();
            if (card.isConnected && window.MoMoPOS?.mountConfigPanel && !host.querySelector('.pm-online-card')) {
                window.MoMoPOS.mountConfigPanel(host);
            }
        } catch (e) { failure(card, e, () => settings(host)) }
    }
    const keys = ['TIENMAT', 'COD', 'CHUYENKHOAN', 'DIEMTHUONG', 'MOMO'];
    const rank = id => keys.includes(id) ? keys.indexOf(id) : 99;
    const money = n => n.toLocaleString('vi-VN') + ' ₫';
    function balance(total, points, amounts) {
        let other = 0;
        for (const [id, value] of amounts) if (id !== 'TIENMAT') other += value;
        const cash = amounts.get('TIENMAT') || 0;
        const due = Math.max(0, total - other);
        const left = Math.max(0, due - cash);
        const available = Math.max(0, points - (amounts.get('DIEMTHUONG') || 0) / 200);
        return {
            paid: other + cash, left, change: Math.max(0, cash - due), available,
            max: 100 * Math.floor(Math.min(available / 100, left / 20000))
        };
    }
    function addAmount(total, points, amounts, id, n) {
        if (id === 'MOMO' || !keys.includes(id)) throw Error('Phương thức chưa được hỗ trợ.');
        const b = balance(total, points, amounts);
        if (!Number.isSafeInteger(n) || n <= 0) throw Error('Nhập số nguyên lớn hơn 0.');
        if (id === 'DIEMTHUONG') {
            if (n % 100 || n > b.max) throw Error('Chỉ dùng bội số 100, tối đa ' + b.max + ' điểm.');
            n *= 200;
        }
        if (!b.left) throw Error('Đơn đã đủ tiền.');
        if (id !== 'TIENMAT' && n > b.left) throw Error('Số tiền không được vượt quá ' + money(b.left) + '.');
        if (!Number.isSafeInteger(b.paid + n)) throw Error('Số tiền quá lớn.');
        if ((amounts.get(id) || 0) + n > 999999999999) throw Error('Số tiền vượt giới hạn thanh toán.');
        amounts.set(id, (amounts.get(id) || 0) + n);
        return n;
    }

    // Mỗi lần thêm là một phần tử riêng, kể cả khi trùng cả phương thức và số tiền.
    // Chỉ cộng gộp khi hiển thị tổng hoặc gửi phần Payments cho BO.
    const removable = id => ['TIENMAT', 'COD', 'DIEMTHUONG'].includes(id);
    function paymentIcon(id) {
        const paths = {
            TIENMAT: 'M2 5h20v14H2z M2 9a4 4 0 0 0 4-4 M18 5a4 4 0 0 0 4 4 M2 15a4 4 0 0 1 4 4 M18 19a4 4 0 0 1 4-4 M15 12a3 3 0 1 0-6 0 3 3 0 1 0 6 0Z',
            COD: 'M2 17V5h12v12H8 M14 9h4l4 5v3h-2 M14 17h2 M8 17a2 2 0 1 0-4 0 2 2 0 1 0 4 0 M20 17a2 2 0 1 0-4 0 2 2 0 1 0 4 0 M14 14h8 M5 10l2 2 4-4',
            CHUYENKHOAN: 'M3 7h17l-4-4 M20 7l-4 4 M21 17H4l4 4 M4 17l4-4',
            DIEMTHUONG: 'M12 2l3 6.4 7 .9-5.1 5 1.3 7-6.2-3.4-6.2 3.4 1.3-7-5.1-5 7-.9Z',
            MOMO: 'M20 8V6H5a2 2 0 0 1 0-4h12v4 M3 4v15a2 2 0 0 0 2 2h15v-5 M21 10h-6a3 3 0 0 0 0 6h6Z M15 13h.5'
        };
        const icon = row('span', 'pm-symbol');
        icon.setAttribute('aria-hidden', 'true');
        icon.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="' +
            (Object.hasOwn(paths, id) ? paths[id] : 'M2 5h20v14H2z M2 10h20 M5 15h4') + '"/></svg>';
        return icon;
    }
    const names = {
        TIENMAT: 'Tiền mặt', COD: 'Thanh toán khi nhận hàng', CHUYENKHOAN: 'Chuyển khoản',
        DIEMTHUONG: 'Điểm thưởng', MOMO: 'Ví điện tử MoMo'
    };
    function groupPayments(parts) {
        const sums = new Map();
        for (const [id, value] of parts) {
            const sum = (sums.get(id) || 0) + value;
            if (!keys.includes(id) || !Number.isSafeInteger(value) || value <= 0 || !Number.isSafeInteger(sum) ||
                (id === 'DIEMTHUONG' && value % 20000 !== 0)) throw Error('Dữ liệu thanh toán chưa hợp lệ. Cần đối soát.');
            sums.set(id, sum);
        }
        return sums;
    }
    function makeLedger(order, save) {
        // Đọc được cả parts của đơn v13 đang chờ đối soát.
        let parts = order.tender?.parts ?? order.paymentLines ?? [];
        function replace(next) {
            if (order.tender) throw Error('Đơn đang chờ BO xác nhận.');
            const before = order.paymentLines;
            order.paymentLines = next;
            try { save() } catch (e) { order.paymentLines = before; throw e }
            parts = next;
        }
        return {
            get rows() { return parts },
            get sums() { return groupPayments(parts) },
            add(total, points, id, n) {
                const amount = addAmount(total, points, groupPayments(parts), id, n);
                replace([...parts, [id, amount]]);
            },
            remove(index) {
                const part = parts[index];
                if (!part || !removable(part[0])) throw Error('Không thể xóa khoản thanh toán trực tuyến.');
                replace(parts.filter((_, i) => i !== index));
            }
        };
    }
    function describe(title, id, value) {
        return title + (id === 'DIEMTHUONG' ? ' (' + (value / 200).toLocaleString('vi-VN') + ' điểm)' : '');
    }
    function drawAmounts(methods, ledger, b, onRemove) {
        const history = $('pmHistory'), summary = $('payLines');
        const sums = ledger.sums, rows = ledger.rows;
        const titles = new Map(methods.map(m => [m.id, m.name]));
        const title = (id, n) => describe(titles.get(id) || names[id] || id, id, n);
        history.replaceChildren();
        history.hidden = !rows.length;
        if (rows.length) {
            const top = row('div', 'pm-history-head');
            top.append(row('h3', '', 'Thông tin các khoản thanh toán'), row('span', 'pm-count', rows.length + ' khoản'));
            const table = row('table', 'pm-history-table');
            const thead = row('thead', ''), head = row('tr', '');
            for (const text of ['Lần', 'Phương thức thanh toán', 'Số tiền', 'Thao tác']) {
                const th = row('th', '', text); th.scope = 'col'; head.append(th);
            }
            thead.append(head);
            const body = row('tbody', '');
            rows.forEach(([id, value], i) => {
                const tr = row('tr', ''), action = row('td', ''), label = title(id, value);
                if (onRemove && removable(id)) {
                    const del = row('button', 'pm-remove');
                    del.type = 'button';
                    del.title = 'Xóa lần ' + (i + 1) + ' · ' + label + ' · ' + money(value);
                    del.setAttribute('aria-label', del.title);
                    del.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7"/></svg>';
                    del.onclick = () => { if (!history.inert && ledger.rows === rows) onRemove(i, id) };
                    action.append(del);
                } else {
                    const lock = row('span', 'pm-locked');
                    lock.title = removable(id) ? 'Đang đối soát với BO' : 'Không thể xóa khoản thanh toán trực tuyến';
                    lock.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3m-4 4v3"/></svg>';
                    lock.append(row('span', '', 'Đã khóa')); action.append(lock);
                }
                tr.append(row('td', '', String(i + 1)), row('td', '', label), row('td', '', money(value)), action);
                body.prepend(tr);
            });
            table.append(thead, body);
            const wrap = row('div', 'pm-history-scroll'); wrap.append(table);
            history.append(top, wrap);
            wrap.scrollTop = 0;
        }
        summary.replaceChildren();
        function line(label, n, cls = '') {
            const item = row('div', 'pm-line ' + cls);
            item.append(row('span', '', label), row('b', '', money(n))); summary.append(item);
        }
        if (!sums.size) summary.append(row('small', 'muted', 'Chưa thêm khoản thanh toán.'));
        for (const id of keys) if (sums.has(id)) line(title(id, sums.get(id)), sums.get(id));
        line('Tổng tiền thanh toán', b.paid, 'pm-sum');
        line('Tiền còn lại', b.left, 'pm-due');
        line('Tiền thừa', b.change, 'pm-change');
    }

    const saleItems = order => order.items.map(({ id, qty, price }) => ({ id, qty, price }));
    function saleHeaders() {
        const token = document.querySelector('#posAntiforgeryToken input[name="__RequestVerificationToken"]')?.value;
        if (!token) throw Error('Thiếu mã xác thực phiên.');
        return { 'Content-Type': 'application/json', RequestVerificationToken: token, 'X-POS-UUID': window.miniMartDeviceUUID || '' };
    }
    const momoGet = async url => {
        const r = await fetch(url, {
            credentials: 'same-origin',
            cache: 'no-store',
            headers: { Accept: 'application/json', 'X-POS-UUID': window.miniMartDeviceUUID || '' }
        });
        const data = await r.json().catch(() => null);
        return { ok: r.ok, status: r.status, data };
    };
    const momoStatusText = d => {
        if (d.state === 'done' || d.status === 'HOAN_TAT') return 'Đã hoàn tất';
        if (d.status === 'DA_THU_TIEN') return 'Đã thu tiền MoMo — chờ đối soát kho/điểm';
        if (d.status === 'THAT_BAI') return 'Đã hủy hoặc thất bại';
        if (d.status === 'DANG_CHO') {
            const exp = Date.parse(d.expiresAtUtc);
            return Number.isFinite(exp) && exp <= Date.now()
                ? 'Đang chờ (đã quá hạn QR)'
                : 'Đang chờ khách hàng thanh toán';
        }
        return d.status || d.state || 'Chưa xác định';
    };
    function extractMomoIds(problem, rawMsg) {
        const set = new Set();
        const list = Array.isArray(problem?.momoPending) ? problem.momoPending : [];
        for (const item of list) {
            const mid = typeof item === 'string' ? item : (item?.orderId || item?.id || item?.maHD);
            if (mid) set.add(String(mid));
        }
        for (const candidate of [problem?.maGiaoDichMoMo, problem?.orderId, problem?.momoOrderId]) {
            if (candidate) set.add(String(candidate));
        }
        for (const m of rawMsg.matchAll(/\bHD[0-9A-Z]{8,24}\b/gi)) set.add(m[0].toUpperCase());
        return [...set];
    }
    function appendMoMoRecovery(warning, problem, shift, reload, live) {
        const ok = () => !live || live();
        const box = row('div', 'mt-3 pt-2 border-top border-danger-subtle');
        const msg = row('div', 'small mb-2', '');
        msg.setAttribute('role', 'status');
        const listEl = row('div', 'd-flex flex-column gap-2 mb-2');
        const seen = new Set();

        const saveOldAndReload = async (data, note) => {
            if (!window.POSOrders?.store) {
                msg.textContent = 'Đơn cũ ' + data.id + ' đã thu xong nhưng thiếu DonHangPOS.js để lưu cục bộ.';
                return;
            }
            try {
                await window.POSOrders.store(shift, data);
            } catch (e) {
                msg.textContent = 'Đơn cũ ' + data.id + ' đã thanh toán nhưng chưa lưu được cục bộ: ' + e.message;
                return;
            }
            if (!ok()) return;
            window.MoMoPOS?.closeModal?.();
            pendingNotice = note;
            reload();
        };

        const drawItem = (orderId, initialData = null) => {
            const itemKey = String(orderId || '').trim().toUpperCase();
            if (!itemKey || seen.has(itemKey)) return;
            seen.add(itemKey);

            const item = row('div', 'p-2 bg-white border rounded small');
            const info = row('div', 'mb-2', 'Đang tra cứu giao dịch ' + itemKey + '…');
            const btns = row('div', 'd-flex flex-wrap gap-2');
            item.append(info, btns);
            listEl.append(item);

            const renderInfo = d => {
                btns.replaceChildren();
                if (!d) {
                    info.textContent = 'Không tìm thấy hoặc không truy cập được mã ' + itemKey + '.';
                    return;
                }
                const amt = Number.isFinite(Number(d.amount)) ? ' · ' + money(Number(d.amount)) : '';
                const exp = d.expiresAtUtc ? ' · Hạn: ' + new Date(d.expiresAtUtc).toLocaleTimeString('vi-VN') : '';
                info.textContent = itemKey + amt + ' — ' + momoStatusText(d) + exp;

                const recheck = row('button', 'btn btn-sm btn-outline-primary', 'Kiểm tra trạng thái');
                recheck.type = 'button';
                recheck.onclick = async () => {
                    recheck.disabled = true;
                    try { await loadStatus() } finally { recheck.disabled = false }
                };
                btns.append(recheck);

                if (d.status === 'DANG_CHO') {
                    if (window.MoMoPOS?.resumePayment) {
                        const reopen = row('button', 'btn btn-sm btn-outline-secondary', 'Mở lại QR');
                        reopen.type = 'button';
                        reopen.onclick = () => {
                            window.MoMoPOS.resumePayment(itemKey, {
                                onCompleted: async res => {
                                    if (!ok()) return;
                                    await saveOldAndReload(res, 'Đơn MoMo cũ ' + itemKey + ' đã thanh toán và được lưu. Tiếp tục đơn hiện tại.');
                                },
                                onCancelled: () => {
                                    if (!ok()) return;
                                    pendingNotice = 'Đã hủy chờ giao dịch MoMo cũ ' + itemKey + '.';
                                    reload();
                                },
                                onFailed: () => {
                                    if (!ok()) return;
                                    pendingNotice = 'Giao dịch MoMo cũ ' + itemKey + ' đã hết hạn hoặc thất bại.';
                                    reload();
                                }
                            });
                        };
                        btns.append(reopen);
                    }

                    const cancel = row('button', 'btn btn-sm btn-danger', 'Hủy chờ đơn cũ');
                    cancel.type = 'button';
                    cancel.onclick = async () => {
                        if (!window.confirm('Xác nhận hủy chờ giao dịch MoMo ' + itemKey + '? Chỉ hủy khi chắc chắn khách chưa thanh toán.')) return;
                        cancel.disabled = true;
                        msg.textContent = 'Đang hủy giao dịch ' + itemKey + '…';
                        try {
                            const r = await fetch('/api/pos/shift/momo/cancel', {
                                method: 'POST',
                                credentials: 'same-origin',
                                cache: 'no-store',
                                headers: { ...saleHeaders(), Accept: 'application/json' },
                                body: JSON.stringify({ orderId: itemKey })
                            });
                            const out = await r.json().catch(() => null);
                            if (!ok()) return;
                            if (out?.state === 'done') {
                                await saveOldAndReload(out, 'Đơn MoMo cũ ' + itemKey + ' đã hoàn tất trước khi hủy và đã được lưu.');
                                return;
                            }
                            if (r.status === 409 && out?.status === 'HOAN_TAT') {
                                await loadStatus();
                                return;
                            }
                            if (r.ok && out?.status === 'THAT_BAI') {
                                window.MoMoPOS?.closeModal?.();
                                pendingNotice = 'Đã hủy giao dịch MoMo cũ ' + itemKey + '.';
                                reload();
                                return;
                            }
                            msg.textContent = out?.message || 'Không hủy được giao dịch ' + itemKey + '.';
                            await loadStatus();
                        } catch (e) {
                            msg.textContent = 'Lỗi kết nối khi hủy: ' + e.message;
                        } finally {
                            cancel.disabled = false;
                        }
                    };
                    btns.append(cancel);
                } else if (d.status === 'DA_THU_TIEN') {
                    btns.append(row('span', 'text-danger fw-bold', 'Không hủy — báo quản lý đối soát.'));
                }
            };

            const loadStatus = async () => {
                try {
                    const res = await momoGet('/api/pos/shift/momo/status/' + encodeURIComponent(itemKey));
                    if (!ok()) return;
                    if (!res.ok || !res.data) {
                        renderInfo(null);
                        msg.textContent = res.data?.message || ('Lỗi HTTP ' + res.status + ' khi tra cứu ' + itemKey + '.');
                        return;
                    }
                    const d = res.data;
                    if (d.state === 'done') {
                        await saveOldAndReload(d, 'Đơn MoMo cũ ' + itemKey + ' đã thanh toán xong và được lưu vào lịch sử.');
                        return;
                    }
                    if (d.status === 'THAT_BAI') {
                        window.MoMoPOS?.closeModal?.();
                        pendingNotice = 'Giao dịch MoMo cũ ' + itemKey + ' đã đóng. Đang kiểm tra lại đơn hiện tại.';
                        reload();
                        return;
                    }
                    renderInfo(d);
                } catch (e) {
                    info.textContent = 'Lỗi mạng khi kiểm tra ' + itemKey + ': ' + e.message;
                }
            };

            if (initialData && initialData.status) renderInfo(initialData);
            else loadStatus();
        };

        const details = Array.isArray(problem?.chiTiet) ? problem.chiTiet : [];
        const rawMsg = [problem?.message || '', ...details.map(d => d?.thongBao || '')].join(' ');
        const provided = Array.isArray(problem?.momoPending) ? problem.momoPending : [];

        if (provided.length) {
            for (const item of provided) {
                const itemId = typeof item === 'string' ? item : (item?.orderId || item?.id || item?.maHD);
                if (itemId) drawItem(itemId, typeof item === 'object' && item?.status ? item : null);
            }
        } else {
            extractMomoIds(problem, rawMsg).forEach(mid => drawItem(mid));
        }

        const form = row('div', 'd-flex flex-wrap gap-2 align-items-center mt-2');
        const inp = row('input', 'form-control form-control-sm');
        inp.type = 'text';
        inp.style.maxWidth = '260px';
        inp.placeholder = 'Nhập mã giao dịch MoMo cũ (vd: HD...)';
        const lookup = row('button', 'btn btn-sm btn-outline-dark', 'Tra cứu mã');
        lookup.type = 'button';
        lookup.onclick = () => {
            const val = inp.value.trim().toUpperCase();
            if (!val) { msg.textContent = 'Nhập mã giao dịch bắt đầu bằng HD.'; return }
            drawItem(val);
            inp.value = '';
        };
        form.append(inp, lookup);

        box.append(row('div', 'fw-bold small mb-2', 'Gỡ giao dịch MoMo đang treo'), listEl, msg, form);
        warning.append(box);

        // Nếu phản hồi chặn chưa kèm sẵn momoPending, tự gọi endpoint pending để lấy danh sách
        if (!provided.length && shift?.maCa) {
            momoGet('/api/pos/shift/momo/pending?maCa=' + encodeURIComponent(shift.maCa))
                .then(res => {
                    if (!ok() || !res.ok || !res.data) return;
                    const rows = Array.isArray(res.data) ? res.data : (res.data.items || res.data.pending || []);
                    if (!rows.length && !seen.size) {
                        msg.textContent = 'Không tìm thấy dòng MoMo đang chờ nào trên ca này.';
                        return;
                    }
                    for (const item of rows) drawItem(item.orderId || item.id || item.maHD, item);
                })
                .catch(() => { });
        }
    }

    // Chỉ kiểm tra giỏ. Không tạo mã hóa đơn, không gửi các khoản thu và không ghi giao dịch.
    async function checkBasket(shift, order, total) {
        const response = await fetch('/api/pos/shift/kiem-tra-gio-hang', {
            method: 'POST', credentials: 'same-origin', cache: 'no-store', headers: saleHeaders(),
            body: JSON.stringify({ maCa: shift.maCa, items: saleItems(order) })
        });
        const data = await response.json().catch(() => null);
        if (response.status === 400 && data?.rejected === true) {
            if ((data.code === 'KIEM_TRA_GIO_HANG' || data.code === 'MOMO_PENDING') && data.maST !== shift.maST)
                throw Error('Đã thay đổi siêu thị.');
            return data;
        }
        if (!response.ok || !data?.success) {
            if (response.status === 401 || response.status === 403) throw Error('Kiểm tra lại phiên đăng nhập, quyền bán hàng và ca đang mở.');
            if (response.status === 404) throw Error('Cần cập nhật chức năng kiểm tra giỏ hàng trên MiniMart.Web.');
            throw Error(data?.message || 'Chưa kiểm tra được giá bán với BO.');
        }
        if (data.maST !== shift.maST || data.maCa !== shift.maCa) throw Error('Dữ liệu giỏ hàng không khớp với ca đang mở.');
        if (data.tongTienBO !== total) throw Error('Tổng tiền POS khác BO. Quay lại kiểm tra đơn trước khi thu tiền.');
        return null;
    }
    function basketProblem(panel, problem, total, ledger, reload, applyPrices, shift, live) {
        const details = Array.isArray(problem.chiTiet) ? problem.chiTiet : [];
        const priceOnly = details.length > 0 && details.every(d => d.maLoi === 'LECH_GIA');
        const warning = row('section', priceOnly ? 'alert alert-warning pm-price-change mb-0' : 'alert alert-danger mb-0');
        warning.setAttribute('role', 'alert');
        warning.append(row('h3', 'mb-2', priceOnly ? 'Giá bán đã thay đổi' : 'Cần kiểm tra đơn hàng'));
        if (details.length) {
            const list = row('ul', 'mb-2 ps-3');
            for (const d of details) {
                const text = priceOnly && d.tenSP ?
                    d.tenSP + (d.upc ? ' · UPC ' + d.upc : '') + ' — Đơn giá POS ' + money(d.giaPOS) + ', đơn giá BO ' + money(d.giaBO) + '.' : d.thongBao;
                list.append(row('li', 'mb-1', text));
            }
            warning.append(list);
        } else warning.append(row('p', 'mb-2', problem.message || 'Kiểm tra lại thông tin giỏ hàng.'));
        if (ledger.rows.length) warning.append(row('p', 'mb-2', 'Các khoản đã nhập vẫn được giữ trong đơn. Không thu tiền lại.'));
        const controls = row('div', 'd-flex flex-wrap gap-2 mt-3');
        const retry = row('button', '', 'Kiểm tra lại');
        retry.type = 'button'; retry.onclick = reload;
        controls.append(retry);
        const newTotal = problem.tongTienBO;
        if (priceOnly && Number.isSafeInteger(newTotal) && newTotal > 0) {
            warning.append(row('p', 'mb-1 fw-bold', 'Tổng đơn hiện tại ' + money(total) + ' · Theo giá BO ' + money(newTotal)));
            const locked = ledger.rows.reduce((sum, [id, n]) => sum + (removable(id) ? 0 : n), 0);
            if (locked > newTotal) {
                warning.append(row('p', 'mb-1', 'Đã nhận trực tuyến ' + money(locked) + ', cao hơn tổng mới. Cần đối soát với quản lý trước khi đổi giá.'));
            } else if (applyPrices) {
                warning.append(row('p', 'mb-1', 'Xác nhận để cập nhật giỏ hàng theo giá mới từ BO.'));
                const apply = row('button', 'pm-confirm-price', 'Xác nhận');
                apply.type = 'button';
                const error = row('div', 'mt-2');
                apply.onclick = () => {
                    try { applyPrices(details, newTotal) }
                    catch (e) { error.textContent = e.message }
                };
                controls.prepend(apply);
                warning.append(error);
            } else warning.append(row('p', 'mb-1', 'Cập nhật BanHang.js để áp dụng giá mới.'));
        }
        const rawMsg = [problem.message || '', ...details.map(d => d?.thongBao || '')].join(' ');
        const momoBlocked = /momo/i.test(rawMsg) || problem.code === 'MOMO_PENDING' || !!problem.maGiaoDichMoMo || Array.isArray(problem.momoPending);
        if (momoBlocked) appendMoMoRecovery(warning, problem, shift, reload, live);
        warning.append(controls);
        panel.append(warning);
        $('pmNotice').textContent = 'Xem chi tiết kiểm tra ở bên trái.';
        $('sCheckout').scrollTop = 0;
    }

    let ticket = 0, shortcuts = new Map(), pendingNotice = '';
    function flow(shift, order, total, valid, done, save, seq, ledger, methods, reload) {
        const final = $('pmFinish'), notice = $('pmNotice'), panel = $('payEditor');
        let working = false, checking = false, refresh;
        const live = () => ticket === seq && valid();
        const id = () => 'HD' + crypto.randomUUID().replaceAll('-', '').slice(0, 18).toUpperCase();
        function persist(state) {
            const old = order.tender;
            if (state) order.tender = { id: old?.id || id(), state, parts: ledger.rows };
            else {
                order.paymentLines = ledger.rows;
                delete order.tender;
            }
            try { save() } catch (e) { if (old) order.tender = old; else delete order.tender; throw e }
            $('sBack').disabled = !!state;
        }
        async function send(mode) {
            const response = await fetch('/api/pos/shift/checkout/' + mode, {
                method: 'POST', credentials: 'same-origin',
                headers: saleHeaders(),
                body: JSON.stringify({
                    id: order.tender.id, maCa: shift.maCa, maKH: order.maKH || 'KHVLMINIMART', note: order.note,
                    items: saleItems(order), payments: Object.fromEntries(ledger.sums),
                    paymentLines: ledger.rows.map(([id, amount]) => ({ id, amount }))
                })
            });
            const data = await response.json().catch(() => null);
            if (!data) throw Error('BO chưa trả về dữ liệu. Không thu tiền lại.');
            if (!response.ok) throw Object.assign(Error(data.message || 'Không thể xác nhận giao dịch.'), {
                rejected: response.status === 400 && data.rejected === true,
                problem: (data.code === 'KIEM_TRA_GIO_HANG' || data.code === 'MOMO_PENDING') && data.maST === shift.maST ? data : null
            });
            if (data.id !== order.tender.id) throw Error('Sai mã giao dịch.');
            return data;
        }
        function retry(text, fn, label = 'Kiểm tra lại') {
            notice.textContent = text + ' ';
            const button = row('button', '', label); button.type = 'button'; button.onclick = fn; notice.append(button);
        }
        function finishOrder(result) {
            const titles = new Map(Object.entries(names));
            for (const m of methods) if (m.name) titles.set(m.id, m.name);
            done(result.id, result, titles);
        }
        function clearMoMoAndReload(message) {
            const oldTender = order.tender;
            const oldLines = order.paymentLines;
            delete order.tender;
            if (Array.isArray(order.paymentLines)) {
                order.paymentLines = order.paymentLines.filter(([pid]) => pid !== 'MOMO');
            }
            try {
                save();
            } catch (e) {
                if (oldTender) order.tender = oldTender;
                order.paymentLines = oldLines;
                retry('Chưa cập nhật được trạng thái máy POS. ' + e.message, () => resumeMoMo());
                return;
            }
            pendingNotice = message;
            working = false;
            checking = false;
            $('sBack').disabled = false;
            reload();
        }
        function momoCallbacks() {
            return {
                onCompleted: async result => {
                    if (!live()) return;
                    if (!result || result.id !== order.tender?.id) {
                        retry('Sai mã giao dịch MoMo trả về. Không thu tiền lại.', () => resumeMoMo());
                        return;
                    }
                    if (!window.POSOrders?.store) {
                        retry('Chưa tải được DonHangPOS.js để lưu đơn ' + result.id + '. Không thu tiền lần nữa.', () => resumeMoMo());
                        return;
                    }
                    try {
                        await window.POSOrders.store(shift, result);
                        if (live()) finishOrder(result);
                    } catch (e) {
                        if (live()) retry('BO đã lưu ' + result.id + '. Chưa cập nhật được máy POS. ' + e.message +
                            ' Không thu tiền lần nữa.', () => resumeMoMo());
                    }
                },
                onCancelled: () => clearMoMoAndReload('Đã hủy chờ thanh toán MoMo.'),
                onFailed: () => clearMoMoAndReload('Giao dịch MoMo thất bại hoặc đã hết hạn.')
            };
        }
        async function startMoMo(momoAmount) {
            if (!live() || checking) return;
            if (!window.MoMoPOS?.startPayment) {
                notice.textContent = 'Chưa tải được Momo-POS.js. Hãy tải lại màn hình.';
                return;
            }
            if (!window.POSOrders?.store) {
                notice.textContent = 'Chưa tải được DonHangPOS.js. Hãy tải lại màn hình.';
                return;
            }
            const b = balance(total, 0, ledger.sums);
            if (momoAmount !== b.left) {
                notice.textContent = 'Vui lòng nhập các khoản tiền mặt/điểm trước rồi dùng MoMo cho toàn bộ phần còn lại (' + money(b.left) + ').';
                return;
            }
            if (momoAmount < 1000) {
                notice.textContent = 'Số tiền MoMo tối thiểu là 1.000 ₫.';
                return;
            }
            const partsWithMoMo = [...ledger.rows, ['MOMO', momoAmount]];
            const sumsWithMoMo = groupPayments(partsWithMoMo);
            const oldTender = order.tender;
            order.tender = { id: oldTender?.id || id(), state: 'momo_waiting', parts: partsWithMoMo };
            try {
                save();
            } catch (e) {
                if (oldTender) order.tender = oldTender; else delete order.tender;
                notice.textContent = 'Không lưu được mã giao dịch. ' + e.message;
                return;
            }
            checking = true; working = true; final.disabled = true;
            $('paymentOptions').inert = $('pmHistory').inert = panel.inert = $('sBack').disabled = true;
            shortcuts.clear();
            notice.textContent = 'Đang tạo mã thanh toán MoMo…';
            try {
                const init = await window.MoMoPOS.startPayment({
                    id: order.tender.id,
                    maCa: shift.maCa,
                    maKH: order.maKH || 'KHVLMINIMART',
                    note: order.note,
                    items: saleItems(order),
                    payments: Object.fromEntries(sumsWithMoMo),
                    paymentLines: partsWithMoMo.map(([pid, amount]) => ({ id: pid, amount }))
                }, momoCallbacks());
                if (!live()) return;
                if (!init.ok) {
                    if (init.rejected) {
                        try {
                            if (oldTender) order.tender = oldTender; else delete order.tender;
                            save();
                        } catch (err) {
                            retry(err.message, () => resumeMoMo());
                            return;
                        }
                        working = false;
                        $('sBack').disabled = !!order.tender;
                        refresh?.();
                        notice.textContent = init.message;
                    } else {
                        retry('Đơn ' + order.tender.id + '. ' + init.message, () => resumeMoMo());
                    }
                } else if (order.tender) {
                    notice.textContent = 'Đang chờ khách hàng thanh toán MoMo (' + order.tender.id + ')…';
                }
            } catch (e) {
                if (live()) retry('Đơn ' + order.tender.id + '. ' + e.message, () => resumeMoMo());
            } finally {
                checking = false;
            }
        }
        async function resumeMoMo() {
            if (!live() || checking || !order.tender || order.tender.state !== 'momo_waiting') return;
            working = true; checking = true; final.disabled = true;
            $('paymentOptions').inert = $('pmHistory').inert = panel.inert = $('sBack').disabled = true;
            shortcuts.clear();
            if (!window.MoMoPOS?.resumePayment) {
                checking = false;
                retry('Chưa tải được Momo-POS.js cho đơn ' + order.tender.id + '. Hãy tải lại màn hình.', () => resumeMoMo());
                return;
            }
            notice.textContent = 'Đang kiểm tra giao dịch MoMo ' + order.tender.id + '…';
            try {
                await window.MoMoPOS.resumePayment(order.tender.id, momoCallbacks());
            } catch (e) {
                if (live()) retry('Đơn ' + order.tender.id + '. ' + e.message, () => resumeMoMo());
            } finally {
                checking = false;
            }
        }
        async function process(mode) {
            if (!live() || checking) return;
            if (!window.POSOrders?.store) { notice.textContent = 'Chưa tải được DonHangPOS.js. Hãy tải lại màn hình.'; return }
            if (mode === 'finish' && balance(total, 0, ledger.sums).left > 0) return;
            checking = true; working = true; final.disabled = true;
            try {
                if (mode !== 'status') persist('finishing');
                $('paymentOptions').inert = true; $('pmHistory').inert = true; shortcuts.clear();
                panel.inert = true; notice.textContent = 'Đang xác minh giao dịch…';
                const result = await send(mode);
                if (!live()) return;
                if (result.state === 'done') {
                    try {
                        await window.POSOrders.store(shift, result);
                        if (live()) finishOrder(result);
                    } catch (e) {
                        if (live()) retry('BO đã lưu ' + result.id + '. Chưa cập nhật được máy POS. ' + e.message +
                            ' Không thu tiền lần nữa.', () => process('status'));
                    }
                    return;
                }
                if (result.state === 'missing') {
                    retry('BO chưa ghi nhận đơn ' + order.tender.id + '.', () => process('finish'), 'Gửi lại cùng mã'); return;
                }
                throw Error('Cần đối soát.');
            } catch (e) {
                if (!live()) return;
                if (!order.tender) {
                    working = false; refresh(); notice.textContent = 'Không lưu được mã giao dịch. ' + e.message;
                } else if (e.rejected && mode !== 'status') {
                    try { persist(null) } catch (err) { retry(err.message, () => process('status')); return }
                    working = false;
                    if (e.problem) refresh(false, e.problem);
                    else { refresh(); notice.textContent = e.message }
                } else retry('Đơn ' + order.tender.id + '. ' + e.message, () => process('status'));
            } finally { checking = false }
        }
        return {
            bind(redraw, b, block = false) {
                if (working) return;
                refresh = redraw;
                $('paymentOptions').inert = $('pmHistory').inert = panel.inert = !!order.tender;
                $('sBack').disabled = !!order.tender;
                final.disabled = working || block || b.left > 0 || !ledger.rows.length || !valid() || !!order.tender;
                final.onclick = () => { if (!final.disabled && !working) process('finish') };
            },
            startMoMo,
            resume() {
                if (!order.tender) return;
                if (order.tender.state === 'momo_waiting') resumeMoMo();
                else process('status');
            },
        };
    }
    function renderPayment(methods, total, points, valid, session, ledger, problem, reload, applyPrices, shift) {
        const box = $('paymentOptions'), panel = $('payEditor');
        const drafts = new Map();
        let current;
        methods.sort((a, b) => rank(a.id) - rank(b.id));
        function show(focus = false, conflict = null) {
            if (conflict) problem = conflict;
            box.replaceChildren(); panel.replaceChildren(); shortcuts.clear();
            const amounts = ledger.sums;
            const b = balance(total, points, amounts);
            drawAmounts(methods, ledger, b, (index, id) => {
                if (!valid() || panel.inert) return;
                try {
                    ledger.remove(index);
                    current = methods.find(m => m.id === id);
                    $('pmNotice').textContent = '';
                    show(true);
                } catch (e) { $('pmNotice').textContent = e.message }
            });
            // Chuyển màn hình, đổi cài đặt hoặc thay đổi số dư không được làm mất khoản đã thêm.
            const issue = (amounts.get('DIEMTHUONG') || 0) > points * 200 ? 'Không đủ điểm. Hãy xóa dòng điểm thưởng và nhập lại.' :
                b.paid - (amounts.get('TIENMAT') || 0) > total ? 'Tổng khoản ngoài tiền mặt vượt giá trị đơn. Kiểm tra lại các dòng.' :
                    [...amounts.keys()].some(id => !methods.some(m => m.id === id)) ? 'Có phương thức đã tắt. Kiểm tra Cấu hình POS và đối soát khoản đã nhận.' :
                        amounts.has('MOMO') ? 'Cần đối soát giao dịch MoMo với BO.' : '';
            session.bind(show, b, !!issue || !!problem);
            if (issue && !problem) { panel.append(row('p', 'text-danger', issue)); return }
            if (!methods.length && !problem) { box.textContent = 'Chưa có phương thức khả dụng. Kiểm tra Cấu hình POS.'; return }
            const disabled = m => !!problem || !b.left || (m.id === 'DIEMTHUONG' && !b.max);
            if (!current || disabled(current)) current = methods.find(m => !disabled(m));
            for (const m of methods) {
                const btn = row('button', 'pm-tile'), key = rank(m.id) < 5 ? 'F' + (rank(m.id) + 2) : '';
                btn.type = 'button'; btn.disabled = disabled(m); btn.setAttribute('aria-pressed', String(m === current));
                const first = row('span', 'pm-symbol-key');
                first.append(paymentIcon(m.id), row('kbd', '', key || '—'));
                btn.append(first, row('span', '', m.name));
                if (btn.disabled) btn.title = problem ? 'Cần kiểm tra đơn hàng' : b.left ? 'Cần ít nhất 100 điểm và còn lại từ 20.000 ₫' : 'Đã đủ tiền';
                btn.onclick = () => { current = m; show(true) };
                if (key && !btn.disabled) shortcuts.set(key, btn);
                box.append(btn);
            }
            if (problem) {
                basketProblem(panel, problem, total, ledger, reload, applyPrices, shift, valid);
                return;
            }
            if (!current) { panel.textContent = b.left ? 'Không đủ điểm. Chọn phương thức khác trong Cấu hình POS.' : 'Đã thanh toán đủ tiền cho đơn hàng'; return }
            const id = current.id, reward = id === 'DIEMTHUONG', momo = id === 'MOMO';
            const form = row('form', 'pm-entry'), input = row('input', ''), label = row('label', '', reward ? 'Số điểm sử dụng' : 'Số tiền thanh toán');
            label.htmlFor = input.id = 'pmValue'; input.inputMode = 'numeric'; input.autocomplete = 'off'; input.placeholder = '0';
            input.value = momo ? String(b.left) : (drafts.get(id) || '');
            if (momo) input.readOnly = true;
            const hint = row('div', 'pm-hint'), error = row('div', 'text-danger'); error.setAttribute('role', 'alert');
            const add = row('button', 's-primary', momo ? 'Tạo mã QR' : 'Thêm thanh toán');
            add.type = 'submit';
            if (momo) {
                add.disabled = b.left < 1000;
                error.textContent = b.left < 1000 ? 'Số tiền MoMo tối thiểu là 1.000 ₫.' : '';
            }
            form.append(row('h3', '', current.name));
            if (reward) {
                form.append(row('div', 'muted', 'Khả dụng: ' + b.available + ' điểm · 100 điểm = 20.000 ₫'));
                const group = row('div', 'pm-presets');
                for (const v of [100, 200, 500, 1000, 'Toàn bộ']) {
                    const n = v === 'Toàn bộ' ? b.max : v;
                    const btn = row('button', '', String(v)); btn.type = 'button'; btn.disabled = n > b.max;
                    btn.onclick = () => { input.value = String(n); input.oninput(); input.focus() };
                    group.append(btn);
                }
                form.append(group);
            }
            if (momo) {
                form.append(row('div', 'muted', 'Nhập tiền mặt/điểm trước nếu trả kết hợp. MoMo áp dụng cho toàn bộ số tiền còn lại.'));
            }
            input.oninput = () => {
                if (!momo) {
                    drafts.set(id, input.value);
                    error.textContent = '';
                } else {
                    error.textContent = b.left < 1000 ? 'Số tiền MoMo tối thiểu là 1.000 ₫.' : '';
                }
                const n = Number(input.value);
                hint.textContent = /^\d+$/.test(input.value) && Number.isSafeInteger(n) ? (reward ? 'Số tiền thanh toán: ' : '') + money(reward ? n * 200 : n) : '';
            };
            const field = row('div', 'pm-field'); field.append(input, row('b', '', reward ? 'điểm' : '₫'));
            const group = row('div', 'pm-input-row'); group.append(field, add);
            form.append(label, group, hint, error);
            form.onsubmit = e => {
                e.preventDefault();
                if (panel.inert || !valid()) return;
                if (momo) {
                    const n = /^\d+$/.test(input.value) ? Number(input.value) : NaN;
                    if (!Number.isSafeInteger(n) || n < 1000) {
                        error.textContent = 'Số tiền MoMo tối thiểu là 1.000 ₫.';
                        input.focus();
                        return;
                    }
                    if (n !== b.left) {
                        error.textContent = 'Vui lòng nhập các khoản tiền mặt/điểm trước rồi dùng MoMo cho toàn bộ phần còn lại (' + money(b.left) + ').';
                        input.focus();
                        return;
                    }
                    session.startMoMo(n);
                    return;
                }
                try {
                    if (!valid()) throw Error('Phiên hoặc đơn hàng đã thay đổi.');
                    const n = /^\d+$/.test(input.value) ? Number(input.value) : NaN;
                    ledger.add(total, points, id, n); drafts.delete(id);
                    $('pmNotice').textContent = ''; show(true);
                } catch (err) { error.textContent = err.message; input.select() }
            };
            panel.append(form); input.oninput();
            if (focus) {
                if (momo && !add.disabled) add.focus();
                else { input.focus(); input.select() }
            }
        }
        show();
    }
    async function checkout(shift, order, total, valid, done, save, applyPrices) {
        const summary = $('paySummary');
        if (!summary || !$('payLines') || !$('payEditor') || !order || typeof valid !== 'function') {
            $('paymentOptions').textContent = 'Giao diện chưa đồng bộ. Cập nhật _BanHang.cshtml và BanHang.js rồi tải lại POS.';
            return;
        }
        if (!$('pmNotice')) {
            const notice = row('div', ''); notice.id = 'pmNotice'; notice.setAttribute('role', 'status'); summary.append(notice);
        }
        if (!$('pmFinish')) {
            const button = row('button', 's-primary s-pay', 'THANH TOÁN');
            button.id = 'pmFinish'; button.type = 'button'; summary.append(button);
        }
        const noteAfterReload = pendingNotice; pendingNotice = '';
        $('pmFinish').disabled = true; $('pmNotice').textContent = ''; $('sBack').disabled = !!order.tender;
        $('paymentOptions').inert = $('payEditor').inert = false;
        $('pmFinish').onclick = null;
        const seq = ++ticket, box = $('paymentOptions');
        shortcuts.clear(); $('payEditor').replaceChildren(); $('payLines').replaceChildren();
        if (!$('pmHistory')) {
            const history = row('section', ''); history.id = 'pmHistory';
            history.setAttribute('aria-label', 'Thông tin các khoản thanh toán'); $('sCheckout').append(history);
        }
        $('pmHistory').replaceChildren(); $('pmHistory').hidden = true;
        const ledger = makeLedger(order, save);
        const live = () => ticket === seq && valid();
        const reload = () => { if (live()) return checkout(shift, order, total, valid, done, save, applyPrices) };
        if (ledger.rows.length) drawAmounts([], ledger, balance(total, 0, ledger.sums), null);
        box.textContent = 'Đang tải phương thức thanh toán…';
        try {
            const c = await catalog(false);
            if (c.st !== shift.maST || c.pos !== shift.maPOS || c.nv !== shift.maNV) throw Error('Phiên POS đã thay đổi.');
            const methods = enabled(c.methods, await local(c)).filter(m => keys.includes(m.id));
            if (ticket !== seq) return;
            if (!valid()) throw Error('Phiên POS hoặc đơn hàng đã thay đổi.');
            if (order.tender) {
                // Đối soát kể cả khi cấu hình PTTT đã đổi. Không sửa các khoản đã gửi.
                const session = flow(shift, order, total, valid, done, save, seq, ledger, c.methods, reload);
                box.textContent = 'Đang kiểm tra đơn ' + order.tender.id + '…';
                const b = balance(total, 0, ledger.sums);
                drawAmounts(c.methods, ledger, b, null);
                session.bind(() => checkout(shift, order, total, valid, done, save, applyPrices), b);
                session.resume(); return;
            }
            // Đơn đang đối soát đi thẳng vào status ở nhánh trên để tránh ghi nhận đơn hai lần.
            box.textContent = 'Đang kiểm tra giá bán…';
            const problem = await checkBasket(shift, order, total);
            if (!live()) return;
            let points = 0;
            if (!problem && order.customer && order.customer.MaKH !== 'KHVLMINIMART') {
                points = await window.POSOrders.points(shift, order.customer.MaKH);
                if (ticket !== seq || !valid()) return;
                order.customer.DiemKhaDung = points; save();
            }
            const session = flow(shift, order, total, valid, done, save, seq, ledger, c.methods, reload);
            const apply = applyPrices ? (changes, newTotal) => {
                if (!live() || order.tender) throw Error('Đơn hàng hoặc ca đã thay đổi.');
                applyPrices(changes, newTotal);
            } : null;
            renderPayment(methods, total, points, live, session, ledger, problem, reload, apply, shift);
            if (noteAfterReload && !$('pmNotice').textContent) $('pmNotice').textContent = noteAfterReload;
            session.resume();
        } catch (e) {
            if (ticket === seq) failure(box, e instanceof TypeError ? Error('Chưa kết nối được BO. Kiểm tra kết nối rồi thử lại.') : e, reload);
        }
    }
    function hotkey(key) { shortcuts.get(key)?.click() }
    const host = $('screenNghiepVu'), menu = $('menuCauHinhPOS');
    function mount() {
        if (!host.hidden && menu.classList.contains('is-active') && !host.querySelector('.pm-card')) settings(host);
    }
    window.POSPayments = { checkout, hotkey };
    if (!host || !menu) return;
    const observer = new MutationObserver(mount);
    observer.observe(host, { childList: true, attributes: true, attributeFilter: ['hidden'] });
    observer.observe(menu, { attributes: true, attributeFilter: ['class'] });
    mount();
})();