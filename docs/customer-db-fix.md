# Quyết định xử lý lỗi `CustomerService` & hướng dẫn huỷ đơn thử

> **Quyết định đã chốt**: **Phương án A – Bỏ `Version` khỏi code `CustomerService`, KHÔNG sửa database `minimart_dev_customer`.**

---

## 1. Lý do & các chỗ đã gỡ `Version`

- DB dev `minimart_dev_customer` được tạo trước commit `d1cf6ac` (`vietyeudoi`, `2026-12-19`), không có cột `Customers.Version`, khiến `GET /api/customers` trả HTTP 500 `Unknown column 'c.Version' in 'field list'`.
- Theo quyết định giữ nguyên DB hiện có, đã gỡ `Version` khỏi:
  - `CustomerService/Models/Customer.cs` — xoá thuộc tính `public int Version { get; set; } = 1;`.
  - `CustomerService/Data/CustomerDbContext.cs` — xoá `entity.Property(e => e.Version).IsConcurrencyToken();`.
  - `CustomerService/Services/CustomerManagementService.cs` — xoá `Version = 1`, mọi `customer.Version++`, hằng số `MaxConcurrencyRetries`, và vòng retry `DbUpdateConcurrencyException`.
  - `tests/CustomerService.Tests/CustomerManagementServiceTests.cs` — xoá 2 test `AddPointsAsync_ShouldRetryOnConcurrencyException` và `WritePaths_ShouldAlwaysIncrementVersion`; bổ sung 4 test mới (`25 → 27 tests PASS`).
- `ICustomerRepository.ClearTracker()` **được giữ lại** vì vẫn cần thiết trong `GetOrCreateMeAsync` (khi bắt `DbUpdateException` unique `UserId`), `ExecuteWithUniqueFallbackAsync` (fallback idempotent cho DB có unique index `PointHistories`), và reload sau `ExecuteUpdateAsync`.
- **Ghi chú cho đồng đội**: Nếu commit `d1cf6ac` đã nằm trên nhánh chung, DB của đồng đội đã có cột `Version INT NOT NULL DEFAULT 1` vẫn **chạy bình thường** với code mới (EF Core đơn giản không map cột đó nữa).

---

## 2. Cơ chế bảo vệ đồng thời thay thế

Thay vì optimistic concurrency bằng `Version`:
- **Trừ điểm (`redeem`)**: dùng `ExecuteUpdateAsync` nguyên tử có điều kiện `c.Id == customerId && c.Points >= points`; nếu `affected == 0` thì trả HTTP 400 `"không đủ điểm"` (không bao giờ âm điểm).
- **Cộng điểm (`add`) & hoàn điểm (`rollback`)**: dùng `ExecuteUpdateAsync` nguyên tử cho `Points` và `TotalSpent` trong cùng transaction với việc ghi `PointHistory`. Sau `add`, nạp lại `Customer` và gọi `UpdateTier()` nếu đổi hạng.
- **Idempotency**: kiểm tra bản ghi `(CustomerId, ReferenceId, TransactionType)` trong cùng transaction trước khi áp dụng (tránh cộng/trừ/hoàn lặp kể cả khi DB cũ chưa có unique index).

### Các lệch còn lại của DB dev cũ so với model (KHÔNG tự sửa DB)
1. `Customers.PhoneNumber` đang là `NOT NULL`: **đã xử lý bằng code (không sửa DB)** — chi tiết tại `docs/customer-phone-required.md`:
   - `POST /api/auth/register` bắt buộc `PhoneNumber` (`^(\+84|0)[0-9]{8,10}$`), sau khi tạo `User` thì gọi nội bộ `CustomerService` (`POST /api/customers` kèm `X-Internal-Key`) để tạo hồ sơ khách hàng có SĐT; nếu thất bại thì xoá `User` để bù trừ.
   - `CustomerManagementService.GetOrCreateMeAsync` không còn tạo hồ sơ với `PhoneNumber = null`; với tài khoản cũ chưa có hồ sơ (như `testcust_162756@example.com`), trả **HTTP 400** `"Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung."` thay vì 500.
   - Lưu ý: nếu muốn tài khoản cũ tự tạo hồ sơ không cần SĐT thì vẫn có thể tự chạy `ALTER TABLE Customers MODIFY PhoneNumber VARCHAR(20) NULL;`, nhưng theo quy tắc mới không khuyến nghị.
