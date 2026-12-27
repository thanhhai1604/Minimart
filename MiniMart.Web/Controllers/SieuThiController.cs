using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers
{
    public class SieuThiController(MiniMartDbContext context) : Controller
    {
        // ==========================================================
        // 1. KIỂM TRA PHÂN QUYỀN
        // ==========================================================
        private bool CoQuyen(string maPQ)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return false;

            var danhSachQuyen = HttpContext.Session.GetObjectFromJson<List<string>>("UserPermissions");

            return danhSachQuyen != null
                && danhSachQuyen.Contains("WEB")
                && danhSachQuyen.Contains(maPQ);
        }

        // Chặn truy cập trực tiếp khi chưa đăng nhập hoặc không có quyền.
        private IActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            return RedirectToAction("Profile", "Account");
        }

        // ==========================================================
        // 2. INDEX - DANH SÁCH SIÊU THỊ
        // ==========================================================
        public async Task<IActionResult> Index()
        {
            if (!CoQuyen("WEB_QL_SIEUTHI"))
                return ChanDirectLink();

            var listSieuThi = await context.SieuThis.ToListAsync();

            return View(listSieuThi);
        }

        // ==========================================================
        // 3. CREATE - THÊM MỚI SIÊU THỊ
        // ==========================================================
        // 3.1. Hiển thị trang thêm mới (GET).
        [HttpGet]
        public IActionResult Create()
        {
            if (!CoQuyen("WEB_QL_SIEUTHI") || !CoQuyen("WEB_QL_ST_THEM"))
                return ChanDirectLink();

            return View();
        }

        // 3.2. Xử lý thêm mới (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SieuThi sieuThi)
        {
            if (!CoQuyen("WEB_QL_SIEUTHI") || !CoQuyen("WEB_QL_ST_THEM"))
                return ChanDirectLink();

            // Kiểm tra mã siêu thị đã tồn tại.
            if (await context.SieuThis.AnyAsync(s => s.MaST == sieuThi.MaST))
            {
                ModelState.AddModelError("MaST", "Mã siêu thị này đã tồn tại trên hệ thống!");
            }

            if (ModelState.IsValid)
            {
                context.SieuThis.Add(sieuThi);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Thêm mới siêu thị thành công!";

                return RedirectToAction(nameof(Index));
            }

            return View(sieuThi);
        }

        // ==========================================================
        // 4. EDIT - XEM VÀ CẬP NHẬT SIÊU THỊ
        // ==========================================================
        // 4.1. Hiển thị thông tin siêu thị (GET).
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!CoQuyen("WEB_QL_SIEUTHI") || !CoQuyen("WEB_QL_ST_XEM"))
                return ChanDirectLink();

            if (string.IsNullOrEmpty(id))
                return NotFound();

            var sieuThi = await context.SieuThis.FindAsync(id);

            if (sieuThi == null)
                return NotFound();

            return View(sieuThi);
        }

        // 4.2. Xử lý cập nhật thông tin (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, SieuThi sieuThi)
        {
            if (!CoQuyen("WEB_QL_SIEUTHI") || !CoQuyen("WEB_QL_ST_XEM") || !CoQuyen("WEB_QL_ST_SUA"))
                return ChanDirectLink();

            if (id != sieuThi.MaST)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    context.Update(sieuThi);
                    await context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Cập nhật thông tin siêu thị thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await context.SieuThis.AnyAsync(e => e.MaST == sieuThi.MaST))
                        return NotFound();

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            return View(sieuThi);
        }

        // ==========================================================
        // 5. DELETE - XÓA SIÊU THỊ
        // ==========================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!CoQuyen("WEB_QL_SIEUTHI") || !CoQuyen("WEB_QL_ST_XOA"))
                return ChanDirectLink();

            var sieuThi = await context.SieuThis.FindAsync(id);

            if (sieuThi != null)
            {
                context.SieuThis.Remove(sieuThi);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Xóa siêu thị thành công!";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}