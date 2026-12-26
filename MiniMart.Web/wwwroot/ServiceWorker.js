/* MiniMart POS - Quản lý Cache giao diện ngoại tuyến */
'use strict';

// 1. CẤU HÌNH CACHE
const TIEN_TO_CACHE = 'MiniMartPOS-';
const TEN_CACHE = TIEN_TO_CACHE + 'v5';

const TRANG_LOGIN = '/POSClient/Login';
const TRANG_OFFLINE = '/OfflinePOS/LoginOffline.html';

// Danh sách tài nguyên cần lưu để sử dụng ngoại tuyến
const TAI_NGUYEN = [
    TRANG_OFFLINE,

    // Hình ảnh
    '/Images/Branding/favicon.ico',
    '/Images/Branding/Minimart_POS_Machine.png',
    '/Images/Branding/Minimart_POS_Logo.png',

    // Bootstrap
    '/lib/bootstrap/dist/css/bootstrap.min.css',
    '/lib/bootstrap/dist/js/bootstrap.bundle.min.js',

    // JavaScript POS
    '/js/POS/IndexedDB.js',
    '/js/POS/DongBo.js',
    '/js/POS/KetNoi.js',
    '/js/POS/XacThucOffline.js'
];

// 2. CÀI ĐẶT SERVICE WORKER
self.addEventListener('install', event => {
    event.waitUntil((async () => {
        console.info('[MiniMart POS] Đang cài đặt Service Worker...');

        try {
            const cache = await caches.open(TEN_CACHE);

            // Tải đầy đủ tài nguyên trước khi hoàn tất cài đặt
            const danhSachRequest = TAI_NGUYEN.map(path =>
                new Request(path, {
                    cache: 'reload',
                    credentials: 'omit',
                    redirect: 'error'
                })
            );

            await cache.addAll(danhSachRequest);
            // Chỉ chuyển sang bộ tệp mới sau khi tải đủ toàn bộ tài nguyên.
            await self.skipWaiting();

            console.info(`[MiniMart POS] Đã lưu thành công ${TAI_NGUYEN.length} tài nguyên ngoại tuyến.`);
        } catch (error) {
            console.error('[MiniMart POS] Cài đặt Service Worker thất bại:', error);

            // Kiểm tra từng tài nguyên để xác định nguyên nhân
            for (const path of TAI_NGUYEN) {
                try {
                    const response = await fetch(path, {
                        cache: 'reload',
                        credentials: 'omit',
                        redirect: 'error'
                    });

                    if (!response.ok) {
                        console.error('[MiniMart POS] Không thể tải:', path, 'HTTP:', response.status);
                    }
                } catch (loi) {
                    console.error('[MiniMart POS] Lỗi tải tài nguyên:', path, loi);
                }
            }

            // Không kích hoạt Worker nếu chưa tải đủ tài nguyên
            throw error;
        }
    })());
});

// 3. KÍCH HOẠT SERVICE WORKER
self.addEventListener('activate', event => {
    event.waitUntil((async () => {
        const danhSachCache = await caches.keys();

        // Chỉ xóa Cache POS thuộc phiên bản cũ
        // Không xóa IndexedDB hoặc dữ liệu giao dịch Offline
        for (const ten of danhSachCache) {
            if (/^MiniMartPOS-v[1-4]$/.test(ten)) {
                await caches.delete(ten);
                console.info('[MiniMart POS] Đã xóa Cache cũ:', ten);
            }
        }

        // Tiếp quản các trang thuộc phạm vi quản lý
        await self.clients.claim();

        console.info('[MiniMart POS] Service Worker đã kích hoạt:', TEN_CACHE);
    })());
});

// 4. TẢI GIAO DIỆN ĐĂNG NHẬP NGOẠI TUYẾN
async function taiTrangOffline() {
    const cache = await caches.open(TEN_CACHE);
    const trang = await cache.match(TRANG_OFFLINE);

    if (!trang) {
        console.error('[MiniMart POS] Không tìm thấy giao diện ngoại tuyến.');
        return Response.error();
    }

    console.info('[MiniMart POS] Đang tải giao diện đăng nhập ngoại tuyến.');

    // Giữ nguyên đường dẫn /POSClient/Login
    // để tương thích với WinForms và WebView2
    return new Response(await trang.blob(), {
        status: 200,
        headers: {
            'Content-Type': 'text/html; charset=utf-8',
            'Cache-Control': 'no-store'
        }
    });
}

// 5. XỬ LÝ YÊU CẦU TẢI TÀI NGUYÊN
self.addEventListener('fetch', event => {
    const req = event.request;
    const url = new URL(req.url);

    // 5.1. Chỉ xử lý GET Request cùng Origin
    if (req.method !== 'GET' || url.origin !== self.location.origin) {
        return;
    }

    // 5.2. Không Cache API
    // Bao gồm API đăng nhập, xác thực và đồng bộ dữ liệu
    if (url.pathname.startsWith('/api/')) {
        return;
    }

    // 5.3. Xử lý trang đăng nhập POS
    if (req.mode === 'navigate' && url.pathname === TRANG_LOGIN) {
        event.respondWith((async () => {
            const cheDo = url.searchParams.get('mode');

            // 5.3.1. Chủ động mở giao diện ngoại tuyến
            if (cheDo === 'offline') {
                console.info('[MiniMart POS] Mở giao diện đăng nhập ngoại tuyến.');
                return await taiTrangOffline();
            }

            // 5.3.2. Ưu tiên đăng nhập trực tuyến
            try {
                // Luôn tải giao diện Login mới từ máy chủ
                // Không lưu giao diện Login trực tuyến vào Cache
                return await fetch(req, {
                    cache: 'no-store'
                });
            } catch (loi) {
                // 5.3.3. Không thể kết nối máy chủ
                console.warn('[MiniMart POS] Không thể tải trang Login từ máy chủ:', loi);

                // Tải giao diện ngoại tuyến từ Cache
                return await taiTrangOffline();
            }
        })());

        return;
    }

    // 5.4. Xử lý tài nguyên tĩnh
    // Chỉ xử lý tài nguyên nằm trong danh sách cho phép
    // Không Cache tài nguyên Back Office khác
    if (url.search || !TAI_NGUYEN.includes(url.pathname)) {
        return;
    }

    event.respondWith((async () => {
        const cache = await caches.open(TEN_CACHE);

        // Ưu tiên tài nguyên đã lưu trong Cache
        const taiNguyen = await cache.match(url.pathname);

        if (taiNguyen) {
            return taiNguyen;
        }

        // Nếu không có trong Cache thì tải từ máy chủ
        return await fetch(req);
    })());
});