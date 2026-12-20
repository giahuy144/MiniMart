# Kế hoạch Port Giao diện từ `frontend-react` sang `frontend` (Angular 21)

> **Phạm vi**: 3 role `Admin`, `Cashier` (Thu ngân / POS), `Stockkeeper` (Thủ kho).
> **Nhánh làm việc**: `feature/react-ui-port` (tách từ `feature/customer-portal`).
> **Trạng thái**: **Bước 1 – Khảo sát hoàn tất, đang chờ duyệt** (chưa sửa code trong `frontend/`).

---

## 0. Phát hiện quan trọng cần lưu ý

1. **`frontend-react` thực chất là bản export Figma Make chạy Angular 20 + Tailwind CSS v4** (dù thư mục tên là `frontend-react` và có `react`/`react-dom`/`vite` trong `package.json`):
   - `src/main.tsx` gọi `bootstrapApplication(App, { providers: [provideZonelessChangeDetection(), provideHttpClient(withInterceptors([gatewayInterceptor]))] })`.
   - Toàn bộ giao diện nằm trong 1 component duy nhất (`src/app/app.ts` + `src/app/template.ts`) và 2 component dùng chung (`src/app/shared/icon.ts`, `src/app/shared/pack.ts`), kèm stylesheet `src/index.css`.
   - Việc port sang `frontend/` (Angular 21 + SCSS thuần, không cài thêm Tailwind hay thư viện mới) vẫn rất rõ ràng và sạch sẽ: tách layout/sidebar/header/footer, tạo shared components tái sử dụng, và port từng màn hình vào đúng route/component Angular hiện có.
2. **Working tree hiện có nhiều file chưa commit từ trước** (KHÔNG chạm vào, KHÔNG commit):
   - Modified: `backend/run-backend.ps1`, `frontend/package.json`, `frontend/src/app/app.html`, `frontend/src/app/features/products/product-list/product-list.component.html`, `frontend/src/styles.scss`.
   - Untracked: `frontend-react/`, `frontend/.figma/`, `frontend/AGENTS.md`, `frontend/CLAUDE.md`, `frontend/index.html`, `frontend/pnpm-lock.yaml`, `frontend/pnpm-workspace.yaml`, `frontend/vite.config.ts`, `frontend/src/index.css`, `frontend/src/main.tsx`, `frontend/src/vite-env.d.ts`, `frontend/src/app/template.ts`, `frontend/src/app/core/{api,data,models}.ts`, `frontend/src/app/shared/{icon,pack}.ts`.
   - *Lưu ý*: Khi port vào `frontend/src/styles.scss` và `frontend/src/app/app.html`, cần chỉ `git add` đúng các file thuộc phạm vi port hoặc báo rõ các hunk có sẵn từ trước.
3. **Khác biệt phiên bản Angular & cấu trúc**:
   - `frontend-react`: Angular 20.3.35, `provideZonelessChangeDetection()`, Tailwind CSS v4, `@if/@for/@switch`.
   - `frontend`: Angular 21.2.0, SCSS thuần, `@fontsource/be-vietnam-pro` (tải font local offline), `@if/@for`, `provideRouter`, `provideHttpClient(withInterceptors([demoMockInterceptor, authInterceptor]))`, `registerLocaleData(localeVi)`.

---

## 1. Cấu trúc `frontend-react` (nguồn tham khảo — KHÔNG sửa/xoá/import)

