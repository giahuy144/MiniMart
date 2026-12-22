# Báo cáo Kết quả Port Giao diện `frontend-react` → `frontend` (Angular 21)

> **Nhánh làm việc**: `feature/react-ui-port` (tách từ `feature/customer-portal`).
> **Trạng thái**: Hoàn tất port giao diện cho 3 role (`Admin`, `Cashier`, `Stockkeeper`), đồng bộ pixel, mở rộng 3 trang còn thiếu (`Đơn hàng`, `Khách hàng`, `Khuyến mãi`), build production `0 lỗi / 0 warning`, unit test `5/5 PASS`. **Chưa push, chưa merge.**

---

## 1. Lịch sử commit trên nhánh `feature/react-ui-port`

| Commit | Mô tả |
|---|---|
| `861769a` | `feat(ui): thiết lập design tokens, layout sidebar 3 role và shared components` |
| `17dc5b4` | `feat(admin): port giao diện dashboard báo cáo từ bản React` |
| `425f7e7` | `fix(ui): đồng bộ pixel shell và dashboard với bản React` |
| `e52c1cd` | `feat(pos): port giao diện bán hàng tại quầy từ bản React` |
| `61eeed0` | `feat(inventory): port giao diện quản lý kho từ bản React` |
| `4ba02bf` | `feat(products): đồng bộ giao diện danh sách sản phẩm cho admin và thu ngân` |
| `91f9653` | `fix(ui): đồng bộ trang tổng quan với bản React` |
| `ded8a12` | `feat(orders): thêm trang đơn hàng cho admin/thu ngân và đồng bộ từ POS` |
| `8b9599a` | `feat(customers): thêm trang khách hàng cho admin/thu ngân và nối POS` |
| `ca34a6f` | `feat(promotions): thêm trang khuyến mãi cho admin và nối mã giảm giá với POS` |

---

## 2. Danh sách màn hình đã port & file tạo/sửa

### Nền tảng & shared components
- Design tokens 4 theme (`forest` mặc định, `terracotta`, `teal`, `olive`) và toàn bộ layout `.bo-*` (scope chặt trong `[data-shell='backoffice']`): `frontend/src/styles/_backoffice-theme.scss`, `frontend/src/styles/_store-product-modals.scss`, `frontend/src/styles.scss` (chỉ thêm `@use`, giữ nguyên font `@fontsource/be-vietnam-pro`).
- Services mới:
  - `frontend/src/app/core/services/theme.service.ts`
  - `frontend/src/app/core/services/toast.service.ts`
  - `frontend/src/app/core/services/backoffice-data.service.ts`
- Shared components mới (đặt tên tránh trùng file untracked cũ `shared/icon.ts`, `shared/pack.ts`):
  - `app-icon`, `app-pack-illustration`, `app-badge`, `app-modal`, `app-toast`, `app-empty-state`, `app-loading`, `app-pagination`.
- Shell layout: `frontend/src/app/app.ts`, `frontend/src/app/app.html`, `frontend/src/app/app.scss`.

