using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers
{
    public class DanhMucController(MiniMartDbContext context) : Controller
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
        // 2. INDEX - DANH SÁCH DANH MỤC
        // ==========================================================
        public async Task<IActionResult> Index()
        {
            if (!CoQuyen("WEB_HH_DANHMUC"))
                return ChanDirectLink();

            // Nạp danh sách danh mục kèm sản phẩm để đếm số lượng.
            var danhMucs = await context.DanhMucs
                .Include(dm => dm.SanPhams)
                .ToListAsync();

            return View(danhMucs);
        }

        // ==========================================================
        // 3. CREATE - THÊM MỚI DANH MỤC
        // ==========================================================
        // 3.1. Hiển thị trang thêm mới (GET).
        [HttpGet]
        public IActionResult Create()
        {
            if (!CoQuyen("WEB_HH_DANHMUC") || !CoQuyen("WEB_HH_DM_THEM"))
                return ChanDirectLink();

            return View();
        }

        // 3.2. Xử lý thêm mới (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(DanhMuc danhMuc)
        {
            if (!CoQuyen("WEB_HH_DANHMUC") || !CoQuyen("WEB_HH_DM_THEM"))
                return ChanDirectLink();

            // Kiểm tra mã danh mục đã tồn tại.
            if (await context.DanhMucs.AnyAsync(d => d.MaDM == danhMuc.MaDM))
            {
                ModelState.AddModelError("MaDM", "Mã danh mục này đã tồn tại trên hệ thống!");
            }

            if (ModelState.IsValid)
            {
                context.DanhMucs.Add(danhMuc);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Thêm mới danh mục thành công!";

                return RedirectToAction(nameof(Index));
            }

            return View(danhMuc);
        }

        // ==========================================================
        // 4. EDIT - XEM VÀ CẬP NHẬT DANH MỤC
        // ==========================================================
        // 4.1. Hiển thị thông tin danh mục (GET).
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!CoQuyen("WEB_HH_DANHMUC") || !CoQuyen("WEB_HH_DM_XEM"))
                return ChanDirectLink();

            if (string.IsNullOrEmpty(id))
                return NotFound();

            var danhMuc = await context.DanhMucs.FindAsync(id);

            if (danhMuc == null)
                return NotFound();

            // Nạp danh sách sản phẩm kèm thông tin thuế.
            ViewBag.DanhSachSanPham = await context.SanPhams
                .Where(sp => sp.MaDM == id)
                .Include(sp => sp.ThueNavigation)
                .ToListAsync();

            return View(danhMuc);
        }

        // 4.2. Xử lý cập nhật thông tin (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, DanhMuc danhMuc)
        {
            if (!CoQuyen("WEB_HH_DANHMUC") || !CoQuyen("WEB_HH_DM_XEM") || !CoQuyen("WEB_HH_DM_SUA"))
                return ChanDirectLink();

            if (id != danhMuc.MaDM)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    context.Update(danhMuc);
                    await context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Cập nhật thông tin danh mục thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await context.DanhMucs.AnyAsync(e => e.MaDM == danhMuc.MaDM))
                        return NotFound();

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            // Nạp lại danh sách sản phẩm khi validation thất bại.
            ViewBag.DanhSachSanPham = await context.SanPhams
                .Where(sp => sp.MaDM == id)
                .Include(sp => sp.ThueNavigation)
                .ToListAsync();

            return View(danhMuc);
        }

        // ==========================================================
        // 5. DELETE - XÓA DANH MỤC
        // ==========================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!CoQuyen("WEB_HH_DANHMUC") || !CoQuyen("WEB_HH_DM_XOA"))
                return ChanDirectLink();

            var danhMuc = await context.DanhMucs.FindAsync(id);

            if (danhMuc != null)
            {
                // Không cho phép xóa danh mục đang chứa sản phẩm.
                bool coSanPham = await context.SanPhams.AnyAsync(sp => sp.MaDM == id);

                if (coSanPham)
                {
                    TempData["ErrorMessage"] = "Không thể xóa danh mục đang chứa sản phẩm!";
                    return RedirectToAction(nameof(Index));
                }

                context.DanhMucs.Remove(danhMuc);
                await context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Xóa danh mục thành công!";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}