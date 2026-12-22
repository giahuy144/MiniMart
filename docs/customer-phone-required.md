# Khảo sát & phương án bắt buộc số điện thoại cho tài khoản Customer

> **Quyết định**: Chọn **Phương án 1 (ưu tiên)** — `POST /api/auth/register` bắt buộc `PhoneNumber`, sau khi tạo `User` thì `AuthService` gọi nội bộ `CustomerService` (`POST /api/customers` kèm `X-Internal-Key`) để tạo hồ sơ khách hàng có `UserId` + `PhoneNumber`. Nếu bước tạo hồ sơ thất bại thì **bù trừ bằng cách xoá `User` vừa tạo**, không để lại user mồ côi. **Không sửa schema / database nào.**

---

## 1. Kết quả khảo sát

### a) Luồng đăng ký hiện tại
- **Backend (`AuthService`)**:
  - `Models/User.cs`: **đã có sẵn cột `PhoneNumber`** (`string`, mặc định `string.Empty`) → **không cần thêm cột** vào Auth DB.
  - `DTOs/AuthDtos.cs`: `RegisterDto.PhoneNumber` đang là `string?` (không bắt buộc).
  - `Validators/AuthValidators.cs`: `RegisterDtoValidator` chỉ kiểm tra `PhonePattern` **khi `PhoneNumber` không rỗng** (`.When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))`).
  - `Services/AuthAccountService.cs`: `RegisterAsync` đã có kiểm tra trùng SĐT trong Auth DB (`ExistsByPhoneNumberAsync`), lưu `User.PhoneNumber`, nhưng **chưa gọi `CustomerService`** để tạo hồ sơ khách.
  - `Repositories/IUserRepository.cs`: chưa có hàm `DeleteAsync(User user)` để bù trừ khi tạo hồ sơ thất bại.
- **Frontend**:
  - `auth.model.ts`: `RegisterRequest.phoneNumber` đã là `string`.
  - `register.component.ts` & `.html`: đã có ô `phoneNumber` (`required`), nhưng **chưa kiểm tra định dạng SĐT** trước khi gửi và chưa hiển thị `errors[0]` từ backend khi trả 400.
  - `demo-mock.interceptor.ts`: mock `POST /api/auth/register` đang chấp nhận `phoneNumber` rỗng và chưa kiểm tra trùng SĐT.

### b) Luồng tạo hồ sơ khách hàng
- `CustomerManagementService.GetOrCreateMeAsync` (`GET /api/customers/me`): khi chưa có hồ sơ cho `userId`, đang tạo mới `Customer` với **`PhoneNumber = null`** → đụng `PhoneNumber NOT NULL` ở DB cũ và trả **HTTP 500**.
- Frontend đang gọi `/api/customers/by-user/{userId}` tại `OrderHistoryComponent` (`/orders` của Customer). Hiện xử lý `404` → danh sách rỗng; với `400`/`409` cần hiện thông báo rõ ràng thay vì lỗi chung.

### c) Cơ chế gọi service-to-service
- Hệ thống đã có sẵn `[InternalOrRoles(...)]` (`MiniMart.Shared.Security.InternalOrRolesAttribute`) kiểm tra header `X-Internal-Key` so với `InternalApi:Key`.
- `ApiGateway/Program.cs` đã tự động **xoá `X-Internal-Key`** từ client bên ngoài nên gọi nội bộ chỉ thực hiện giữa các service.
- `CustomerService/appsettings.Development.json` đã có `InternalApi:Key = "minimart-dev-internal-key-2026"`.
- `CustomersController.CreateCustomer` (`POST /api/customers`) hiện chỉ có `[Authorize(Roles = "Admin,Cashier")]`. Đổi sang `[InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]` cho phép `AuthService` gọi trực tiếp bằng `X-Internal-Key`.
- `CustomerManagementService.CreateCustomerAsync` **đã nhận `dto.UserId`**, tự chuẩn hoá `PhoneNumber`, tự kiểm tra trùng `PhoneNumber` (**409**) và trùng `UserId` (**409**).

### d) Quy tắc định dạng & kiểm tra trùng SĐT
- `AuthService/Validators/ValidationRules.cs`: `PhonePattern = @"^(\+84|0)[0-9]{8,10}$"` (ví dụ `0901234567` hoặc `+84901234567`).
- `CustomerService/Validators/CustomerValidators.cs`: `^[0-9+\-\s]{8,20}$`, tối đa 20 ký tự.
- Thống nhất ở đăng ký (cả backend và frontend): **bắt buộc**, khớp `^(\+84|0)[0-9]{8,10}$` (khi gửi sang `CustomerService` vẫn tương thích).
- Unique index trong `CustomerDbContext`: đã cấu hình `HasIndex(e => e.PhoneNumber).IsUnique()` cho DB mới, nhưng DB cũ có thể thiếu index → `CreateCustomerAsync` đã tự kiểm tra `ExistsByPhoneAsync` và `ExistsByUserIdAsync` để trả **409** rõ ràng thay vì 500.

