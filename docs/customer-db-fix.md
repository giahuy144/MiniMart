# Hướng dẫn sửa lỗi DB `CustomerService` & huỷ đơn thử (Bước 0a & 0b)

> **Lưu ý**: Tôi **không** tự chạy bất kỳ lệnh nào thay đổi/xoá database hay huỷ đơn hàng. Bạn tự chạy các bước bên dưới trên máy của mình.

---

## 1. Nguyên nhân lỗi `GET /api/customers` trả HTTP 500

Lỗi thực tế khi gọi `GET http://localhost:5000/api/customers`:
```text
Unknown column 'c.Version' in 'field list'
```

- Model `backend/src/CustomerService/Models/Customer.cs` (dòng 15) có thêm thuộc tính:
  ```csharp
  public int Version { get; set; } = 1; // Concurrency token tương thích MySQL/Pomelo
  ```
- `CustomerDbContext.cs` (dòng 29) cấu hình:
  ```csharp
  entity.Property(e => e.Version).IsConcurrencyToken();
  ```
- Database `minimart_dev_customer` trên MySQL (`127.0.0.1:3306`, user `root`, password rỗng) được tạo từ trước khi có cột `Version`. Vì `CustomerService` dùng `EnsureCreated()` (không chạy EF migration), bảng `Customers` cũ không được tự thêm cột mới.

---

## 2. Backup trước khi thao tác (BẮT BUỘC)

```powershell
mysqldump -h 127.0.0.1 -P 3306 -u root minimart_dev_customer > minimart_dev_customer_backup.sql
```

---

## 3. Cách sửa

### Cách 1 (Khuyên dùng – giữ nguyên dữ liệu cũ): `ALTER TABLE`

```sql
USE minimart_dev_customer;

ALTER TABLE `Customers`
  ADD COLUMN `Version` INT NOT NULL DEFAULT 1;
```

Kiểm tra lại:
```sql
DESCRIBE `Customers`;
SELECT Id, FullName, PhoneNumber, Tier, Points, Version FROM `Customers`;
```

*(Nếu gặp lỗi thiếu unique index hoặc bảng `PointHistories` cũ khác schema, chuyển sang Cách 2.)*

### Cách 2 (Nếu muốn làm sạch DB dev): Xoá và tạo lại DB

```sql
DROP DATABASE IF EXISTS `minimart_dev_customer`;
```

Sau đó khởi động lại `CustomerService` (port `5006`): `EnsureCreated()` sẽ tự tạo bảng đúng model kèm 2 khách hàng seed (`Id = 1`: `Nguyễn Văn Khách` / `0900000004`; `Id = 2`: `Trần Thị Mai` / `0987654321`).

---

## 4. Hướng dẫn huỷ đơn thử `ORD-20261220072830-489044` (Bước 0b)

Đơn thử đã được tạo khi smoke-test Bước 3:
- **`id`**: `cbf2a275-54b3-4003-8418-8a7953de527f`
- **`orderNumber`**: `ORD-20261220072830-489044`
- **`items`**: `productId = 1`, `quantity = 1`, `customerId = null` (khách vãng lai)

### Gọi API huỷ bằng token Admin (hoặc Cashier)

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
1. **Tồn kho `productId = 1`**:
   ```powershell
   Invoke-RestMethod -Uri "http://localhost:5000/api/inventory/stock/1" -Headers @{ Authorization = "Bearer $token" }
   ```
   Số lượng `quantity` của sản phẩm `#1` phải **tăng lại +1** so với trước khi huỷ.
2. **Trạng thái đơn**:
   ```powershell
   Invoke-RestMethod -Uri "http://localhost:5000/api/orders/cbf2a275-54b3-4003-8418-8a7953de527f" -Headers @{ Authorization = "Bearer $token" }
   ```
   Trường `status` phải là `"Cancelled"`, `notes` có ghi chú `"Đã hủy đơn: ..."`.
3. **Điểm khách**: đơn này `customerId = null` nên không phát sinh điểm; với đơn có khách hàng, kiểm tra `GET /api/customers/{id}/points/history` phải có bản ghi `Rollback` tương ứng.
