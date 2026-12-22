# HỆ THỐNG QUẢN LÝ SIÊU THỊ MINI (MINIMART)
### Học phần: Kiến trúc hướng dịch vụ (SOA) — Năm học 2026 – 2027
**Trường Đại học Quy Nhơn — Khoa Công nghệ Thông tin**  
**Giảng viên hướng dẫn:** Võ Thị Mỹ

---

## 1. Giới thiệu & Công nghệ sử dụng

**MiniMart** là hệ thống quản lý bán hàng và kho cho siêu thị mini, xây dựng theo kiến trúc **Hướng dịch vụ (SOA - Service-Oriented Architecture)** gồm API Gateway, 7 microservices độc lập và ứng dụng web SPA.

- **Backend:** `.NET 9`, `ASP.NET Core Web API`, `Ocelot` (API Gateway), `Entity Framework Core` (`Pomelo.EntityFrameworkCore.MySql` & `InMemory`), `JWT Bearer Authentication`, `Swagger / OpenAPI`, `xUnit` (unit test).
- **Database:** `MySQL` (mô hình Database-per-service).
- **Frontend:** `Angular 21` (Standalone Components, Signals), `TypeScript`, `SCSS`, `@zxing/browser` & `@zxing/library` (giải mã barcode/QR đa nền tảng iOS & Android), `qrcode` (tạo mã QR ghép nối điện thoại), `Vitest` (unit test).

---

## 2. Thành viên nhóm & Phân công nhiệm vụ

| STT | Họ và tên | Vai trò / Phụ trách | Phạm vi dịch vụ |
| :-: | :--- | :--- | :--- |
| 1 | **Phan Nguyễn Gia Huy** | Trưởng nhóm / Kiến trúc | Tổng quan, API Gateway, Kiến trúc SOA, Điều phối tổng hợp |
| 2 | **Hồ Minh Chí** | Thành viên | **Product Service** (Sản phẩm, danh mục, nhà cung cấp, barcode) |
| 3 | **Trần Thị Mỹ Thu** | Thành viên | **Inventory Service** (Tồn kho, nhập kho) & **Promotion Service** (Khuyến mãi) |
| 4 | **Võ Thị Kiều Trang** | Thành viên | **Order Service** (Đơn hàng, chi tiết đơn, thanh toán, điều phối luồng mua hàng) |
| 5 | **Trần Bảo Việt** | Thành viên | **Customer Service** (Khách hàng, tích điểm) & **Report Service** (Báo cáo thống kê) |

- **Phụ trách cá nhân (người thực hiện nhánh này):** **Quét mã vạch (POS Barcode / Camera / Phone Scan), Hộp thư và Khuyến mãi** *(Lưu ý: tính năng Hộp thư hiện chưa có module/API hoàn chỉnh trong mã nguồn — trạng thái: **chưa hoàn thành**; phần Khuyến mãi trên màn hình `/pos` mới dừng ở mức bật/tắt ưu đãi cục bộ 5% — tích hợp API khuyến mãi & thanh toán POS thật: **chưa hoàn thành**)*.

---

## 3. Kiến trúc tổng thể hệ thống (SOA)

- **Client (Frontend Angular):** Giao diện SPA kết nối tập trung qua **API Gateway** (hoặc qua proxy `/api` của Angular dev server khi phát triển).
- **API Gateway (Ocelot):** Đóng vai trò Reverse Proxy, điểm vào duy nhất (Single Point of Entry), định tuyến request, xác thực JWT và CORS.
- **7 Microservices độc lập:** Mỗi service sở hữu cơ sở dữ liệu riêng, giao tiếp qua HTTP/RESTful API (`IHttpClientFactory`).
- **Thư viện dùng chung (`MiniMart.Shared`):** Chuẩn hóa `ApiResponse<T>`, `PagedResponse<T>`, `GlobalExceptionMiddleware` và cấu hình JWT Bearer dùng chung.

