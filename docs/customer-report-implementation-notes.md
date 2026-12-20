# Tài liệu Triển khai CustomerService & ReportService (MiniMart SOA)

## 1. Danh sách Endpoint

### A. CustomerService (`http://localhost:5006` / qua Gateway `5000`)
| Method | Route | Quyền truy cập | Mô tả |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/customers` | `Admin`, `Cashier` | Danh sách phân trang (`search` theo Id/tên/SĐT/email, `tier`, `isActive`). Cashier chỉ thấy `IsActive=true`. |
| `GET` | `/api/customers/me` | `Customer` | Lấy hồ sơ theo `UserId` từ JWT; tự tạo mới nếu chưa có; trả `403` nếu bị vô hiệu hóa. |
| `PUT` | `/api/customers/me` | `Customer` | Cập nhật `FullName`, `PhoneNumber`, `Email`, `Address` (bỏ qua điểm/hạng); trùng SĐT trả `409`. |
| `GET` | `/api/customers/me/points/history` | `Customer` | Lịch sử điểm phân trang (`PagedResponse<PointHistoryDto>`) của chính mình. |
| `GET` | `/api/customers/me/orders` | `Customer` | Lịch sử mua hàng gọi sang `OrderService` (timeout 5s + Polly retry, lỗi trả `503`). |
| `GET` | `/api/customers/{id}` | `InternalKey` \| `Admin`, `Cashier` | Tra cứu theo Id (`Cashier` không thấy `IsActive=false`). |
| `GET` | `/api/customers/by-phone/{phone}` | `Admin`, `Cashier` | Tra cứu theo SĐT (`Cashier` không thấy `IsActive=false`). |
| `GET` | `/api/customers/by-user/{userId}` | `InternalKey` \| `Admin`, `Cashier` | Tra cứu theo `UserId`. |
| `POST` | `/api/customers` | `Admin`, `Cashier` | Tạo hồ sơ mới (kiểm tra trùng SĐT và `UserId` trả `409`). |
| `PUT` | `/api/customers/{id}` | `Admin`, `Cashier` | Cập nhật thông tin cá nhân khách hàng. |
| `PATCH` | `/api/customers/{id}/status` | `Admin` | Soft delete / kích hoạt lại (`{ "isActive": true|false }` bắt buộc). |
| `POST` | `/api/customers/{id}/points/add` | `InternalKey` \| `Admin`, `Cashier` | Cộng điểm idempotent theo `(CustomerId, OrderId, "Earn")`; `CustomPoints` chỉ cho `Admin`/`InternalKey`. |
| `POST` | `/api/customers/{id}/points/redeem` | `InternalKey` \| `Admin`, `Cashier` | Đổi điểm giảm giá idempotent theo `(CustomerId, OrderId, "Redeem")`. |
| `POST` | `/api/customers/{id}/points/rollback` | `InternalKey` \| `Admin`, `Cashier` | Hoàn điểm đã tích + hoàn điểm đã đổi (`RedeemRefund`) idempotent, không hạ hạng. |
| `GET` | `/api/customers/{id}/points/history` | `Admin`, `Cashier` | Lịch sử điểm phân trang theo `id`. |
| `GET` | `/api/customers/{id}/orders` | `Admin`, `Cashier` | Lịch sử mua hàng theo `id` gọi sang `OrderService`. |
| `GET` | `/api/customers/stats/tiers` | `InternalKey` \| `Admin` | Thống kê số lượng khách theo từng hạng (`IsActive` tách riêng). |
| `POST` | `/api/customers/lookup` | `InternalKey` \| `Admin` | Tra cứu hàng loạt tối đa 500 `customerIds` cho báo cáo. |

### B. ReportService (`http://localhost:5007` / qua Gateway `5000`)
Toàn bộ endpoint yêu cầu `[Authorize(Roles = "Admin")]`.
| Method | Route | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/reports/revenue` | Báo cáo doanh thu (`day\|week\|month\|year`) & lợi nhuận ước tính. |
| `GET` | `/api/reports/best-selling` | Top sản phẩm bán chạy, lọc theo `categoryId` & tổng hợp theo danh mục. |
| `GET` | `/api/reports/inventory` | Tồn kho hiện tại/sắp hết & lịch sử nhập xuất (2 luồng phân trang). |
| `GET` | `/api/reports/promotions` | Hiệu quả chương trình khuyến mãi (lượt dùng, lượt hoàn, tổng tiền giảm). |
| `GET` | `/api/reports/customers` | Tần suất mua, giá trị đơn TB, phân nhóm theo hạng & đơn vãng lai. |
| `GET` | `/api/reports/export/excel` | Xuất file `.xlsx` (ClosedXML) cho 5 loại báo cáo (`type=...`), an toàn formula injection. |
| `GET` | `/api/reports/histories` | Tra cứu lịch sử truy vấn/xuất báo cáo (`ReportHistories`). |

---

## 2. Quy tắc nghiệp vụ đã cài đặt
- **Tích điểm (`Earn`)**: `floor(OrderTotal / EarnVndPerPoint)` với `OrderTotal` là số tiền thực trả (sau khuyến mãi & đổi điểm). Mặc định `EarnVndPerPoint = 10,000`.
- **Đổi điểm (`Redeem`)**: `1 điểm = 1,000 VNĐ` (`RedeemVndPerPoint = 1000`), tối thiểu `10 điểm/lần` (`MinRedeemPoints = 10`), không vượt số dư và không vượt giá trị đơn, phần dư giữ lại.
- **Xếp hạng (`Tier`)**: `Thường` (`< 1,000,000`), `Bạc` (`>= 1,000,000`), `Vàng` (`>= 5,000,000`), `Kim Cương` (`>= 10,000,000`) theo `TotalSpent`. Khi hoàn đơn chỉ trừ điểm & `TotalSpent` (kẹp về `0`), **không hạ hạng** trong kỳ hiện tại.
- **Idempotent & Đồng thời**: Unique Index `(CustomerId, ReferenceId, TransactionType)` trên `PointHistories` kết hợp `Customer.Version` (concurrency token) và transaction. Nếu đơn đã bị `Rollback`, chặn `add`/`redeem` trả `409`.
- **Soft Delete**: Vô hiệu hóa qua `IsActive = false` (chỉ Admin), không xóa vật lý; đơn cũ của khách bị khóa vẫn cho phép `rollback` điểm.

---

## 3. Các điểm khác với đặc tả gốc (đã thống nhất)
1. **Hệ quản trị CSDL**: Toàn bộ backend sử dụng **MySQL (`Pomelo.EntityFrameworkCore.MySql`)** thay vì SQL Server.
2. **DB riêng cho ReportService**: Tạo DB riêng `minimart_dev_report` chỉ chứa bảng `ReportHistories`, không lưu dữ liệu nghiệp vụ của service khác.
3. **Cấu hình Loyalty**: Đưa các hằng số tích/đổi điểm vào mục `Loyalty` trong `appsettings.json` (`EarnVndPerPoint`, `RedeemVndPerPoint`, `MinRedeemPoints`).
4. **Giới hạn truy vấn & xuất file**: Khoảng thời gian báo cáo tối đa **366 ngày** (mặc định 30 ngày gần nhất UTC); xuất Excel giới hạn **5.000 dòng/sheet**; endpoint `OrderService/stats/best-selling` giới hạn tối đa **200 sản phẩm**.
5. **Lợi nhuận ước tính**: Do `OrderDetails` chưa lưu giá vốn tại thời điểm bán, lợi nhuận được tính ước tính theo `totalRevenue - tổng(QuantitySold * CostPrice hiện tại)` và luôn gắn `Warnings`.
6. **Giảm giá điểm & Khuyến mãi**: Tiền giảm giá từ điểm được gộp vào `Orders.DiscountAmount` (không thêm cột DB mới). Báo cáo khuyến mãi lấy độc lập từ `PromotionUsages`, không dùng `Orders.DiscountAmount`.
7. **Bảo mật service-to-service**: Dùng header `X-Internal-Key` (`InternalOrRolesAttribute`), Gateway tự động xóa header này từ request bên ngoài.

---

## 4. Hạn chế còn lại
- Giao tiếp giữa các service vẫn dùng **HTTP đồng bộ** (chưa có Message Broker/Event Bus); lỗi cộng điểm sau khi đơn `Confirmed` được ghi log mức `Error` để đối soát thủ công.
- `ApiGateway` đang dùng CORS policy `AllowAll` (chỉ phù hợp môi trường dev) và chưa tích hợp hệ thống log tập trung (Seq/ELK).
- **Xuất PDF (`QuestPDF`)** chưa triển khai ở giai đoạn này do thư viện chưa có sẵn trong môi trường offline.
