# Báo cáo Kiểm tra 3 Nhánh Backend Trước Khi Gộp (`docs/api-branch-merge-check.md`)

> **Ngày kiểm tra**: 20/12/2026
> **Nhánh hiện tại**: `feature/react-ui-port` (trên `fd8e3b4`)
> **Trạng thái**: **Bước 1 – CHƯA merge**, chờ duyệt kế hoạch giải conflict.
> **Working tree**: còn nguyên các file modified/untracked cũ (`backend/run-backend.ps1`, `frontend/package.json`, `frontend/src/styles.scss`, `frontend/src/app/features/products/product-list/product-list.component.html`, `frontend-react/`, ...).

---

## 1. Xác nhận 3 nhánh trên `origin`

Đã chạy `git fetch --all --prune`. Cả 3 nhánh đều tồn tại chính xác trên `origin`:
- `origin/feat/order-service`
- `origin/feature/product-api-integration`
- `origin/feat/inventory-promotion`

---

## 2. Phân tích từng nhánh so với `feature/customer-portal` & `feature/react-ui-port`

| Nhánh | Commit mới nhất | Tác giả / Ngày | Ahead / Behind `customer-portal` | Merge-base (cả 2 nhánh) | `git cherry` vs `customer-portal` | Nhóm file chạm vào |
|---|---|---|---|---|---|---|
| `origin/feat/order-service` | `5be6554` — *fix(order): complete OrderOrchestrationService merge and await rollback* | `Changgy-oo5` / 2026-12-19 | **7 ahead / 2 behind** (total 33) | `513cfd5` | **4 commit mới (`+`)** / 2 commit trùng (`-`: `f002de2`, `a93b5e2`) | `OrderService`, `CustomerService`, `ReportService`, `ProductService`, `InventoryService`, `PromotionService`, `ApiGateway`, `MiniMart.Shared`, tests |
| `origin/feature/product-api-integration` | `6f343a2` — *Fix product MySQL data and image display* | `NaraMiriki` / 2026-12-16 | **4 ahead / 5 behind** | `1847e1d` | **2 commit mới (`+`)** (kèm 2 merge commit) | `ProductService`, **`227 file bin/obj`**, **`13 file backend/logs/*.log`**, `frontend/angular.json`, `product-list`, `cart/product/category/supplier.service.ts` |
| `origin/feat/inventory-promotion` | `33470a3` — *feat(inventory,promotion): hoan thien InventoryService va PromotionService* | `Thu tran` / 2026-12-14 | **1 ahead / 5 behind** | `1847e1d` | **1 commit mới (`+`)** | `InventoryService`, `PromotionService`, `AuthService`, `ApiGateway`, `MiniMart.Shared`, `frontend` (`app.*`, `login.*`, `stock-list.*`, `promotion-list/*`) |

### Kiểm tra chồng chéo giữa 3 nhánh
- **Không có nhánh nào là ancestor của nhánh khác** (cả 6 cặp `is-ancestor` đều `False`).
- **Không có nhánh nào đã nằm trong `feature/customer-portal`**.
- `origin/feat/order-service` có **2 commit đã có nội dung tương đương** trên `feature/customer-portal`: `f002de2` (CustomerService + ReportService) và `a93b5e2` (InternalApi key — tương ứng `6e41290`).

---

## 3. API mới nổi bật trên từng nhánh (rất giá trị cho bước nối API)

- **`origin/feat/order-service`**:
  - Harden phân quyền `[InternalOrRoles(...)]` trên `OrdersController`: `GET /api/orders`, `GET /api/orders/{id:guid}`, `POST /api/orders`, `POST /api/orders/{id:guid}/cancel`, `GET /api/orders/stats/{revenue,best-selling,customers}`.
  - Hoàn thiện compensation rollback trong `OrderOrchestrationService`, bỏ field `PaymentMethod` bị trùng trong `CreateOrderRequestDto`.