```text
                  ┌─────────────────────────────────────────┐
                  │        Client (Angular 21 SPA)          │
                  │         http://localhost:4200           │
                  └────────────────────┬────────────────────┘
                                       │ HTTP / JSON + JWT (/api proxy)
                                       ▼
                  ┌─────────────────────────────────────────┐
                  │       API Gateway (Ocelot - C#)         │
                  │         http://localhost:5000           │
                  └───────┬─────────────────────────┬───────┘
                          │                         │
     ┌────────────────────┼─────────────────────────┼────────────────────┐
     ▼                    ▼                         ▼                    ▼
┌──────────────┐   ┌──────────────┐          ┌──────────────┐   ┌──────────────┐
│ Auth/User    │   │ Product      │          │ Inventory    │   │ Promotion    │
│ Port: 5001   │   │ Port: 5002   │          │ Port: 5003   │   │ Port: 5004   │
└──────┬───────┘   └──────┬───────┘          └──────┬───────┘   └──────┬───────┘
       ▼                  ▼                         ▼                    ▼
   [AuthDb]           [ProductDb]               [InventoryDb]       [PromotionDb]

     ┌────────────────────┼─────────────────────────┼────────────────────┐
     ▼                    ▼                         ▼                    ▼
┌──────────────┐   ┌──────────────┐          ┌──────────────┐   ┌──────────────┐
│ Order/Sales  │   │ Customer     │          │ Report       │   │ MiniMart     │
│ Port: 5005   │   │ Port: 5006   │          │ Port: 5007   │   │ .Shared      │
└──────┬───────┘   └──────┬───────┘          └──────┬───────┘   └──────────────┘
       ▼                  ▼                         │
   [OrderDb]         [CustomerDb]          (Đọc dữ liệu qua API)
```

---

## 4. Danh mục Cổng mạng (Ports) & Swagger API

| STT | Tên Service | Port | Đường dẫn Swagger Docs |
| :-: | :--- | :---: | :--- |
| 1 | **API Gateway** | `5000` | `http://localhost:5000` |
| 2 | **Auth / User Service** | `5001` | `http://localhost:5001/swagger` |
| 3 | **Product Service** | `5002` | `http://localhost:5002/swagger` |
| 4 | **Inventory Service** | `5003` | `http://localhost:5003/swagger` |
| 5 | **Promotion Service** | `5004` | `http://localhost:5004/swagger` |
| 6 | **Order / Sales Service** | `5005` | `http://localhost:5005/swagger` |
| 7 | **Customer Service** | `5006` | `http://localhost:5006/swagger` |
| 8 | **Report Service** | `5007` | `http://localhost:5007/swagger` |

---

## 5. Cơ sở dữ liệu & Thứ tự import SQL

Thư mục `backend/database/` hiện có 1 file SQL tổng hợp:
1. **`backend/database/minimart_dev.sql`**: chứa cấu trúc bảng và dữ liệu mẫu cho các schema (`minimart_dev_auth`, `minimart_dev_product`, `minimart_dev_inventory`, `minimart_dev_promotion`, `minimart_dev_order`, `minimart_dev_customer`).

Import bằng MySQL CLI hoặc công cụ quản trị (phpMyAdmin / MySQL Workbench / DBeaver):
```powershell
mysql -u root -p < backend/database/minimart_dev.sql
```
*(Nếu chạy bằng `-DatabaseProvider InMemory`, không cần import MySQL — dữ liệu seed được tạo tự động trong bộ nhớ).*

---

## 6. Biến môi trường & Cấu hình

Các file `appsettings.json` trong từng service (hoặc biến môi trường hệ điều hành) sử dụng các khóa sau (không lưu mật khẩu thật hoặc khóa bí mật trong tài liệu/repo công khai):

