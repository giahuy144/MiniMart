# API Contract — Thống kê & Báo cáo (MiniMart SOA)

Tài liệu mô tả các endpoint thống kê phục vụ **ReportService** (Bước 6 / P1.5).  
Toàn bộ các endpoint thống kê mới sử dụng `[InternalOrRoles("Admin")]`: chấp nhận header `X-Internal-Key` (service-to-service) **hoặc** JWT với role `Admin`.

> [!IMPORTANT]
> **Quy ước dữ liệu bắt buộc:**
> - **Doanh thu** = `Orders.TotalAmount` (số tiền thực trả), chỉ tính các đơn có `Status IN ("Confirmed", "Completed")` và `PaymentStatus == "Paid"`, loại bỏ `Cancelled` và `Failed`.
> - **Báo cáo khuyến mãi** lấy từ bảng `PromotionUsages` (`Status == "Used"` cho lượt dùng & `TotalDiscount`, `Status == "Reverted"` cho lượt hoàn). **KHÔNG** dùng `Orders.DiscountAmount` cho báo cáo khuyến mãi vì `Orders.DiscountAmount` đang gộp cả tiền giảm giá do đổi điểm tích lũy (`RedeemPoints`).
> - **Giá vốn (`CostAmount`)**: `OrderDetails` hiện **chưa lưu** giá vốn tại thời điểm bán nên `/api/orders/stats/best-selling` trả `costAmount: null`. ReportService tạm lấy `CostPrice` hiện tại từ `ProductService` và đánh dấu là ước tính.
> - **Thời gian**: Toàn bộ `fromDate`, `toDate` theo UTC (ISO 8601). Nếu `toDate` chỉ có phần ngày (`00:00:00`), hệ thống tự hiểu là hết ngày đó (`< toDate.Date + 1 ngày`). Nếu `fromDate > toDate` trả `400 BadRequest`.

---

## 1. OrderService (`http://localhost:5005`)

### `GET /api/orders` (mở rộng tham số lọc)
- **Role**: `InternalKey` hoặc `Admin`, `Cashier`, `Customer` (chỉ thấy đơn của mình).
- **Query mới**: `fromDate` (DateTime?), `toDate` (DateTime?).

### `GET /api/orders/stats/revenue`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `fromDate`, `toDate`, `groupBy=day|week|month|year` (mặc định `day`, tuần theo chuẩn ISO).
- **Response**:
```json
{
  "success": true,
  "message": "Thành công",
  "data": [
    {
      "period": "2026-W51",
      "orderCount": 12,
      "grossAmount": 1500000,
      "discountAmount": 120000,
      "revenue": 1380000
    }
  ]
}
```

### `GET /api/orders/stats/best-selling`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `fromDate`, `toDate`, `top=20` (1..200).
- **Response**:
```json
{
  "success": true,
  "data": [
    {
      "productId": 1,
      "productName": "Sữa tươi Vinamilk 180ml",
      "quantitySold": 120,
      "revenue": 1200000,
      "costAmount": null
    }
  ]
}
```

### `GET /api/orders/stats/customers`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `fromDate`, `toDate`.
- **Response**:
```json
{
  "success": true,
  "data": {
    "walkInOrderCount": 5,
    "customers": [
      { "customerId": 1, "orderCount": 4, "totalPaid": 950000 }
    ]
  }
}
```

---

## 2. InventoryService (`http://localhost:5003`)

### `GET /api/inventory/reports/transactions`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `fromDate`, `toDate`, `transactionType` (`Import|Sale|Rollback|Adjust`), `productId`, `page=1`, `pageSize=20`.
- **Response**: `PagedResponse<StockTransaction>`.

### `GET /api/inventory/reports/stock`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `lowStockOnly` (`bool?`), `search`, `page=1`, `pageSize=20`.
- **Response**: `PagedResponse<StockDto>`.

---

## 3. PromotionService (`http://localhost:5004`)

### `GET /api/promotions/usages/stats`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `fromDate`, `toDate`.
- **Response**:
```json
{
  "success": true,
  "data": [
    {
      "promotionId": 1,
      "code": "GIAM10",
      "name": "Giảm 10%",
      "usageCount": 8,
      "refundedCount": 1,
      "totalDiscount": 240000,
      "orderCount": 8
    }
  ]
}
```

---

## 4. ProductService (`http://localhost:5002`)

### `GET /api/products/by-ids`
- **Role**: `InternalKey` hoặc `Admin`.
- **Query**: `ids=1,2,3` (tối đa 200 id, vượt trả `400`).
- **Response**: `ApiResponse<List<ProductDto>>` (chứa `categoryId`, `categoryName`, `costPrice`, `sellingPrice`, `status`).

---

## 5. CustomerService (`http://localhost:5006`)

### `GET /api/customers/stats/tiers`
- **Role**: `InternalKey` hoặc `Admin`.
- **Response**:
```json
{
  "success": true,
  "data": {
    "totalCustomers": 10,
    "activeCustomers": 9,
    "inactiveCustomers": 1,
    "tiers": [
      { "tier": "Thường", "activeCount": 5, "inactiveCount": 1, "totalCount": 6 }
    ]
  }
}
```

### `POST /api/customers/lookup`
- **Role**: `InternalKey` hoặc `Admin`.
- **Body**: `{ "customerIds": [1, 2, 3] }` (tối đa 500 id, vượt trả `400`).
- **Response**:
```json
{
  "success": true,
  "data": [
    { "id": 1, "fullName": "Nguyễn Văn Khách", "tier": "Bạc", "isActive": true }
  ]
}
```
