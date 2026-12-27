using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MiniMart.Web.DTOs;
using System.Globalization;

namespace MiniMart.Web.Services
{
    public static class XuatBaoCaoService
    {
        private const string TieuDeBaoCao = "BÁO CÁO THỐNG KÊ DOANH THU TỔNG HỢP";
        private const string MauXanh = "198754";
        private const string MauXanhDam = "146C43";
        private const string MauXanhNhat = "E8F5E9";
        private const string MauVien = "B7C9BD";
        private const string FontChu = "Times New Roman";
        private const string DinhDangTienExcel = "#,##0\" đ\";[Red](#,##0\" đ\");0\" đ\"";
        private const string DinhDangSoExcel = "#,##0";
        private static readonly CultureInfo VanHoa = CultureInfo.GetCultureInfo("vi-VN");

        // ==================================================
        // 1. ĐỊNH DẠNG DỮ LIỆU DÙNG CHUNG
        // ==================================================
        private static string DinhDangTien(decimal giaTri)
        {
            return $"{giaTri.ToString("N0", VanHoa)} đ";
        }

        private static string DinhDangSo(int giaTri)
        {
            return giaTri.ToString("N0", VanHoa);
        }

        private static string DinhDangNgay(DateTime ngay)
        {
            return ngay.ToString("dd/MM/yyyy");
        }

        private static string DinhDangThoiGian(DateTime ngay)
        {
            return ngay.ToString("HH:mm:ss 'ngày' dd/MM/yyyy");
        }

        private static string LayTenCachThongKe(string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => "Theo ngày",
                "THANG" => "Theo tháng",
                "QUY" => "Theo quý",
                "NAM" => "Theo năm",
                _ => "Theo ngày"
            };
        }