| Biến / Khóa cấu hình | Mô tả | Giá trị mẫu (placeholder) |
| :--- | :--- | :--- |
| `Database__Provider` | Nhà cung cấp DB (`MySql` hoặc `InMemory`) | `MySql` |
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối MySQL của từng service | `Server=127.0.0.1;Port=3306;Database=minimart_dev_product;User=<db-user>;Password=<db-password>;CharSet=utf8mb4;` |
| `JwtSettings__SecretKey` | Khóa ký JWT dùng chung giữa Gateway & các service | `<your-jwt-secret-key>` |
| `InternalApi__Key` | Khóa xác thực gọi nội bộ giữa các service | `<your-internal-api-key>` |
| `frontend/src/environments/environment.ts` | `apiUrl: ''` để đi qua `proxy.conf.json` (`/api` -> `http://localhost:5000`) | `''` |
| `frontend/src/environments/environment.production.ts` | Địa chỉ API Gateway cho bản production | `http://localhost:5000` |

---

## 7. Tài khoản mẫu để kiểm thử (Seed Accounts)

Hệ thống đã thiết lập sẵn các tài khoản demo tương ứng với 4 vai trò chính:

| Vai trò | Tên đăng nhập | Mật khẩu | Quyền hạn chính |
| :--- | :--- | :--- | :--- |
| **Quản trị viên (Admin)** | `admin` | `admin123` | Toàn quyền quản trị hệ thống, sản phẩm, nhân sự, báo cáo |
| **Thu ngân (Cashier)** | `cashier` | `cashier123` | Bán hàng POS tại quầy, tra cứu sản phẩm/khách hàng, thanh toán |
| **Thủ kho (Stockkeeper)** | `stockkeeper` | `stock123` | Lập phiếu nhập kho, điều chỉnh tồn kho, kiểm tra cảnh báo thiếu hàng |
| **Khách hàng (Customer)** | `customer` | `customer123` | Đặt hàng trực tuyến nhận tại quầy, xem lịch sử mua sắm & tích điểm |

---

## 8. Hướng dẫn cài đặt & Khởi chạy hệ thống

### 8.1 Khởi chạy Backend (.NET 9)

**Cách 1: Khởi động đồng thời toàn bộ 8 services (Khuyến nghị)**
```powershell
cd backend
.\run-backend.ps1
# Hoặc chạy không cần MySQL:
.\run-backend.ps1 -DatabaseProvider InMemory
```

**Cách 2: Biên dịch và chạy thủ công từng service**
```powershell
cd backend
dotnet build
```
Sau đó mở từng terminal chạy `dotnet run` tại `backend/src/ApiGateway`, `backend/src/AuthService`, `backend/src/ProductService`, `backend/src/InventoryService`, v.v.

### 8.2 Khởi chạy Frontend (Angular 21)

```powershell
cd frontend
npm install
npm start
```
Ứng dụng chạy tại `http://localhost:4200`.

**Chạy HTTPS để test camera trên điện thoại (iOS/Android):**
- **Cách 1 (Cloudflare Tunnel — khuyên dùng cho iOS Safari):**
  ```powershell
  # Terminal 1 (trong thư mục frontend)
  npm start

  # Terminal 2 (trong thư mục frontend)
  npm run tunnel
  # Hoặc: npx cloudflared tunnel --url http://localhost:4200
  ```
  Mở đường dẫn `https://...trycloudflare.com` trên máy tính (POS), vào **Quét camera -> Camera điện thoại**, rồi dùng iPhone/Android quét mã QR.
- **Cách 2 (LAN HTTPS tự ký):**
  ```powershell
  cd frontend
  npm run start:phone
  ```

---

## 9. Hướng dẫn sử dụng chức năng Quét mã vạch POS (`/pos`)

1. **Máy quét mã vạch USB:** Ở màn hình `/pos`, máy quét USB hoạt động như bàn phím tốc độ cao; POS tự bắt chuỗi ký tự quét được (kể cả khi con trỏ chưa đặt trong ô tìm kiếm) và tự thêm sản phẩm khi nhận phím `Enter`.
2. **Nhập tay / Tìm kiếm nhanh:** Nhấn `F2` hoặc click vào ô tìm kiếm, nhập mã vạch, SKU hoặc tên sản phẩm rồi chọn từ danh sách gợi ý hoặc nhấn `Enter`.
3. **Camera máy tính & Camera điện thoại:**
   - Bấm **Quét camera** trên `/pos` để mở hộp thoại 2 tab:
     - **Camera máy tính:** Dùng webcam trực tiếp qua `@zxing/browser`.
     - **Camera điện thoại:** Tạo phiên tại `POST /api/scan-sessions`, hiển thị mã QR mở trang `/phone-scan?token=...`. Trên điện thoại, bấm **Bật camera quét mã** để quét liên tục và gửi mã về POS qua `/api/scan-sessions/phone/{token}/barcodes`.