2. `Customers.UserId` có thể chưa có `UNIQUE INDEX` → rủi ro tạo trùng 2 hồ sơ nếu 2 request `/me` tới cùng lúc.
3. `PointHistories` có thể chưa có `UNIQUE INDEX (CustomerId, ReferenceId, TransactionType)` → đã được giảm thiểu bằng kiểm tra idempotency trong cùng transaction ở code (cấu hình index trong `CustomerDbContext` vẫn giữ nguyên cho DB mới).
4. **Hạn chế đã biết — Chưa khoá dòng `SELECT ... FOR UPDATE` trong `add`/`redeem`/`rollback`**:
   - Nếu hai request trùng `ReferenceId` đến **cùng một mili-giây** trên DB cũ không có `UNIQUE INDEX (CustomerId, ReferenceId, TransactionType)`, cả hai transaction đều có thể đọc thấy chưa có lịch sử và cùng chèn bản ghi.
   - Chưa thêm `SELECT * FROM Customers WHERE Id = {id} FOR UPDATE` vì unit test hiện dùng EF InMemory (không kiểm chứng được hành vi khoá dòng thật của MySQL và phụ thuộc cú pháp provider).
   - **Khuyến nghị dài hạn**: thêm `UNIQUE INDEX (CustomerId, ReferenceId, TransactionType)` trên DB hoặc bổ sung integration test MySQL thật rồi mới thêm `FOR UPDATE` ở đầu transaction.

---

## 3. Kết quả kiểm tra API thật sau khi gỡ `Version`

- `dotnet build backend/MiniMart.sln`: **0 Error, 0 Warning**.
- `CustomerService.Tests`: **25 → 27/27 PASS**.
- Test thật qua API Gateway (`http://localhost:5000`, tài khoản Admin):
  - `GET /api/customers` → **HTTP 200** (`totalItems: 3`).
  - `GET /api/customers/3` → **HTTP 200** (`points: 20`, `totalSpent: 200000.00`, `isActive: false` — đã dọn khách thử `#3` bằng `PATCH status`).
  - `GET /api/customers/3/points/history` → **HTTP 200** (`totalItems: 7`).
  - `GET /api/customers/3/orders` → **HTTP 200** (có đơn `ORD-20261220092159-D79810`, `status: "Cancelled"`).
  - Luồng `OrderService`: `POST /api/orders` (`customerId: 3`, `redeemPoints: 10`) → **`before=20 → afterOrder=10 → afterCancel=20`** (`orderId=d02c9b7c-22f2-4a4a-bb97-83af2de9fb35`).
- `POST /api/customers` **không có SĐT**: không tạo được bản ghi trên DB dev cũ (lệch `PhoneNumber NOT NULL` nêu ở mục 2).

---

## 4. Hướng dẫn huỷ đơn thử `ORD-20261220072830-489044` (Bước 0b)

Đơn thử đã được tạo khi smoke-test Bước 3:
- **`id`**: `cbf2a275-54b3-4003-8418-8a7953de527f`
- **`orderNumber`**: `ORD-20261220072830-489044`
- **`items`**: `productId = 1`, `quantity = 1`, `customerId = null` (khách vãng lai)

```powershell
$token = (Invoke-RestMethod -Uri "http://localhost:5000/api/auth/login" `
  -Method Post -ContentType "application/json" `
  -Body '{"email":"admin@gmail.com","password":"123456"}').data.token

Invoke-RestMethod -Uri "http://localhost:5000/api/orders/cbf2a275-54b3-4003-8418-8a7953de527f/cancel" `
  -Method Post -Headers @{ Authorization = "Bearer $token" } `
  -ContentType "application/json" `
  -Body '{"reason":"Hủy đơn smoke-test sau khi gộp nhánh"}'
```

### Cách kiểm tra hoàn lại tồn kho / điểm
1. **Tồn kho `productId = 1`**: `GET /api/inventory/stock/1` → `quantity` tăng lại `+1`.
2. **Trạng thái đơn**: `GET /api/orders/cbf2a275-54b3-4003-8418-8a7953de527f` → `status: "Cancelled"`.
3. **Điểm khách**: đơn này `customerId = null` nên không phát sinh điểm; với đơn có khách hàng, kiểm tra `GET /api/customers/{id}/points/history` phải có bản ghi `Rollback` / `RedeemRefund`.
