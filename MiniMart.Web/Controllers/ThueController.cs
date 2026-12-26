using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers
{
    public class ThueController(MiniMartDbContext context) : Controller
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
        // 2. INDEX - DANH SÁCH THUẾ
        // ==========================================================
        public async Task<IActionResult> Index()
        {
            if (!CoQuyen("WEB_HH_THUE"))
                return ChanDirectLink();

            var listThue = await context.Thues.ToListAsync();

            return View(listThue);
        }

        // ==========================================================
        // 3. CREATE - THÊM MỚI THUẾ
        // ==========================================================
        // 3.1. Hiển thị trang thêm mới (GET).
        [HttpGet]
        public IActionResult Create()
        {
            if (!CoQuyen("WEB_HH_THUE") || !CoQuyen("WEB_HH_THUE_THEM"))
                return ChanDirectLink();

            return View();
        }

        // 3.2. Xử lý thêm mới (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Thue thue)
        {
            if (!CoQuyen("WEB_HH_THUE") || !CoQuyen("WEB_HH_THUE_THEM"))
                return ChanDirectLink();

            // Kiểm tra mã thuế đã tồn tại.
            if (await context.Thues.AnyAsync(t => t.MaThue == thue.MaThue))
            {
                ModelState.AddModelError("MaThue", "Mã thuế này đã tồn tại trên hệ thống!");
                return View(thue);
            }

            if (ModelState.IsValid)
            {
                context.Thues.Add(thue);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Thêm mới mức thuế thành công!";

                return RedirectToAction(nameof(Index));
            }

            return View(thue);
        }

        // ==========================================================
        // 4. EDIT - XEM VÀ CẬP NHẬT THUẾ
        // ==========================================================
        // 4.1. Hiển thị thông tin thuế (GET).
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!CoQuyen("WEB_HH_THUE") || !CoQuyen("WEB_HH_THUE_XEM"))
                return ChanDirectLink();

            if (string.IsNullOrEmpty(id))
                return NotFound();

            var thue = await context.Thues.FindAsync(id);

            if (thue == null)
                return NotFound();

            return View(thue);
        }

        // 4.2. Xử lý cập nhật thông tin (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Thue thue)
        {
            if (!CoQuyen("WEB_HH_THUE") || !CoQuyen("WEB_HH_THUE_XEM") || !CoQuyen("WEB_HH_THUE_SUA"))
                return ChanDirectLink();

            if (id != thue.MaThue)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    context.Update(thue);
                    await context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Cập nhật thông tin thuế thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await context.Thues.AnyAsync(e => e.MaThue == thue.MaThue))
                        return NotFound();

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            return View(thue);
        }

        // ==========================================================
        // 5. DELETE - XÓA THUẾ
        // ==========================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!CoQuyen("WEB_HH_THUE") || !CoQuyen("WEB_HH_THUE_XOA"))
                return ChanDirectLink();

            var thue = await context.Thues.FindAsync(id);

            if (thue != null)
            {
                context.Thues.Remove(thue);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Xóa mức thuế thành công!";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}