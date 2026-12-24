# Nhật ký phát triển — Nhánh Quét mã vạch & Hộp thư khách hàng

---

## Phần 1: Quét mã vạch (POS Barcode / Camera / Phone Scan)
- **Ngày:** Trước 2026-12-23
- **Chức năng:**
  - Quét mã vạch sản phẩm trên màn hình POS (`/pos`) bằng đầu đọc USB, camera trực tiếp (`@zxing/browser`, `@zxing/library`), hoặc ghép nối điện thoại qua mã QR (`qrcode`).
- **Luồng hoạt động:**
  - Frontend (`/pos`) đọc mã vạch từ camera/thiết bị, gọi API tìm sản phẩm theo barcode qua API Gateway tới `ProductService` và thêm vào giỏ hàng POS.
- **Cách test:**
  - Unit test tại `backend/tests/PosBarcode.Tests` và frontend Vitest.
- **Việc còn thiếu:**
  - Tích hợp API khuyến mãi & thanh toán POS thật (hiện mới có bật/tắt ưu đãi cục bộ 5% trên `/pos`).

---

## Phần 3: Admin & Thu ngân gửi tin nhắn kèm mã giảm giá vào hộp thư
- **Ngày:** 2026-12-24
- **Chức năng:**
  - **Phân quyền ở máy chủ:**
    - `Admin`: tạo/sửa/xóa mã giảm giá (bật/tắt cờ `AllowCashierSend`), gửi mã cho 1 khách, 1 hạng (`Tier`), hoặc tất cả (`All`), và xem lịch sử gửi (`GET /api/customers/inbox/history`).
    - `Cashier` (Thu ngân): chỉ gửi mã có sẵn mà Admin cho phép (`AllowCashierSend == true`), cho từng khách hàng một (`TargetType == "Customer"`), không được tạo/sửa/xóa mã.
  - **Luồng gửi & Quy tắc mã:**
    - Tìm khách theo SĐT, tên hoặc email; nếu khách chưa có tài khoản (`UserId == null`) thì báo rõ và gợi ý in phiếu.
    - Chống gửi trùng cùng một mã cho cùng một khách.
    - Lưu người gửi (`SenderUserId`, `SenderName`, `SenderRole`), người nhận (`CustomerId`), mã (`PromoCode`) và thời gian gửi (`CreatedAt`).
    - Mã đã sử dụng (`PromotionUsages`) hoặc hết hạn bị từ chối khi áp dụng.
  - **Hiển thị hộp thư khách hàng:**
    - Hiện mã giảm giá, mức giảm, điều kiện áp dụng, hạn dùng, nút sao chép mã và trạng thái (`Chưa dùng`, `Đã dùng`, `Hết hạn`).
- **Cách test:**
  - `dotnet build` cho `PromotionService` và `CustomerService` (0 lỗi).
  - `npm run build` cho `frontend` Angular.
- **Việc còn thiếu:**
  - Chưa chạy end-to-end với MySQL live trên môi trường Docker/dev (cần bổ sung cột `AllowCashierSend` trên bảng `Promotions` và `SenderUserId`, `SenderName`, `SenderRole` trên bảng `CustomerInboxMessages` nếu dùng DB cũ).