| Nhóm | File | Mô tả |
|---|---|---|
| Entry & cấu hình | `package.json`, `vite.config.ts`, `index.html`, `src/main.tsx` | Bootstrap Angular 20 bằng Vite, đăng ký `gatewayInterceptor` |
| Style & theme | `src/index.css` | Font `Be Vietnam Pro`, 4 theme (`forest`, `terracotta`, `teal`, `olive`), CSS variables, utility/component classes, responsive breakpoints (`1600px`, `1200–1350px`, `1199px`, `1000px`, `760px`, `480px`), print CSS |
| Layout & toàn bộ màn hình | `src/app/app.ts`, `src/app/template.ts` | 1 component đơn chứa sidebar thu gọn, header (breadcrumb, đổi theme 4 màu, chuông thông báo, nút tài khoản/đổi role), footer phím tắt, toast, modal (`<dialog>`), và 9 view điều khiển bằng `page()` signal |
| Component dùng chung | `src/app/shared/icon.ts` (`mm-icon`) | Bộ 30+ icon SVG outline `stroke-width="1.65"` |
| | `src/app/shared/pack.ts` (`mm-pack`) | Minh hoạ bao bì sản phẩm SVG (`carton`, `can`, `bottle`, `water`, `eggs`, `yogurt`, `tissue`, `bag`) |
| Core / dữ liệu mẫu | `src/app/core/models.ts` | Interfaces: `ApiResponse`, `PagedResponse`, `Product`, `Category`, `Supplier`, `InventoryItem`, `StockReceipt`, `Promotion`, `OrderItem`, `Customer`, `LoyaltyPoint`, `Order`, `Role` |
| | `src/app/core/data.ts` | 12 sản phẩm mẫu + 3 khách hàng mẫu |
| | `src/app/core/api.ts` | `gatewayInterceptor` (dùng `sessionStorage['minimart-token']`, phát `CustomEvent('minimart-error')`) |

### Routing / Menu theo role trong `frontend-react`
- Điều hướng nội bộ bằng signal `page()` (KHÔNG dùng Angular Router):
  - **Admin**: `dashboard` (Tổng quan), `pos` (Bán hàng tại quầy), `products` (Sản phẩm), `inventory` (Quản lý kho), `promotions` (Khuyến mãi), `customers` (Khách hàng), `orders` (Đơn hàng), `reports` (Báo cáo).
  - **Cashier**: `pos`, `products`, `customers`, `orders`.
  - **Stockkeeper**: `inventory`.
  - **Customer** *(ngoài phạm vi port này)*: `shop`, `orders`.

---

## 2. Cấu trúc `frontend/` (Angular 21 hiện tại)

| Nhóm | File | Mô tả |
|---|---|---|
| Entry & cấu hình | `angular.json`, `package.json`, `src/main.ts`, `src/app/app.config.ts` | Angular 21 standalone, `provideRouter`, `demoMockInterceptor` + `authInterceptor`, locale `vi` |
| Shell / Layout | `src/app/app.ts`, `src/app/app.html`, `src/app/app.scss` | Navbar dính trên cùng (top bar), hiển thị menu theo `auth.userRole()`, `<router-outlet>`, `<app-chatbot />` |
| Routing & Guard | `src/app/app.routes.ts`, `src/app/core/guards/auth.guard.ts` | `authGuard`, `guestGuard`, `homeRedirectGuard`, `roleGuard` (kiểm tra `route.data['roles']`) |
| Interceptor | `src/app/core/interceptors/auth.interceptor.ts`, `demo-mock.interceptor.ts` | Đính kèm `Authorization: Bearer` từ `localStorage['minimart_token']`, mock `/api/auth/login`, `/api/auth/register`, `/api/customers/by-user/*`, `/api/orders` khi `environment.demoMode = true` |
| Models | `src/app/core/models/api-response.model.ts`, `auth.model.ts` | `ApiResponse<T>`, `LoginRequest`, `RegisterRequest`, `AuthResponse`, `UserInfo` |
| Services | `src/app/core/services/auth.service.ts` | Signals `currentUser`, `isLoggedIn`, `userRole`, `fullName`; `homePathForRole()` (Admin→`/reports`, Cashier→`/pos`, Stockkeeper→`/inventory`, Customer→`/products`); gọi `/api/auth/*` |
| | `src/app/core/services/cart.service.ts` | Signals `items`/`posItems`, `itemCount`/`posItemCount`, `subtotal`/`posSubtotal`; lưu `localStorage` (`minimart_cart`, `minimart_pos_cart`) |
| Data mẫu | `src/app/core/data/demo-catalog.data.ts` | `DEMO_CATALOG_PRODUCTS` (có `sku`, `barcode`, `soldToday`, `sold7d`, `sold30d`), `TOP_SELLING_PRODUCTS` |
| Styles | `src/styles.scss` | `@fontsource/be-vietnam-pro`, design tokens `--color-primary`, `--bg-*`, `.mm-*` helpers |
| Shared | `src/app/shared/components/chatbot/chatbot.component.ts` | Widget chatbot hiện có (giữ nguyên) |

