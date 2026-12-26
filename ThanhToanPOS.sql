-- MiniMart POS v13.2 · chạy toàn bộ trong cơ sở dữ liệu của MiniMart.Web.
-- Dùng chung cho cài mới và nâng cấp. Nếu một bước lỗi, toàn bộ giao dịch sẽ bị hủy.
-- Bảng đối soát    POS_DOISOATTHANHTOAN (MaHD, MaCa, DuLieuDonHang, TienMoMo, MaQR,
--                                        MaGiaoDichMoMo, TrangThai, ThoiGianTao)
-- Bảng điểm        POS_DIEMHOADON (MaHD, MaKH, TienDoiDiem, DiemCong, DiemTru,
--                                  TongTienTra, MaNVHuy, ThoiGianHuy)
-- Phần 1 nhận diện tên cũ để chuyển dữ liệu. Phần 2 khai báo cấu trúc mới.
BEGIN;
SET LOCAL search_path = pg_catalog, public;

-- 1. Chuyển tên cũ của v12, v13 và v13.1. Các tên tiếng Anh ở đây
-- dùng để tìm đúng đối tượng đã cài, không tạo thêm bảng song song.
DO $chuyen_ten$
DECLARE
    cap record;
    luoc_do_cu text;
    rang_buoc record;
BEGIN
    FOR cap IN SELECT * FROM (VALUES
        ('pos_checkout',     'POS_DOISOATTHANHTOAN'),
        ('pos_order_points', 'POS_DIEMHOADON')
    ) AS ds(ten_cu, ten_moi)
    LOOP
        IF to_regclass(format('public.%I',cap.ten_cu)) IS NOT NULL AND
           to_regclass(format('public.%I',cap.ten_moi)) IS NOT NULL THEN
            RAISE EXCEPTION 'Đã có cả % và %. Hãy đối chiếu dữ liệu trước khi nâng cấp.',cap.ten_cu,cap.ten_moi;
        END IF;
        SELECT n.nspname INTO luoc_do_cu
        FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
        WHERE c.relkind IN ('r','p') AND c.relname IN (cap.ten_cu,cap.ten_moi)
          AND n.nspname NOT LIKE 'pg_%' AND n.nspname <> 'public'
          AND to_regclass(format('public.%I',cap.ten_moi)) IS NULL
          AND to_regclass(format('public.%I',cap.ten_cu)) IS NULL
        LIMIT 1;
        IF FOUND THEN
            RAISE EXCEPTION 'Đã có bảng thanh toán trong lược đồ %. Kiểm tra dữ liệu cũ trước khi nâng cấp.',luoc_do_cu;
        END IF;
    END LOOP;

    IF to_regclass('public.pos_checkout') IS NOT NULL THEN
        ALTER TABLE public.pos_checkout RENAME TO "POS_DOISOATTHANHTOAN";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN id TO "MaHD";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN shift_id TO "MaCa";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN basket TO "DuLieuDonHang";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN momo TO "TienMoMo";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN qr TO "MaQR";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN trans_id TO "MaGiaoDichMoMo";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN state TO "TrangThai";
        ALTER TABLE public."POS_DOISOATTHANHTOAN" RENAME COLUMN created_at TO "ThoiGianTao";

        -- Đổi mã trạng thái và điều kiện của chỉ mục ví trong cùng giao dịch.
        ALTER TABLE public."POS_DOISOATTHANHTOAN" DROP CONSTRAINT IF EXISTS pos_checkout_state_check;
        IF EXISTS (SELECT 1 FROM pg_catalog.pg_index WHERE indrelid='public."POS_DOISOATTHANHTOAN"'::regclass
                   AND indexrelid=to_regclass('public.one_wallet_per_shift')) THEN
            DROP INDEX public.one_wallet_per_shift;
        END IF;
        UPDATE public."POS_DOISOATTHANHTOAN" SET "TrangThai" = CASE "TrangThai"
            WHEN 'waiting' THEN 'DANG_CHO' WHEN 'paid' THEN 'DA_THU_TIEN'
            WHEN 'done' THEN 'HOAN_TAT' WHEN 'failed' THEN 'THAT_BAI'
            ELSE "TrangThai" END;
        ALTER TABLE public."POS_DOISOATTHANHTOAN" ADD CONSTRAINT "CK_POS_DOISOATTHANHTOAN_TRANGTHAI"
            CHECK ("TrangThai" IN ('DANG_CHO','DA_THU_TIEN','HOAN_TAT','THAT_BAI'));
    END IF;

    IF to_regclass('public.pos_order_points') IS NOT NULL THEN
        DROP TRIGGER IF EXISTS pos_points_on_sale ON public.pos_order_points;
        ALTER TABLE public.pos_order_points RENAME TO "POS_DIEMHOADON";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN invoice_id TO "MaHD";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN customer_id TO "MaKH";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN redemption_vnd TO "TienDoiDiem";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN earned TO "DiemCong";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN spent TO "DiemTru";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN refunded TO "TongTienTra";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN cancelled_by TO "MaNVHuy";
        ALTER TABLE public."POS_DIEMHOADON" RENAME COLUMN cancelled_at TO "ThoiGianHuy";
    END IF;

    -- Đổi tên khóa, ràng buộc và chỉ mục đi kèm. Không tạo lại khóa ngoại.
    FOR rang_buoc IN
        SELECT c.conrelid::regclass AS bang, c.conname, ds.ten_moi
        FROM pg_catalog.pg_constraint c JOIN (VALUES
            ('pos_checkout_pkey','PK_POS_DOISOATTHANHTOAN'),
            ('pos_checkout_trans_id_key','UQ_POS_DOISOATTHANHTOAN_MAGIAODICHMOMO'),
            ('pos_order_points_pkey','PK_POS_DIEMHOADON'),
            ('pos_order_points_invoice_id_fkey','FK_POS_DIEMHOADON_HOADON'),
            ('pos_order_points_customer_id_fkey','FK_POS_DIEMHOADON_KHACHHANG'),
            ('pos_order_points_redemption_vnd_check','CK_POS_DIEMHOADON_TIENDOIDIEM'),
            ('pos_order_points_earned_check','CK_POS_DIEMHOADON_DIEMCONG'),
            ('pos_order_points_spent_check','CK_POS_DIEMHOADON_DIEMTRU'),
            ('pos_order_points_refunded_check','CK_POS_DIEMHOADON_TONGTIENTRA'),
            ('pos_order_points_check','CK_POS_DIEMHOADON_KHACHVANGLAI')
        ) AS ds(ten_cu,ten_moi) ON c.conname=ds.ten_cu
        WHERE c.conrelid IN (to_regclass('public."POS_DOISOATTHANHTOAN"'),to_regclass('public."POS_DIEMHOADON"'))
    LOOP
        EXECUTE format('ALTER TABLE %s RENAME CONSTRAINT %I TO %I',
            rang_buoc.bang, rang_buoc.conname, rang_buoc.ten_moi);
    END LOOP;

    -- Từ PostgreSQL 18, ràng buộc NOT NULL cũng có tên riêng.
    FOR rang_buoc IN
        SELECT c.conrelid::regclass AS bang, c.conname, b.relname, a.attname
        FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class b ON b.oid=c.conrelid
        JOIN pg_catalog.pg_attribute a ON a.attrelid=b.oid AND a.attnum=c.conkey[1]
        WHERE c.contype='n' AND (c.conname LIKE 'pos_checkout_%' OR c.conname LIKE 'pos_order_points_%')
          AND c.conrelid IN (to_regclass('public."POS_DOISOATTHANHTOAN"'),to_regclass('public."POS_DIEMHOADON"'))
    LOOP
        EXECUTE format('ALTER TABLE %s RENAME CONSTRAINT %I TO %I',rang_buoc.bang,rang_buoc.conname,
            'NN_' || rang_buoc.relname || '_' || upper(rang_buoc.attname));
    END LOOP;
    IF EXISTS (SELECT 1 FROM pg_catalog.pg_index WHERE indrelid='public."TRAHANG"'::regclass
               AND indexrelid=to_regclass('public.pos_returns_invoice')) THEN
        ALTER INDEX public.pos_returns_invoice RENAME TO "IX_POS_TRAHANG_MAHD";
    END IF;
