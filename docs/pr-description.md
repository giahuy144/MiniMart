# PR: Tích hợp giao diện React + nối API thật + trang Hồ sơ cá nhân (`feature/react-ui-api-wiring` → `feature/customer-portal`)

## 1. Mục tiêu
- Đồng bộ giao diện **3 role nội bộ (`Admin`, `Cashier`, `Stockkeeper`)** từ bản tham khảo `frontend-react` sang Angular 21 với 4 theme (`forest` mặc định, `terracotta`, `teal`, `olive`), giữ nguyên giao diện và luồng `Customer` / guest hiện có.
- Gộp 3 nhánh backend (`feat/order-service`, `feat/inventory-promotion`, `feature/product-api-integration`) và nối frontend với **API thật** qua API Gateway (`http://localhost:5000`).
- Bổ sung trang **Hồ sơ cá nhân (`/profile`)** cho cả 4 role được hỗ trợ.

## 2. Thay đổi theo nhóm

### Giao diện & nền tảng frontend
- Design tokens, layout sidebar/header/footer 3 role và shared components (`app-icon`, `app-pack-illustration`, `app-badge`, `app-modal`, `app-toast`, `app-empty-state`, `app-loading`, `app-pagination`).
- Các màn hình đã port & đồng bộ pixel: `/reports` (Tổng quan), `/pos` (POS), `/products` (Admin/Cashier), `/inventory` (Kho), `/back-orders` (Đơn hàng nội bộ, tách biệt với `/orders` của Customer), `/customers` (Khách hàng), `/promotions` (Khuyến mãi).

### Nối API thật (`environment.demoMode = false`)
- **Sản phẩm & Kho**: `ProductApiService`, `InventoryApiService`, `CatalogFacadeService` (ghép theo `productId` số, làm mới cache sau thanh toán/nhập kho). Áp dụng thống nhất cho `/pos`, `/products` (cả Admin/Cashier lẫn **Customer**), `/cart` (đối chiếu giá/tồn kho khi tải giỏ), `/inventory` và Dashboard (`Cần bổ sung hàng`, `Top bán chạy`).
- **Khách hàng**: `CustomerApiService` — `GET/POST/PUT /api/customers`, `PATCH /api/customers/{id}/status` (ngưng hoạt động/kích hoạt lại), `GET /api/customers/by-phone/{phone}`, `GET /api/customers/{id}/orders`.
- **Khuyến mãi**: `PromotionApiService` — Admin CRUD (`GET/POST/PUT/DELETE /api/promotions`), Cashier chỉ đọc và gọi `POST /api/promotions/calculate` (không gọi `record-usage` riêng).
- **Đơn hàng**: `OrderApiService` — POS thanh toán qua `POST /api/orders` (tự trừ kho, áp & ghi nhận mã, đổi/cộng điểm đúng **1 lần**), `/back-orders` (lọc, phân trang, xem chi tiết, in lại, hủy đơn có hoàn kho/điểm/mã), Dashboard `Đơn hàng gần đây` không fallback dữ liệu mẫu khi `demoMode=false`.
- **Hồ sơ cá nhân (`/profile`)**: `ProfileApiService` + `ProfileComponent` (lazy-load, `authGuard`). Admin/Cashier/Stockkeeper dùng layout backoffice `.bo-*`; Customer dùng layout storefront kèm thẻ thành viên, tiến độ hạng (`Customer.UpdateTier`), lịch sử điểm, đơn hàng gần đây và đổi mật khẩu.

### Backend & Xác thực
- **`CustomerService`**: bỏ cột `Version` khỏi model/DbContext/service để chạy trên DB dev cũ mà **không sửa DB**; thay bằng `ExecuteUpdateAsync` nguyên tử + kiểm tra idempotency `(CustomerId, ReferenceId, TransactionType)` trong transaction (`CustomerService.Tests` **27/27 PASS**).
- **`AuthService` + `CustomerService`**: bắt buộc `PhoneNumber` (`^(\+84|0)[0-9]{8,10}$`) khi đăng ký; `AuthService` gọi nội bộ `POST /api/customers` bằng `X-Internal-Key` để tạo hồ sơ khách kèm SĐT; có bù trừ xoá `User` nếu lỗi (và kiểm tra `GET /api/customers/by-user/{id}` trước khi bù trừ nếu timeout). `GetOrCreateMeAsync` trả **400** thay vì 500 cho tài khoản cũ chưa có hồ sơ.
- **Xử lý role chưa hỗ trợ ở frontend**: không hỗ trợ `PromotionManager` (`promo@gmail.com`) ở UI — tự xoá phiên, ở lại `/login` và hiện `"Tài khoản này chưa được hỗ trợ trên giao diện hiện tại."` (cả khi F5, không vòng lặp).