---

## 2. Phương án triển khai đã chọn (Phương án 1)

1. **`CustomerService`**:
   - Cho phép `POST /api/customers` nhận `[InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]`.
   - `CreateCustomerAsync`: nếu gọi với `UserId` mà hồ sơ đã tồn tại cho `UserId` đó (idempotent) hoặc trùng SĐT → trả `409` rõ ràng (không 500). Không cho phép `GetOrCreateMeAsync` tạo hồ sơ với `PhoneNumber` null/rỗng; nếu chưa có hồ sơ thì trả **400** với thông điệp: `"Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung."` và **không ghi DB**.
2. **`AuthService`**:
   - `RegisterDtoValidator`: bắt buộc `PhoneNumber` (`NotEmpty()` + `Matches(ValidationRules.PhonePattern)`).
   - Cấu hình `HttpClient` `"CustomerService"` với `Services:CustomerServiceUrl` (`http://localhost:5006`) và `InternalApi:Key`.
   - Trong `RegisterAsync`:
     1. Kiểm tra trùng username/email/phone trong Auth DB → 409.
     2. Tạo `User` trong Auth DB.
     3. Gọi `POST /api/customers` kèm `userId`, `fullName`, `email`, `phoneNumber` và `X-Internal-Key`.
     4. Nếu `CustomerService` trả lỗi (409 trùng SĐT ở Customer DB, 400, 5xx, timeout, mất kết nối) → **xoá `User` vừa tạo** (bù trừ) rồi trả mã lỗi tương ứng để người dùng đăng ký lại ngay.
3. **Frontend**:
   - `RegisterComponent`: validate `PhoneNumber` khớp `^(\+84|0)[0-9]{8,10}$`, hiển thị `errors[0]` / `message` từ backend.
   - `demo-mock.interceptor.ts`: mock `POST /api/auth/register` bắt buộc SĐT đúng định dạng và kiểm tra trùng SĐT.
   - `OrderHistoryComponent`: xử lý rõ lỗi `400`/`404`/`409` khi gọi `/api/customers/by-user/{userId}`.

---

## 3. Luồng mới & hạn chế đã biết

- **Luồng đăng ký mới**:
  `Client → POST /api/auth/register (bắt buộc PhoneNumber) → AuthService tạo User → gọi nội bộ POST /api/customers (X-Internal-Key) → thành công trả 201 / thất bại xoá User bù trừ và trả 4xx/503 rõ ràng.`
- **Hạn chế đã biết**:
  - Các tài khoản Customer cũ đã đăng ký trước thay đổi này (như `testcust_162756@example.com`, chưa có hồ sơ ở `CustomerService`): khi gọi `GET /api/customers/me` sẽ nhận **400** `"Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung."` thay vì 500.
  - Chưa thêm màn hình tự bổ sung SĐT riêng cho tài khoản cũ để giữ phạm vi thay đổi nhỏ và không đụng schema; Admin/Cashier có thể tạo hồ sơ khách kèm SĐT qua trang `/customers` nếu cần.
  - **Trường hợp biên timeout khi tạo hồ sơ**: đã giảm thiểu bằng cách gọi `GET /api/customers/by-user/{userId}` khi `POST /api/customers` gặp ngoại lệ/timeout; nếu hồ sơ đã tồn tại thì giữ nguyên `User` và trả `201`. Rủi ro còn lại nếu **cả hai** lời gọi `POST` và `GET` đều timeout liên tiếp (hồ sơ mồ côi giữ SĐT trong DB Customer, cần Admin xử lý thủ công).
  - **Rà soát cấu hình (đã xác nhận)**:
    - `AuthService/appsettings.json` (dòng 22, 25): `Services:CustomerServiceUrl = "http://localhost:5006"`, `InternalApi:Key = ""` (production cấp qua env `InternalApi__Key`).
    - `AuthService/appsettings.Development.json` (dòng 9, 12): `Services:CustomerServiceUrl = "http://localhost:5006"`, `InternalApi:Key = "minimart-dev-internal-key-2026"` (key dev có sẵn trong repo).
    - Không có `docker-compose*.yml` trong worktree `MiniMart-merge`.
    - Tài khoản seed Customer demo `customer@gmail.com` (`44444444-4444-4444-4444-444444444444`) đã có hồ sơ khách khớp (`id = 1`, `phoneNumber = "0900000004"`), `GET /api/customers/me` trả **200 OK**.