END $chuyen_ten$;

-- Chỉ thay các bộ kích hoạt và hàm của gói cũ. Không dùng CASCADE.
DROP TRIGGER IF EXISTS pos_points_on_status ON public."HOADON";
DROP TRIGGER IF EXISTS pos_points_on_return ON public."TRAHANG";
DROP FUNCTION IF EXISTS public.pos_check_invoice_points();
DROP FUNCTION IF EXISTS public.pos_check_return_points();
DROP FUNCTION IF EXISTS public.pos_reconcile_points(text);

-- 2. Cấu trúc chính thức. Các bảng đã đổi tên ở trên sẽ được giữ lại.
CREATE TABLE IF NOT EXISTS public."POS_DOISOATTHANHTOAN" (
    "MaHD" text CONSTRAINT "PK_POS_DOISOATTHANHTOAN" PRIMARY KEY,
    "MaCa" text NOT NULL,
    "DuLieuDonHang" text NOT NULL,
    "TienMoMo" bigint NOT NULL,
    "MaQR" text,
    "MaGiaoDichMoMo" bigint CONSTRAINT "UQ_POS_DOISOATTHANHTOAN_MAGIAODICHMOMO" UNIQUE,
    "TrangThai" text NOT NULL CONSTRAINT "CK_POS_DOISOATTHANHTOAN_TRANGTHAI"
        CHECK ("TrangThai" IN ('DANG_CHO','DA_THU_TIEN','HOAN_TAT','THAT_BAI')),
    "ThoiGianTao" timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS "UX_POS_DOISOATTHANHTOAN_VIDANGCHO"
    ON public."POS_DOISOATTHANHTOAN" ("MaCa") WHERE "TrangThai" IN ('DANG_CHO','DA_THU_TIEN');
ALTER TABLE public."POS_DOISOATTHANHTOAN" ENABLE ROW LEVEL SECURITY;

CREATE TABLE IF NOT EXISTS public."POS_DIEMHOADON" (
    "MaHD" text CONSTRAINT "PK_POS_DIEMHOADON" PRIMARY KEY
        CONSTRAINT "FK_POS_DIEMHOADON_HOADON" REFERENCES public."HOADON"("MaHD"),
    "MaKH" text NOT NULL CONSTRAINT "FK_POS_DIEMHOADON_KHACHHANG" REFERENCES public."KHACHHANG"("MaKH"),
    "TienDoiDiem" bigint NOT NULL CONSTRAINT "CK_POS_DIEMHOADON_TIENDOIDIEM"
        CHECK ("TienDoiDiem" >= 0 AND "TienDoiDiem" % 20000 = 0),
    "DiemCong" integer NOT NULL DEFAULT 0 CONSTRAINT "CK_POS_DIEMHOADON_DIEMCONG" CHECK ("DiemCong" >= 0),
    "DiemTru" integer NOT NULL DEFAULT 0 CONSTRAINT "CK_POS_DIEMHOADON_DIEMTRU" CHECK ("DiemTru" >= 0),
    "TongTienTra" numeric(18,2) NOT NULL DEFAULT 0 CONSTRAINT "CK_POS_DIEMHOADON_TONGTIENTRA" CHECK ("TongTienTra" >= 0),
    "MaNVHuy" text,
    "ThoiGianHuy" timestamptz,
    CONSTRAINT "CK_POS_DIEMHOADON_KHACHVANGLAI" CHECK ("MaKH" <> 'KHVLMINIMART' OR "TienDoiDiem" = 0)
);
ALTER TABLE public."POS_DIEMHOADON" ENABLE ROW LEVEL SECURITY;
CREATE INDEX IF NOT EXISTS "IX_POS_TRAHANG_MAHD" ON public."TRAHANG" ("MaHD");

INSERT INTO public."KHACHHANG" ("MaKH","TenKH","DiemTichLuy","DiemSuDung","DiemKhaDung")
VALUES ('KHVLMINIMART','Khách hàng vãng lai',0,0,0)
ON CONFLICT ("MaKH") DO NOTHING;

-- 3. Tính lại điểm của hóa đơn, chỉ cập nhật chênh lệch vào số dư khách hàng.
CREATE OR REPLACE FUNCTION public."POS_TinhLaiDiemHoaDon"(ma_hoa_don text)
RETURNS void LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
DECLARE
    so_diem public."POS_DIEMHOADON"%ROWTYPE;
    hoa_don public."HOADON"%ROWTYPE;
    tong_da_tra numeric;
    diem_cong_moi integer := 0;
    diem_tru_moi integer := 0;
    chenh_lech_cong integer;
    chenh_lech_tru integer;
BEGIN
    SELECT * INTO so_diem FROM public."POS_DIEMHOADON" WHERE "MaHD"=ma_hoa_don FOR UPDATE;
    IF NOT FOUND THEN RETURN; END IF;
    SELECT * INTO STRICT hoa_don FROM public."HOADON" WHERE "MaHD"=ma_hoa_don;
    IF hoa_don."MaKH" IS DISTINCT FROM so_diem."MaKH" OR hoa_don."TongTienDonHang" IS NULL
       OR hoa_don."TongTienDonHang" < so_diem."TienDoiDiem" THEN
        RAISE EXCEPTION 'POS_HOADON_KHONGKHOP';
    END IF;
    SELECT COALESCE(SUM("TongTienTra"),0) INTO tong_da_tra
      FROM public."TRAHANG" WHERE "MaHD"=ma_hoa_don;
    IF tong_da_tra < 0 OR tong_da_tra > hoa_don."TongTienDonHang"
       OR (tong_da_tra > 0 AND hoa_don."TrangThai" IN (0,4)) THEN
        RAISE EXCEPTION 'POS_TRAHANG_KHONGHOPLE';
    END IF;

    IF so_diem."MaKH" <> 'KHVLMINIMART' AND hoa_don."TrangThai" <> 4 THEN
        -- Trừ ngay cả khi COD chưa thu. Trả hàng khác với hủy hóa đơn.
        diem_tru_moi := so_diem."TienDoiDiem" / 200;
        IF hoa_don."TrangThai" IN (1,2) THEN
            diem_cong_moi := FLOOR(GREATEST(
                0, hoa_don."TongTienDonHang" - tong_da_tra - so_diem."TienDoiDiem"
            ) / 10000);
        END IF;
    END IF;
    chenh_lech_cong := diem_cong_moi - so_diem."DiemCong";
    chenh_lech_tru := diem_tru_moi - so_diem."DiemTru";

    IF chenh_lech_cong <> 0 OR chenh_lech_tru <> 0 THEN
        -- Không dùng điểm sắp được cộng của chính hóa đơn để thanh toán.
        UPDATE public."KHACHHANG" SET
            "DiemTichLuy" = "DiemTichLuy" + chenh_lech_cong,
            "DiemSuDung" = "DiemSuDung" + chenh_lech_tru,
            "DiemKhaDung" = GREATEST(0, ("DiemTichLuy" + chenh_lech_cong) - ("DiemSuDung" + chenh_lech_tru))
        WHERE "MaKH"=so_diem."MaKH"
          AND (chenh_lech_tru <= 0 OR LEAST("DiemKhaDung","DiemTichLuy"-"DiemSuDung") >= chenh_lech_tru)
          AND "DiemTichLuy" + chenh_lech_cong >= 0 AND "DiemSuDung" + chenh_lech_tru >= 0;
        IF NOT FOUND THEN RAISE EXCEPTION 'POS_SODUDIEM_KHONGHOPLE'; END IF;
    END IF;
    UPDATE public."POS_DIEMHOADON" SET "DiemCong"=diem_cong_moi, "DiemTru"=diem_tru_moi, "TongTienTra"=tong_da_tra
    WHERE "MaHD"=ma_hoa_don;
END $$;

CREATE OR REPLACE FUNCTION public."POS_CapNhatDiemKhiDoiHoaDon"()
RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
BEGIN
    PERFORM public."POS_TinhLaiDiemHoaDon"(NEW."MaHD");
    RETURN NULL;
END $$;

CREATE OR REPLACE FUNCTION public."POS_CapNhatDiemKhiTraHang"()
RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        PERFORM public."POS_TinhLaiDiemHoaDon"(OLD."MaHD");
    ELSE
        IF TG_OP = 'UPDATE' AND OLD."MaHD" IS DISTINCT FROM NEW."MaHD" THEN
            PERFORM public."POS_TinhLaiDiemHoaDon"(OLD."MaHD");
        END IF;
        IF (NEW."TongTienTra" IS NULL OR NEW."TongTienTra" < 0)
            AND EXISTS(SELECT 1 FROM public."POS_DIEMHOADON" WHERE "MaHD"=NEW."MaHD") THEN
            RAISE EXCEPTION 'POS_TRAHANG_KHONGHOPLE';
        END IF;
        PERFORM public."POS_TinhLaiDiemHoaDon"(NEW."MaHD");
    END IF;
    RETURN NULL;
END $$;

-- 4. Đăng ký bộ kích hoạt một lần cho mỗi nghiệp vụ.
DROP TRIGGER IF EXISTS "TRG_POS_DIEMHOADON_THEM" ON public."POS_DIEMHOADON";
CREATE TRIGGER "TRG_POS_DIEMHOADON_THEM" AFTER INSERT ON public."POS_DIEMHOADON"
FOR EACH ROW EXECUTE FUNCTION public."POS_CapNhatDiemKhiDoiHoaDon"();
DROP TRIGGER IF EXISTS "TRG_POS_HOADON_CAPNHAT" ON public."HOADON";
CREATE TRIGGER "TRG_POS_HOADON_CAPNHAT" AFTER UPDATE OF "TrangThai","TongTienDonHang","MaKH"
ON public."HOADON" FOR EACH ROW EXECUTE FUNCTION public."POS_CapNhatDiemKhiDoiHoaDon"();
DROP TRIGGER IF EXISTS "TRG_POS_TRAHANG_CAPNHAT" ON public."TRAHANG";
CREATE TRIGGER "TRG_POS_TRAHANG_CAPNHAT" AFTER INSERT OR UPDATE OR DELETE ON public."TRAHANG"
FOR EACH ROW EXECUTE FUNCTION public."POS_CapNhatDiemKhiTraHang"();

COMMIT;

SELECT current_database() AS "CoSoDuLieu",
       to_regclass('public."POS_DOISOATTHANHTOAN"') IS NOT NULL AS "CoBangDoiSoat",
       to_regclass('public."POS_DIEMHOADON"') IS NOT NULL AS "CoBangDiem",
       (SELECT count(*) FROM pg_catalog.pg_trigger WHERE tgenabled IN ('O','A') AND (
         (tgrelid=to_regclass('public."POS_DIEMHOADON"') AND tgname='TRG_POS_DIEMHOADON_THEM')
         OR (tgrelid=to_regclass('public."HOADON"') AND tgname='TRG_POS_HOADON_CAPNHAT')
         OR (tgrelid=to_regclass('public."TRAHANG"') AND tgname='TRG_POS_TRAHANG_CAPNHAT')
       )) AS "SoBoKichHoat";