## 3. Ảnh hưởng tới service khác (khi gộp nhánh)
- **`ApiGateway` (`ocelot.json`, `ocelot.Docker.json`)**: tách route `Promotion` (`GET`/calculate mở cho user đăng nhập; `POST/PUT/DELETE` yêu cầu `Admin,PromotionManager`); cập nhật route `/api/inventory/import-receipts`.
- **`OrderService`, `ProductService`, `InventoryService`, `PromotionService`**: giữ nguyên logic nghiệp vụ đã gộp; dọn sạch file `bin/`/`obj/`/`logs/` khỏi git index.
- **`AuthService`**: thêm cấu hình `Services:CustomerServiceUrl` (`http://localhost:5006`) và `InternalApi:Key` (dev key có sẵn; production cấp qua biến môi trường).

## 4. Cách chạy & kiểm tra
```powershell
# 1. Build backend (1 lần)
dotnet build backend/MiniMart.sln

# 2. Chạy 8 service (--no-build) ở cổng mặc định 5000..5007
$env:DOTNET_ROLL_FORWARD = "Major"
$env:ASPNETCORE_ENVIRONMENT = "Development"
# Auth 5001, Product 5002, Inventory 5003, Promotion 5004, Order 5005, Customer 5006, Report 5007, Gateway 5000

# 3. Frontend (demoMode = false)
cd frontend
.\node_modules\.bin\ng.cmd build
- **`ng test --watch=false`**: **15/15 test files, 90/90 tests PASS**.
- **Danh mục sản phẩm Customer (`/products`)**: đã sửa từ mảng cứng sang dữ liệu thật (`customerCategoryChips()`), hiển thị số đếm chính xác (`Tất cả (5)`, `Sữa & Sản phẩm từ sữa (1)`, `Mì ăn liền & Đồ khô (1)`, `Nước giải khát (2)`, `Bánh kẹo & Ăn vặt (1)`), ẩn danh mục rỗng (`Gia vị & Đồ hộp`), không gọi `/api/inventory/*`, chuẩn hoá so sánh không phân biệt hoa thường/dấu, fallback `"Chưa phân loại"`, cập nhật `category` trong `CartService.reconcileWithCatalog()`. Chi tiết: `docs/category-audit.md`.
- **Thay đổi hành vi truy cập (Guest Access)**: khách chưa đăng nhập xem được `/`, `/products` (storefront + danh mục thật) và `/cart` (xem/sửa/xoá giỏ `localStorage`). Đặt hàng cần đăng nhập (`/cart` hiện nút `"Đăng nhập để đặt hàng"` → `/login?returnUrl=/cart`, đăng nhập xong quay lại `/cart` với giỏ còn nguyên). `/orders`, `/profile` và 6 trang backoffice chuyển về `/login?returnUrl=...`. Hết phiên `401` trên trang công khai chỉ xoá phiên (giữ nguyên giỏ) và hiện toast `"Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại"`, không ép rời trang. Khi bấm **Đăng xuất chủ động**, hệ thống xoá cả `minimart_cart` và `minimart_pos_cart` để bảo vệ riêng tư trên máy dùng chung. Chatbot hoạt động 100% phía client (không gọi API cần token). Chi tiết: `docs/guest-access.md`.
```
- **Tài khoản demo (mật khẩu `123456`)**: `admin@gmail.com`, `cashier@gmail.com`, `stock@gmail.com`, `customer@gmail.com`. `promo@gmail.com` bị chặn đúng thiết kế ở `/login`.

## 5. Thay đổi code chung của nhóm
- **`authInterceptor` & `AuthService.handleAuthError`**:
  - **401 Unauthorized**: giữ nguyên hành vi cũ (đăng xuất, xoá phiên và chuyển về `/login`).
  - **403 Forbidden**: **KHÔNG đăng xuất** nữa; hiện toast tiếng Việt `"Bạn không có quyền thực hiện thao tác này"` (qua `ToastService`) và để lỗi tiếp tục trả về cho nơi gọi tự xử lý. Lý do: tránh bị đăng xuất nhầm khi một API phụ từ chối quyền. Đã thêm unit test trong `auth.interceptor.spec.ts`.
  - Đã rà soát toàn bộ nơi dùng `status === 403` / `handleAuthError` / `logout()`: không còn component nào phụ thuộc vào hành vi cũ (các trang đều tự hiển thị thông báo tiếng Việt phù hợp khi nhận 403).

## 6. Kết quả kiểm tra thống kê backend (CHỈ ĐỌC, không sửa code)
- **`GET /api/orders/stats/best-selling`** và **`GET /api/orders/stats/revenue`**:
  - Đã thử tạo đơn `ORD-20261221043929-C736C2` (3 × `productId=2`, tổng `15.000đ`), kiểm tra thấy số liệu tăng đúng, sau đó hủy đơn và kiểm tra lại thấy **cả hai endpoint đều đã loại trừ đơn đã hủy** đúng thiết kế.
  - Xác nhận trong code tại `backend/src/OrderService/Controllers/OrdersController.cs` (hàm `BuildValidPaidOrdersQuery`, dòng **377–380**): lọc chặt `Where(o => (o.Status == "Confirmed" || o.Status == "Completed") && o.PaymentStatus == "Paid")`.
  - *(Lưu ý nhỏ không thuộc phạm vi PR)*: `OrderDetails` chưa lưu giá vốn tại thời điểm bán nên `CostAmount` đang trả `null` (`OrdersController.cs:331`).

## 7. Hạn chế đã biết & việc đồng đội cần lưu ý
- **Customer `/products` không hiển thị tồn kho**: do role `Customer` không có quyền gọi `/api/inventory/stock`; trường hợp đặt vượt tồn sẽ bị backend từ chối với lỗi HTTP `400` kèm thông báo rõ ràng.
- **Ảnh sản phẩm phụ thuộc Unsplash**: toàn bộ 5 sản phẩm thật dùng URL tuyệt đối `images.unsplash.com` (không phụ thuộc route Ocelot, nhưng cần Internet để tải; nếu lỗi/bị chặn mạng, lưới Customer đã có fallback `(error)` hiển thị khung minh hoạ, không vỡ layout).
- **Tài khoản thử còn trong Auth DB dev** (không chạy lệnh xoá DB): `nophone1@example.com`, `dupphone1@example.com`, `custok_164710@example.com`, `testcust_162756@example.com`, `custok2_164743@example.com`, `pwdtest_113118@example.com` (các hồ sơ Customer tương ứng đã được vô hiệu hoá bằng `PATCH /status`).
- DB dev cũ `minimart_dev_customer`: thiếu `Version` (đã gỡ khỏi code), `PhoneNumber NOT NULL` (đã bắt buộc SĐT ở đăng ký), có thể thiếu unique index `Customers.UserId` và `PointHistories (CustomerId, ReferenceId, TransactionType)` (chưa thêm `SELECT ... FOR UPDATE` do unit test dùng EF InMemory).
- Backend chưa có `POST /api/customers/me` nên tài khoản cũ chưa có hồ sơ (`testcust_162756@example.com`) chỉ hiện thông báo rõ ở `/profile`.
- **Role `PromotionManager`** chưa được hỗ trợ ở frontend theo quyết định đã chốt.
- **Docker/Production**: cần cấu hình biến môi trường `Services__CustomerServiceUrl` và `InternalApi__Key` cho `AuthService`.
- **Lưu ý DB đồng đội**: nếu DB đã có cột `Customers.Version INT NOT NULL DEFAULT 1`, code mới vẫn chạy bình thường.