### Routing & Guard hiện có cho 3 role
| Path | Roles được phép | Component |
|---|---|---|
| `/reports` | `Admin` | `DashboardComponent` (`features/reports/dashboard/`) |
| `/pos` | `Cashier`, `Admin` | `PosCheckoutComponent` (`features/pos/pos-checkout/`) |
| `/products` | `Customer`, `Cashier`, `Admin` | `ProductListComponent` (`features/products/product-list/`) |
| `/inventory` | `Stockkeeper`, `Admin` | `StockListComponent` (`features/inventory/stock-list/`) |
| `/orders` | `Customer` *(hiện chưa mở cho Admin/Cashier)* | `OrderHistoryComponent` (`features/orders/order-history/`) |
| `/cart` | `Customer` | `CartComponent` |
| `/login`, `/register` | Guest | `LoginComponent`, `RegisterComponent` |

---

## 3. Bảng ánh xạ màn hình (`frontend-react` → `frontend` Angular)

| # | Màn hình / View trong `frontend-react` | Role | Component Angular tương ứng | Trạng thái | Ghi chú port |
|---|---|---|---|---|---|
| 1 | **Shell chung** (Sidebar thu gọn + Header breadcrumb + đổi 4 theme + chuông thông báo + tài khoản + Footer phím tắt) | Cả 3 role | `src/app/app.ts` + `app.html` + `app.scss` | **Cập nhật** | Chỉ bật shell sidebar cho `Admin`, `Cashier`, `Stockkeeper`; giữ giao diện topbar cũ cho `Customer`/guest để không phá giao diện ngoài phạm vi. Giữ `<app-chatbot />`. |
| 2 | **Tổng quan (`dashboard`) & Báo cáo (`reports`)** | Admin | `features/reports/dashboard/dashboard.component.*` (`/reports`) | **Cập nhật** | Port layout KPI 4 thẻ, biểu đồ doanh thu SVG/CSS thuần, danh sách sản phẩm sắp hết, nút xuất CSV. Giữ logic chuyển kỳ `today / 7d / 30d`, donut SVG và `TOP_SELLING_PRODUCTS` hiện có. |
| 3 | **Bán hàng tại quầy (`pos`)** | Admin, Cashier | `features/pos/pos-checkout/pos-checkout.component.*` (`/pos`) | **Cập nhật** | Port layout 2 cột (lưới/bảng sản phẩm + tìm kiếm/quét mã F2 + lọc danh mục + giỏ hàng bên phải, thanh toán Tiền mặt/Chuyển khoản/Thẻ, tính tiền thừa, modal xác nhận & in hoá đơn). Dùng `CartService` (`posItems`, `posSubtotal`) và `DEMO_CATALOG_PRODUCTS`. |
| 4 | **Sản phẩm (`products`)** | Admin, Cashier *(+ Customer giữ nguyên)* | `features/products/product-list/product-list.component.*` (`/products`) | **Cập nhật (UI cho Admin/Cashier)** | Port chế độ chỉ xem lưới/bảng (ẩn giỏ hàng phải), lọc danh mục, sắp xếp, tìm kiếm, modal thêm sản phẩm (Admin). Đảm bảo không làm hỏng luồng của `Customer`. |
| 5 | **Quản lý kho (`inventory`)** | Admin, Stockkeeper | `features/inventory/stock-list/stock-list.component.*` (`/inventory`) | **Cập nhật** | Port banner cảnh báo sắp hết, KPI tóm tắt, bảng tồn kho chuẩn `.data-table` với badge trạng thái (`Còn hàng` / `Sắp hết` / `Hết hàng`), modal nhập/điều chỉnh tồn kho và modal thêm/sửa sản phẩm kho hiện có. |
| 6 | **Khuyến mãi (`promotions`)** | Admin | **Chưa có – cần tạo (placeholder)** | Tạm để placeholder hoặc ghi chú nếu cần mở route `/promotions` | Hiện Angular chưa có route/service/backend API quản lý khuyến mãi. Theo nguyên tắc không bịa API, sẽ đề xuất tạo route `/promotions` chỉ hiển thị UI demo tĩnh có nhãn rõ ràng **HOẶC** tạm ẩn khỏi menu cho đến khi chốt API. |
| 7 | **Khách hàng (`customers`)** | Admin, Cashier | **Chưa có – cần tạo (placeholder)** | Tạm để placeholder hoặc ghi chú | Hiện Angular chưa có màn hình/service danh sách khách hàng (chỉ có `demoMockInterceptor` cho `/api/customers/by-user/*`). |
| 8 | **Đơn hàng (`orders`) cho Admin/Cashier** | Admin, Cashier | `features/orders/order-history/order-history.component.ts` | **Cập nhật nhẹ / giữ nguyên guard** | Hiện `/orders` chỉ cho `['Customer']`. Để giữ nguyên guard/routing theo role hiện tại, cần bạn xác nhận có mở `/orders` cho `Admin`/`Cashier` không. |
| 9 | **Dialog thông báo tồn kho / Trợ giúp / Đổi theme** | Cả 3 role | Shared component mới (`modal`, `toast`, `icon`, `pack`, `badge`, `empty-state`, `loading`) | **Cần tạo** | Tái sử dụng chung cho cả 3 role, không copy-paste lặp. |
| 10 | **Dialog Đăng nhập demo (`modal === 'login'`)** | — | Không port (giữ `/login` thật của Angular) | Bỏ qua | Angular đã có `LoginComponent` + `AuthService` + `authGuard`. |