### Các màn hình theo role
| Route | Role được phép | Component | Trạng thái dữ liệu hiện tại |
|---|---|---|---|
| `/reports` | `Admin` | `DashboardComponent` | `FIXED_*`, `TOP_SELLING_PRODUCTS`; `Đơn hàng gần đây` tự đọc từ `BackofficeDataService.orders()` (fallback dữ liệu cố định nếu rỗng) |
| `/pos` | `Admin`, `Cashier` | `PosCheckoutComponent` | `CartService` (`minimart_pos_cart`), `DEMO_CATALOG_PRODUCTS`, `BackofficeDataService` (`orders`, `customers`, `promotions`) |
| `/products` | `Admin`, `Cashier`, `Customer` | `ProductListComponent` | Admin/Cashier dùng giao diện React mới (lưới 4 cột / bảng); **Customer giữ nguyên 100% giao diện & luồng cũ** |
| `/inventory` | `Admin`, `Stockkeeper` | `StockListComponent` | `StockItem` (`minimart_stock_items`), phiếu nhập (`minimart_stock_receipts`) |
| `/back-orders` | `Admin`, `Cashier` | `BackofficeOrdersComponent` | Demo `localStorage['minimart_back_orders']` (đồng bộ trực tiếp từ POS, **tách biệt hoàn toàn** với `/orders` của Customer) |
| `/customers` | `Admin`, `Cashier` | `CustomersComponent` | Demo `localStorage['minimart_customers']` (đồng bộ trực tiếp với POS, tự cộng điểm & tổng chi tiêu khi thanh toán) |
| `/promotions` | `Admin` | `PromotionsComponent` | Demo `localStorage['minimart_promotions']` (seed `MINI10`, `CHAOBANMOI`, áp dụng trực tiếp tại POS) |
| `/orders`, `/cart` | `Customer` | `OrderHistoryComponent`, `CartComponent` | **Giữ nguyên**, gọi API thật qua `authInterceptor` |
| `/login`, `/register` | Guest | `LoginComponent`, `RegisterComponent` | **Giữ nguyên**, gọi `/api/auth/*` thật qua API Gateway |

---

## 3. Đối chiếu API thật vs Demo `localStorage` (Bước 1)

