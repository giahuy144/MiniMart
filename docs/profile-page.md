# Khảo sát API & Thiết kế trang Hồ sơ cá nhân (`/profile`) (Phần B1 & B5)

> Worktree `MiniMart-merge`, nhánh `feature/react-ui-api-wiring`. **Không sửa backend/DB.**

---

## 1. Khảo sát endpoint backend hiện có

### `AuthService` (mọi role đã đăng nhập)
| Endpoint | Method | Role | Request / Response | Ghi chú |
|---|---|---|---|---|
| `/api/auth/me` | `GET` | `[Authorize]` | `ApiResponse<UserDto>` (`id`, `username`, `fullName`, `email`, `phoneNumber`, `role`, `isActive`, `createdAt`) | Lấy thông tin tài khoản đang đăng nhập |
| `/api/auth/profile` | `PUT` | `[Authorize]` | `UpdateProfileDto` (`fullName`, `phoneNumber`) → `ApiResponse<UserDto>` | Bắt buộc SĐT đúng `^(\+84\|0)[0-9]{8,10}$`, trả **409** nếu trùng |
| `/api/auth/change-password` | `PUT` | `[Authorize]` | `ChangePasswordDto` (`oldPassword`, `newPassword`, `confirmPassword`) → `ApiResponse<bool>` | Kiểm tra mật khẩu cũ + chính sách mật khẩu mạnh |

### `CustomerService` (chỉ role `Customer`)
| Endpoint | Method | Role | Request / Response | Ghi chú |
|---|---|---|---|---|
| `/api/customers/me` | `GET` | `Customer` | `ApiResponse<CustomerDto>` | Trả **400** `"Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung."` nếu tài khoản cũ chưa có hồ sơ |
| `/api/customers/me` | `PUT` | `Customer` | `UpdateCustomerDto` (`fullName`, `phoneNumber`, `email`, `address`) → `ApiResponse<CustomerDto>` | Giữ nguyên `points`, `totalSpent`, `tier`; trả **409** nếu trùng SĐT |
| `/api/customers/me/points/history` | `GET` | `Customer` | `PagedResponse<PointHistoryDto>` | `pointsChanged`, `pointsBalanceAfter`, `transactionType`, `referenceId`, `reason`, `createdAt` |
| `/api/customers/me/orders` | `GET` | `Customer` | `PagedResponse<CustomerOrderDto>` | Đơn hàng gần đây của chính khách |
| `/api/customers/me` (tạo mới hồ sơ) | `POST` | — | **Chưa có ở backend** | Tài khoản cũ chưa có hồ sơ chỉ hiển thị thông báo rõ, không bịa endpoint |

### Ngưỡng hạng thành viên (xác nhận từ `CustomerService/Models/Customer.cs` → `UpdateTier()`)
- **Thường**: `< 1.000.000 ₫`
- **Bạc**: `>= 1.000.000 ₫`
- **Vàng**: `>= 5.000.000 ₫`
- **Kim Cương**: `>= 10.000.000 ₫`

---

## 2. Thiết kế giao diện `/profile`
- **Route**: `/profile` (lazy-load, bảo vệ bằng `authGuard` — mở cho cả 4 role được hỗ trợ: `Admin`, `Cashier`, `Stockkeeper`, `Customer`; role lạ tự đăng xuất như hiện tại).
- **Admin / Cashier / Stockkeeper**: dùng layout backoffice `.bo-*` (tự động nhận 4 theme), gồm:
  - Avatar chữ cái đầu, họ tên, username, email, vai trò (badge), SĐT, ngày tạo.
  - Form cập nhật thông tin (`PUT /api/auth/profile`) với validate SĐT bắt buộc.
  - Form đổi mật khẩu (`PUT /api/auth/change-password`).
  - Nút đăng xuất.
  - Điểm vào: bấm avatar/tên ở header shell backoffice; breadcrumb `"Hồ sơ cá nhân"`.
- **Customer**: dùng layout storefront hiện có (KHÔNG dùng shell backoffice), gồm:
  - Thông tin cá nhân (`GET/PUT /api/customers/me` — nếu trả `400` cho tài khoản cũ thì hiện banner thông báo rõ, không trang trống/loop).
  - Thẻ thành viên (hạng, điểm hiện có, tổng chi tiêu, thanh tiến độ lên hạng kế tiếp theo ngưỡng thật).
  - Lịch sử điểm (`GET /api/customers/me/points/history`).
  - Đơn hàng gần đây (`GET /api/customers/me/orders` + link sang `/orders`).
  - Form đổi mật khẩu (`PUT /api/auth/change-password`).
  - Điểm vào: liên kết `"Hồ sơ"` trên thanh điều hướng Customer.
- **Hạn chế đã biết**: backend chưa có `POST /api/customers/me` nên tài khoản cũ (`testcust_162756@example.com`) chưa tự bổ sung SĐT trực tiếp tại `/profile` được; Admin/Cashier có thể tạo hồ sơ khách kèm SĐT qua trang `/customers`.

---

## 3. Kết quả kiểm tra thật & ảnh chụp CDP
- **Sửa hồ sơ (`PUT /api/customers/me`)**: `customer@gmail.com` cập nhật thành công (`200`), đã hoàn tác về `Nguyễn Văn Khách` / `0900000004` / `170 An Dương Vương, TP. Quy Nhơn`.
- **Đổi mật khẩu (`PUT /api/auth/change-password`)**: đã kiểm tra trên tài khoản thử `pwdtest_113118@example.com` (`200`), đăng nhập lại bằng mật khẩu mới thành công (`200`), đã vô hiệu hóa khách thử `#8` (`PATCH status`).
- **Sửa lỗi 403 phát hiện qua CDP**: `OrderHistoryComponent` (`/orders`) đã chuyển sang gọi `GET /api/customers/me` (thay cho `/by-user/{id}` chỉ dành cho Admin/Cashier); `CatalogFacadeService` thêm tham số `includeStock` để `Customer` không gọi `/api/inventory/stock`.
- **Ảnh chụp (`overflowX: false` toàn bộ)**:
  - `docs/ui-parity/angular-profile-admin-1366.png` & `760.png` (shell backoffice `.bo-*`)
  - `docs/ui-parity/angular-profile-cashier-1366.png` (shell backoffice `.bo-*`)
  - `docs/ui-parity/angular-profile-stockkeeper-1366.png` (shell backoffice `.bo-*`)
  - `docs/ui-parity/angular-profile-customer-1366.png` & `760.png` (layout storefront + thẻ thành viên Bạc)
  - `docs/ui-parity/angular-profile-oldcust-1366.png` (banner cảnh báo `400` rõ ràng)
  - `docs/ui-parity/angular-customer-orders-after-profile-1366.png`, `angular-oldcust-orders-1366.png`, `angular-customer-cart-reconciled-1366.png`