- **Ngày:** 2026-12-23
- **Chức năng:**
  - **Quét mã vạch & tự động sinh mã vạch:** Khi tạo sản phẩm mới trong `ProductBusinessService.CreateProductAsync` mà để trống `Barcode`, hệ thống tự động sinh mã vạch 13 số bắt đầu bằng `893` và kiểm tra trùng lặp.
  - **Khách hàng (`Customer`):** Icon hộp thư (`mail`) đặt bên trái tên khách hàng trên thanh header ([app.html](file:///d:/SOA/MiniMart/frontend/src/app/app.html)), dẫn tới `/notifications`; xem danh sách thư (mới nhất trước, phân trang), xem chi tiết thư, đếm số thư chưa đọc, đánh dấu đã đọc 1 thư, đánh dấu đã đọc tất cả.
  - **Admin & Thu ngân (`Cashier`) & Service nội bộ:** Soạn/gửi thư cho 1 khách hàng (`Customer`), 1 hạng khách (`Tier`), hoặc tất cả (`All`) với 3 loại thư: `General` (thông báo chung), `Promotion` (khuyến mãi kèm mã), `Discount` (sản phẩm giảm giá).
  - Tự động bỏ qua khách vãng lai (`UserId == null`) và khách bị khóa (`IsActive == false`).
- **File đã tạo / sửa:**
  - Tạo mới:
    - [CustomerInboxMessage.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Models/CustomerInboxMessage.cs)
    - [CustomerInboxDtos.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/DTOs/CustomerInboxDtos.cs)
    - [SendInboxMessageValidator.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Validators/SendInboxMessageValidator.cs)
    - [CustomerInboxService.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Services/CustomerInboxService.cs)
    - [CustomerInboxController.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Controllers/CustomerInboxController.cs)
    - [CustomerInboxServiceTests.cs](file:///d:/SOA/MiniMart/backend/tests/CustomerService.Tests/CustomerInboxServiceTests.cs)
  - Chỉnh sửa:
    - [CustomerDbContext.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Data/CustomerDbContext.cs)
    - [Program.cs](file:///d:/SOA/MiniMart/backend/src/CustomerService/Program.cs)
- **Bảng dữ liệu (`CustomerInboxMessages` trong `minimart_dev_customer`):**
  - `Id` (PK), `CustomerId` (FK -> `Customers.Id`), `Type` (`General`/`Promotion`/`Discount`), `Title`, `Content`, `PromoCode`, `ReferenceId`, `IsRead`, `ReadAt`, `CreatedAt`.
  - Tạo bảng bằng `CREATE TABLE IF NOT EXISTS` trong `CustomerService/Program.cs` (chạy lại an toàn, không mất dữ liệu cũ).
- **API (qua `/api/customers` trên `ApiGateway`):**
  - `GET /api/customers/me/inbox?page=1&pageSize=10` (`Customer`)
  - `GET /api/customers/me/inbox/unread-count` (`Customer`)
  - `GET /api/customers/me/inbox/{id}` (`Customer`)
  - `POST /api/customers/me/inbox/{id}/read` (`Customer`)
  - `POST /api/customers/me/inbox/read-all` (`Customer`)
  - `POST /api/customers/inbox/send` (`Admin` hoặc `X-Internal-Key`)
- **Luồng hoạt động:**
  - Khách hàng đăng nhập bằng JWT (`RoleConstants.Customer`); Controller lấy `UserId` (GUID) từ token (`ClaimTypes.NameIdentifier` / `sub`), ánh xạ sang `Customers.Id` và lọc mọi truy vấn theo `CustomerId` đó (khách A không thể đọc/sửa thư của khách B).
  - Admin hoặc service nội bộ (khuyến mãi / giảm giá) gọi `POST /api/customers/inbox/send` (hoặc inject `ICustomerInboxService.SendAsync`).
- **Cách test:**
  - Chạy `dotnet test backend/tests/CustomerService.Tests/CustomerService.Tests.csproj` (gồm các test: khách A đọc thư khách B, gửi `All` bỏ qua `UserId == null`, gửi theo `Tier`, phân trang, đếm chưa đọc, đánh dấu đã đọc).
- **Việc còn thiếu:**
  - Giao diện Frontend cho hộp thư khách hàng và trang Admin soạn thư.
  - Chạy `dotnet test` trực tiếp trên máy người dùng (trong môi trường sandbox bị chặn quyền đọc `NuGet.Config`).

---

## Phần 4: Sửa lỗi phân quyền xem sản phẩm, thiếu cột `AllowCashierSend` và lỗi trừ kho `InventoryService`
- **Ngày:** 2026-12-24
- **Nguyên nhân & Khắc phục:**
  1. **Xem sản phẩm khi chưa đăng nhập (`ProductService`):**
     - `ProductsController` trước đây trả về `CostPrice` ở các endpoint công khai (`GET /api/products`, `by-ids`, `{id}`, `barcode/{barcode}`) và chưa gắn `[Authorize]` cho `POST/PUT/PATCH/DELETE`.
     - Đã sửa [ProductsController.cs](file:///d:/SOA/MiniMart/backend/src/ProductService/Controllers/ProductsController.cs) và [CategoriesController.cs](file:///d:/SOA/MiniMart/backend/src/ProductService/Controllers/CategoriesController.cs): giữ `[AllowAnonymous]` cho các endpoint `GET`, chỉ trả về `CostPrice` khi người dùng đã đăng nhập với vai trò nội bộ (`Admin`, `Cashier`, `Stockkeeper`), và gắn `[Authorize(Roles = "Admin,Stockkeeper")]` cho các endpoint thêm/sửa/xóa.
  2. **Lỗi `Unknown column 'p.AllowCashierSend' in 'field list'` (`PromotionService`):**
     - Bảng `promotions` trong `minimart_dev_promotion` và [minimart_dev.sql](file:///d:/SOA/MiniMart/backend/database/minimart_dev.sql) thiếu cột `AllowCashierSend`.
     - Đã cập nhật [minimart_dev.sql](file:///d:/SOA/MiniMart/backend/database/minimart_dev.sql), tạo script migration idempotent [20261224_fix_missing_columns_and_stocks.sql](file:///d:/SOA/MiniMart/backend/database/migrations/20261224_fix_missing_columns_and_stocks.sql), và bổ sung tự động kiểm tra/thêm cột `AllowCashierSend` (`DEFAULT 0`) khi `PromotionService` khởi động ([Program.cs](file:///d:/SOA/MiniMart/backend/src/PromotionService/Program.cs)).
  3. **Lỗi `"Lỗi kết nối đến Inventory Service khi kiểm tra tồn kho"` / `"Đã xảy ra lỗi trong quá trình xử lý hệ thống."` khi thanh toán (`OrderService` & `InventoryService`):**
     - Nguyên nhân gốc là `InventoryService` trả HTTP 500 do thiếu các cột mới trong bảng `StockTransactions` (`BatchId`, `Type`, `ReferenceCode`, `UnitCost`, `CreatedAt`), còn `OrderOrchestrationService` cố deserialize `ApiResponse<bool>` khi gặp HTTP 500 nên văng `JsonException` và báo lỗi chung.
     - Đã sửa [OrderOrchestrationService.cs](file:///d:/SOA/MiniMart/backend/src/OrderService/Services/OrderOrchestrationService.cs) để đọc raw response, ghi log đầy đủ status code + nội dung lỗi gốc từ `InventoryService`, và bổ sung tự động thêm các cột thiếu trên `StockTransactions` + đồng bộ bảng `Stocks` từ `minimart_dev_product.products` khi [InventoryService/Program.cs](file:///d:/SOA/MiniMart/backend/src/InventoryService/Program.cs) khởi động.
  4. **Trang đầu tiên lỗi khi chưa đăng nhập (`ProductListComponent`):**
     - `loadExpiryOffers()` gọi `inventoryApi.getExpiringBatches(30)` (cần đăng nhập) ngay cả khi khách chưa đăng nhập. Đã sửa [product-list.component.ts](file:///d:/SOA/MiniMart/frontend/src/app/features/products/product-list/product-list.component.ts) để chỉ gọi khi `this.auth.isLoggedIn()`.
