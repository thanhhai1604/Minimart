BEGIN;
CREATE TABLE IF NOT EXISTS pos_checkout (
 id text PRIMARY KEY, shift_id text NOT NULL, basket text NOT NULL,
 momo bigint NOT NULL, qr text, trans_id bigint UNIQUE,
 state text NOT NULL CHECK(state IN ('waiting','paid','done','failed')),
 created_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS one_wallet_per_shift ON pos_checkout(shift_id) WHERE state IN ('waiting','paid');
ALTER TABLE pos_checkout ENABLE ROW LEVEL SECURITY;

-- Mỗi đơn v13 lưu phần điểm đang thực sự đóng góp vào số dư khách.
-- Không chạy lại điểm cho hóa đơn đã tồn tại trước khi nâng cấp.
CREATE TABLE IF NOT EXISTS public.pos_order_points (
    invoice_id text PRIMARY KEY REFERENCES public."HOADON"("MaHD"),
    customer_id text NOT NULL REFERENCES public."KHACHHANG"("MaKH"),
    redemption_vnd bigint NOT NULL CHECK (redemption_vnd >= 0 AND redemption_vnd % 20000 = 0),
    earned integer NOT NULL DEFAULT 0 CHECK (earned >= 0),
    spent integer NOT NULL DEFAULT 0 CHECK (spent >= 0),
    refunded numeric(18,2) NOT NULL DEFAULT 0 CHECK (refunded >= 0),
    cancelled_by text,
    cancelled_at timestamptz,
    CHECK (customer_id <> 'KHVLMINIMART' OR redemption_vnd = 0)
);
ALTER TABLE public.pos_order_points ENABLE ROW LEVEL SECURITY;
CREATE INDEX IF NOT EXISTS pos_returns_invoice ON public."TRAHANG" ("MaHD");

INSERT INTO public."KHACHHANG" ("MaKH","TenKH","DiemTichLuy","DiemSuDung","DiemKhaDung")
VALUES ('KHVLMINIMART','Khách hàng vãng lai',0,0,0)
ON CONFLICT ("MaKH") DO NOTHING;

CREATE OR REPLACE FUNCTION public.pos_reconcile_points(p_id text)
RETURNS void LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
DECLARE
    book public.pos_order_points%ROWTYPE;
    bill public."HOADON"%ROWTYPE;
    returned numeric;
    target_earned integer := 0;
    target_spent integer := 0;
    earn_delta integer;
    spend_delta integer;
BEGIN
    SELECT * INTO book FROM public.pos_order_points WHERE invoice_id=p_id FOR UPDATE;
    IF NOT FOUND THEN RETURN; END IF;
    SELECT * INTO STRICT bill FROM public."HOADON" WHERE "MaHD"=p_id;
    IF bill."MaKH" IS DISTINCT FROM book.customer_id OR bill."TongTienDonHang" IS NULL
       OR bill."TongTienDonHang" < book.redemption_vnd THEN
        RAISE EXCEPTION 'POS_INCONSISTENT_INVOICE';
    END IF;
    SELECT COALESCE(SUM("TongTienTra"),0) INTO returned
      FROM public."TRAHANG" WHERE "MaHD"=p_id;
    IF returned < 0 OR returned > bill."TongTienDonHang"
       OR (returned > 0 AND bill."TrangThai" IN (0,4)) THEN
        RAISE EXCEPTION 'POS_INVALID_RETURN';
    END IF;

    IF book.customer_id <> 'KHVLMINIMART' AND bill."TrangThai" <> 4 THEN
        -- Trừ ngay cả khi COD chưa thu. Trả hàng khác với hủy hóa đơn.
        target_spent := book.redemption_vnd / 200;
        IF bill."TrangThai" IN (1,2) THEN
            target_earned := FLOOR(GREATEST(
                0, bill."TongTienDonHang" - returned - book.redemption_vnd
            ) / 10000);
        END IF;
    END IF;
    earn_delta := target_earned - book.earned;
    spend_delta := target_spent - book.spent;

    IF earn_delta <> 0 OR spend_delta <> 0 THEN
        -- Không dùng điểm sắp được cộng của chính hóa đơn để thanh toán.
        UPDATE public."KHACHHANG" SET
            "DiemTichLuy" = "DiemTichLuy" + earn_delta,
            "DiemSuDung" = "DiemSuDung" + spend_delta,
            "DiemKhaDung" = GREATEST(0, ("DiemTichLuy" + earn_delta) - ("DiemSuDung" + spend_delta))
        WHERE "MaKH"=book.customer_id
          AND (spend_delta <= 0 OR LEAST("DiemKhaDung","DiemTichLuy"-"DiemSuDung") >= spend_delta)
          AND "DiemTichLuy" + earn_delta >= 0 AND "DiemSuDung" + spend_delta >= 0;
        IF NOT FOUND THEN RAISE EXCEPTION 'POS_POINT_BALANCE'; END IF;
    END IF;
    UPDATE public.pos_order_points SET earned=target_earned, spent=target_spent, refunded=returned
    WHERE invoice_id=p_id;
END $$;

CREATE OR REPLACE FUNCTION public.pos_check_invoice_points()
RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
BEGIN
    IF TG_OP = 'INSERT' THEN
        PERFORM public.pos_reconcile_points(NEW.invoice_id);
    ELSE
        PERFORM public.pos_reconcile_points(NEW."MaHD");
    END IF;
    RETURN NULL;
END $$;

CREATE OR REPLACE FUNCTION public.pos_check_return_points()
RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        PERFORM public.pos_reconcile_points(OLD."MaHD");
    ELSE
        IF TG_OP = 'UPDATE' AND OLD."MaHD" IS DISTINCT FROM NEW."MaHD" THEN
            PERFORM public.pos_reconcile_points(OLD."MaHD");
        END IF;
        IF (NEW."TongTienTra" IS NULL OR NEW."TongTienTra" < 0)
            AND EXISTS(SELECT 1 FROM public.pos_order_points WHERE invoice_id=NEW."MaHD") THEN
            RAISE EXCEPTION 'POS_INVALID_RETURN';
        END IF;
        PERFORM public.pos_reconcile_points(NEW."MaHD");
    END IF;
    RETURN NULL;
END $$;

DROP TRIGGER IF EXISTS pos_points_on_sale ON public.pos_order_points;
CREATE TRIGGER pos_points_on_sale AFTER INSERT ON public.pos_order_points
FOR EACH ROW EXECUTE FUNCTION public.pos_check_invoice_points();
DROP TRIGGER IF EXISTS pos_points_on_status ON public."HOADON";
CREATE TRIGGER pos_points_on_status AFTER UPDATE OF "TrangThai","TongTienDonHang","MaKH"
ON public."HOADON" FOR EACH ROW EXECUTE FUNCTION public.pos_check_invoice_points();
DROP TRIGGER IF EXISTS pos_points_on_return ON public."TRAHANG";
CREATE TRIGGER pos_points_on_return AFTER INSERT OR UPDATE OR DELETE ON public."TRAHANG"
FOR EACH ROW EXECUTE FUNCTION public.pos_check_return_points();

COMMIT;