| Tính năng | Endpoint Backend đã có (qua API Gateway `http://localhost:5000`) | Chưa có ở Backend | Frontend hiện đang dùng | Đề xuất nối API thật (KHÔNG sửa backend) |
|---|---|---|---|---|
| **Xác thực (`Auth`)** | `POST /api/auth/login`, `POST /api/auth/register`, `GET /api/auth/me` | Refresh token endpoint | **API thật** | Đã nối sẵn, giữ nguyên |
| **Đơn hàng (`/back-orders`, `/pos`, `/reports`)** | `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders`, `POST /api/orders/{id}/cancel`, `GET /api/orders/stats/{revenue,best-selling,customers}` (Roles: `Customer,Cashier,Admin`) | — | **API thật** (`OrderApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `POS` (`POST /api/orders` với `productId` số, `paymentMethod` `'Cash' \| 'Banking' \| 'Card'`, **không** gọi trùng `record-usage`/`points/add`/`adjust`), `/back-orders` (phân trang, lọc trạng thái/ngày/phương thức, chi tiết, in lại, hủy đơn có xác nhận) và Dashboard `Đơn hàng gần đây` (**không** fallback dữ liệu mẫu khi `demoMode=false`; có trạng thái lỗi + nút Thử lại và trạng thái rỗng thật) |
| **Khách hàng (`/customers`, `/pos`)** | `GET /api/customers`, `GET /api/customers/{id}`, `GET /api/customers/by-phone/{phone}`, `GET /api/customers/by-user/{userId}`, `POST /api/customers`, `PUT /api/customers/{id}`, `PATCH /api/customers/{id}/status`, `POST /api/customers/{id}/points/{add,redeem,rollback}`, `GET /api/customers/{id}/orders`, `POST /api/customers/lookup` (Roles: `Customer,Cashier,Admin`) | `DELETE /api/customers/{id}` (hard delete) | **API thật** (`CustomerApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `/customers` (`GET/POST/PUT/PATCH status`, lịch sử đơn `GET /{id}/orders`) và tra cứu thành viên ở `POS` (`GET /api/customers/by-phone/{phone}`); form bắt buộc SĐT 10 số hợp lệ do DB cũ `PhoneNumber NOT NULL` |
| **Khuyến mãi (`/promotions`, `/pos`)** | `GET /api/promotions`, `GET /api/promotions/code/{code}`, `POST /api/promotions/calculate` (field **`promoCode`**), `POST /api/promotions/record-usage`, `POST /api/promotions/rollback-usage`, `GET /api/promotions/usages/stats` (user đăng nhập); **`POST /api/promotions`, `PUT /api/promotions/{id}`, `DELETE /api/promotions/{id}`** (Roles: `Admin,PromotionManager`) | — | **API thật** (`PromotionApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `/promotions` (Admin CRUD, `id` số, validate ngày/giới hạn lượt dùng) và `POS` (`POST /api/promotions/calculate`, Cashier chỉ đọc/áp mã, **không** gọi `record-usage` riêng vì `POST /api/orders` tự ghi nhận). Role `PromotionManager` vẫn chưa hỗ trợ ở frontend |
| **Sản phẩm (`/products`, `/pos`, `/cart`, `/inventory`)** | `GET /api/products`, `GET /api/products/categories`, `GET /api/products/{id}`, `GET /api/products/barcode/{barcode}`, `POST/PUT/PATCH status/DELETE /api/products` | — | **API thật** (`CatalogFacadeService` ghép `ProductApiService` + `InventoryApiService` theo `productId`) | Đã thống nhất cả Admin/Cashier và **Customer** (`/products`, `/cart` đối chiếu giá/tồn kho khi tải giỏ), `/inventory` ghép SKU/danh mục/đơn vị, Dashboard `Cần bổ sung hàng` & `Top bán chạy` (`/api/orders/stats/best-selling`) |
| **Quản lý kho (`/inventory`)** | `GET /api/inventory/stock`, `PUT /api/inventory/stock/{productId}/threshold`, `POST /api/inventory/stock/{productId}/adjust`, `GET/POST /api/inventory/import-receipts`, `/api/stock-checks/*` (Roles: `Admin,Stockkeeper,Cashier`) | — | **API thật** (`InventoryApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `getStock()`, `adjustStock()`, `createImportReceipt()` với backend (route `/api/inventory/import-receipts`); lưu ý API `adjust` hiện yêu cầu `quantity >= 1` |
| **Hồ sơ cá nhân (`/profile`)** | `GET /api/auth/me`, `PUT /api/auth/profile`, `PUT /api/auth/change-password`; Customer: `GET/PUT /api/customers/me`, `GET /api/customers/me/points/history`, `GET /api/customers/me/orders` | `POST /api/customers/me` (tạo mới hồ sơ cho tài khoản cũ) | **API thật** (`ProfileApiService` khi `demoMode=false`, mock khi `demoMode=true`) | Lazy-load cho cả 4 role (`authGuard`); Admin/Cashier/Stockkeeper dùng shell backoffice `.bo-*`, Customer dùng layout storefront + thẻ thành viên & lịch sử điểm; tài khoản cũ chưa có hồ sơ hiện thông báo rõ từ lỗi `400` |

---

## 4. Kiểm tra chất lượng (Build, Test, Lint, Guard, Customer)

### Build, Test & Lint
- **`pnpm run build` (production)**: **PASS — 0 lỗi, 0 warning** (`dist/minimart-client`).
- **`ng test --watch=false` (Vitest)**: **PASS — 13 test files, 71/71 tests passed** (bao gồm `auth.guard.spec.ts` 36 tests = 28/28 ma trận phân quyền + 6 tests `/profile` + 2 tests role chưa hỗ trợ, `profile.component.spec.ts` 3 tests, `profile-api.service.spec.ts` 3 tests, `catalog-facade.service.spec.ts` 2 tests, `auth.service.spec.ts` 3 tests, `customer-api.service.spec.ts` 5 tests, `order-api.service.spec.ts` 4 tests, `promotion-api.service.spec.ts` 3 tests, `register.component.spec.ts` 3 tests, `product-api.service.spec.ts` 2 tests, `inventory-api.service.spec.ts` 2 tests, `backoffice-data.service.spec.ts` 3 tests, `app.spec.ts` 2 tests).
- **Chụp ảnh kiểm tra bằng script CDP không cài thư viện ngoài (`tools/ui-check/cdp-check.mjs`, Node 22+ `WebSocket`)**:
  - Đã chụp `docs/ui-parity/angular-register-phone-1366.png` (`hasPhoneInput: true`), `docs/ui-parity/angular-login-unsupported-api-1366.png` (hiển thị `"Tài khoản này chưa được hỗ trợ trên giao diện hiện tại."`), `docs/ui-parity/angular-guest-redirect-api-1366.png`.
  - Cách chạy: `node tools/ui-check/cdp-check.mjs <url> <output-png> [width] [height]`.
- **Lint**: `frontend/package.json` hiện **không khai báo script `lint`** nên không có linter cấu hình sẵn để chạy.

### Ma trận Guard phân quyền (28/28 trường hợp PASS)
| Role | `/reports` | `/pos` | `/products` | `/inventory` | `/back-orders` | `/customers` | `/promotions` |
|---|---|---|---|---|---|---|---|
| **Admin** | `/reports` | `/pos` | `/products` | `/inventory` | `/back-orders` | `/customers` | `/promotions` |
| **Cashier** | → `/pos` | `/pos` | `/products` | → `/pos` | `/back-orders` | `/customers` | → `/pos` |
| **Stockkeeper** | → `/inventory` | → `/inventory` | → `/inventory` | `/inventory` | → `/inventory` | → `/inventory` | → `/inventory` |
| **Customer** | → `/products` | → `/products` | `/products` | → `/products` | → `/products` | → `/products` | → `/products` |

### Kiểm tra Customer & Guest không bị ảnh hưởng
- `/login`, `/register`, `/cart`, `/products` (Customer): giữ nguyên layout topbar cũ, màu/font/spacing cũ — đã lưu ảnh đối chiếu `docs/ui-parity/customer-products-before-1366.png`, `customer-products-after-1366.png`, `check-guest-login-1366.png`, `check-guest-register-1366.png`, `check-customer-cart-1366.png`.
- **Tách biệt đơn hàng**: Khi chèn đơn POS `DH99999` vào `minimart_back_orders`, `/orders` của Customer **không hiển thị đơn POS** (`CUSTOMER_ORDERS_SEES_POS_BACKORDER=false`). Với token giả, `/orders` gọi API thật nhận `401` và `authInterceptor` tự chuyển về `/login` đúng thiết kế.

---

## 5. Điểm khác biệt có chủ đích so với `frontend-react` & việc cần bạn quyết định

### Điểm khác biệt có chủ đích
1. Dùng `@fontsource/be-vietnam-pro` (tải local offline) thay cho Google Fonts CDN.
2. Giữ nguyên nút Đăng xuất thật trên header (không thay bằng modal đổi role demo) và giữ `<app-chatbot />`.
3. `/back-orders` dùng đường dẫn riêng thay vì đè lên `/orders` để bảo toàn tuyệt đối luồng `OrderHistoryComponent` của `Customer`.
4. Trang **Tổng quan** giữ đầy đủ phần phân tích mở rộng của Angular (chuyển kỳ `Hôm nay / 7 ngày / 30 ngày`, donut cơ cấu thanh toán, Top mặt hàng bán chạy, bảng Đơn hàng gần đây) nhưng sắp xếp Hàng 1 (4 KPI) + Hàng 2 (`Doanh thu` trái / `Cần bổ sung hàng` phải) đúng bố cục `frontend-react`.
5. Không đụng vào và không commit các file untracked/modified có sẵn từ trước (`frontend-react/`, `frontend/package.json`, `frontend/vite.config.ts`, `frontend/src/main.tsx`, `backend/run-backend.ps1`, ...).

### Việc cần bạn quyết định tiếp
1. **Dọn ảnh `docs/ui-parity/`**: hiện có **85 file (~10,3 MB)** — tương đối nhẹ nên chưa xoá; nếu muốn gọn repo có thể chỉ giữ ảnh tiêu biểu của từng màn hình.
2. **Dọn file rác untracked trong thư mục chính `MiniMart/frontend/`**: các file copy nhầm từ `frontend-react` (`src/main.tsx`, `vite.config.ts`, `index.html`, `src/app/template.ts`, `.figma/`...).
3. **Merge nhánh**: khi bạn hài lòng với nhánh `feature/react-ui-api-wiring`, quyết định có merge về nhánh chung / tạo PR không.

---

## 6. Tổng kết nối API thật (`feature/react-ui-api-wiring`)

### Trạng thái kết nối API vs Demo
- **API thật (`environment.demoMode = false`)**:
  - **Xác thực (`Auth`)**: `POST /api/auth/login`, `POST /api/auth/register` (bắt buộc SĐT, tự tạo hồ sơ Customer qua `X-Internal-Key` + bù trừ nếu lỗi), `GET /api/auth/me`.
  - **Sản phẩm (`/products` Admin/Cashier, `/pos`)**: `ProductApiService` — `GET /api/products`, `GET /api/products/categories`, `POST /api/products` (dùng `productId` số).
  - **Kho (`/inventory`)**: `InventoryApiService` — `GET /api/inventory/stock`, `POST /api/inventory/stock/{productId}/adjust`, `PUT /api/inventory/stock/{productId}/threshold`, `GET/POST /api/inventory/import-receipts`.
  - **Khách hàng (`/customers`, `/pos`)**: `CustomerApiService` — `GET/POST/PUT /api/customers`, `PATCH /api/customers/{id}/status`, `GET /api/customers/by-phone/{phone}`, `GET /api/customers/{id}/orders`.
  - **Khuyến mãi (`/promotions`, `/pos`)**: `PromotionApiService` — `GET/POST/PUT/DELETE /api/promotions` (Admin CRUD), `POST /api/promotions/calculate` (Cashier chỉ đọc & áp mã, không gọi `record-usage` riêng).
  - **Đơn hàng (`/back-orders`, `/pos`, Dashboard `Đơn hàng gần đây`)**: `OrderApiService` — `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders`, `POST /api/orders/{id}/cancel`.
- **Còn dùng dữ liệu cố định / demo**:
  - Các chỉ số tổng hợp trên **Dashboard** (`FIXED_KPI`, `FIXED_SERIES`, `FIXED_PAYMENT_SPLIT`, `TOP_SELLING_PRODUCTS`, `LOW_STOCK_ALERTS`) — giữ nguyên logic đã duyệt (riêng khối **Đơn hàng gần đây** đã nối API thật và **không** fallback khi `demoMode = false`).
  - Toàn bộ chế độ `environment.demoMode = true` vẫn dùng `localStorage` như cũ.

### Quyết định đã chốt & hạn chế đã biết
- **Không hỗ trợ role `PromotionManager` ở frontend**: đăng nhập `promo@gmail.com` hoặc role lạ sẽ tự đăng xuất, xoá token, ở lại `/login` và hiển thị `"Tài khoản này chưa được hỗ trợ trên giao diện hiện tại."` (cả khi F5 trong `authGuard`/`roleGuard`/`guestGuard`, không gây vòng lặp).
- **Truy cập khách chưa đăng nhập (Guest Access)**: `/` → `/products`; guest xem được `/products` và `/cart` (storefront, `publicOrCustomerGuard`), đặt hàng chuyển `/login?returnUrl=/cart` và quay lại sau đăng nhập; `/orders`, `/profile` và 6 trang backoffice vẫn yêu cầu đăng nhập; 401 ở trang công khai chỉ xoá phiên + hiện toast tiếng Việt. Chi tiết: `docs/guest-access.md`.
- **Không sửa DB dev cũ (`minimart_dev_customer`)**:
  - Đã bỏ `Version` khỏi `CustomerService` (commit `57ed7c8`), thay bằng cập nhật nguyên tử `ExecuteUpdateAsync` + kiểm tra idempotency trong transaction.
  - `Customers.PhoneNumber NOT NULL` được xử lý bằng code: bắt buộc SĐT khi đăng ký (`837dfd0`), `GetOrCreateMeAsync` trả **400** thay vì 500 với tài khoản cũ chưa có hồ sơ (`b85f7c3`).
  - Hạn chế còn lại: chưa khoá dòng `SELECT ... FOR UPDATE` khi 2 request trùng `ReferenceId` đến cùng mili-giây trên DB thiếu unique index `PointHistories`; nếu cả `POST /api/customers` và `GET /by-user/{id}` đều timeout liên tiếp khi đăng ký thì có thể để lại hồ sơ mồ côi giữ SĐT.
- **Chưa kiểm chứng tự động (cần test tay nhanh trên trình duyệt)**: click-through toàn bộ form POS (bấm đúp nút thanh toán, in hoá đơn `window.print()`), thao tác tạo/sửa/xoá trên `/customers`, `/promotions`, `/inventory`, `/products`, và đặt hàng thật từ `/cart` của Customer.

### Hướng dẫn chạy toàn hệ thống (từ `MiniMart-merge`)
1. **Build backend**:
   ```powershell
   dotnet build backend/MiniMart.sln
   ```
2. **Chạy 8 service (`--no-build`, cổng mặc định `5000`–`5007`)**:
   ```powershell
   $env:DOTNET_ROLL_FORWARD = "Major"
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   # AuthService 5001, ProductService 5002, InventoryService 5003, PromotionService 5004,
   # OrderService 5005, CustomerService 5006, ReportService 5007, ApiGateway 5000
   ```
3. **Chạy frontend (`demoMode = false`, trỏ `http://localhost:5000`)**:
   ```powershell
   cd frontend
   .\node_modules\.bin\ng.cmd serve
   ```
4. **Tài khoản demo (mật khẩu `123456`)**:
   - Admin: `admin@gmail.com` → `/reports`
   - Cashier: `cashier@gmail.com` → `/pos`
   - Stockkeeper: `stock@gmail.com` → `/inventory`
   - Customer: `customer@gmail.com` → `/products`
   - PromotionManager (chưa hỗ trợ UI): `promo@gmail.com` → bị chặn ở `/login`

### Danh sách commit trên nhánh `feature/react-ui-api-wiring`
| Commit | Mô tả |
|---|---|
| `04b56d6` | `docs: thêm hướng dẫn sửa DB Customer và hợp đồng API OrderService` |
| `5458524` | `feat(api): nối API thật cho Sản phẩm, POS và Quản lý kho (Bước 1)` |
| `57ed7c8` | `refactor(customer): bỏ Version, dùng cập nhật nguyên tử cho điểm tích luỹ` |
| `fc42ded` | `chore: bỏ theo dõi ocelot.Docker.json trong thư mục bin` |
| `9681da8` | `feat(api): nối API thật cho Khách hàng và tra cứu thành viên ở POS (Bước 2)` |
| `837dfd0` | `feat(auth): bắt buộc số điện thoại khi đăng ký và tạo hồ sơ khách kèm SĐT` |
| `b85f7c3` | `fix(customer): không tạo hồ sơ khách khi thiếu số điện thoại` |
| `0690c98` | `feat(register): thêm ô số điện thoại ở form đăng ký` |
| `1d9ec23` | `docs: cập nhật tài liệu bắt buộc số điện thoại cho khách hàng` |
| `329213e` | `fix(auth): kiểm tra hồ sơ khách theo userId trước khi bù trừ sau timeout` |
| `d0a321a` | `feat(api): nối API thật cho Khuyến mãi và tính mã giảm giá ở POS (Bước 3)` |
| `812e1fd` | `feat(api): nối API thật cho Đơn hàng và thanh toán POS (Bước 4)` |
| `51bc37e` | `fix(ui): bỏ fallback dữ liệu mẫu khi demoMode=false ở Dashboard, POS và Sản phẩm` |
| `d0859f7` | `chore: bỏ theo dõi file nhị phân trong bin` |
| `4a35cfd` | `fix(auth): xử lý tài khoản role chưa hỗ trợ` |
