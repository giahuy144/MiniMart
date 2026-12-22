# PR: Port giao diện React cho Admin/Thu ngân/Thủ kho, nối API thật, trang Hồ sơ, khách xem sản phẩm khi chưa đăng nhập (`feature/react-ui-api-wiring` → `dev`)

## Lưu ý cho reviewer (ĐỌC TRƯỚC)
- **Nguyên tắc merge `origin/dev` vào `feature/react-ui-api-wiring`:** PR đã merge `origin/dev` (commit merge `ae6d5dd`) theo nguyên tắc **bản của nhánh `feature/react-ui-api-wiring` thắng ở tất cả các file hai bên cùng sửa (nhóm A)**. Chi tiết đối chiếu đầy đủ: [`docs/dev-merge-plan.md`](dev-merge-plan.md).
- **Hệ quả trực tiếp đối với refactor PR #6 của Miriki (`IProductService`):**
  - `backend/src/ProductService/Controllers/ProductsController.cs` giữ bản dùng `ProductDbContext` (có thêm endpoint `GET /api/products/by-ids` đang được `ReportService` và `ReportService.Tests` gọi trực tiếp — bản `dev` không có endpoint này).
  - `backend/src/ProductService/Controllers/CategoriesController.cs` giữ bản nhánh (`ProductDbContext`).
  - `backend/src/ProductService/Controllers/SuppliersController.cs` (nhóm B) được trả về bản merge-base (`ProductDbContext`) để khớp với `Program.cs` của nhánh (không đăng ký `ISupplierService`).
  - `backend/src/ProductService/appsettings.json` (nhóm B) **giữ nguyên bản `origin/dev`** (`Password=123456;`), không đổi mật khẩu dùng chung.
  - Các file service mới từ PR #6 (`IProductService.cs`, `ProductBusinessService.cs`, `ICategoryService.cs`, `CategoryService.cs`, `ISupplierService.cs`, `SupplierService.cs`) vẫn còn trong source từ `dev` nhưng hiện **không được controller dùng tới**.
- **Danh sách đầy đủ 12 file nhóm A đã ép về bản của nhánh:**
  1. `backend/src/OrderService/OrderService.csproj`
  2. `backend/src/ProductService/Controllers/CategoriesController.cs`
  3. `backend/src/ProductService/Controllers/ProductsController.cs`
  4. `backend/src/ProductService/Program.cs`
  5. `frontend/public/products/placeholder.svg`
  6. `frontend/src/app/core/services/cart.service.ts`
  7. `frontend/src/app/core/services/category.service.ts`
  8. `frontend/src/app/core/services/product.service.ts`
  9. `frontend/src/app/core/services/supplier.service.ts`
  10. `frontend/src/app/features/products/product-list/product-list.component.html`
  11. `frontend/src/app/features/products/product-list/product-list.component.scss`
  12. `frontend/src/app/features/products/product-list/product-list.component.ts`