        private static string LayTenCotThoiGian(string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => "Ngày",
                "THANG" => "Tháng",
                "QUY" => "Quý",
                "NAM" => "Năm",
                _ => "Ngày"
            };
        }

        private static string LayTieuDeChiTiet(string thongKeTheo)
        {
            return $"III. THỐNG KÊ DOANH THU CHI TIẾT {LayTenCachThongKe(thongKeTheo).ToUpperInvariant()}";
        }

        // ==================================================
        // 2. TẠO TÊN FILE BÁO CÁO
        // ==================================================
        public static string LayTenFile(ThongKeDoanhThuDTO baoCao, string dinhDang)
        {
            return $"MiniMart_ThongKeDoanhThu_{baoCao.BoLoc.TuNgay:yyyyMMdd}_{baoCao.BoLoc.DenNgay:yyyyMMdd}_{baoCao.ThoiGianThongKe:yyyyMMdd_HHmmss}.{dinhDang}";
        }

        // ==================================================
        // 3. TỔNG HỢP DANH SÁCH THUẾ
        // ==================================================
        private static List<ChiTietThueThongKeDTO> LayDanhSachThue(ThongKeDoanhThuDTO baoCao)
        {
            return
            [
                .. baoCao.DoanhThu.ChiTietThue
            .Where(x => x.TienThueBanHang != 0 || x.TienThueTraHang != 0)
            .OrderBy(x => x.ThueSuat)
            .ThenBy(x => x.TenThue)
            ];
        }

        // ==================================================
        // 4. XUẤT BÁO CÁO EXCEL
        // ==================================================
        public static byte[] XuatExcel(ThongKeDoanhThuDTO baoCao)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Thống kê doanh thu");

            sheet.Style.Font.FontName = FontChu;
            sheet.Style.Font.FontSize = 11;
            sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            // 4.1. Cấu hình chiều rộng các cột
            sheet.Column(1).Width = 23;
            sheet.Column(2).Width = 15;
            sheet.Column(3).Width = 23;
            sheet.Column(4).Width = 23;
            sheet.Column(5).Width = 23;
            sheet.Column(6).Width = 21;
            sheet.Column(7).Width = 24;

            // 4.2. Cấu hình trang in
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
            sheet.PageSetup.FitToPages(1, 0);
            sheet.PageSetup.Margins.Top = 0.4;
            sheet.PageSetup.Margins.Bottom = 0.4;
            sheet.PageSetup.Margins.Left = 0.3;
            sheet.PageSetup.Margins.Right = 0.3;
            sheet.PageSetup.CenterHorizontally = true;

            var dong = 1;

            // 4.3. Thương hiệu MiniMart
            var thuongHieu = sheet.Range(dong, 1, dong, 7);
            thuongHieu.Merge();
            thuongHieu.FirstCell().Value = "MINIMART - BACK OFFICE";
            thuongHieu.Style.Font.Bold = true;
            thuongHieu.Style.Font.FontSize = 17;
            thuongHieu.Style.Font.FontColor = XLColor.FromHtml(MauXanh);
            thuongHieu.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Row(dong).Height = 28;
            dong++;

            // 4.4. Tiêu đề báo cáo
            var tieuDe = sheet.Range(dong, 1, dong, 7);
            tieuDe.Merge();
            tieuDe.FirstCell().Value = TieuDeBaoCao;
            tieuDe.Style.Font.Bold = true;
            tieuDe.Style.Font.FontSize = 18;
            tieuDe.Style.Font.FontColor = XLColor.FromHtml(MauXanhDam);
            tieuDe.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Row(dong).Height = 32;
            dong += 2;

            // 4.5. Thông tin báo cáo
            GhiThongTinExcel(sheet, dong++, "Siêu thị:", baoCao.TenSieuThi);
            GhiThongTinExcel(sheet, dong++, "Thiết bị POS:", baoCao.TenPOS);
            GhiThongTinExcel(sheet, dong++, "Thống kê theo:", LayTenCachThongKe(baoCao.BoLoc.ThongKeTheo));
            GhiThongTinExcel(sheet, dong++, "Thời gian thống kê:", $"Từ {DinhDangNgay(baoCao.BoLoc.TuNgay)} đến {DinhDangNgay(baoCao.BoLoc.DenNgay)}");
            GhiThongTinExcel(sheet, dong++, "Dữ liệu thống kê đến:", DinhDangThoiGian(baoCao.ThoiGianThongKe));
            GhiThongTinExcel(sheet, dong++, "Người lập báo cáo:", baoCao.NguoiLapBaoCao);
            dong++;

            // ==================================================
            // 5. EXCEL - TỔNG HỢP DOANH THU
            // ==================================================
            TaoTieuDeMucExcel(sheet, dong++, "I. TỔNG HỢP DOANH THU");

            // 5.1. Tiêu đề bảng tổng hợp
            sheet.Range(dong, 1, dong, 2).Merge();
            sheet.Range(dong, 3, dong, 5).Merge();
            sheet.Range(dong, 6, dong, 7).Merge();

            sheet.Cell(dong, 1).Value = "Nhóm thống kê";
            sheet.Cell(dong, 3).Value = "Chỉ tiêu";
            sheet.Cell(dong, 6).Value = "Giá trị";

            DinhDangTieuDeBangExcel(sheet.Range(dong, 1, dong, 7));
            dong++;

            // 5.2. Nhóm doanh thu
            var dongBatDauDoanhThu = dong;

            GhiChiTieuExcel(sheet, dong++, "Doanh thu thuần", baoCao.DoanhThu.DoanhThuThuan, true, true);
            GhiChiTieuExcel(sheet, dong++, "Doanh thu trước thuế", baoCao.DoanhThu.DoanhThuTruocThue, true);
            GhiChiTieuExcel(sheet, dong++, "Tiền thuế", baoCao.DoanhThu.TienThue, true);
            GhiChiTieuExcel(sheet, dong++, "Giá trị đơn hàng trung bình", baoCao.DoanhThu.GiaTriDonHangTrungBinh, true);

            TaoNhomExcel(sheet, dongBatDauDoanhThu, dong - 1, "DOANH THU", "E8F5E9", "198754");

            // 5.3. Nhóm bán hàng
            var dongBatDauBanHang = dong;

            GhiChiTieuExcel(sheet, dong++, "Tổng tiền bán hàng", baoCao.BanHang.TongTienBanHang, true, true);
            GhiChiTieuExcel(sheet, dong++, "Tiền hàng trước thuế", baoCao.BanHang.TienTruocThue, true);
            GhiChiTieuExcel(sheet, dong++, "Tiền thuế bán hàng", baoCao.BanHang.TienThue, true);
            GhiChiTieuExcel(sheet, dong++, "Số đơn hàng đã thanh toán", baoCao.BanHang.SoDonHang, false);

            TaoNhomExcel(sheet, dongBatDauBanHang, dong - 1, "BÁN HÀNG", "E7F3FF", "0D6EFD");

            // 5.4. Nhóm trả hàng
            var dongBatDauTraHang = dong;

            GhiChiTieuExcel(sheet, dong++, "Tổng tiền trả hàng", baoCao.TraHang.TongTienTraHang, true, true);
            GhiChiTieuExcel(sheet, dong++, "Tiền hàng trả trước thuế", baoCao.TraHang.TienTruocThue, true);
            GhiChiTieuExcel(sheet, dong++, "Tiền thuế hoàn trả", baoCao.TraHang.TienThue, true);
            GhiChiTieuExcel(sheet, dong++, "Số phiếu trả hàng", baoCao.TraHang.SoPhieuTraHang, false);

            TaoNhomExcel(sheet, dongBatDauTraHang, dong - 1, "TRẢ HÀNG", "FFF3E0", "D98A00");
            dong++;

            // ==================================================
            // 6. EXCEL - CHI TIẾT TIỀN THUẾ
            // ==================================================
            TaoTieuDeMucExcel(sheet, dong++, "II. CHI TIẾT TIỀN THUẾ");

            sheet.Range(dong, 1, dong, 2).Merge();
            sheet.Range(dong, 4, dong, 5).Merge();
            sheet.Range(dong, 6, dong, 7).Merge();

            sheet.Cell(dong, 1).Value = "Loại thuế";
            sheet.Cell(dong, 3).Value = "Thuế bán hàng";
            sheet.Cell(dong, 4).Value = "Thuế hoàn trả";
            sheet.Cell(dong, 6).Value = "Thuế doanh thu";

            DinhDangTieuDeBangExcel(sheet.Range(dong, 1, dong, 7));
            dong++;

            var danhSachThue = LayDanhSachThue(baoCao);

            if (danhSachThue.Count == 0)
            {
                var vungTrong = sheet.Range(dong, 1, dong, 7);
                vungTrong.Merge();
                vungTrong.FirstCell().Value = "Không có tiền thuế phát sinh trong kỳ.";
                vungTrong.Style.Font.Italic = true;
                vungTrong.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                DinhDangVienExcel(vungTrong);
                sheet.Row(dong).Height = 24;
                dong++;
            }
            else
            {
                foreach (var thue in danhSachThue)
                {
                    GhiDongThueExcel(sheet, dong++, thue.TenThue, thue.TienThueBanHang, thue.TienThueTraHang, thue.TienThueDoanhThu);
                }
            }

            GhiDongThueExcel(sheet, dong, "TỔNG CỘNG", baoCao.BanHang.TienThue, baoCao.TraHang.TienThue, baoCao.DoanhThu.TienThue);
            DinhDangTongCongExcel(sheet.Range(dong, 1, dong, 7));
            dong += 2;

            // ==================================================
            // 7. EXCEL - THỐNG KÊ DOANH THU CHI TIẾT
            // ==================================================
            TaoTieuDeMucExcel(sheet, dong++, LayTieuDeChiTiet(baoCao.BoLoc.ThongKeTheo));

            string[] tieuDeCot =
            [
                LayTenCotThoiGian(baoCao.BoLoc.ThongKeTheo),
                "Số đơn",
                "Tiền bán hàng",
                "Tiền trả hàng",
                "DT trước thuế",
                "Tiền thuế",
                "Doanh thu thuần"
            ];

            for (var i = 0; i < tieuDeCot.Length; i++)
                sheet.Cell(dong, i + 1).Value = tieuDeCot[i];

            DinhDangTieuDeBangExcel(sheet.Range(dong, 1, dong, 7));
            sheet.Row(dong).Height = 28;
            dong++;

            // 7.1. Dữ liệu chi tiết theo kỳ
            if (baoCao.ChiTiet.Count == 0)
            {
                var vungTrong = sheet.Range(dong, 1, dong, 7);
                vungTrong.Merge();
                vungTrong.FirstCell().Value = "Không có dữ liệu trong kỳ thống kê.";
                vungTrong.Style.Font.Italic = true;
                vungTrong.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                DinhDangVienExcel(vungTrong);
                sheet.Row(dong).Height = 24;
                dong++;
            }
            else
            {
                foreach (var chiTiet in baoCao.ChiTiet)
                {
                    GhiDongChiTietExcel(sheet, dong, chiTiet);

                    if (dong % 2 == 0)
                        sheet.Range(dong, 1, dong, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("F8FBF9");

                    dong++;
                }
            }

            // 7.2. Dòng tổng cộng
            GhiDongChiTietExcel(sheet, dong, baoCao.TongCong, true);
            DinhDangTongCongExcel(sheet.Range(dong, 1, dong, 7));
            dong += 2;

            // ==================================================
            // 8. EXCEL - CHỮ KÝ
            // ==================================================
            sheet.Range(dong, 5, dong, 7).Merge();
            sheet.Cell(dong, 5).Value = $"Ngày {baoCao.ThoiGianThongKe.Day} tháng {baoCao.ThoiGianThongKe.Month} năm {baoCao.ThoiGianThongKe.Year}";
            sheet.Range(dong, 5, dong, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Range(dong, 5, dong, 7).Style.Font.Italic = true;
            dong++;

            sheet.Range(dong, 1, dong, 3).Merge();
            sheet.Range(dong, 5, dong, 7).Merge();

            sheet.Cell(dong, 1).Value = "NGƯỜI LẬP BÁO CÁO";
            sheet.Cell(dong, 5).Value = "NGƯỜI PHÊ DUYỆT";

            sheet.Range(dong, 1, dong, 7).Style.Font.Bold = true;
            sheet.Range(dong, 1, dong, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            dong++;

            sheet.Range(dong, 1, dong, 3).Merge();
            sheet.Range(dong, 5, dong, 7).Merge();

            sheet.Cell(dong, 1).Value = "(Ký, ghi rõ họ tên)";
            sheet.Cell(dong, 5).Value = "(Ký, ghi rõ họ tên)";

            sheet.Range(dong, 1, dong, 7).Style.Font.Italic = true;
            sheet.Range(dong, 1, dong, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            dong += 4;

            sheet.Range(dong, 1, dong, 3).Merge();
            sheet.Cell(dong, 1).Value = baoCao.NguoiLapBaoCao;
            sheet.Range(dong, 1, dong, 3).Style.Font.Bold = true;
            sheet.Range(dong, 1, dong, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            // 8.1. Hoàn thiện bảng tính
            sheet.PageSetup.PrintAreas.Add($"A1:G{dong}");
            sheet.SheetView.FreezeRows(2);
            sheet.ShowGridLines = false;

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        // ==================================================
        // 9. EXCEL - CÁC HÀM ĐỊNH DẠNG
        // ==================================================
        public static byte[] XuatExcelTraHang(ThongKeTraHangDTO baoCao)
        {
            using var tep = new XLWorkbook();
            var bang = tep.Worksheets.Add("Trả hàng");
            var loc = baoCao.KhoiTao.BoLocMacDinh;
            bang.Columns(1, 6).Width = 23;
            TaoTieuDeMucExcel(bang, 1, "THỐNG KÊ TRẢ HÀNG", 6);
            GhiThongTinExcel(bang, 2, "Siêu thị", loc.MaST == "ALL" ? "Tất cả siêu thị" : loc.MaST, 6);
            GhiThongTinExcel(bang, 3, "Thiết bị POS", loc.MaPOS == "ALL" ? "Tất cả POS" : loc.MaPOS, 6);
            GhiThongTinExcel(bang, 4, "Thời gian", $"{DinhDangNgay(loc.TuNgay)} – {DinhDangNgay(loc.DenNgay)}", 6);
            GhiThongTinExcel(bang, 5, "Dữ liệu đến", DinhDangThoiGian(baoCao.ThoiGianThongKe), 6);
            bang.Cell(6, 1).Value = "Giá trị hoàn trung bình";
            bang.Cell(6, 2).Value = baoCao.TrungBinh;
            bang.Cell(6, 2).Style.NumberFormat.Format = DinhDangTienExcel;
            string[] cot = [baoCao.TenCotKy, "Số phiếu trả", "Số lượng trả", "Tiền trước thuế", "Tiền thuế", "Tổng tiền hoàn"];
            for (var i = 0; i < cot.Length; i++)
                bang.Cell(8, i + 1).Value = cot[i];
            DinhDangTieuDeBangExcel(bang.Range(8, 1, 8, 6));
            var dong = 8;
            foreach (var muc in baoCao.TheoKy.Append(baoCao.TongCong))
            {
                dong++;
                bang.Cell(dong, 1).Value = muc.KyThongKe;
                bang.Cell(dong, 2).Value = muc.SoPhieuTraHang;
                bang.Cell(dong, 3).Value = muc.SoLuongTra;
                bang.Cell(dong, 4).Value = muc.TienTruocThue;
                bang.Cell(dong, 5).Value = muc.TienThue;
                bang.Cell(dong, 6).Value = muc.TongTienTraHang;
            }
            bang.Range(9, 2, dong, 3).Style.NumberFormat.Format = DinhDangSoExcel;
            bang.Range(9, 4, dong, 6).Style.NumberFormat.Format = DinhDangTienExcel;
            DinhDangVienExcel(bang.Range(8, 1, dong, 6));
            DinhDangTongCongExcel(bang.Range(dong, 1, dong, 6));
            using var noiDung = new MemoryStream();
            tep.SaveAs(noiDung);
            return noiDung.ToArray();
        }

        private static void GhiThongTinExcel(IXLWorksheet sheet, int dong, string nhan, string giaTri, int cotCuoi = 7)
        {
            sheet.Range(dong, 1, dong, 2).Merge();
            sheet.Range(dong, 3, dong, cotCuoi).Merge();

            sheet.Cell(dong, 1).Value = nhan;
            sheet.Cell(dong, 3).Value = giaTri;

            sheet.Cell(dong, 1).Style.Font.Bold = true;
            sheet.Row(dong).Height = 22;
        }

        private static void TaoTieuDeMucExcel(IXLWorksheet sheet, int dong, string tieuDe, int cotCuoi = 7)
        {
            var range = sheet.Range(dong, 1, dong, cotCuoi);

            range.Merge();
            range.FirstCell().Value = tieuDe;
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(MauXanh);
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 12;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            sheet.Row(dong).Height = 27;
        }

        private static void DinhDangTieuDeBangExcel(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(MauXanhNhat);
            range.Style.Font.FontColor = XLColor.FromHtml(MauXanhDam);
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;

            DinhDangVienExcel(range);
        }

        private static void DinhDangVienExcel(IXLRange range)
        {
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.FromHtml(MauVien);
            range.Style.Border.InsideBorderColor = XLColor.FromHtml(MauVien);
        }

        private static void DinhDangTongCongExcel(IXLRange range)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(MauXanhNhat);
            range.Style.Font.FontColor = XLColor.FromHtml(MauXanhDam);
            range.Style.Font.Bold = true;
            DinhDangVienExcel(range);
        }

        private static void TaoNhomExcel(IXLWorksheet sheet, int tuDong, int denDong, string tenNhom, string mauNen, string mauChu)
        {
            var range = sheet.Range(tuDong, 1, denDong, 2);

            range.Merge();
            range.FirstCell().Value = tenNhom;
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(mauNen);
            range.Style.Font.FontColor = XLColor.FromHtml(mauChu);
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 12;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            DinhDangVienExcel(range);
        }

        private static void GhiChiTieuExcel(IXLWorksheet sheet, int dong, string tenChiTieu, decimal giaTri, bool laTien, bool noiBat = false)
        {
            sheet.Range(dong, 3, dong, 5).Merge();
            sheet.Range(dong, 6, dong, 7).Merge();

            sheet.Cell(dong, 3).Value = tenChiTieu;
            sheet.Cell(dong, 6).Value = giaTri;

            sheet.Cell(dong, 6).Style.NumberFormat.Format = laTien ? DinhDangTienExcel : DinhDangSoExcel;
            sheet.Cell(dong, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            if (noiBat)
            {
                sheet.Range(dong, 3, dong, 7).Style.Font.Bold = true;
                sheet.Range(dong, 3, dong, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("F4F8F5");
            }

            DinhDangVienExcel(sheet.Range(dong, 3, dong, 5));
            DinhDangVienExcel(sheet.Range(dong, 6, dong, 7));

            sheet.Row(dong).Height = 23;
        }

        private static void GhiDongThueExcel(IXLWorksheet sheet, int dong, string tenThue, decimal thueBanHang, decimal thueTraHang, decimal thueDoanhThu)
        {
            sheet.Range(dong, 1, dong, 2).Merge();
            sheet.Range(dong, 4, dong, 5).Merge();
            sheet.Range(dong, 6, dong, 7).Merge();

            sheet.Cell(dong, 1).Value = tenThue;
            sheet.Cell(dong, 3).Value = thueBanHang;
            sheet.Cell(dong, 4).Value = thueTraHang;
            sheet.Cell(dong, 6).Value = thueDoanhThu;

            sheet.Range(dong, 3, dong, 7).Style.NumberFormat.Format = DinhDangTienExcel;
            sheet.Range(dong, 3, dong, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            DinhDangVienExcel(sheet.Range(dong, 1, dong, 7));
            sheet.Row(dong).Height = 23;
        }

        private static void GhiDongChiTietExcel(IXLWorksheet sheet, int dong, ChiTietThongKeDoanhThuDTO chiTiet, bool laTongCong = false)
        {
            sheet.Cell(dong, 1).Value = laTongCong ? "TỔNG CỘNG" : chiTiet.KyThongKe;
            sheet.Cell(dong, 2).Value = chiTiet.SoDonHang;
            sheet.Cell(dong, 3).Value = chiTiet.TienBanHang;
            sheet.Cell(dong, 4).Value = chiTiet.TienTraHang;
            sheet.Cell(dong, 5).Value = chiTiet.DoanhThuTruocThue;
            sheet.Cell(dong, 6).Value = chiTiet.TienThue;
            sheet.Cell(dong, 7).Value = chiTiet.DoanhThuThuan;

            sheet.Cell(dong, 2).Style.NumberFormat.Format = DinhDangSoExcel;
            sheet.Cell(dong, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Range(dong, 3, dong, 7).Style.NumberFormat.Format = DinhDangTienExcel;
            sheet.Range(dong, 3, dong, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            DinhDangVienExcel(sheet.Range(dong, 1, dong, 7));
            sheet.Row(dong).Height = 23;
        }

        // ==================================================
        // 10. XUẤT BÁO CÁO WORD
        // ==================================================
        public static byte[] XuatWord(ThongKeDoanhThuDTO baoCao)
        {
            using var stream = new MemoryStream();

            using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
            {
                var mainPart = document.AddMainDocumentPart();
                var body = new Body();

                mainPart.Document = new Document(body);

                // 10.1. Cấu hình font chữ mặc định
                TaoStyleMacDinhWord(mainPart);

                // 10.2. Thương hiệu MiniMart
                body.Append(TaoDoanVanWord("MINIMART - BACK OFFICE", true, 15, MauXanh, JustificationValues.Center, 0, 80));

                // 10.3. Tiêu đề báo cáo
                body.Append(TaoDoanVanWord(TieuDeBaoCao, true, 16, MauXanhDam, JustificationValues.Center, 0, 180));

                // 10.4. Thông tin báo cáo
                body.Append(TaoThongTinWord("Siêu thị: ", baoCao.TenSieuThi));
                body.Append(TaoThongTinWord("Thiết bị POS: ", baoCao.TenPOS));
                body.Append(TaoThongTinWord("Thống kê theo: ", LayTenCachThongKe(baoCao.BoLoc.ThongKeTheo)));
                body.Append(TaoThongTinWord("Thời gian thống kê: ", $"Từ {DinhDangNgay(baoCao.BoLoc.TuNgay)} đến {DinhDangNgay(baoCao.BoLoc.DenNgay)}"));
                body.Append(TaoThongTinWord("Dữ liệu thống kê đến: ", DinhDangThoiGian(baoCao.ThoiGianThongKe)));
                body.Append(TaoThongTinWord("Người lập báo cáo: ", baoCao.NguoiLapBaoCao));

                // ==================================================
                // 11. WORD - TỔNG HỢP DOANH THU
                // ==================================================
                body.Append(TaoTieuDeMucWord("I. TỔNG HỢP DOANH THU"));

                int[] doRongCotTongHop = [1900, 4300, 3300];
                var bangTongHop = TaoBangWord(doRongCotTongHop);

                bangTongHop.Append(TaoDongWord(
                    ["Nhóm thống kê", "Chỉ tiêu", "Giá trị"],
                    doRongCotTongHop, true, true, MauXanhNhat, 10));

                // 11.1. Doanh thu
                ThemNhomTongHopWord(bangTongHop, "DOANH THU",
                [
                    ("Doanh thu thuần", DinhDangTien(baoCao.DoanhThu.DoanhThuThuan)),
                    ("Doanh thu trước thuế", DinhDangTien(baoCao.DoanhThu.DoanhThuTruocThue)),
                    ("Tiền thuế", DinhDangTien(baoCao.DoanhThu.TienThue)),
                    ("Giá trị đơn hàng trung bình", DinhDangTien(baoCao.DoanhThu.GiaTriDonHangTrungBinh))
                ], doRongCotTongHop, "E8F5E9", "198754");

                // 11.2. Bán hàng
                ThemNhomTongHopWord(bangTongHop, "BÁN HÀNG",
                [
                    ("Tổng tiền bán hàng", DinhDangTien(baoCao.BanHang.TongTienBanHang)),
                    ("Tiền hàng trước thuế", DinhDangTien(baoCao.BanHang.TienTruocThue)),
                    ("Tiền thuế bán hàng", DinhDangTien(baoCao.BanHang.TienThue)),
                    ("Số đơn hàng đã thanh toán", DinhDangSo(baoCao.BanHang.SoDonHang))
                ], doRongCotTongHop, "E7F3FF", "0D6EFD");

                // 11.3. Trả hàng
                ThemNhomTongHopWord(bangTongHop, "TRẢ HÀNG",
                [
                    ("Tổng tiền trả hàng", DinhDangTien(baoCao.TraHang.TongTienTraHang)),
                    ("Tiền hàng trả trước thuế", DinhDangTien(baoCao.TraHang.TienTruocThue)),
                    ("Tiền thuế hoàn trả", DinhDangTien(baoCao.TraHang.TienThue)),
                    ("Số phiếu trả hàng", DinhDangSo(baoCao.TraHang.SoPhieuTraHang))
                ], doRongCotTongHop, "FFF3E0", "D98A00");

                body.Append(bangTongHop);

                // ==================================================
                // 12. WORD - CHI TIẾT TIỀN THUẾ
                // ==================================================
                body.Append(TaoTieuDeMucWord("II. CHI TIẾT TIỀN THUẾ"));

                int[] doRongCotThue = [2500, 2350, 2350, 2300];
                var bangThue = TaoBangWord(doRongCotThue);

                bangThue.Append(TaoDongWord(
                    ["Loại thuế", "Thuế bán hàng", "Thuế hoàn trả", "Thuế doanh thu"],
                    doRongCotThue, true, true, MauXanhNhat, 10));

                var danhSachThue = LayDanhSachThue(baoCao);

                if (danhSachThue.Count == 0)
                {
                    bangThue.Append(TaoDongTrongWord("Không có tiền thuế phát sinh trong kỳ.", doRongCotThue));
                }
                else
                {
                    foreach (var thue in danhSachThue)
                    {
                        bangThue.Append(TaoDongWord(
                        [
                            thue.TenThue,
                            DinhDangTien(thue.TienThueBanHang),
                            DinhDangTien(thue.TienThueTraHang),
                            DinhDangTien(thue.TienThueDoanhThu)
                        ], doRongCotThue, false, false, "FFFFFF", 10));
                    }
                }

                bangThue.Append(TaoDongWord(
                [
                    "TỔNG CỘNG",
                    DinhDangTien(baoCao.BanHang.TienThue),
                    DinhDangTien(baoCao.TraHang.TienThue),
                    DinhDangTien(baoCao.DoanhThu.TienThue)
                ], doRongCotThue, true, false, MauXanhNhat, 10));

                body.Append(bangThue);

                // ==================================================
                // 13. WORD - THỐNG KÊ DOANH THU CHI TIẾT
                // ==================================================
                body.Append(TaoTieuDeMucWord(LayTieuDeChiTiet(baoCao.BoLoc.ThongKeTheo)));

                int[] doRongCotChiTiet = [1400, 650, 1500, 1450, 1500, 1350, 1650];
                var bangChiTiet = TaoBangWord(doRongCotChiTiet);

                bangChiTiet.Append(TaoDongWord(
                [
                    LayTenCotThoiGian(baoCao.BoLoc.ThongKeTheo),
                    "Số đơn",
                    "Tiền bán hàng",
                    "Tiền trả hàng",
                    "DT trước thuế",
                    "Tiền thuế",
                    "Doanh thu thuần"
                ], doRongCotChiTiet, true, true, MauXanhNhat, 9));

                if (baoCao.ChiTiet.Count == 0)
                {
                    bangChiTiet.Append(TaoDongTrongWord("Không có dữ liệu trong kỳ thống kê.", doRongCotChiTiet));
                }
                else
                {
                    var soDong = 0;

                    foreach (var chiTiet in baoCao.ChiTiet)
                    {
                        var mauNen = soDong % 2 == 0 ? "FFFFFF" : "F8FBF9";

                        bangChiTiet.Append(TaoDongChiTietWord(chiTiet, doRongCotChiTiet, false, mauNen));
                        soDong++;
                    }
                }

                bangChiTiet.Append(TaoDongChiTietWord(baoCao.TongCong, doRongCotChiTiet, true, MauXanhNhat));

                body.Append(bangChiTiet);

                // ==================================================
                // 14. WORD - CHỮ KÝ
                // ==================================================
                body.Append(TaoBangChuKyWord(baoCao));

                // ==================================================
                // 15. WORD - FOOTER VÀ SỐ TRANG
                // ==================================================
                var footerPart = mainPart.AddNewPart<FooterPart>();
                footerPart.Footer = TaoFooterWord();
                footerPart.Footer.Save();

                // 15.1. Cấu hình khổ giấy A4 Portrait
                var sectionProperties = new SectionProperties(
                    new FooterReference
                    {
                        Type = HeaderFooterValues.Default,
                        Id = mainPart.GetIdOfPart(footerPart)
                    },
                    new PageSize
                    {
                        Width = 11906U,
                        Height = 16838U,
                        Orient = PageOrientationValues.Portrait
                    },
                    new PageMargin
                    {
                        Top = 1100,
                        Bottom = 1100,
                        Left = 1203U,
                        Right = 1203U,
                        Header = 500U,
                        Footer = 500U,
                        Gutter = 0U
                    }
                );

                body.Append(sectionProperties);

                mainPart.Document.Save();
            }

            return stream.ToArray();
        }

        // ==================================================
        // 16. WORD - FONT CHỮ VÀ ĐOẠN VĂN
        // ==================================================
        private static void TaoStyleMacDinhWord(MainDocumentPart mainPart)
        {
            var stylePart = mainPart.AddNewPart<StyleDefinitionsPart>();

            stylePart.Styles = new Styles(
                new DocDefaults(
                    new RunPropertiesDefault(
                        new RunPropertiesBaseStyle(
                            new RunFonts
                            {
                                Ascii = FontChu,
                                HighAnsi = FontChu,
                                EastAsia = FontChu,
                                ComplexScript = FontChu
                            },
                            new FontSize { Val = "22" },
                            new FontSizeComplexScript { Val = "22" }
                        )
                    ),
                    new ParagraphPropertiesDefault(
                        new ParagraphPropertiesBaseStyle(
                            new SpacingBetweenLines
                            {
                                After = "60",
                                Line = "240",
                                LineRule = LineSpacingRuleValues.Auto
                            }
                        )
                    )
                )
            );

            stylePart.Styles.Save();
        }

        private static Run TaoRunWord(string noiDung, bool inDam = false, int coChu = 11, string mauChu = "000000", bool inNghieng = false)
        {
            var runProperties = new RunProperties();

            runProperties.Append(new RunFonts
            {
                Ascii = FontChu,
                HighAnsi = FontChu,
                EastAsia = FontChu,
                ComplexScript = FontChu
            });

            if (inDam)
                runProperties.Append(new Bold());

            if (inNghieng)
                runProperties.Append(new Italic());

            runProperties.Append(new Color { Val = mauChu });
            runProperties.Append(new FontSize { Val = (coChu * 2).ToString() });
            runProperties.Append(new FontSizeComplexScript { Val = (coChu * 2).ToString() });

            return new Run(runProperties, new Text(noiDung) { Space = SpaceProcessingModeValues.Preserve });
        }

        private static Paragraph TaoDoanVanWord(string noiDung, bool inDam = false, int coChu = 11, string mauChu = "000000", JustificationValues? canLe = null, int khoangCachTruoc = 0, int khoangCachSau = 60, bool inNghieng = false)
        {
            var paragraphProperties = new ParagraphProperties(
                new SpacingBetweenLines
                {
                    Before = khoangCachTruoc.ToString(),
                    After = khoangCachSau.ToString(),
                    Line = "240",
                    LineRule = LineSpacingRuleValues.Auto
                },
                new Justification
                {
                    Val = canLe ?? JustificationValues.Left
                }
            );

            return new Paragraph(paragraphProperties, TaoRunWord(noiDung, inDam, coChu, mauChu, inNghieng));
        }

        private static Paragraph TaoThongTinWord(string nhan, string giaTri)
        {
            return new Paragraph(
                new ParagraphProperties(
                    new SpacingBetweenLines
                    {
                        After = "45",
                        Line = "240",
                        LineRule = LineSpacingRuleValues.Auto
                    }
                ),
                TaoRunWord(nhan, true),
                TaoRunWord(giaTri)
            );
        }

        private static Paragraph TaoTieuDeMucWord(string tieuDe)
        {
            var paragraph = TaoDoanVanWord(tieuDe, true, 12, MauXanhDam, JustificationValues.Left, 200, 100);

            paragraph.ParagraphProperties?.PrependChild(new KeepNext());

            return paragraph;
        }

        // ==================================================
        // 17. WORD - TẠO BẢNG
        // ==================================================
        private static Table TaoBangWord(int[] doRongCot, bool coVien = true)
        {
            var table = new Table();
            var kieuVien = coVien ? BorderValues.Single : BorderValues.Nil;

            var tableProperties = new TableProperties(
                new TableWidth
                {
                    Type = TableWidthUnitValues.Dxa,
                    Width = doRongCot.Sum().ToString()
                },
                new TableJustification
                {
                    Val = TableRowAlignmentValues.Center
                },
                new TableBorders(
                    new TopBorder { Val = kieuVien, Size = 4U, Color = MauVien },
                    new LeftBorder { Val = kieuVien, Size = 4U, Color = MauVien },
                    new BottomBorder { Val = kieuVien, Size = 4U, Color = MauVien },
                    new RightBorder { Val = kieuVien, Size = 4U, Color = MauVien },
                    new InsideHorizontalBorder { Val = kieuVien, Size = 4U, Color = MauVien },
                    new InsideVerticalBorder { Val = kieuVien, Size = 4U, Color = MauVien }
                ),
                new TableLayout
                {
                    Type = TableLayoutValues.Fixed
                },
                new TableCellMarginDefault(
                    new TopMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                    new TableCellLeftMargin { Width = 65, Type = TableWidthValues.Dxa },
                    new BottomMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                    new TableCellRightMargin { Width = 65, Type = TableWidthValues.Dxa }
                )
            );

            table.Append(tableProperties);

            var grid = new TableGrid();

            foreach (var doRong in doRongCot)
                grid.Append(new GridColumn { Width = doRong.ToString() });

            table.Append(grid);

            return table;
        }

        private static TableCell TaoOExcelWord(string noiDung, int doRong, bool inDam = false, int coChu = 10, string mauNen = "FFFFFF", string mauChu = "000000", JustificationValues? canLe = null)
        {
            var cellProperties = new TableCellProperties(
                new TableCellWidth
                {
                    Type = TableWidthUnitValues.Dxa,
                    Width = doRong.ToString()
                },
                new Shading
                {
                    Val = ShadingPatternValues.Clear,
                    Color = "auto",
                    Fill = mauNen
                },
                new TableCellVerticalAlignment
                {
                    Val = TableVerticalAlignmentValues.Center
                }
            );

            return new TableCell(
                cellProperties,
                TaoDoanVanWord(noiDung, inDam, coChu, mauChu, canLe ?? JustificationValues.Left, 0, 0)
            );
        }

        private static TableRow TaoDongWord(string[] duLieu, int[] doRongCot, bool inDam = false, bool laTieuDe = false, string mauNen = "FFFFFF", int coChu = 10)
        {
            var row = new TableRow();
            var rowProperties = new TableRowProperties(new CantSplit());

            // Lặp lại tiêu đề bảng khi chuyển sang trang mới
            if (laTieuDe)
                rowProperties.Append(new TableHeader());

            row.Append(rowProperties);

            for (var i = 0; i < duLieu.Length; i++)
            {
                var canLe = laTieuDe
                    ? JustificationValues.Center
                    : i == 0 ? JustificationValues.Left : JustificationValues.Right;

                var mauChu = inDam ? MauXanhDam : "000000";

                row.Append(TaoOExcelWord(duLieu[i], doRongCot[i], inDam, coChu, mauNen, mauChu, canLe));
            }

            return row;
        }

        private static TableRow TaoDongTrongWord(string noiDung, int[] doRongCot)
        {
            var cell = TaoOExcelWord(noiDung, doRongCot.Sum(), false, 10, "FFFFFF", "666666", JustificationValues.Center);

            cell.TableCellProperties?.AddChild(new GridSpan { Val = doRongCot.Length }, true);

            return new TableRow(
                new TableRowProperties(new CantSplit()),
                cell
            );
        }

        // ==================================================
        // 18. WORD - NHÓM TỔNG HỢP DOANH THU
        // ==================================================
        private static void ThemNhomTongHopWord(Table table, string tenNhom, (string ChiTieu, string GiaTri)[] danhSach, int[] doRongCot, string mauNen, string mauChu)
        {
            for (var i = 0; i < danhSach.Length; i++)
            {
                var row = new TableRow(new TableRowProperties(new CantSplit()));

                // 18.1. Gộp ô nhóm thống kê theo chiều dọc
                var cellNhom = TaoOExcelWord(
                    i == 0 ? tenNhom : "",
                    doRongCot[0],
                    true,
                    10,
                    mauNen,
                    mauChu,
                    JustificationValues.Center
                );

                cellNhom.TableCellProperties?.AddChild(new VerticalMerge
                {
                    Val = i == 0 ? MergedCellValues.Restart : MergedCellValues.Continue
                }, true);

                row.Append(cellNhom);

                // 18.2. Tên chỉ tiêu
                row.Append(TaoOExcelWord(
                    danhSach[i].ChiTieu,
                    doRongCot[1],
                    i == 0,
                    10,
                    i == 0 ? "F4F8F5" : "FFFFFF",
                    "000000",
                    JustificationValues.Left
                ));

                // 18.3. Giá trị chỉ tiêu
                row.Append(TaoOExcelWord(
                    danhSach[i].GiaTri,
                    doRongCot[2],
                    i == 0,
                    10,
                    i == 0 ? "F4F8F5" : "FFFFFF",
                    i == 0 ? mauChu : "000000",
                    JustificationValues.Right
                ));

                table.Append(row);
            }
        }

        // ==================================================
        // 19. WORD - DÒNG THỐNG KÊ CHI TIẾT
        // ==================================================
        private static TableRow TaoDongChiTietWord(ChiTietThongKeDoanhThuDTO chiTiet, int[] doRongCot, bool laTongCong, string mauNen)
        {
            string[] duLieu =
            [
                laTongCong ? "TỔNG CỘNG" : chiTiet.KyThongKe,
                DinhDangSo(chiTiet.SoDonHang),
                DinhDangTien(chiTiet.TienBanHang),
                DinhDangTien(chiTiet.TienTraHang),
                DinhDangTien(chiTiet.DoanhThuTruocThue),
                DinhDangTien(chiTiet.TienThue),
                DinhDangTien(chiTiet.DoanhThuThuan)
            ];

            var row = new TableRow(new TableRowProperties(new CantSplit()));

            for (var i = 0; i < duLieu.Length; i++)
            {
                var canLe = i <= 1 ? JustificationValues.Center : JustificationValues.Right;
                var mauChu = laTongCong ? MauXanhDam : "000000";

                row.Append(TaoOExcelWord(
                    duLieu[i],
                    doRongCot[i],
                    laTongCong,
                    9,
                    mauNen,
                    mauChu,
                    canLe
                ));
            }

            return row;
        }

        // ==================================================
        // 20. WORD - KHU VỰC CHỮ KÝ
        // ==================================================
        private static Table TaoBangChuKyWord(ThongKeDoanhThuDTO baoCao)
        {
            int[] doRongCot = [4750, 4750];
            var table = TaoBangWord(doRongCot, false);

            var row = new TableRow(new TableRowProperties(new CantSplit()));

            var cellNguoiLap = new TableCell(
                new TableCellProperties(
                    new TableCellWidth
                    {
                        Type = TableWidthUnitValues.Dxa,
                        Width = "4750"
                    },
                    new TableCellVerticalAlignment
                    {
                        Val = TableVerticalAlignmentValues.Top
                    }
                ),
                TaoDoanVanWord("", false, 11, "000000", JustificationValues.Center, 200, 100),
                TaoDoanVanWord("NGƯỜI LẬP BÁO CÁO", true, 11, "000000", JustificationValues.Center),
                TaoDoanVanWord("(Ký, ghi rõ họ tên)", false, 10, "000000", JustificationValues.Center, 0, 900, true),
                TaoDoanVanWord(baoCao.NguoiLapBaoCao, true, 11, "000000", JustificationValues.Center)
            );

            var cellNguoiDuyet = new TableCell(
                new TableCellProperties(
                    new TableCellWidth
                    {
                        Type = TableWidthUnitValues.Dxa,
                        Width = "4750"
                    },
                    new TableCellVerticalAlignment
                    {
                        Val = TableVerticalAlignmentValues.Top
                    }
                ),
                TaoDoanVanWord(
                    $"Ngày {baoCao.ThoiGianThongKe.Day} tháng {baoCao.ThoiGianThongKe.Month} năm {baoCao.ThoiGianThongKe.Year}",
                    false, 10, "000000", JustificationValues.Center, 200, 100, true
                ),
                TaoDoanVanWord("NGƯỜI PHÊ DUYỆT", true, 11, "000000", JustificationValues.Center),
                TaoDoanVanWord("(Ký, ghi rõ họ tên)", false, 10, "000000", JustificationValues.Center, 0, 900, true),
                TaoDoanVanWord("", false, 11, "000000", JustificationValues.Center)
            );

            row.Append(cellNguoiLap, cellNguoiDuyet);
            table.Append(row);

            return table;
        }

        // ==================================================
        // 21. WORD - FOOTER VÀ SỐ TRANG TỰ ĐỘNG
        // ==================================================
        private static Footer TaoFooterWord()
        {
            var paragraph = new Paragraph(
                new ParagraphProperties(
                    new Justification { Val = JustificationValues.Center },
                    new SpacingBetweenLines { After = "0" }
                )
            );

            paragraph.Append(TaoRunWord("MiniMart Back Office | Trang ", false, 9, "666666"));

            // Số trang hiện tại
            paragraph.Append(TaoTruongWord("PAGE"));

            paragraph.Append(TaoRunWord(" / ", false, 9, "666666"));

            // Tổng số trang
            paragraph.Append(TaoTruongWord("NUMPAGES"));

            return new Footer(paragraph);
        }

        private static SimpleField TaoTruongWord(string lenh)
        {
            var field = new SimpleField
            {
                Instruction = $" {lenh} ",
                Dirty = true
            };

            field.Append(TaoRunWord("1", false, 9, "666666"));

            return field;
        }
    }
}