---

## 4. So sánh Design Tokens (`frontend-react/src/index.css` vs `frontend/src/styles.scss`)

| Token | `frontend-react` (mặc định `forest`) | `frontend` hiện tại | Hướng xử lý |
|---|---|---|---|
| Font family | `'Be Vietnam Pro', sans-serif` (Google Fonts CDN) | `'Be Vietnam Pro', ...` (`@fontsource/be-vietnam-pro` local) | **Giữ `@fontsource` local** (hoạt động offline, không cần CDN) |
| Font size body | `14px` | `15px` | Chuyển `14px` trong scope layout 3 role (hoặc cập nhật có kiểm soát) |
| `--bg-page` | `#f7f9f7` | `#f6f7f2` | Đồng bộ theo `forest` (`#f7f9f7`) qua `[data-theme]` |
| `--bg-surface` | `#fff` | `#ffffff` | Giữ nguyên |
| `--bg-subtle` | `#eff3ef` | `#f1f6ef` | Đồng bộ `#eff3ef` |
| `--color-primary` | `#2f6744` | `#176b42` | Đồng bộ `#2f6744` cho 4 theme (`forest`, `terracotta`, `teal`, `olive`) |
| `--color-primary-dark` | `#234f33` | `#104a31` | Đồng bộ `#234f33` |
| `--color-primary-soft` | `#e4eee4` | `#eaf1e7` | Đồng bộ `#e4eee4` |
| `--color-primary-border` | `#b7ceb9` | `#b7d3c2` | Đồng bộ `#b7ceb9` |
| `--text-primary` | `#202a24` | `#1e3527` | Đồng bộ `#202a24` |
| `--text-secondary` | `#5c6b61` | `#4e5e54` | Đồng bộ `#5c6b61` |
| `--text-muted` | `#6c7b70` | `#5b6b61` | Đồng bộ `#6c7b70` |
| `--border-color` | `#dfe5df` | `#dce5da` | Đồng bộ `#dfe5df` |
| `--border-strong` | `#c4cfc5` | `#c4d1c1` | Đồng bộ `#c4cfc5` |
| Status (`success` / `warning` / `danger` / `info`) | `#36754a` (`#eaf3e9`) / `#95601c` (`#fff4db`, border `#eddbb1`) / `#b84343` (`#fcecec`) / `#306d97` (`#eaf3fa`) | `#176b42` / `#92400e` / `#b91c1c` / chưa có `info` | Bổ sung `--color-info`, `--color-info-bg`, `--warning-border`, `--product-bg`, `--swatch-*` |
| 4 theme switcher | `forest`, `terracotta`, `teal`, `olive` lưu `localStorage['minimart-theme']` | Chưa có | Thêm vào `styles.scss` theo `[data-theme='...']` mà không phá giao diện `Customer`/guest |
| Sidebar width | `228px` (mở) / `82px` (thu gọn / `<=1199px`) / `64px` (`<=760px`) | Top navbar sticky | Port SCSS thuần trong `app.scss` |
| Radius | `8px` (`lg`), `12px` (`xl`), `16px` (`2xl` dialog), `6px` (`md` badge) | `8px`, `10px`, `14px` | Giữ biến `--radius-sm/md/lg` và bổ sung `--radius-xl: 12px`, `--radius-2xl: 16px` |
| Print CSS | Ẩn shell/dialog header, in gọn `#receipt-content` | Chưa có | Bổ sung `@media print` cho hoá đơn POS |