- **Các commit PR này kéo theo mà `dev` chưa có:**
  - `origin/feat/order-service`: **5 commit**
  - `origin/feat/inventory-promotion`: **1 commit**
  - `origin/feature/customer-portal`: **2 commit**
  - *(Tổng trước merge: 59 commit; nhánh `feature/product-api-integration` đã vào `dev` qua PR #6).*
- **Không có PR trùng nào được kiểm tra tự động** do máy chưa cài GitHub CLI (`gh`) — reviewer/chủ repo vui lòng kiểm tra thủ công các PR đang mở vào `dev`.

---

## 1. Mục tiêu
- Đồng bộ giao diện **3 role nội bộ (`Admin`, `Cashier`, `Stockkeeper`)** từ bản tham khảo `frontend-react` sang Angular 21 với 4 theme (`forest` mặc định, `terracotta`, `teal`, `olive`), giữ nguyên giao diện và luồng `Customer` / guest hiện có.
- Gộp 3 nhánh backend (`feat/order-service`, `feat/inventory-promotion`, `feature/product-api-integration`) và nối frontend với **API thật** qua API Gateway (`http://localhost:5000`).
- Bổ sung trang **Hồ sơ cá nhân (`/profile`)** cho cả 4 role được hỗ trợ.
- Cho phép **khách chưa đăng nhập** xem `/`, `/products` (danh mục thật) và `/cart`.

## 2. Thay đổi theo nhóm

### Giao diện & nền tảng frontend
- Design tokens, layout sidebar/header/footer 3 role và shared components (`app-icon`, `app-pack-illustration`, `app-badge`, `app-modal`, `app-toast`, `app-empty-state`, `app-loading`, `app-pagination`).
- Các màn hình đã port & đồng bộ: `/reports` (Tổng quan), `/pos` (POS), `/products` (Admin/Cashier), `/inventory` (Kho), `/back-orders` (Đơn hàng nội bộ, tách biệt với `/orders` của Customer), `/customers` (Khách hàng), `/promotions` (Khuyến mãi).

### Nối API thật (`environment.demoMode = false`)
- **Sản phẩm & Kho**: `ProductApiService`, `InventoryApiService`, `CatalogFacadeService` (ghép theo `productId` số, làm mới cache sau thanh toán/nhập kho).
- **Danh mục theo dữ liệu thật**: Customer `/products` lấy chip danh mục thật (`customerCategoryChips()`), ẩn danh mục rỗng, không gọi `/api/inventory/*`, chuẩn hoá so sánh không phân biệt hoa thường/dấu, fallback `"Chưa phân loại"`. Chi tiết: `docs/category-audit.md`.
- **Khách hàng**: `CustomerApiService` — `GET/POST/PUT /api/customers`, `PATCH /api/customers/{id}/status`, `GET /api/customers/by-phone/{phone}`, `GET /api/customers/{id}/orders`.
- **Khuyến mãi**: `PromotionApiService` — Admin CRUD, Cashier chỉ đọc và gọi `POST /api/promotions/calculate`.
- **Đơn hàng**: `OrderApiService` — POS thanh toán qua `POST /api/orders`, `/back-orders` (lọc, phân trang, xem chi tiết, in lại, hủy đơn có hoàn kho/điểm/mã), Dashboard `Đơn hàng gần đây` không fallback dữ liệu mẫu khi `demoMode=false`.
- **Hồ sơ cá nhân (`/profile`)**: `ProfileApiService` + `ProfileComponent` cho cả 4 role (`Admin`, `Cashier`, `Stockkeeper`, `Customer`).
- **Khách chưa đăng nhập (Guest Access)**: xem được `/`, `/products`, `/cart`; đặt hàng chuyển tới `/login?returnUrl=/cart`. Chi tiết: `docs/guest-access.md`.

### Backend & Xác thực
- **`CustomerService`**: bỏ cột `Version` để chạy trên DB dev cũ mà không sửa DB; cập nhật điểm nguyên tử bằng `ExecuteUpdateAsync` + kiểm tra idempotency trong transaction.
- **`AuthService` + `CustomerService`**: bắt buộc `PhoneNumber` (`^(\+84|0)[0-9]{8,10}$`) khi đăng ký; `AuthService` gọi nội bộ `POST /api/customers` bằng `X-Internal-Key` để tạo hồ sơ khách kèm SĐT, có bù trừ xoá `User` khi lỗi (kiểm tra `by-user` trước khi bù trừ nếu timeout).
- **Xử lý role chưa hỗ trợ ở frontend**: `PromotionManager` (`promo@gmail.com`) bị chặn sạch ở `/login`.

## 3. Ảnh hưởng tới service của người khác
- **`OrderService`, `ProductService`, `InventoryService`, `PromotionService`**: đã gộp code; dọn sạch file `bin/`/`obj/`/`logs/` khỏi git index.
- **`ApiGateway` (`ocelot.json`, `ocelot.Docker.json`)**: tách route `Promotion` (`GET`/calculate mở cho user đăng nhập; `POST/PUT/DELETE` yêu cầu `Admin,PromotionManager`); cập nhật route `/api/inventory/import-receipts`. (Merge `origin/dev` không chạm Ocelot.)
- **`AuthService`**: thêm cấu hình `Services:CustomerServiceUrl` (`http://localhost:5006`) và `InternalApi:Key`.
- **Gói `MySqlConnector 2.6.1`** được nhận từ `origin/dev` cho `AuthService.csproj` và `PromotionService.csproj`.

## 4. Thay đổi code chung của nhóm
- **`authInterceptor` & `AuthService.handleAuthError`**:
  - **401 Unauthorized**: đăng xuất, xoá phiên và chuyển `/login` (trên trang công khai giữ giỏ hàng).
  - **403 Forbidden**: **KHÔNG đăng xuất**; hiện toast tiếng Việt `"Bạn không có quyền thực hiện thao tác này"` và trả lỗi về cho nơi gọi.
- **Xoá giỏ hàng khi đăng xuất chủ động**: xoá cả `minimart_cart` và `minimart_pos_cart` trên máy dùng chung.
- **`CustomerService`**: bỏ `Version`, cập nhật điểm nguyên tử.
- **`AuthService`**: bắt buộc số điện thoại khi đăng ký, gọi `CustomerService` nội bộ.

## 5. Cách chạy & kiểm tra
```powershell
# 1. Build backend
dotnet build backend/MiniMart.sln

# 2. Chạy unit test backend
dotnet test backend/MiniMart.sln --no-build

# 3. Chạy 8 service (--no-build) ở cổng mặc định 5000..5007
$env:DOTNET_ROLL_FORWARD = "Major"
$env:ASPNETCORE_ENVIRONMENT = "Development"
# Auth 5001, Product 5002, Inventory 5003, Promotion 5004, Order 5005, Customer 5006, Report 5007, Gateway 5000

# 4. Frontend (demoMode = false)
cd frontend
npx ng build --configuration production
npx ng test --watch=false
```
- **Tài khoản demo (mật khẩu `123456`)**: `admin@gmail.com`, `cashier@gmail.com`, `stock@gmail.com`, `customer@gmail.com`. `promo@gmail.com` bị chặn ở `/login`.

### Chạy cục bộ khi MySQL `root` không có mật khẩu
Do mật khẩu `root` MySQL khác nhau giữa các máy trong nhóm, **không sửa file `appsettings.json` dùng chung** (`ProductService/appsettings.json` giữ nguyên bản `origin/dev`). Thay vào đó, đặt biến môi trường trước khi chạy `ProductService` trong PowerShell (chỉ có hiệu lực trong phiên terminal đó và tiến trình con):
```powershell
$env:ConnectionStrings__DefaultConnection = "Server=127.0.0.1;Port=3306;Database=minimart_dev_product;User=root;Password=;CharSet=utf8mb4;"
```
Hoặc dùng `dotnet user-secrets` cho môi trường cá nhân.

## 6. Kết quả kiểm tra sau merge `origin/dev`
- `dotnet build backend/MiniMart.sln`: **PASS (0 Error, 0 Warning)**
- `dotnet test backend/MiniMart.sln --no-build`: **PASS (57/57)** — `CustomerService.Tests` 27/27, `ReportService.Tests` 16/16, `ProductService.Tests` 6/6 (gồm 5 test mới cho `SuppliersController`), `OrderService.Tests` 5/5, `InventoryService.Tests` 2/2, `PromotionService.Tests` 1/1
- `npx ng build --configuration production`: **PASS (0 Error, 0 Warning, Initial `415.39 kB`)**
- `npx ng test --watch=false`: **PASS (15/15 test files, 90/90 tests)**
- **Chạy live 8 service (cổng 5000–5007, `--no-build`, `ProductService` override `ConnectionStrings__DefaultConnection` mật khẩu rỗng qua biến môi trường phiên):**
  - Cả 8 service khởi động **PASS** (0 byte stderr, không lỗi `ImageUrl longtext` hay `MySqlConnector 2.6.1`).
  - `GET /api/products` (guest): **200** (5 sản phẩm, `imageUrl` đầy đủ 63–66 ký tự, không cắt).
  - `GET /api/products/1`, `/api/products/barcode/8934673123456`: **200**.
  - `GET /api/products/categories`: **200** (`productCount=0`, lỗi backend cũ ngoài phạm vi). `GET /api/categories`: **200** (`1, 1, 2, 1, 0`).
  - `GET /api/products/by-ids?ids=1,2`: **401** khi không có key, **200** (2 SP) khi gọi nội bộ kèm `X-Internal-Key`.
  - `GET /api/reports/best-selling` và `/api/reports/inventory` (Admin): **200** (phân giải đúng tên/danh mục từ `by-ids`).
  - Đăng nhập 4 tài khoản demo (`admin`, `cashier`, `stock`, `customer`): **4/4 200 OK**.
  - `POST /api/suppliers`: tên rỗng/khoảng trắng → **400** `"Tên nhà cung cấp không được để trống."`; tên `"  NCC Kiem Thu Merge  "` → **200**, đã Trim thành `"NCC Kiem Thu Merge"` (`id=5`).
  - CRUD sản phẩm Admin (`POST`/`PUT`/`DELETE /api/products`): **201 / 200 / 200** (đã xoá `id=6`).
  - Luồng đặt/huỷ đơn đầu-cuối (`POST /api/orders` bằng Cashier + khách `#2` + mã `CHAOMUNG` + `2×p1`): **200** (điểm `35 → 37`, chi tiêu `350000 → 370000`, tồn kho `44 → 42`); huỷ đơn **200** (hoàn về đúng `35`, `350000`, `44`).
  - Đăng ký Customer mới có SĐT (`mergetest_682117@example.com`, `0912682117`): **201**, đăng nhập gọi `/api/customers/me` **200** (`id=10`, đúng SĐT), đã vô hiệu hoá bằng `PATCH /status`.
- **Kiểm tra UI bằng `cdp-check.mjs` (`demoMode = false`, 1366×900):** chụp 7 ảnh `docs/ui-parity/angular-after-dev-merge-*.png` (Customer `/products`, Guest `/products`, Guest `/cart`, Admin `/products`, Cashier `/pos`, Stockkeeper `/inventory`, Admin `/profile`). Tất cả **overflowX: false**, giao diện khớp với trước merge.
- **Dữ liệu thử không dọn được qua API (chỉ ghi nhận, không sửa DB trực tiếp):**
  - Nhà cung cấp `id=5` (`"NCC Kiem Thu Merge"`) do `SuppliersController` chưa có endpoint `DELETE`.
  - Tài khoản Auth `mergetest_682117@example.com` (hồ sơ Customer `#10` đã vô hiệu hoá).
  - Đơn hàng thử `ORD-20261222033800-FCA902` (đã huỷ và hoàn tài nguyên đầy đủ).

## 7. Hạn chế đã biết & lỗi backend ngoài phạm vi
- **DB dev cũ `minimart_dev_customer`**: lệch schema cũ (`Version` đã bỏ khỏi code), `PhoneNumber NOT NULL`, có thể thiếu unique index `Customers.UserId` và `PointHistories (CustomerId, ReferenceId, TransactionType)`.
- **Role `PromotionManager`** chưa hỗ trợ ở frontend.
- **Ảnh sản phẩm** phụ thuộc URL tuyệt đối Unsplash (có fallback `(error)` khi mất mạng).
- **Customer `/products` không hiển thị tồn kho** (không có quyền gọi `/api/inventory/stock`).
- **Docker/Production**: cần cấu hình biến môi trường `Services__CustomerServiceUrl` và `InternalApi__Key` cho `AuthService`.
- **Giỏ hàng** còn nguyên khi phiên hết hạn (`401` trên trang công khai), chỉ xoá khi đăng xuất chủ động.
- **Lỗi backend phát hiện (không thuộc phạm vi PR)**:
  - `GET /api/products/categories` trả `productCount = 0` trong khi `GET /api/categories` trả đúng.
  - `OrderDetails` chưa lưu giá vốn nên `CostAmount` trả `null` (`OrdersController.cs:331`).

## 8. Việc đồng đội / reviewer cần kiểm tra
- **Miriki (chủ `ProductService` / PR #6):** xác nhận có chấp nhận hoàn tác `IProductService` tại `ProductsController.cs` (và `CategoriesController.cs`, `SuppliersController.cs`) để giữ endpoint `GET /api/products/by-ids` cho `ReportService` hay muốn port `by-ids` sang `IProductService` trong PR tiếp theo.
- **Kiểm tra thủ công trên GitHub:** xem có PR nào đang mở trùng từ `feat/order-service`, `feat/inventory-promotion`, `feature/customer-portal` vào `dev`.
- **Kiểm tra sau khi merge:** chạy 8 service với MySQL đang bật để xác nhận luồng đặt/hủy đơn, điểm tích lũy, mã khuyến mãi, danh mục Customer và guest `/products`, `/cart`.
- **Lưu ý DB đồng đội:** nếu DB đã có `Customers.Version INT NOT NULL DEFAULT 1`, code mới vẫn chạy bình thường.