- **`origin/feat/inventory-promotion`**:
  - **`PromotionService` CÓ CRUD ĐẦY ĐỦ**: `POST /api/promotions`, `PUT /api/promotions/{id:int}`, `DELETE /api/promotions/{id:int}` + DTO `SavePromotionRequestDto`!
  - **`InventoryService` bổ sung**: `PUT /api/inventory/stock/{productId}/threshold`, `POST /api/inventory/stock/{productId}/adjust` + `GET /api/inventory/import-receipts` & `{id:int}`.
  - Thêm role `PromotionManager` (`RoleConstants.PromotionManager`, seed `promo@gmail.com` trong `AuthDbContext.cs`).
- **`origin/feature/product-api-integration`**:
  - Bổ sung `GET /api/products/categories`, `GET /api/products/{id:int}`, `POST/PUT/PATCH status/DELETE /api/products`, validate trùng tên danh mục ở `CategoriesController`.

---

## 4. Kết quả gộp thử (`git merge-tree --write-tree`, không đổi working tree)

### A. Từng nhánh vào `feature/react-ui-port`
| Nhánh | Số file conflict | Danh sách file conflict |
|---|---|---|
| `origin/feat/order-service` | **3** | `backend/src/OrderService/Controllers/OrdersController.cs`, `backend/src/OrderService/DTOs/OrderDtos.cs`, `backend/src/OrderService/Services/OrderOrchestrationService.cs` |
| `origin/feature/product-api-integration` | **3** | `backend/src/ProductService/Controllers/ProductsController.cs`, `frontend/src/app/features/products/product-list/product-list.component.{ts,scss}` |
| `origin/feat/inventory-promotion` | **9** | `backend/src/InventoryService/Controllers/InventoryController.cs`, `backend/src/PromotionService/Controllers/PromotionsController.cs`, `frontend/src/app/app.{ts,html}`, `frontend/src/app/features/auth/login/login.component.ts`, `frontend/src/app/features/inventory/stock-list/stock-list.component.{ts,html,scss}` |

### B. Xung đột chéo giữa 3 nhánh
- `order-service` vs `inventory-promotion`: conflict ở `InventoryController.cs`, `PromotionsController.cs`, `login.component.ts`.
- `order-service` vs `product-api-integration`: conflict ở `ProductsController.cs`.
- `product-api-integration` vs `inventory-promotion`: **0 conflict**.

> Đổi thứ tự merge **không làm giảm số conflict** (vì cả 3 nhánh đều tách từ trước và sửa chung vào controller / frontend). Thứ tự khuyến nghị: **`order-service` → `inventory-promotion` → `product-api-integration`** (backend lõi trước, phần có nhiều rác `bin/obj/logs` sau cùng để dễ lọc).

---

## 5. Cảnh báo quan trọng cần bạn quyết định trước khi gộp (Bước 2)

1. **Rác `bin/` / `obj/` / `logs/` trong `origin/feature/product-api-integration`**:
   - Nhánh này commit tới **227 file `bin/` & `obj/`** và **13 file `backend/logs/*.log`** (chỉ có 14 file code thật).
   - **Đề xuất**: Khi merge, **KHÔNG lấy** các file `bin/`, `obj/`, `backend/logs/*` (chỉ lấy phần code thật của `ProductService`).
2. **Đổi mật khẩu MySQL trong `origin/feature/product-api-integration`**:
   - Sửa `backend/src/ProductService/appsettings.json` từ `Password=;` sang **`Password=123456;`**.
   - **Đề xuất**: **GIỮ `Password=;`** (cấu hình đang chạy được trên máy hiện tại).
3. **Thay đổi route & role ở `origin/feat/inventory-promotion`**:
   - Đổi `/api/import-receipts/{everything}` → `/api/inventory/import-receipts/{everything}` trong `ocelot.json` / `ocelot.Docker.json`.
   - Thêm `"Role": "Admin,PromotionManager"` cho `/api/promotions/{everything}` (hiện là mọi user đã đăng nhập). **Lưu ý**: có thể ảnh hưởng nếu `Cashier` hoặc `Customer` cần gọi `GET /api/promotions` hoặc `POST /api/promotions/calculate`!
   - **Đề xuất**: Giữ `InternalOrRoles` / route đang chạy cho `GET/calculate`, chỉ áp `Admin,PromotionManager` cho CRUD hoặc giữ mở theo `ocelot.json` hiện tại — cần bạn chốt.