---

## 5. Khác biệt về dữ liệu / API giữa hai bản

| Khía cạnh | `frontend-react` | `frontend` (Angular) | Quyết định |
|---|---|---|---|
| **Auth token key** | `sessionStorage['minimart-token']` | `localStorage['minimart_token']` + `minimart_user` | **GIỮ cách Angular** |
| **Auth interceptor** | `gatewayInterceptor` (emit `CustomEvent('minimart-error')`) | `authInterceptor` (401/403 gọi `authService.logout()`) + `demoMockInterceptor` | **GIỮ nguyên** `authInterceptor` + `demoMockInterceptor` |
| **Field sản phẩm** | `Product { id: number, sku, price, category, stock, unit, color, shape, label, sub }` | `StoreProduct { id: string, name, category, price, unit, mark, tone, imageUrl?, description? }`, `DemoCatalogProduct` (+ `sku`, `barcode`, `soldToday`, `sold7d`, `sold30d`), `StockItem` (+ `quantity`, `minimum`, `updatedAt`, `costPrice?`, `sellPrice?`) | **GIỮ đúng tên field Angular**, tạo helper map hình minh hoạ SVG `mm-pack` theo `id`/`sku`/`category` (không đổi model gốc) |
| **Giỏ hàng POS** | Signal `cart` trong `App` (không lưu storage) | `CartService.posItems` (`localStorage['minimart_pos_cart']`) | **GIỮ `CartService`** |
| **Khuyến mãi / Điểm tích luỹ** | Mã mẫu `MINI10`, `CHAOBANMOI` + `selectedCustomer` + `usePoints` | `promoEnabled` (5%), `DEMO_MEMBERS` (`discountRate` 2%/5%) | **GIỮ logic Angular**, trình bày theo layout React |
| **Thanh toán POS** | 3 phương thức (`Tiền mặt`, `Chuyển khoản`, `Thẻ`) + nhập tiền khách đưa + tính tiền thừa + modal hoá đơn in được | 2 phương thức (`cash`, `transfer`) + notice hoàn tất | **GIỮ luồng `CartService.clearPos()`**; có thể bổ sung ô tiền khách đưa & modal in hoá đơn phía client (không thêm API) |
| **Báo cáo & Dashboard** | Tính từ mảng `orders` của phiên demo (rỗng ban đầu) + CSV | `FIXED_SERIES` / `FIXED_KPI` / `FIXED_PAYMENT_SPLIT` theo kỳ `today/7d/30d` + `TOP_SELLING_PRODUCTS` + donut SVG + CSV | **GIỮ nguồn dữ liệu Angular** (đã giàu thông tin hơn, không rỗng) |
| **Quản lý kho** | `catalog` với `stock`, chỉ có dialog điều chỉnh số tồn + lý do | `StockItem` (`localStorage['minimart_stock_items']`) + phiếu nhập kho (`minimart_stock_receipts`) + CRUD sản phẩm kho | **GIỮ đủ tính năng Angular**, nâng cấp UI theo chuẩn React |
| **Khách hàng / Khuyến mãi / Đơn hàng (Admin/Cashier)** | State mẫu trong bộ nhớ | Chưa có API/route trong `frontend/` | **KHÔNG bịa API**. Đợi bạn chốt: ẩn khỏi menu hay tạo trang placeholder có nhãn rõ ràng |

