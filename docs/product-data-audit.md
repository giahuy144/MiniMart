# Kiểm kê nguồn dữ liệu sản phẩm & đối chiếu API thật (Phần A1 & A2)

> Thực hiện trên worktree `MiniMart-merge`, nhánh `feature/react-ui-api-wiring`.
> Nguồn kiểm chứng: 8 service chạy tại cổng mặc định `5000`–`5007` (token Admin `admin@gmail.com`).

---

## 1. Kiểm kê mọi nơi hiển thị / sử dụng sản phẩm (A1)

| Màn hình / Service | File | Nguồn dữ liệu trước khi sửa | Field đang dùng | Chênh lệch so với API thật |
|---|---|---|---|---|
| **POS (`/pos`)** | `pos-checkout.component.ts` | `ProductApiService` khi `demoMode=false` (chưa ghép tồn kho); `DEMO_CATALOG_PRODUCTS` khi `demoMode=true` | `id`, `sku`, `barcode`, `name`, `category`, `price`, `unit`, `imageUrl` | Thiếu `quantity` / `isLowStock` từ `InventoryService`, chưa khoá nút thêm khi hết hàng / vượt tồn |
| **`/products` (Admin/Cashier)** | `product-list.component.ts` | `ProductApiService` khi `demoMode=false`; `DEMO_CATALOG_PRODUCTS` khi `demoMode=true` | `id`, `name`, `category`, `price`, `unit`, `imageUrl`, `description` | Chưa ghép tồn kho từ `InventoryService`, chưa hiển thị trạng thái hết hàng |
| **`/products` (Customer)** | `product-list.component.ts` | **Luôn dùng `this.products()` (dữ liệu mẫu cứng)** kể cả khi `demoMode=false` | `id`, `name`, `category`, `price`, `unit`, `imageUrl`, `description` | **Sai dữ liệu hoàn toàn** so với backend (tên, giá, danh mục, `id` chuỗi thay vì số) |
| **`/cart` & `CartService`** | `cart.component.ts`, `cart.service.ts` | `localStorage` (`minimart_cart`, `minimart_pos_cart`) | `id`, `name`, `price`, `unit`, `imageUrl`, `quantity` | Chưa đối chiếu lại với API khi tải giỏ (giá cũ, sản phẩm đã xoá, số lượng vượt tồn) |
| **`/inventory`** | `stock-list.component.ts` | `InventoryApiService.getStock()` (chỉ có `productId`, `productName`, `barcode`, `quantity`, `minStockLevel`) | `id`, `sku`, `name`, `category`, `quantity`, `unit`, `minimum`, `costPrice`, `sellPrice` | Chưa ghép `ProductService` nên thiếu SKU, danh mục, đơn vị, giá vốn/bán thật |
| **Dashboard — Cần bổ sung hàng** | `dashboard.component.ts` | **`LOW_STOCK_ALERTS` (dữ liệu cố định)** | `name`, `sku`, `qty`, `status`, `danger` | Không phản ánh tồn kho thật (`isLowStock` từ `InventoryService`) |
| **Dashboard — Top bán chạy** | `dashboard.component.ts` | **`TOP_SELLING_PRODUCTS` (dữ liệu cố định)** | `name`, `unit`, `qty`, `revenue` | Backend đã có `GET /api/orders/stats/best-selling` cho Admin |
| **Hoá đơn in & `/back-orders`** | `pos-checkout.component.ts`, `backoffice-orders.component.ts` | Phản hồi `OrderDto.details[]` từ API thật khi `demoMode=false` | `productId`, `productName`, `unitPrice`, `quantity`, `totalPrice` | Khớp API thật |
| **Lịch sử đơn Customer (`/orders`)** | `order-history.component.ts` | `GET /api/orders` thật | `details[].productName`, `quantity` | Khớp API thật |

---

## 2. Dữ liệu thật đối chiếu qua API Gateway (`http://localhost:5000`, A2)