4. **Conflict Frontend khi merge `product-api-integration` & `inventory-promotion`**:
   - Cả 2 nhánh sửa trực tiếp giao diện cũ (`app.html`, `app.ts`, `stock-list.*`, `product-list.*`, `login.*`).
   - **Đề xuất**: **GIỮ toàn bộ giao diện React-port của `feature/react-ui-port`** (`--ours` cho các file UI đã port), chỉ gộp phần backend (và giữ riêng các service Angular mới nếu không conflict).

---

## 6. Đề xuất kế hoạch Bước 2 (chờ bạn duyệt)

1. Tạo nhánh `feature/react-ui-api` từ `feature/react-ui-port`.
2. Merge `origin/feat/order-service` (`--no-ff`), giải conflict ở `OrderService` ưu tiên bản harden mới (`5be6554`) nhưng giữ cấu hình `InternalApi` key hiện tại.
3. Merge `origin/feat/inventory-promotion` (`--no-ff`), gộp các endpoint mới ở `InventoryController.cs` & `PromotionsController.cs` (giữ `[InternalOrRoles]` từ `order-service`), giữ nguyên UI `feature/react-ui-port`.
4. Với `origin/feature/product-api-integration`: **lọc bỏ** toàn bộ `bin/`, `obj/`, `backend/logs/*`, giữ `appsettings.json` (`Password=;`), gộp phần code `ProductService` (`ProductsController.cs`, `CategoriesController.cs`, `Program.cs`), giữ nguyên UI `feature/react-ui-port`.
5. Chạy `dotnet build` toàn bộ backend + `pnpm run build` + `ng test --watch=false`, rồi thực hiện Bước 3 (chạy backend và test endpoint thật).

Vui lòng duyệt 4 điểm cảnh báo ở **Mục 5** để tôi bắt đầu **Bước 2 – Gộp**.

---

## 7. Kết quả thực hiện Bước 2 – Gộp trong worktree `..\MiniMart-merge`

- **Nhánh backup**: `backup/react-ui-port-before-api` tại `fd8e3b4`.
- **Worktree merge**: `C:\Users\VIET\source\repos\MiniMart-merge` trên nhánh `feature/react-ui-api`.
- **Thư mục chính** `C:\Users\VIET\source\repos\MiniMart` giữ nguyên 100%, không chạm file untracked/modified.
- **Lịch sử commit merge**:
  1. `a5d6713` — `merge: gộp nhánh feat/order-service vào feature/react-ui-api`
     - Diff thực tế 2-dot với `feature/react-ui-port` trong `CustomerService` và `ReportService`: **0 file khác biệt** (đã có sẵn trên `feature/customer-portal`).
     - Giải 3 conflict ở `OrdersController.cs`, `OrderDtos.cs`, `OrderOrchestrationService.cs` theo bản harden mới của `origin/feat/order-service`.
     - `dotnet build backend/MiniMart.sln`: **0 Error, 1 Warning** (`ProductsController.cs(282,46)` CS8625 cũ).
  2. `723db92` — `merge: gộp nhánh feat/inventory-promotion vào feature/react-ui-api`
     - Gộp giữ cả 2 phía ở `InventoryController.cs` (giữ route `ReportService` phân trang + thêm `threshold`, `adjust`, `import-receipts`) và `PromotionsController.cs` (giữ `usages/stats` + thêm `POST/PUT/DELETE`).
     - `ocelot.json` & `ocelot.Docker.json`: nhận đổi `/api/import-receipts` → `/api/inventory/import-receipts` (đã grep toàn repo, không có code nào gọi route cũ ngoài 2 file ocelot); **tách route Promotions**: `calculate`/`record-usage`/`rollback-usage`/`GET` mở cho user đã đăng nhập, chỉ `POST/PUT/DELETE` CRUD siết `"Role": "Admin,PromotionManager"`.
     - Frontend: giữ bản `feature/react-ui-port` cho mọi file conflict, loại bỏ thư mục trùng `frontend/src/app/features/promotions/promotion-list/`.
     - `dotnet build`: **0 Error, 1 Warning**.
  3. `e78ce24` — `merge: gộp nhánh feature/product-api-integration (lọc bỏ bin/obj/logs và giữ cấu hình cũ)`
     - Đã gỡ sạch **240 file rác** (`bin/`, `obj/`, `backend/logs/*`) khỏi index và worktree. Kiểm tra `git diff --cached --name-only` xác nhận **0 file rác**.
     - Giữ `Password=;` trong `ProductService/appsettings.json`, giữ `frontend/angular.json` (chỉ khác dòng `analytics` GUID), giữ UI `product-list.*` và `cart.service.ts` của `feature/react-ui-port`.
     - Gộp `ProductsController.cs` (giữ endpoint theo IDs cho `ReportService` + thêm `GET /api/products/categories`), bỏ 3 dòng `AddScoped` thiếu namespace `ProductService.Services` trong `Program.cs`.
     - `.gitignore`: đã có sẵn `bin/`, `obj/`, `[Bb]in/`, `[Oo]bj/`, `logs/`, `*.log`.
     - `dotnet build backend/MiniMart.sln`: **0 Error, 0 Warning**!
  4. `0a2ce59` — `fix(merge): khôi phục app.routes, login, auth.service và demo-mock về bản feature/react-ui-port`
     - `ng build` **PASS (0 lỗi, 0 warning)**, `ng test --watch=false` **5/5 PASS**.

