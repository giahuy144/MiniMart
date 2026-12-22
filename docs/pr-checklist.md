# Checklist trước khi tạo PR (`feature/react-ui-api-wiring` → `dev`)

Ngày cập nhật: 2026-12-22  
Worktree: `C:\Users\VIET\source\repos\MiniMart-merge`  
Trạng thái tổng thể: **ĐẠT TOÀN BỘ KIỂM TRA — SẴN SÀNG PUSH VÀ TẠO PR (CHƯA PUSH)**

---

## 1. Merge `origin/dev` & các commit sau merge
- Backup: `backup/react-ui-api-wiring-before-dev-merge`
- Merge commit: `ae6d5dd` — *"merge: gộp origin/dev vào feature/react-ui-api-wiring, giữ bản của nhánh cho các file cùng sửa"*
- Nhóm A (12 file cùng sửa): ép về `HEAD` của nhánh (`git diff HEAD -- <12 file>` rỗng).
- Nhóm B (14 file chỉ `dev` sửa/thêm): giữ bản `dev`, gồm `appsettings.json` (`15d71b2`, giữ nguyên `Password=123456;` của `origin/dev`). Riêng `SuppliersController.cs` giữ `ProductDbContext` khớp DI của `Program.cs` và đã bổ sung validate tên trống (`97386b2`).

## 2. Build & Unit Test
- `dotnet build backend/MiniMart.sln`: **PASS (0 Error, 0 Warning)**
- `dotnet test backend/MiniMart.sln --no-build`: **PASS (57/57)** (`CustomerService.Tests` 27/27, `ReportService.Tests` 16/16, `ProductService.Tests` 6/6, `OrderService.Tests` 5/5, `InventoryService.Tests` 2/2, `PromotionService.Tests` 1/1)
- `npx ng build --configuration production`: **PASS (0 Error, 0 Warning, Initial `415.39 kB`)**
- `npx ng test --watch=false`: **PASS (15/15 test files, 90/90 tests)**

## 3. Kiểm tra live 8 service (cổng 5000–5007)
- MySQL cổng `3306`: mở; cổng `5000–5007` & `4200`: trống trước khi chạy.
- `ProductService` chạy với `$env:ConnectionStrings__DefaultConnection` mật khẩu rỗng (không sửa file `appsettings.json`).
- **Tất cả 8 service khởi động PASS**, stderr `0` byte, không có lỗi từ `ImageUrl longtext` hay `MySqlConnector 2.6.1`.
- API qua Gateway:
  - Guest `GET /api/products` (5 SP, `imageUrl` đầy đủ), `/{id}`, `/barcode/{barcode}`, `/categories`, `/products/categories`: **PASS**.
  - `GET /api/products/by-ids?ids=1,2`: **401** (no key), **200** (có `X-Internal-Key`).
  - `GET /api/reports/best-selling`, `/api/reports/inventory` (Admin): **200 PASS**.
  - Đăng nhập 4 tài khoản demo (`admin`, `cashier`, `stock`, `customer`): **4/4 PASS**.
  - `POST /api/suppliers` (rỗng/khoảng trắng → **400** `"Tên nhà cung cấp không được để trống."`; hợp lệ → **200** đã Trim): **PASS**.
  - CRUD sản phẩm Admin (`POST`/`PUT`/`DELETE`): **201 / 200 / 200 PASS** (đã dọn `id=6`).
  - Đặt & huỷ đơn Cashier (`POST /api/orders` + `POST /api/orders/{id}/cancel`): **200 / 200 PASS** (điểm `35→37→35`, chi tiêu `350000→370000→350000`, tồn p1 `44→42→44`).
  - Đăng ký Customer mới có SĐT (`mergetest_682117@example.com`, `0912682117`): **201 PASS**, `/api/customers/me` **200** (`id=10`), đã vô hiệu hoá.

## 4. Kiểm tra UI (`cdp-check.mjs`, `demoMode = false`)
- Đã chụp 7 ảnh (`docs/ui-parity/angular-after-dev-merge-*.png`), tất cả `overflowX: false`, không khác giao diện trước merge:
  - `customer-products`, `guest-products`, `guest-cart`, `admin-products`, `pos`, `inventory`, `profile`.

## 5. Dọn dẹp & dữ liệu thử không dọn được
- Đã tắt sạch 8 service backend và `ng serve`.
- Không dọn được qua API (không sửa DB trực tiếp):
  - Nhà cung cấp `id=5` (`"NCC Kiem Thu Merge"`, chưa có endpoint `DELETE /api/suppliers/{id}`).
  - Tài khoản Auth `mergetest_682117@example.com` (hồ sơ Customer `#10` đã vô hiệu hoá).
  - Đơn hàng thử `ORD-20261222033800-FCA902` (đã huỷ và hoàn tài nguyên).

## 6. Trạng thái push & PR
- GitHub CLI (`gh`): chưa cài.
- **Sẵn sàng push** — bạn tự chạy `git push` và mở PR tại:
  `https://github.com/giahuy144/MiniMart/compare/dev...feature/react-ui-api-wiring?expand=1`
