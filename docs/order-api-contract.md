# Hợp đồng API Đơn hàng (`OrderService`) & Cấu hình Frontend (Bước 0c & 0d)

---

## 1. Request body cho `POST /api/orders` (`CreateOrderRequestDto`)

Đọc trực tiếp từ `backend/src/OrderService/DTOs/OrderDtos.cs`:

```json
{
  "customerId": 1,
  "customerName": "Nguyễn Văn Khách",
  "customerPhone": "0900000004",
  "promotionCode": "CHAOMUNG",
  "paymentMethod": "Cash",
  "redeemPoints": 0,
  "notes": "",
  "items": [
    {
      "productId": 1,
      "quantity": 2
    }
  ]
}
```

| Field | Kiểu dữ liệu | Bắt buộc | Ghi chú |
|---|---|---|---|
| `customerId` | `number \| null` (`int?`) | Không | `null` cho khách vãng lai; nếu `> 0` backend kiểm tra tồn tại & `IsActive` |
| `customerName` | `string \| null` | Không | Mặc định `"Khách vãng lai"` nếu bỏ trống |
| `customerPhone` | `string \| null` | Không | SĐT khách hàng |
| `promotionCode` | `string \| null` | Không | Mã khuyến mãi (backend tự gọi `PromotionService` tính giảm giá) |
| `paymentMethod` | `'Cash' \| 'Banking' \| 'Card'` | Có (mặc định `'Cash'`) | Regex backend chỉ chấp nhận đúng 3 giá trị này |
| `redeemPoints` | `number \| null` (`int?`) | Không | Nếu `> 0` thì bắt buộc phải có `customerId > 0` |
| `notes` | `string` | Không | Ghi chú đơn hàng |
| `items` | `Array<{ productId: number; quantity: number }>` | **Có** (tối thiểu 1 dòng) | `productId` là **số nguyên** (`int`), `quantity >= 1` |

### Response (`ApiResponse<OrderDto>`)
- `id`: `Guid` (string)
- `orderNumber`: `string` (`ORD-yyyyMMddHHmmss-XXXXXX`)
- `customerId`, `customerName`, `customerPhone`, `createdBy`
- `subTotal`, `discountAmount`, `totalAmount` (`decimal`)
- `promotionCode`, `status` (`"Confirmed"` / `"Cancelled"` / `"Failed"`), `paymentStatus` (`"Paid"` / `"Unpaid"` / `"Failed"`), `notes`, `createdAt`
- `details[]`: `{ id, productId, barcode, productName, unitPrice, quantity, totalPrice }`
- `payments[]`: `{ id, paymentMethod, amount, transactionReference, status, paymentTime }`

---

## 2. Backend **TỰ** xử lý những gì khi `POST /api/orders`?

Theo `OrderOrchestrationService.ProcessOrderCheckoutAsync`:
1. **Bước 0**: Xác minh `customerId` tồn tại và `IsActive == true` qua `CustomerService`.
2. **Bước 1**: Gọi `ProductService` (`GET /api/products/{productId}`) lấy snapshot tên, barcode, **giá bán chính thức** (`SellingPrice`) và kiểm tra `Status == "Active"`.
3. **Bước 2**: Nếu có `promotionCode`, tự gọi `PromotionService` (`POST /api/promotions/calculate`) với body `{ PromoCode, OrderTotal, CustomerId }`.
4. **Bước 2b**: Nếu có `redeemPoints > 0`, tự gọi `CustomerService` (`POST /api/customers/{id}/points/redeem`).
5. **Bước 3**: Tự gọi `InventoryService` (`POST /api/inventory/deduct`). Nếu thiếu hàng → tự rollback điểm đã đổi (nếu có) và lưu đơn `Failed`.
6. **Bước 4**: Lưu `Order` (`Confirmed` / `Paid`) kèm bản ghi `Payment`. Nếu lỗi DB → tự rollback điểm + tồn kho (`POST /api/inventory/rollback`).
7. **Bước 5**: Tự gọi `PromotionService` (`POST /api/promotions/record-usage`) nếu `promoDiscount > 0`, và tự gọi `CustomerService` (`POST /api/customers/{id}/points/add`) nếu `customerId > 0`.

> **QUY TẮC BẮT BUỘC CHO FRONTEND**:
> Khi gọi `POST /api/orders`, frontend **KHÔNG** được gọi thêm:
> - `POST /api/promotions/record-usage`
> - `POST /api/customers/{id}/points/add` hoặc `points/redeem`
> - `POST /api/inventory/deduct` hoặc `adjust`
> để tránh trừ kho / cộng điểm / ghi nhận mã **hai lần**.

### Khi huỷ đơn (`POST /api/orders/{id}/cancel`)
Body: `{ "reason": "..." }`. Backend tự hoàn:
1. Tồn kho (`POST /api/inventory/rollback`)
2. Lượt dùng mã khuyến mãi (`POST /api/promotions/rollback-usage`)
3. Điểm tích lũy & điểm đã đổi (`POST /api/customers/{id}/points/rollback`)

---

## 3. Kiểm tra cấu hình Frontend & CORS (Bước 0d)

- `frontend/src/environments/environment.ts`:
  - `production: false`
  - `demoMode: false`
  - `apiUrl: 'http://localhost:5000'`
- `frontend/src/environments/environment.production.ts`:
  - `production: true`
  - `demoMode: false`
  - `apiUrl: 'http://localhost:5000'`
- `demoMockInterceptor`: dòng đầu tiên là `if (!environment.demoMode || ...)` → khi `demoMode = false`, interceptor **không chặn** bất kỳ request nào.
- `ApiGateway/Program.cs`: policy `"AllowFrontend"` cho phép `http://localhost:4200`, `http://127.0.0.1:4200`, `http://localhost:3000`, `http://127.0.0.1:3000`, `http://localhost:5173`, `http://127.0.0.1:5173`, `AllowAnyHeader()`, `AllowAnyMethod()`, `AllowCredentials()`, `WithExposedHeaders("Content-Disposition")`.
