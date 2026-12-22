# Kế hoạch & báo cáo gộp `origin/dev` vào `feature/react-ui-api-wiring`

Ngày thực hiện: 2026-12-22  
Worktree: `C:\Users\VIET\source\repos\MiniMart-merge`  
Nhánh backup: `backup/react-ui-api-wiring-before-dev-merge`  
Merge-base (`git merge-base origin/dev HEAD`): `a93b5e2d40e948f1a91d81b754c911ac7eb399bc`  
Nguyên tắc gộp: **Bản cuối cùng là của `feature/react-ui-api-wiring`** — toàn bộ file nhóm A (hai bên cùng sửa) ép về `HEAD` của nhánh này; file nhóm B (chỉ `dev` sửa/thêm) giữ bản `dev`, trừ các file gây lỗi/mâu thuẫn trực tiếp (ghi rõ bên dưới).

---

## 1. Nhóm A – File hai bên CÙNG sửa kể từ merge-base (12 file → ép về bản nhánh)

| # | File | Commit / tác giả trên `origin/dev` | Xử lý |
|---|------|-----------------------------------|-------|
| 1 | `backend/src/OrderService/OrderService.csproj` | `f345cfa` Miriki (*Remove tracked build and log artifacts*) | Giữ bản nhánh |
| 2 | `backend/src/ProductService/Controllers/CategoriesController.cs` | `1ef8aaf` Miriki, `58fb896` NaraMiriki | Giữ bản nhánh (`ProductDbContext`) |
| 3 | `backend/src/ProductService/Controllers/ProductsController.cs` | `1ef8aaf` Miriki, `58fb896` NaraMiriki | Giữ bản nhánh (`ProductDbContext`, có `by-ids`) |
| 4 | `backend/src/ProductService/Program.cs` | `6f343a2` NaraMiriki (*Fix product MySQL data and image display*) | Giữ bản nhánh |
| 5 | `frontend/public/products/placeholder.svg` | `6f343a2` NaraMiriki | Giữ bản nhánh |
| 6 | `frontend/src/app/core/services/cart.service.ts` | `58fb896` NaraMiriki | Giữ bản nhánh |
| 7 | `frontend/src/app/core/services/category.service.ts` | `58fb896` NaraMiriki | Giữ bản nhánh |
| 8 | `frontend/src/app/core/services/product.service.ts` | `6f343a2`, `58fb896` NaraMiriki | Giữ bản nhánh |
| 9 | `frontend/src/app/core/services/supplier.service.ts` | `58fb896` NaraMiriki | Giữ bản nhánh |
| 10 | `frontend/src/app/features/products/product-list/product-list.component.html` | `6f343a2`, `1ce63cf`, `58fb896` NaraMiriki | Giữ bản nhánh |
| 11 | `frontend/src/app/features/products/product-list/product-list.component.scss` | `1ce63cf`, `58fb896` NaraMiriki | Giữ bản nhánh |
| 12 | `frontend/src/app/features/products/product-list/product-list.component.ts` | `6f343a2`, `58fb896` NaraMiriki | Giữ bản nhánh |

---

## 2. Nhóm B – File CHỈ `origin/dev` sửa/thêm kể từ merge-base (14 file)