---

## 10. Hướng dẫn tạo và test bảng mã vạch (`/barcode-sheet`)

- Mở trực tiếp đường dẫn **`/barcode-sheet`** (hoặc bấm nút **In mã test** trên thanh công cụ màn hình `/pos`).
- Trang tự gọi API `GET /api/products?page=1&pageSize=200` (lấy từ `minimart_dev_product.products`, không chép cứng danh sách).
- Mã 13 số hợp lệ số kiểm tra được vẽ theo chuẩn **EAN-13**; mã sai số kiểm tra (ví dụ một số dữ liệu mẫu cũ) được vẽ theo chuẩn **CODE 128** để máy quét đọc khớp đúng chuỗi cột `Barcode` mà không làm thay đổi dữ liệu trong DB.
- Bấm **In giấy A4** để in bố cục 2 cột nền trắng, có khoảng trống hai bên.

**Các kịch bản kiểm thử chính:**
1. **Quét trùng để tăng số lượng:** Quét cùng một mã hợp lệ nhiều lần -> số lượng tăng tương ứng.
2. **Mã không tồn tại:** Quét thẻ `[Test Case] Mã không tồn tại` (`9990001112229`) -> POS báo lỗi không tìm thấy sản phẩm.
3. **Sản phẩm hết hạn:** Quét *Nước tinh khiết Aquafina chai 500ml* (`8935049500010`, HSD `31/12/2025`) -> POS từ chối thêm và báo đã hết hạn sử dụng.
4. **Vượt tồn kho:** Quét *Bánh Chocopie Orion hộp 12 cái 360g* (`8934822010101`, tồn kho mẫu `5`) đến lần thứ 6 -> POS cảnh báo vượt số lượng tồn kho.

---

## 11. Trạng thái hoàn thiện & Kiểm thử

- **Đã hoàn thành:** Luồng quét mã vạch POS (USB, nhập tay, camera PC, camera điện thoại tương thích iOS/Android), trang tạo/in mã vạch `/barcode-sheet`, unit test frontend (`npm test -- --watch=false`) và `PosBarcode.Tests`.
- **Chưa hoàn thành:**
  - Chức năng **Hộp thư**: chưa có controller/service và giao diện trong repo.
  - Thanh toán POS thật (`checkout()` gọi `OrderService`) và tra cứu thành viên qua `CustomerService` trên `/pos`: hiện mới chạy cục bộ/demo.
  - Project test cũ `backend/tests/ProductService.Tests/ProductsBatchControllerTests.cs`: đang lỗi biên dịch do chữ ký `ProductsController` đã thay đổi trước đó.

---

## 12. Quy ước chuẩn giao tiếp API

- **Giao thức:** RESTful API qua HTTP/JSON (`camelCase`).
- **Xác thực:** JWT Bearer Token trong Header `Authorization: Bearer <Token>`.
- **Cấu trúc phản hồi (`ApiResponse<T>`):**
  ```json
  {
    "success": true,
    "message": "Thao tác thành công",
    "data": { ... },
    "errors": null
  }
  ```
- **Phân trang (`PagedResponse<T>`):** `?page=1&pageSize=20`.
- **Cơ chế hoàn tác phân tán (Rollback):** Khi tạo đơn hàng lỗi sau bước trừ tồn kho, `OrderService` tự động gửi yêu cầu bù trừ (`POST /api/inventory/rollback`) để bảo toàn tính nhất quán dữ liệu giữa các microservices.
