# Checklist trước khi tạo PR (`feature/react-ui-api-wiring` → `dev`)

Ngày cập nhật: 2026-12-22  
Worktree: `C:\Users\VIET\source\repos\MiniMart-merge`  
Trạng thái tổng thể: **ĐÃ MERGE `origin/dev` CỤC BỘ (`ae6d5dd`), BUILD & UNIT TEST PASS — CHỜ BẬT MYSQL ĐỂ KIỂM TRA LIVE 8 SERVICE & UI (CHƯA PUSH)**

---

## 1. Chuẩn bị & merge `origin/dev`
- Nhánh backup: `backup/react-ui-api-wiring-before-dev-merge`
- Merge-base: `a93b5e2d40e948f1a91d81b754c911ac7eb399bc`
- Commit merge: `ae6d5dd` — *"merge: gộp origin/dev vào feature/react-ui-api-wiring, giữ bản của nhánh cho các file cùng sửa"*
- Nhóm A (12 file hai bên cùng sửa): **đã ép về `HEAD` của nhánh**, xác nhận `git diff HEAD -- <12 file>` rỗng.
- Nhóm B (14 file chỉ `dev` sửa/thêm): giữ 12 file bản `dev`; **trả 2 file về merge-base**:
  - `backend/src/ProductService/appsettings.json` (`Password=;`, không nhận `Password=123456;`)
  - `backend/src/ProductService/Controllers/SuppliersController.cs` (dùng `ProductDbContext` để khớp DI của `Program.cs`)
- Ocelot (`ocelot.json`, `ocelot.Docker.json`): không đổi khi merge `origin/dev`.
- Chi tiết đầy đủ: [`docs/dev-merge-plan.md`](dev-merge-plan.md).

## 2. Bảo mật & file rác
- Không có `bin/`, `obj/`, `*.log` bị theo dõi (`git ls-files`).
- Không có file `> 1 MB`.
- `Password=123456` chỉ nằm trong `docs/api-branch-merge-check.md:72`.
- Không phát hiện secret/token/connection string thật trong diff.

## 3. Build & Unit Test sau merge
- `dotnet build backend/MiniMart.sln`: **PASS (0 Error, 0 Warning)**
- `dotnet test backend/MiniMart.sln --no-build`: **PASS (52/52)**
  - `CustomerService.Tests`: 27/27
  - `ReportService.Tests`: 16/16
  - `OrderService.Tests`: 5/5
  - `InventoryService.Tests`: 2/2
  - `ProductService.Tests`: 1/1
  - `PromotionService.Tests`: 1/1
- `npx ng build --configuration production`: **PASS (0 Error, 0 Warning, Initial `415.39 kB`)**
- `npx ng test --watch=false`: **PASS (15/15 test files, 90/90 tests)**
- CI (`.github/workflows`): **không có workflow CI** trong repo.

## 4. Kiểm tra live 8 service & CDP UI
- **Trạng thái:** **CHƯA CHẠY ĐƯỢC** (chặn bởi môi trường local).
- **Nguyên nhân:** Dịch vụ MySQL local `wampmysqld64` (và `wampmariadb64`) đang ở trạng thái **Stopped** (cổng `3306` đóng); lệnh `Start-Service wampmysqld64` bị từ chối quyền (*Cannot open wampmysqld64 service on computer '.'*).
- `ApiGateway` (5000) khởi động được bình thường; 7 service có DB dừng tại bước kết nối MySQL. Toàn bộ process tạm đã được dọn sạch.
- **Việc cần làm để chạy nốt bước 3:** bật MySQL/WAMP thủ công, sau đó chạy lại smoke test 8 service + `tools/ui-check/cdp-check.mjs` chụp `docs/ui-parity/angular-after-dev-merge-*.png`.

## 5. Kiểm tra PR trùng & push
- GitHub CLI (`gh`): **chưa được cài đặt** (`GH_NOT_INSTALLED`) → không thể tự chạy `gh pr list --base dev --state open` hoặc `gh pr create`.
- Chưa push nhánh (`git push`) do bước kiểm tra live 8 service + CDP UI chưa hoàn tất.
- Link tạo PR thủ công sau khi kiểm tra xong và push:
  `https://github.com/giahuy144/MiniMart/compare/dev...feature/react-ui-api-wiring?expand=1`