| # | File | Tác động | Xử lý |
|---|------|----------|-------|
| 1 | `backend/src/AuthService/AuthService.csproj` | Thêm package `MySqlConnector 2.6.1` | Giữ bản `dev` |
| 2 | `backend/src/PromotionService/PromotionService.csproj` | Thêm package `MySqlConnector 2.6.1` | Giữ bản `dev` |
| 3 | `backend/src/ProductService/appsettings.json` | Đổi `Password=;` thành `Password=123456;` (giữ nguyên cấu hình chung của nhánh `dev`) | **Giữ bản `origin/dev`** (`Password=123456;`) |
| 4 | `backend/src/ProductService/Controllers/SuppliersController.cs` | Refactor sang inject `ISupplierService`, nhưng `Program.cs` của nhánh không đăng ký `ISupplierService` → lỗi DI runtime | **Trả về merge-base** (`ProductDbContext`) để khớp DI hiện tại |
| 5 | `backend/src/ProductService/Data/ProductDbContext.cs` | Thêm `entity.Property(e => e.ImageUrl).HasColumnType("longtext")` | Giữ bản `dev` |
| 6 | `backend/src/ProductService/Services/CategoryService.cs` | Lớp service mới của refactor PR #6 (không được controller dùng) | Giữ bản `dev` |
| 7 | `backend/src/ProductService/Services/ICategoryService.cs` | Interface mới của refactor PR #6 | Giữ bản `dev` |
| 8 | `backend/src/ProductService/Services/IProductService.cs` | Interface mới của refactor PR #6 | Giữ bản `dev` |
| 9 | `backend/src/ProductService/Services/ISupplierService.cs` | Interface mới của refactor PR #6 | Giữ bản `dev` |
| 10 | `backend/src/ProductService/Services/ProductBusinessService.cs` | Lớp service mới của refactor PR #6 | Giữ bản `dev` |
| 11 | `backend/src/ProductService/Services/SupplierService.cs` | Lớp service mới của refactor PR #6 | Giữ bản `dev` |
| 12 | `frontend/angular.json` | Thêm `cli.analytics` GUID | Giữ bản `dev` |
| 13 | `frontend/package-lock.json` | Cập nhật lockfile | Giữ bản `dev` |
| 14 | `frontend/tsconfig.app.json` | Thêm `"rootDir": "./src"` | Giữ bản `dev` |

> **Lưu ý về Ocelot:** Không có file `ocelot.json` / `ocelot.Docker.json` nào nằm trong nhóm A hoặc nhóm B → cấu hình Ocelot không thay đổi so với trước khi merge.

---

## 3. So sánh `ProductsController.cs`: bản `origin/dev` (Miriki, `1ef8aaf`) vs bản nhánh (`HEAD`)

| Endpoint | `origin/dev` (`IProductService`) | Nhánh `feature/react-ui-api-wiring` (`ProductDbContext`) | Consumer |
|----------|----------------------------------|----------------------------------------------------------|----------|
| `GET /api/products` | Có (`PagedResponse<ProductDto>`) | Có (`PagedResponse<ProductDto>`) | Frontend, ApiGateway |
| `GET /api/products/by-ids?ids=...` | **KHÔNG có** | **Có** (`ApiResponse<List<ProductDto>>`) | `ReportService` (`ReportAnalyticsService.cs:404`), `ReportService.Tests` |
| `GET /api/products/categories` | Có (`List<CategoryDto>`) | Có (`List<CategoryDto>`) | Frontend |
| `GET /api/products/{id:int}` | Có (`ApiResponse<ProductDto>`) | Có (`ApiResponse<ProductDto>`) | Frontend, OrderService, InventoryService |
| `GET /api/products/barcode/{barcode}` | Có (`ApiResponse<ProductDto>`) | Có (`ApiResponse<ProductDto>`) | Frontend POS |
| `POST /api/products` | Có (`ApiResponse<ProductDto>`) | Có (`ApiResponse<ProductDto>`) | Frontend Admin |
| `PUT /api/products/{id:int}` | Có (`ApiResponse<ProductDto>`) | Có (`ApiResponse<ProductDto>`) | Frontend Admin |
| `PATCH /api/products/{id:int}/status` | Có (`ApiResponse<bool>`) | Có (`ApiResponse<bool>`) | Frontend Admin |
| `DELETE /api/products/{id:int}` | Có (`ApiResponse<bool>`) | Có (`ApiResponse<bool>`) | Frontend Admin |

**Kết luận đối chiếu:**
- **Không có endpoint nào tồn tại ở bản `dev` mà bản nhánh thiếu.**
- Ngược lại, bản nhánh có thêm `GET /api/products/by-ids` đang được `ReportService` và `ReportService.Tests` gọi trực tiếp.
- Việc giữ bản nhánh **hoàn tác** refactor `IProductService` ở `ProductsController.cs` (PR #6 của Miriki). Các file `IProductService`, `ProductBusinessService`, `ICategoryService`, `CategoryService`, `ISupplierService`, `SupplierService` vẫn được giữ trong source từ `dev` nhưng không được controller gọi tới.