### Danh mục (`GET /api/products/categories`)
1. `id=1` — `Sữa & Sản phẩm từ sữa`
2. `id=2` — `Mì ăn liền & Đồ khô`
3. `id=3` — `Nước giải khát`
4. `id=4` — `Bánh kẹo & Ăn vặt`
5. `id=5` — `Gia vị & Đồ hộp`

### Sản phẩm (`GET /api/products`) & Tồn kho (`GET /api/inventory/stock`)
| `id` | `sku` | `barcode` | `name` | `categoryName` | `unit` | `sellingPrice` | `costPrice` | `quantity` | `minStockLevel` | `isLowStock` | `imageUrl` |
|---:|---|---|---|---|---|---:|---:|---:|---:|---|---|
| 1 | `SUA-VNM-180` | `8934673123456` | Sữa tươi tiệt trùng Vinamilk có đường 180ml | Sữa & Sản phẩm từ sữa | Hộp | 10.000 | 7.500 | 49 | 10 | `false` | `https://images.unsplash.com/photo-1550583724-b2692b85b150?w=400` |
| 2 | `MI-HAOHAO-TC` | `8934567890123` | Mì Hảo Hảo tôm chua cay 75g | Mì ăn liền & Đồ khô | Gói | 5.000 | 3.500 | 100 | 20 | `false` | `https://images.unsplash.com/photo-1569718212165-3a8278d5f624?w=400` |
| 3 | `NG-COCA-330` | `8935001700012` | Nước ngọt Coca-Cola lon 330ml | Nước giải khát | Lon | 11.000 | 7.000 | 40 | 15 | `false` | `https://images.unsplash.com/photo-1622483767028-3f66f32aef97?w=400` |
| 4 | `BK-CHOCOPIE-12` | `8934822010101` | Bánh Chocopie Orion hộp 12 cái 360g | Bánh kẹo & Ăn vặt | Hộp | 55.000 | 42.000 | **5** | **10** | **`true`** | `https://images.unsplash.com/photo-1548848221-0c2e497ed557?w=400` |
| 5 | `NS-AQUAFINA-500` | `8935049500010` | Nước tinh khiết Aquafina chai 500ml | Nước giải khát | Chai | 6.000 | 3.000 | 60 | 15 | `false` | `https://images.unsplash.com/photo-1560023907-5f339617ea30?w=400` |

### Ảnh sản phẩm (`imageUrl`)
- Toàn bộ 5 sản phẩm thật hiện dùng URL tuyệt đối (`https://images.unsplash.com/...`) nên **không cần thêm route Ocelot cho file ảnh**.
- Hàm dùng chung `resolveProductImageUrl(url)`: giữ nguyên URL tuyệt đối `http(s)://` / `data:`, nếu là đường dẫn tương đối bắt đầu bằng `/` thì ghép `${environment.apiUrl}`; nếu rỗng hoặc lỗi tải thì fallback sang `app-pack-illustration` / ảnh mặc định.

### Endpoint thống kê bán chạy
- `GET /api/orders/stats/best-selling` hoạt động tốt với token Admin:
  `[{"productId":1,"productName":"Sữa tươi tiệt trùng Vinamilk có đường 180ml","quantitySold":1,"revenue":10000}]`.

---

## 3. Phương án sửa (A3)
- Tạo `CatalogFacadeService` làm nguồn sự thật duy nhất khi `demoMode=false`: gọi song song `ProductApiService.getProducts(1, 200)` + `InventoryApiService.getStock()` (xử lý chịu lỗi độc lập để không ẩn sản phẩm thiếu một phía), ghép theo `productId` số, cung cấp `refresh()` và cache in-memory ngắn.
- Đồng bộ `POS`, `/products` (cả Admin/Cashier lẫn Customer), `CartService` (đối chiếu giỏ khi tải từ `localStorage`), `/inventory` (ghép SKU/danh mục/đơn vị/giá từ `ProductService`), và `Dashboard` (`Cần bổ sung hàng` từ tồn kho thật, `Top bán chạy` từ `/api/orders/stats/best-selling`).
