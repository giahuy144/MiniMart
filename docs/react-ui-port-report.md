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
| **Đơn hàng (`/back-orders`, `/pos`, `/reports`)** | `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders`, `POST /api/orders/{id}/cancel`, `GET /api/orders/stats/{revenue,best-selling,customers}` (Roles: `Customer,Cashier,Admin`) | — | **API thật** (`OrderApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `POS` (`POST /api/orders` với `productId` số, `paymentMethod` `'Cash' \| 'Banking' \| 'Card'`, **không** gọi trùng `record-usage`/`points/add`/`adjust`), `/back-orders` (phân trang, lọc trạng thái/ngày/phương thức, chi tiết, in lại, hủy đơn có xác nhận) và Dashboard `Đơn hàng gần đây` (fallback dữ liệu cố định khi lỗi/rỗng) |
| **Khách hàng (`/customers`, `/pos`)** | `GET /api/customers`, `GET /api/customers/{id}`, `GET /api/customers/by-phone/{phone}`, `GET /api/customers/by-user/{userId}`, `POST /api/customers`, `PUT /api/customers/{id}`, `PATCH /api/customers/{id}/status`, `POST /api/customers/{id}/points/{add,redeem,rollback}`, `GET /api/customers/{id}/orders`, `POST /api/customers/lookup` (Roles: `Customer,Cashier,Admin`) | `DELETE /api/customers/{id}` (hard delete) | **API thật** (`CustomerApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `/customers` (`GET/POST/PUT/PATCH status`, lịch sử đơn `GET /{id}/orders`) và tra cứu thành viên ở `POS` (`GET /api/customers/by-phone/{phone}`); form bắt buộc SĐT 10 số hợp lệ do DB cũ `PhoneNumber NOT NULL` |
| **Khuyến mãi (`/promotions`, `/pos`)** | `GET /api/promotions`, `GET /api/promotions/code/{code}`, `POST /api/promotions/calculate` (field **`promoCode`**), `POST /api/promotions/record-usage`, `POST /api/promotions/rollback-usage`, `GET /api/promotions/usages/stats` (user đăng nhập); **`POST /api/promotions`, `PUT /api/promotions/{id}`, `DELETE /api/promotions/{id}`** (Roles: `Admin,PromotionManager`) | — | **API thật** (`PromotionApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `/promotions` (Admin CRUD, `id` số, validate ngày/giới hạn lượt dùng) và `POS` (`POST /api/promotions/calculate`, Cashier chỉ đọc/áp mã, **không** gọi `record-usage` riêng vì `POST /api/orders` tự ghi nhận). Role `PromotionManager` vẫn chưa hỗ trợ ở frontend |
| **Sản phẩm (`/products`, `/pos`)** | `GET /api/products`, `GET /api/products/categories`, `GET /api/products/{id}`, `GET /api/products/barcode/{barcode}`, `POST/PUT/PATCH status/DELETE /api/products` (Roles: `Admin,Stockkeeper` cho ghi) | — | **API thật** (`ProductApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `POS` và `/products` (Admin/Cashier) với `productId` số của backend; giữ nguyên giao diện Customer |
| **Quản lý kho (`/inventory`)** | `GET /api/inventory/stock`, `PUT /api/inventory/stock/{productId}/threshold`, `POST /api/inventory/stock/{productId}/adjust`, `GET/POST /api/inventory/import-receipts`, `/api/stock-checks/*` (Roles: `Admin,Stockkeeper,Cashier`) | — | **API thật** (`InventoryApiService` khi `demoMode=false`, giữ demo khi `demoMode=true`) | Đã nối `getStock()`, `adjustStock()`, `createImportReceipt()` với backend (route `/api/inventory/import-receipts`); lưu ý API `adjust` hiện yêu cầu `quantity >= 1` |
| **Báo cáo (`/reports`)** | `/api/reports/*` (Role: `Admin`) | — | **`FIXED_*` + đơn POS** | Chưa nối tự động để giữ nguyên logic đã duyệt |

---

## 4. Kiểm tra chất lượng (Build, Test, Lint, Guard, Customer)

### Build, Test & Lint
- **`pnpm run build` (production)**: **PASS — 0 lỗi, 0 warning** (`dist/minimart-client`).
- **`ng test --watch=false` (Vitest)**: **PASS — 8 test files, 24/24 tests passed** (thêm `order-api.service.spec.ts` 4 tests, `promotion-api.service.spec.ts` 3 tests, `register.component.spec.ts` 3 tests).
- **Chụp ảnh kiểm tra bằng script CDP không cài thư viện ngoài (`tools/ui-check/cdp-check.mjs`, Node 22+ `WebSocket`)**:
  - Đã chụp `docs/ui-parity/angular-register-phone-1366.png` (`hasPhoneInput: true`).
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
1. **Nối API thật cho 3 trang mới**: bạn có muốn bắt đầu pha tích hợp `OrderApiService`, `CustomerApiService`, `PromotionApiService` theo bảng mục **3** không? (Với `PromotionService`, cần quyết định có thêm CRUD ở backend hay giữ tạm demo.)
2. **Dọn file rác untracked trong `frontend/`**: các file copy nhầm từ `frontend-react` (`src/main.tsx`, `vite.config.ts`, `index.html`, `src/app/template.ts`, `.figma/`...) không được Angular CLI dùng nhưng dễ gây nhầm khi mở project — bạn có muốn xoá/dọn không?
3. **Merge nhánh**: khi bạn hài lòng với nhánh `feature/react-ui-port`, có muốn merge vào `feature/customer-portal` (hoặc tạo PR) không?
