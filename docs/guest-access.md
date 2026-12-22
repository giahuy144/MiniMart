# Khảo sát & Thiết kế truy cập Khách chưa đăng nhập (Guest Access)

> Worktree `MiniMart-merge`, nhánh `feature/react-ui-api-wiring`. **Không sửa DB/backend.**

---

## 1. Khảo sát endpoint backend không cần token (Bước 1b)

| Endpoint | HTTP status (không token) | Dùng cho guest? |
|---|---|---|
| `GET /api/products?page=1&pageSize=20` | **200 OK** | Có (`/products`, `/cart` đối chiếu giá) |
| `GET /api/products/{id}` | **200 OK** | Có |
| `GET /api/products/categories` | **200 OK** | Có (mở công khai) |
| `GET /api/categories` | **200 OK** | Có (mở công khai) |
| `GET /api/products/barcode/{barcode}` | **200 OK** | Có |
| `GET /api/promotions` | **401 Unauthorized** | **Không** (chỉ gọi khi đã đăng nhập) |
| `/api/inventory/*`, `/api/customers/*`, `/api/orders/*`, `/api/auth/me`, `/api/reports/*` | **401 Unauthorized** | **Không** (không gọi khi guest) |

---

## 2. Bảng phân quyền route (trước & sau)

| Route | Trước | Sau (Guest) | Sau (Customer) | Sau (Staff) |
|---|---|---|---|---|
| `/` | → `/login` | **→ `/products`** | → `/products` | Home theo role |
| `/products` | `authGuard` | **Cho phép** (storefront) | Cho phép (storefront) | Admin/Cashier (backoffice); Stockkeeper → `/inventory` |
| `/cart` | `authGuard` | **Cho phép** (xem/sửa giỏ localStorage) | Cho phép | Home theo role |
| `/orders` | `authGuard` | → `/login?returnUrl=%2Forders` | Cho phép | Home theo role |
| `/profile` | `authGuard` | → `/login?returnUrl=%2Fprofile` | Cho phép | Cho phép |
| `/reports`, `/pos`, `/inventory`, `/back-orders`, `/customers`, `/promotions` | `authGuard` + `roleGuard` | → `/login?returnUrl=...` | → `/products` | Giữ nguyên 28/28 ma trận cũ |
| `/login`, `/register` | `guestGuard` | Cho phép | → `/products` | Home theo role |

---

## 3. Quyết định thiết kế
- **Giỏ hàng (`CartService`) & riêng tư trên máy dùng chung**: dùng `minimart_cart` (storefront) và `minimart_pos_cart` (POS).
  - Guest thêm/sửa/xoá sản phẩm thoải mái; khi bấm `"Đăng nhập để đặt hàng"` sẽ chuyển `/login?returnUrl=/cart`, sau đăng nhập quay lại `/cart` với giỏ còn nguyên.
  - Khi người dùng bấm **Đăng xuất chủ động** (`AuthService.logout()`): **xoá cả `minimart_cart` và `minimart_pos_cart`** để người dùng kế tiếp không thấy giỏ hàng hoặc giỏ POS đang dở.
  - Khi **hết phiên (`401`) trên trang công khai** (`clearSession()`): **giữ nguyên giỏ hàng** để khách không mất sản phẩm đã chọn.
- **Navbar storefront cho guest**: hiển thị `Sản phẩm`, `Giỏ hàng (số lượng)`, `Đăng nhập`, `Tạo tài khoản`. Ẩn hoàn toàn `Đơn hàng`, `Hồ sơ`, tên/avatar và nút `Đăng xuất`.
- **Chatbot**: `<app-chatbot />` hoạt động **100% phía client** (chỉ đọc `AuthService.userRole()` và `CartService`, **không gọi API nào**), nên khách chưa đăng nhập dùng được bình thường, không gây 401/403 hay toast lỗi.
- **Hết phiên (401) trên trang công khai (`/products`, `/cart`)**: `authInterceptor` gọi `authService.clearSession()` (không chuyển trang), giữ người dùng tiếp tục xem trang như guest và hiện toast `"Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại"`. Trên trang cần đăng nhập, giữ nguyên hành vi đăng xuất về `/login`.
- **403 Forbidden**: giữ nguyên không đăng xuất, chỉ hiện toast `"Bạn không có quyền thực hiện thao tác này"`.
- **Tài khoản `PromotionManager`**: giữ nguyên chặn ở `/login` và xoá phiên khi F5.

---

## 4. Hạn chế đã biết
- Chưa tách khoá `localStorage` theo từng `userId`; đã giảm thiểu rủi ro riêng tư bằng cách xoá cả `minimart_cart` và `minimart_pos_cart` khi người dùng bấm đăng xuất chủ động.

---

## 5. Chạy cục bộ khi MySQL `root` không có mật khẩu
Mật khẩu `root` MySQL khác nhau giữa các máy trong nhóm, vì vậy **đừng sửa file cấu hình chung** (`backend/src/ProductService/appsettings.json` giữ nguyên bản `origin/dev`). Trước khi chạy `ProductService` trên máy dùng mật khẩu rỗng, hãy đặt biến môi trường trong PowerShell (chỉ có hiệu lực trong phiên terminal đó và tiến trình con):
```powershell
$env:ConnectionStrings__DefaultConnection = "Server=127.0.0.1;Port=3306;Database=minimart_dev_product;User=root;Password=;CharSet=utf8mb4;"
```
Hoặc cấu hình riêng bằng `dotnet user-secrets`.