---

## 6. Component dùng chung sẽ tạo ở Bước 2

Đặt tại `frontend/src/app/shared/`:
1. `components/icon/icon.component.ts` (`app-icon`) — Bộ icon SVG outline (30+ icon như `mm-icon`).
2. `components/pack-illustration/pack-illustration.component.ts` (`app-pack-illustration`) — Minh hoạ bao bì SVG tương thích `StoreProduct` / `DemoCatalogProduct` (fallback sạch nếu không khớp mã).
3. `components/badge/badge.component.ts` (`app-badge`) — `success`, `warning`, `danger`, `info`, `primary`.
4. `components/modal/modal.component.ts` (`app-modal`) — Hộp thoại accessible (ESC để đóng, click backdrop, focus-trap cơ bản, hỗ trợ print).
5. `components/toast/toast.component.ts` (`app-toast`) + `core/services/toast.service.ts` — Thông báo nổi tự ẩn.
6. `components/empty-state/empty-state.component.ts` (`app-empty-state`) — Trạng thái rỗng có icon, tiêu đề, mô tả, action slot.
7. `components/loading/loading.component.ts` (`app-loading`) — Spinner đồng bộ design token mới.
8. `components/pagination/pagination.component.ts` (`app-pagination`) — Phân trang tái sử dụng cho bảng/lưới.

---

## 7. Kế hoạch commit theo từng giai đoạn

1. **Bước 2 – Nền tảng dùng chung**: `feat(ui): thiết lập design tokens, layout sidebar 3 role và shared components`
2. **Bước 3a – Admin**: `feat(admin): port giao diện dashboard báo cáo từ bản React`
3. **Bước 3b – Cashier / POS**: `feat(pos): port giao diện bán hàng tại quầy từ bản React`
4. **Bước 3c – Stockkeeper**: `feat(inventory): port giao diện quản lý kho từ bản React`
5. **Bước 3d – Products (UI Admin/Cashier)**: `feat(products): đồng bộ giao diện danh sách sản phẩm cho admin và thu ngân`
6. **Bước 4 & 5 – Kiểm tra & Báo cáo**: `docs: thêm báo cáo kết quả port giao diện react sang angular`

---

## 8. Điểm cần bạn duyệt / quyết định trước khi qua Bước 2

1. **Mục menu chưa có API/route** (`Khuyến mãi`, `Khách hàng`, `Đơn hàng` cho Admin/Cashier):
   - *Phương án an toàn (mặc định)*: Tạm **ẩn** khỏi sidebar để không tạo route chết, chỉ hiện các mục đang chạy thật (`/reports`, `/pos`, `/products`, `/inventory`). Hoặc nếu bạn muốn thấy đầy đủ mục như bản mẫu, tôi sẽ tạo placeholder tĩnh có nhãn *"Chưa kết nối API"*.