### Kiểm tra Auth/DB (`AuthDbContext` / `PromotionManager`)
- `AuthDbContext.cs` thêm role `PromotionManager` và seed `promo@gmail.com` (`Id = 55555555-...`, mật khẩu `123456`).
- `AuthService/Program.cs` dùng `EnsureCreated()` rồi upsert từng `demoAccount` theo `Id`: **không xoá dữ liệu hiện có**, nhưng với database MySQL đã tồn tại thì `EnsureCreated()` sẽ **không tự alter schema**.
- **Lưu ý frontend**: role `PromotionManager` **chưa được hỗ trợ** ở `roleGuard` / `homePathForRole()` của Angular (cần bổ sung khi tích hợp).

---

## 8. Kết quả chạy Backend & kiểm tra API thật (Bước 3)

Đã khởi chạy đủ **8 service** từ `..\MiniMart-merge` (`5000..5007` với `--no-build`) và gọi thử qua API Gateway (`http://localhost:5000`):

| Test | Role | HTTP | Kết quả / Ghi chú |
|---|---|---|---|
| `GET /api/orders` | Admin | **200** | `{"page":1,"pageSize":20,"totalItems":0,"data":[]}` |
| `POST /api/orders` | Admin | **200** | `"Tạo đơn hàng và thanh toán thành công!"` (`orderNumber: ORD-20261220072830-489044`) |
| `GET /api/customers` | Admin | **500** | **`Unknown column 'c.Version' in 'field list'`** — DB `minimart_dev_customer` cũ thiếu cột `Version` của model mới (KHÔNG tự sửa/xoá DB) |
| `GET /api/promotions` | Admin | **200** | Trả danh sách thật (seed `CHAOMUNG`) |
| `GET /api/promotions` | Cashier | **200** | Xác nhận tách route Ocelot cho phép Cashier đọc |
| `POST /api/promotions/calculate` | Cashier | **400** | Validation: field DTO tên là **`PromoCode`** (không phải `code`) — route mở đúng |
| `POST /api/promotions` | Cashier | **403** | `FORBIDDEN` — xác nhận tách route Ocelot chặn Cashier CRUD |
| `GET /api/products` | Admin | **200** | Trả 5 sản phẩm thật từ MySQL |
| `GET /api/products/categories` | Admin | **200** | Trả danh sách danh mục thật |
| `GET /api/inventory/stock` | Admin | **200** | Trả tồn kho thật (`isLowStock`, `minStockLevel`) |
| `GET /api/inventory/import-receipts` | Cashier | **200** | Xác nhận route mới `/api/inventory/import-receipts` hoạt động |

> **Lưu ý kỹ thuật khi chạy `run-backend.ps1`**: nếu chạy song song nhiều `dotnet run` không `--no-build`, `PromotionService` có thể gặp lỗi lock `MiniMart.Shared.dll` (CS2012). Khởi động bằng `--no-build` sau khi `dotnet build MiniMart.sln` thì cả 8 service lên ổn định.

