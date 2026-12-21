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
- **Giỏ hàng (`CartService`)**: dùng `minimart_cart` trên `localStorage`. Guest thêm/sửa/xoá sản phẩm thoải mái; khi bấm `"Đăng nhập để đặt hàng"` sẽ chuyển `/login?returnUrl=/cart`, sau đăng nhập quay lại `/cart` với giỏ còn nguyên. Khi gọi `logout()`, **giữ nguyên** giỏ guest không xoá dữ liệu trình duyệt trừ khi cần tách riêng; ở phiên đăng nhập sau không nhân đôi số lượng.
- **Navbar storefront cho guest**: hiển thị `Sản phẩm`, `Giỏ hàng (số lượng)`, `Đăng nhập`, `Tạo tài khoản`. Ẩn hoàn toàn `Đơn hàng`, `Hồ sơ`, tên/avatar và nút `Đăng xuất`.
- **Chatbot**: `<app-chatbot />` hoạt động phía client (không gọi API yêu cầu token), giữ nguyên cho cả guest và người dùng đăng nhập.
- **Hết phiên (401) trên trang công khai (`/products`, `/cart`)**: `authInterceptor` gọi `authService.clearSession()` (không chuyển trang), giữ người dùng tiếp tục xem trang như guest và hiện toast `"Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại"`. Trên trang cần đăng nhập, giữ nguyên hành vi đăng xuất về `/login`.
- **403 Forbidden**: giữ nguyên không đăng xuất, chỉ hiện toast `"Bạn không có quyền thực hiện thao tác này"`.
- **Tài khoản `PromotionManager`**: giữ nguyên chặn ở `/login` và xoá phiên khi F5.

---

## 4. Hạn chế đã biết
- Chưa tách khoá `localStorage` giỏ hàng riêng theo từng `userId` (`minimart_cart_<userId>`) — dùng chung `minimart_cart` để giữ đơn giản và đảm bảo giỏ guest giữ nguyên sau khi đăng nhập.
