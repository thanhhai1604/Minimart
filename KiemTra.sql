-- Chỉ đọc. Phần 1 kiểm tra database, schema và các trigger trước khi cập nhật.
SELECT current_database() AS "CoSoDuLieu", current_setting('search_path') AS "DuongDanTimKiem",
       to_regclass('public."POS_DOISOATTHANHTOAN"') AS "BangDoiSoat",
       to_regclass('public."POS_DIEMHOADON"') AS "BangDiem";

SELECT n.nspname AS "LuocDo", c.relname AS "TenBang"
FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
WHERE c.relname IN ('POS_DOISOATTHANHTOAN','POS_DIEMHOADON') AND c.relkind IN ('r','p');

SELECT c.relname AS "Bang", t.tgname AS "BoKichHoat", p.proname AS "Ham",
       pg_get_triggerdef(t.oid) AS "DinhNghia"
FROM pg_trigger t JOIN pg_class c ON t.tgrelid = c.oid
JOIN pg_namespace n ON n.oid = c.relnamespace JOIN pg_proc p ON p.oid = t.tgfoid
WHERE n.nspname = 'public' AND NOT t.tgisinternal
  AND c.relname IN ('HOADON','CHITIETHOADON','CHITIETTHANHTOAN','KHACHHANG',
                    'SANPHAMTONKHO','TRAHANG','POS_DIEMHOADON')
ORDER BY c.relname,t.tgname;

-- Phần 2. Sau khi cài v13.2, kiểm tra 50 hóa đơn mới nhất.
-- Có thể điền mã đơn tại điều kiện WHERE đang để chú thích.
WITH q AS (
    SELECT h."MaHD", h."NgayLap", h."MaCa", h."MaKH", h."TrangThai",
           h."TongTienDonHang" AS "TongDon", b."TienDoiDiem" AS "TienDoiDiem",
           COALESCE((SELECT SUM(t."TongTienTra") FROM public."TRAHANG" t
                     WHERE t."MaHD"=h."MaHD"),0) AS "DaTraHang",
           b."DiemTru" AS "DiemDaTru", b."DiemCong" AS "DiemDaCong",
           k."DiemKhaDung" AS "SoDuHienTai"
    FROM public."HOADON" h JOIN public."POS_DIEMHOADON" b ON h."MaHD"=b."MaHD"
    JOIN public."KHACHHANG" k ON k."MaKH"=h."MaKH"
    -- WHERE h."MaHD" = 'HD...'
    ORDER BY h."NgayLap" DESC LIMIT 50
)
SELECT q.*,
       CASE WHEN "MaKH"='KHVLMINIMART' OR "TrangThai" NOT IN (1,2) THEN 0
            ELSE FLOOR(GREATEST(0,"TongDon"-"DaTraHang"-"TienDoiDiem") / 10000)
       END AS "DiemCongMongDoi",
       CASE WHEN "TrangThai"=4 OR "MaKH"='KHVLMINIMART' THEN 0
            ELSE "TienDoiDiem"/200 END AS "DiemTruMongDoi"
FROM q ORDER BY "NgayLap" DESC;


-- Phần 3. Đối chiếu các lần thanh toán của 50 hóa đơn gần nhất.
-- Đọc thêm định dạng cũ của v13.1, giữ nguyên dữ liệu gốc của đơn đã thanh toán.
WITH gan_nhat AS (
    SELECT "MaHD", "DuLieuDonHang"::jsonb AS du_lieu, "ThoiGianTao"
    FROM public."POS_DOISOATTHANHTOAN"
    WHERE "TrangThai"='HOAN_TAT' ORDER BY "ThoiGianTao" DESC LIMIT 50
), lan_thu AS (
    SELECT g."MaHD", g."ThoiGianTao", l.stt,
           COALESCE(l.khoan->>'MaPTTT',l.khoan->>'Id') AS ma_pttt,
           COALESCE(l.khoan->>'SoTien',l.khoan->>'Amount')::bigint AS so_tien
    FROM gan_nhat g CROSS JOIN LATERAL jsonb_array_elements(
        CASE WHEN jsonb_typeof(g.du_lieu->'CacLanThanhToan')='array' THEN g.du_lieu->'CacLanThanhToan'
             WHEN jsonb_typeof(g.du_lieu->'PaymentLines')='array' THEN g.du_lieu->'PaymentLines'
             ELSE '[]'::jsonb END
    ) WITH ORDINALITY AS l(khoan,stt)
)
SELECT l."MaHD", l.stt AS "Lan", l.ma_pttt AS "MaPTTT", l.so_tien AS "SoTien",
       sum(l.so_tien) OVER (PARTITION BY l."MaHD", l.ma_pttt) AS "TongTheoPTTT",
       c."SoTienThanhToan" AS "TongDaLuuBO"
FROM lan_thu l
LEFT JOIN public."CHITIETTHANHTOAN" c ON c."MaHD"=l."MaHD" AND c."MaPTTT"=l.ma_pttt
ORDER BY l."ThoiGianTao" DESC, l."MaHD", l.stt;