2. **Thứ tự mặc định của 4 theme**: Đặt mặc định là `forest` (`#2f6744`) giống `frontend-react`, cho phép chuyển sang `terracotta`, `teal`, `olive` ngay trên header.
3. **Ảnh sản phẩm**: Giữ `imageUrl` nếu sản phẩm có ảnh thật, fallback sang `app-pack-illustration` (SVG) giống bản React cho sản phẩm mẫu.

Vui lòng xác nhận **duyệt kế hoạch** (và góp ý nếu muốn đổi phương án ở mục 8) để tôi bắt đầu **Bước 2**.

---

## 9. Bảng đối chiếu Pixel-Parity: Shell & Dashboard (`/reports`)

> **Phương pháp**: Chạy song song `frontend-react` (`http://localhost:5173`) và `frontend` Angular (`http://localhost:4200`), chụp ảnh bằng Chrome headless CDP cùng role `Admin`, theme `forest`, tại 7 độ rộng `1920`, `1600`, `1366`, `1199`, `1000`, `760`, `480` (lưu tại `docs/ui-parity/react-dashboard-*.png` và `docs/ui-parity/angular-reports-*.png`).

| Khu vực | Bản React (`frontend-react`) | Bản Angular (trước pass sửa) | Bản Angular (sau pass sửa) | Trạng thái |
|---|---|---|---|---|
| **Sidebar width** | `228px` / `82px` (`<=1199`) / `64px` (`<=760`) | `228px` / `82px` / `64px` | `228px` / `82px` / `64px` | Khớp pixel |
| **Brand `MiniMart`** | `25px`, `weight: 700`, `tracking: -1px` | `24px`, `-0.8px` | `25px`, `weight: 700`, `tracking: -1px` | Khớp pixel |
| **Branch box** | `margin: 12px 16px 24px`, `gap: 12px`, `MiniMart Quy Nhơn` xuống 2 dòng | `margin: 4px 16px 22px`, bị cắt `...` | `margin: 12px 16px 24px`, xuống 2 dòng | Khớp pixel |
| **Nav label** | `11px`, `tracking: 1.7px`, `pb-3` | `tracking: 1.5px` | `11px`, `tracking: 1.7px`, `pb-3` | Khớp pixel |
| **Nav item** | `min-h: 48px`, `Bán hàng tại quầy` xuống 2 dòng; `Tổng quan` + icon `grid` | `46px`, bị cắt `...`; nhãn dài `Tổng quan & Báo cáo` | `48px`, xuống 2 dòng; nhãn `Tổng quan` + icon `grid` | Khớp pixel |
| **Sidebar bottom (`<=1199px`)** | Ẩn toàn bộ (cả nút Trợ giúp & version dot) | Vẫn hiện icon `?` và dot xanh | Ẩn toàn bộ `.bo-sidebar-bottom` ở `<=1199px` | Khớp pixel |
| **Header** | `h: 76px`, `px-8` (`32px`) / `px-6` (`24px` `<1024px`) / `8px 12px` (`<=760px`) | `px: 28px` | `h: 76px`, `32px` / `24px` / `8px 12px` | Khớp pixel |
| **Bộ chọn 4 theme** | `hidden lg:flex` (`>=1024px` hiện, `<1024px` ẩn), `gap: 8px`, nút `28×36px` | Bị ẩn sớm ở `<=1199px`, `gap: 4px`, nút `30×36px` | `1023: none`, `1024: flex`, `1199: flex`, `gap: 8px`, `28×36px` | Khớp pixel |
| **Divider header** | `hidden sm:block` (`>=640px`) | Ẩn ở `<=760px` | Ẩn ở `<=639px` | Khớp pixel |
| **Footer** | `font-size: 10px`, `padding: 16px 0 0` (`h: 32px`) | `11px`, `padding: 16px 0 20px` (`h: 58px`) | `10px`, `padding: 16px 0 0` | Khớp pixel |
| **Heading `h1`** | `Tổng quan`, `25px/600`, `126×38px` (`line-height: 1.5`) | `254×31px` (`line-height: 1.25`) | `Tổng quan`, `25px/600`, `126×38px` | Khớp pixel |
| **KPI Grid** | `xl:4` (`>=1280`), `sm:2` (`640–1279`), `1` (`<640`) | `<=1199` / `<=600` | `>=1280: 4`, `640–1279: 2`, `<640: 1` | Khớp pixel |
| **KPI Card** | Label `14px/400` + icon `20px`, value `30px/600`, `mt-5` (`20px`), màu `#202a24` | Label `13px/500`, icon `18px`, value `28px`, đổi màu xanh/vàng/xanh dương | Label `14px/400` + icon `20px`, value `30px/600`, `mt-5`, màu `#202a24` | Khớp pixel |
| **Chart & Ops Grid** | `xl: 1.6fr 1fr`, `gap: 20px`, thumb tồn kho `56×56px`, `py-4` | `<=1199`, thumb `54×54px`, `py-3.5` | `>=1280: 1.6fr 1fr`, `gap: 20px`, thumb `56×56px`, `py-4` | Khớp pixel |

### Khác biệt có chủ đích (giữ nguyên theo quyết định đã duyệt)
1. Menu sidebar chỉ hiện 4 mục đã có route/API thật (`Tổng quan`, `Bán hàng tại quầy`, `Sản phẩm`, `Quản lý kho`); ẩn 3 mục chưa có API (`Khuyến mãi`, `Khách hàng`, `Đơn hàng`).
2. Giữ nguyên dữ liệu và tính năng Angular ở `/reports`: chuyển kỳ `Hôm nay / 7 ngày / 30 ngày`, donut cơ cấu thanh toán SVG, Top mặt hàng bán chạy, bảng Đơn hàng gần đây, nút `Xuất báo cáo CSV`.
3. Giữ nguyên nút Đăng xuất thật trên header (không thay bằng modal đổi role demo) và widget `<app-chatbot />`.

---

## 10. Khảo sát Backend cho 3 trang mở rộng (Bước 0 – Phần 1)

| Service / Gateway prefix | Endpoint đã có thật | Chưa có (phải dùng demo `localStorage` / ghi chú rõ) |
|---|---|---|
| **PromotionService** (`/api/promotions`, port `5004`, Auth Bearer) | `GET /api/promotions`, `GET /api/promotions/code/{code}`, `POST /api/promotions/calculate`, `POST /api/promotions/record-usage`, `POST /api/promotions/rollback-usage`, `GET /api/promotions/usages/stats` | **Chưa có CRUD** (`POST`/`PUT`/`PATCH`/`DELETE /api/promotions/{id}`) → UI tạo/sửa/bật-tắt/xoá lưu demo ở `localStorage['minimart_promotions']` |
| **CustomerService** (`/api/customers`, port `5006`, Roles: `Customer,Cashier,Admin`) | `GET /api/customers`, `GET /api/customers/{id}`, `GET /api/customers/by-phone/{phone}`, `GET /api/customers/by-user/{userId}`, `POST /api/customers`, `PUT /api/customers/{id}`, `PATCH /api/customers/{id}/status`, `GET /api/customers/stats/tiers`, `POST /api/customers/lookup`, `GET/PUT /api/customers/me`, `points/*` | **Chưa có `DELETE /api/customers/{id}`** → thao tác xoá trên UI thực hiện soft-delete (`status`) hoặc demo `localStorage['minimart_customers']` khi offline/demo |
| **OrderService** (`/api/orders`, port `5005`, Roles: `Customer,Cashier,Admin`) | `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders`, `POST /api/orders/{id}/cancel`, `GET /api/orders/stats/revenue`, `GET /api/orders/stats/best-selling`, `GET /api/orders/stats/customers` | — (dùng thêm `localStorage['minimart_back_orders']` để hiển thị ngay các đơn tạo từ POS ở chế độ client/demo mà không phá luồng `OrderHistoryComponent` của Customer tại `/orders`) |


