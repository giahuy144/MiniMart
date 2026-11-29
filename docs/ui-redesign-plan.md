# Kế hoạch Kiểm thử & Thiết kế lại Giao diện MiniMart

> **Trạng thái:** Chờ duyệt (Kết thúc Giai đoạn 1 & 2 — chưa sửa code ứng dụng)  
> **Nhánh làm việc dự kiến (Giai đoạn 3):** `feature/ui-redesign`  
> **Phạm vi:** `frontend/` (Angular 21, `Be Vietnam Pro`, không đổi logic nghiệp vụ hay API backend)

---

## A. Báo cáo lỗi giao diện hiện tại (Giai đoạn 1)

Kiểm thử bằng Playwright trên 3 kích thước màn hình (`1440px`, `768px`, `375px`) cho 5 trạng thái (`Guest`, `Customer`, `Cashier`, `Stockkeeper`, `Admin`) — tổng 36 ảnh chụp, ghi nhận **18 lỗi console**, **5 lỗi tràn ngang trên mobile**, và nhiều lỗi đồng bộ/tương phản.

| Trang | Role | Loại lỗi | Mô tả | Mức độ | File liên quan |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `/orders`, `/pos` | Customer, Cashier, Admin | Console / Locale | `NG0701: Missing locale data for the locale "vi-VN"` khi dùng `currency:...:'vi-VN'` hoặc `number`, làm giá trị tiền/tổng tiền trên POS bị **trống hoàn toàn** | **Cao** | `frontend/src/app/app.config.ts`, `frontend/src/app/features/orders/order-history/order-history.component.ts` (L27), `frontend/src/app/features/pos/pos-checkout/pos-checkout.component.html` (L36-37, L85, L98) |
| `/pos` | Cashier, Admin | Responsive / Tràn ngang | `.pos-layout` dùng `grid-template-columns: 1fr 420px` cố định, không có breakpoint mobile/tablet. Ở `375px` bị tràn ngang (`502px > 375px`), cột trái bị ép nhỏ không dùng được | **Cao** | `frontend/src/app/features/pos/pos-checkout/pos-checkout.component.scss` (L1-5) |
| `/reports` | Admin | Responsive / Tràn ngang | `.reports-header`, `.kpi-grid` (`repeat(4, 1fr)`), `.chart-grid` (`2fr 1fr`) thiếu responsive. Ở `375px` tràn ngang (`656px > 375px`), tiêu đề bị bẻ từng chữ theo chiều dọc | **Cao** | `frontend/src/app/features/reports/dashboard/dashboard.component.scss` (L6-92) |
| `/inventory` | Stockkeeper, Admin | Responsive / Tràn ngang | `.kpi-grid` (`repeat(4, 1fr)`) và bảng tồn kho làm tràn ngang ở `375px` (`389px > 375px`). Badge `"Sắp hết hàng"` bị xuống 2 dòng | **Cao** | `frontend/src/app/features/inventory/stock-list/stock-list.component.scss` (L50-55), `stock-list.component.html` (L29) |
| `/pos` vs toàn app | Cashier, Admin | Đồng bộ / Màu sắc | Trang POS dùng nền tối (`#0f172a`, `#1e293b`) đối lập hoàn toàn với navbar trắng (`#ffffff`) và toàn bộ các trang sáng (`#f6f7f2`) | **Cao** | `frontend/src/app/features/pos/pos-checkout/pos-checkout.component.scss` (L7-17) |
| Toàn bộ | Tất cả | Design tokens xung đột | Tồn tại 2 bộ biến CSS khác nhau: `styles.scss` (`--color-primary: #176b42`, `Be Vietnam Pro`) và `shared/design-tokens.scss` (`--minimart-primary: #10B981`, `Plus Jakarta Sans`, không được import) | **Trung** | `frontend/src/styles.scss` (L7-50), `frontend/src/app/shared/design-tokens.scss` (L1-22) |
| `/products` | Customer, Cashier, Admin | Đồng bộ / Link mặc định | Nút `.cart-shortcut` ("Giỏ hàng 0") bị trình duyệt tô xanh dương + gạch chân mặc định của thẻ `<a>`. Nút, ô tìm kiếm, card sản phẩm đều vuông (`border-radius: 0`) khác hẳn các trang khác | **Trung** | `frontend/src/app/features/products/product-list/product-list.component.scss` (L38-47, L64-71, L134-136, L227-234) |
| `/products`, `/cart`, `/orders` | Customer, Admin | Màu sắc / Tương phản | Chữ phụ `#758078` trên nền `#ffffff` đạt ~3.95:1, chữ `--text-muted: #849087` đạt ~3.18:1 — **dưới chuẩn WCAG AA (4.5:1)** cho chữ thường | **Trung** | `frontend/src/styles.scss` (L26), `product-list.component.scss` (L126, L224), `cart.component.scss` (L148) |
| `/reports`, `/pos` | Admin, Cashier | Nội dung / Ngôn ngữ | Còn sót thuật ngữ nội bộ kỹ thuật trên UI: `"(Report Service)"`, `"(Mục 7.2)"`, `"Promotion Service"`, `"READY"` | **Trung** | `frontend/src/app/features/reports/dashboard/dashboard.component.html` (L4-5, L11, L31, L43), `pos-checkout.component.html` (L7) |
| `/login` | Guest | Demo / Đăng nhập | Mục `<details class="demo-accounts">` ghi `admin@gmail.com` / `123456`, trong khi `demo-mock.interceptor.ts` định nghĩa `admin@minimart.vn` / `demo`; chưa có nút đăng nhập nhanh theo role ở dev | **Trung** | `frontend/src/app/features/auth/login/login.component.html` (L47-54), `frontend/src/app/core/interceptors/demo-mock.interceptor.ts` (L12-57) |
| Navbar (`app.html`) | Tất cả | Menu bar / Mobile | Trên mobile `<= 768px`, `.account span` (tên + role) bị `display: none`, người dùng không biết đang đăng nhập role nào; menu chỉ wrap tự do, chưa gọn gàng | **Thấp** | `frontend/src/app/app.scss` (L147-155) |
| `/products`, `/cart`, `/orders` | Customer | Định dạng tiền tệ | `/products` và `/cart` dùng `currency:'VND':'symbol':'1.0-0'` (hiển thị `₫36,000`), còn `/reports` và `/pos` hiển thị `14.850.000₫` không nhất quán | **Thấp** | `product-list.component.html` (L52), `cart.component.html` (L19) |

> **Ghi nhận tích cực:** Font `Be Vietnam Pro` đã được tải đầy đủ (`loadedFontsCount: 8–12`, `beVietnamLoaded: true`) trên tất cả các trang, không bị lỗi dấu tiếng Việt.

---

## B. Design System đề xuất (dùng `frontend-design` + `theme-factory`)

Phong cách **Siêu thị mini thân thiện — Sạch, Sáng, Dễ đọc** (lấy cảm hứng từ bảng màu thiên nhiên *Botanical Garden / Forest Canopy* kết hợp với hệ thống `.mm-*` sẵn có trong `styles.scss`, hợp nhất và loại bỏ `shared/design-tokens.scss` dư thừa).

### 1. Bảng màu & Tỉ lệ tương phản (WCAG AA >= 4.5:1)

| Nhóm | Biến CSS | Mã màu | Dùng cho | Tỉ lệ tương phản |
| :--- | :--- | :--- | :--- | :--- |
| **Chính (Primary)** | `--color-primary` | `#176B42` | Nút chính, brand mark, giá tiền, active nav | `6.45:1` trên `#FFFFFF` (Đạt AAA/AA) |
| **Chính đậm** | `--color-primary-dark` | `#104A31` | Hover nút chính | `9.72:1` trên `#FFFFFF` (Đạt AAA) |
| **Chính nhạt** | `--color-primary-soft` | `#EAF1E7` | Nền active nav, badge thành công | Chữ `#176B42` trên nền này: `5.65:1` (Đạt AA) |
| **Phụ / Khuyến mãi** | `--color-accent` | `#B45309` | Nhãn khuyến mãi, điểm nổi bật | `5.02:1` trên `#FFFFFF` (Đạt AA) |
| **Nền trang** | `--bg-page` | `#F6F7F2` | Nền tổng thể dịu mắt | — |
| **Nền bề mặt** | `--bg-surface` | `#FFFFFF` | Card, bảng, modal, navbar | — |
| **Nền phụ** | `--bg-subtle` | `#F1F6EF` | Header bảng, ô tìm kiếm, box phụ | — |
| **Chữ chính** | `--text-primary` | `#1E3527` | Tiêu đề, nội dung chính | `12.6:1` trên `#FFFFFF` (Đạt AAA) |
| **Chữ phụ** | `--text-secondary` | `#4E5E54` *(nâng từ `#607065`)* | Mô tả, nhãn bảng, phụ đề | `6.55:1` trên `#FFFFFF` (Đạt AA) |
| **Chữ mờ** | `--text-muted` | `#5B6B61` *(nâng từ `#849087`)* | Placeholder, ghi chú nhỏ | `5.32:1` trên `#FFFFFF` (Đạt AA) |
| **Thành công** | `--color-success` / `-bg` | `#176B42` / `#EAF1E7` | Trạng thái "An toàn", "Còn hàng" | `5.65:1` |
| **Cảnh báo** | `--color-warning` / `-bg` | `#92400E` / `#FEF3C7` | Trạng thái "Sắp hết hàng" | `6.41:1` |
| **Lỗi / Nguy hiểm** | `--color-danger` / `-bg` | `#B91C1C` / `#FEE2E2` | Trạng thái "Hết hàng", nút xóa | `5.21:1` |

### 2. Typography, Khoảng cách, Bo góc, Bóng đổ & Component dùng chung
- **Font:** `'Be Vietnam Pro', 'Inter', 'Segoe UI', Roboto, Arial, sans-serif` (cố định `letter-spacing: 0` để dấu tiếng Việt không bị dính).
- **Thang cỡ chữ:** `12px` (badge/nhãn nhỏ) · `13px` (caption/th) · `14px` (input/button/table) · `15px` (body mặc định) · `18px` (brand/card title) · `22px–26px` (tiêu đề trang/modal) · `clamp(26px, 3.5vw, 40px)` (hero).
- **Khoảng cách (bội số 4px):** `--space-1: 4px`, `--space-2: 8px`, `--space-3: 12px`, `--space-4: 16px`, `--space-6: 24px`, `--space-8: 32px`.
- **Bo góc:** `--radius-sm: 8px` (badge, tag), `--radius-md: 10px` (nút, input), `--radius-lg: 14px` (card, bảng, modal).
- **Bóng đổ:** `--shadow-sm: 0 1px 3px rgba(16, 74, 49, 0.06)`, `--shadow-md: 0 8px 24px rgba(16, 74, 49, 0.10)`.
- **Component dùng chung (khai báo trong `styles.scss`):** chuẩn hóa toàn bộ các trang về `.mm-card`, `.mm-btn` (`.mm-btn-primary`, `.mm-btn-secondary`, `.mm-btn-danger`, min-height `40px`), `.mm-input`/`.mm-select` (min-height `42px`), `.mm-table-wrap`/`.mm-table`, `.mm-badge`.

---

## C. Menu theo Role & Phân quyền 2 lớp

### Kết quả kiểm thử Route Guard hiện tại (Playwright)
`roleGuard` hiện tại đã chặn đúng khi gõ URL trực tiếp và chuyển hướng về trang chủ của từng role. Tuy nhiên cần rà soát lại danh sách menu để gọn gàng, nhất quán:

| Role | Menu được phép hiển thị | Route được phép truy cập | Hành vi khi gõ URL trái quyền |
| :--- | :--- | :--- | :--- |
| **Guest** (chưa đăng nhập) | `Đăng nhập`, `Tạo tài khoản` (ẩn nút của chính trang đang đứng) | `/login`, `/register` | Chuyển về `/login?returnUrl=...` |
| **Customer** (Khách hàng) | `Sản phẩm`, `Đơn hàng`, `Giỏ hàng (số lượng)` | `/products`, `/orders`, `/cart` | Chuyển về `/products` |
| **Cashier** (Thu ngân) | `Bán hàng tại quầy`, `Tra cứu sản phẩm` | `/pos`, `/products` | Chuyển về `/pos` |
| **Stockkeeper** (Nhân viên kho) | `Tồn kho` (bỏ link trùng `/inventory#stock-intake` gây rối active state; nút `+ Tạo phiếu nhập hàng` đã có ngay trong trang `/inventory`) | `/inventory` | Chuyển về `/inventory` |
| **Admin** (Quản trị viên) | `Báo cáo`, `Sản phẩm`, `Bán hàng`, `Tồn kho` *(đưa `Báo cáo` lên đầu khớp với trang chủ mặc định `/reports`)* | `/reports`, `/products`, `/pos`, `/inventory` | Chuyển về `/reports` |

### Bảo vệ 2 lớp + Lưu ý Backend
1. **Lớp 1 (Giao diện):** Navbar trong `app.html` chỉ render các mục menu thuộc đúng `auth.userRole()`. Trên mobile, hiển thị badge role gọn ở góc trên hoặc trong menu thu gọn.
2. **Lớp 2 (Định tuyến):** `authGuard` + `roleGuard` trên từng route trong `app.routes.ts` chặn người dùng gõ URL trực tiếp.
3. **Lưu ý quan trọng về bảo mật:** Phân quyền ở frontend (ẩn menu + `roleGuard`) chỉ phục vụ trải nghiệm người dùng và có thể bị vượt qua qua DevTools. **Mọi quyền truy cập dữ liệu và thao tác thật sự bắt buộc phải được kiểm tra lại ở Backend API** (JWT claims + `[Authorize(Roles = "...")]`).

---

## D. Đăng nhập nhanh theo Role (Chỉ môi trường Development)

- **Vị trí:** Thêm khối `"Đăng nhập nhanh (Chỉ môi trường Dev)"` ngay bên dưới form ở `login.component.html`, gồm 4 nút:
  - `Admin` (`admin@minimart.vn`)
  - `Thu ngân` (`cashier@minimart.vn`)
  - `Nhân viên kho` (`stock@minimart.vn`)
  - `Khách hàng` (`customer@minimart.vn`)
- **Điều kiện hiển thị:** Bọc bằng `@if (!isProduction)` với `isProduction = environment.production` (chỉ hiện khi `environment.production === false`, tự động biến mất khi `ng build` production).
- **Bảo mật mật khẩu:**
  - Không hard-code mật khẩu thật của hệ thống production trong code frontend.
  - Khi `environment.demoMode === true`, nút gọi `auth.login({ email, password: 'demo' })` khớp với `DEFAULT_DEMO_USERS` trong `demo-mock.interceptor.ts`.
  - Đồng bộ lại text hướng dẫn trong `<details class="demo-accounts">` từ `admin@gmail.com` thành `admin@minimart.vn` (và nhắc rõ: nếu tắt `demoMode` để chạy với Backend thật, bạn cần tự seed 4 tài khoản demo này trong `AuthService` / database backend).

---

## E. Chatbot hỗ trợ (Đề xuất 2 phương án)

### Phương án 1: Chatbot theo kịch bản / FAQ chạy phía Frontend *(Khuyến nghị)*
- **Cách hoạt động:** Service nội bộ (`ChatbotService`) khớp từ khóa tiếng Việt (không dấu & có dấu) + gợi ý nhanh theo từng role, đọc dữ liệu hiện có từ `CartService` / sản phẩm mẫu hoặc điều hướng nhanh tới trang tương ứng (`/products`, `/orders`, `/pos`, `/inventory`).
- **Ưu điểm:** Không tốn chi phí API, phản hồi tức thì (`0ms`), không cần cấu hình backend hay bảo mật API key, hoạt động cả khi `demoMode: true` lẫn offline.
- **Nhược điểm:** Chỉ trả lời được các kịch bản định sẵn, chưa hiểu câu hỏi tự do phức tạp.
- **Độ khó:** Thấp (~150–200 dòng code, 1 component + 1 service).

### Phương án 2: Chatbot gọi AI qua Backend Proxy
- **Cách hoạt động:** Frontend gửi câu hỏi + role lên endpoint backend (ví dụ `POST /api/chat`), backend giữ API key (Gemini/OpenAI) và trả câu trả lời về. **Tuyệt đối không đặt API key trong `frontend/`.**
- **Ưu điểm:** Trả lời linh hoạt mọi câu hỏi tự nhiên, có thể truy vấn dữ liệu thật từ DB.
- **Nhược điểm:** Phải viết thêm endpoint ở backend, cần cấu hình API key & giới hạn rate-limit, tốn chi phí token.
- **Độ khó:** Trung bình – Cao (cần sửa cả backend ngoài phạm vi frontend hiện tại).

> **Đề xuất chọn:** **Phương án 1 (Chatbot kịch bản/FAQ phía Frontend)** — phù hợp nhất với quy tắc *"không đổi API backend, ưu tiên thay đổi nhỏ nhất (ponytail)"*, có thể nâng cấp lên Phương án 2 sau này chỉ bằng cách thay hàm xử lý trong `ChatbotService`.

### Thiết kế giao diện Chatbot
- Nút nổi tròn góc phải dưới (`bottom: 20px; right: 20px; z-index: 60`), màu `--color-primary`, icon chat + tooltip `"Trợ lý MiniMart"`.
- Cửa sổ chat (`340px × 460px` trên desktop, `calc(100vw - 24px)` trên mobile), hiển thị lịch sử hội thoại (lưu tạm trong session), ô nhập + nút gửi.
- **Gợi ý câu hỏi nhanh theo role:**
  - *Guest / Customer:* `"Tìm sản phẩm bán chạy"`, `"Kiểm tra giỏ hàng"`, `"Xem đơn hàng của tôi"`, `"Chính sách giao hàng"`.
  - *Cashier:* `"Phím tắt POS"`, `"Cách tìm khách thành viên"`, `"Tra cứu giá sản phẩm"`.
  - *Stockkeeper:* `"Xem hàng sắp hết"`, `"Cách tạo phiếu nhập kho"`.
  - *Admin:* `"Xem báo cáo hôm nay"`, `"Chuyển sang quầy POS"`, `"Kiểm tra tồn kho"`.

---

## F. Danh sách công việc, Thứ tự ưu tiên, Rủi ro & Kiểm thử

| Thứ tự | Nhóm công việc (mỗi nhóm 1 commit) | File dự kiến ảnh hưởng | Rủi ro & Cách giảm thiểu |
| :---: | :--- | :--- | :--- |
| **1** | **Design system & Locale `vi-VN`** | `styles.scss`, `app.config.ts`, xóa `shared/design-tokens.scss` | Kiểm tra kỹ độ tương phản WCAG AA; đăng ký `registerLocaleData(localeVi)` để hết lỗi `NG0701` |
| **2** | **Layout, Menu theo role & Route guard** | `app.html`, `app.scss`, `app.ts`, `app.routes.ts` | Không đổi đường dẫn route hiện có để tránh gãy link; hiển thị role gọn trên mobile |
| **3** | **Đồng bộ component dùng chung** | `styles.scss` (`.mm-*`) | Giữ nguyên selector cũ nếu cần, chỉ bổ sung/chuẩn hóa class `.mm-*` |
| **4** | **Sửa từng trang theo danh sách lỗi** | `products`, `cart`, `orders`, `pos-checkout`, `stock-list`, `dashboard` | Đặc biệt chú ý chuyển `/pos` sang nền sáng đồng bộ và thêm responsive `768px`/`375px` cho `/pos`, `/reports`, `/inventory` |
| **5** | **Đăng nhập nhanh theo role (dev only)** | `login.component.html`, `login.component.ts`, `login.component.scss` | Kiểm tra `!environment.production` bằng `ng build` để chắc chắn không lộ ở production |
| **6** | **Chatbot nổi góc phải dưới** | `shared/components/chatbot/*` (tạo mới), `app.html` | Đặt `z-index` hợp lý không che nút thanh toán POS trên mobile |

### Cách kiểm thử lại (Giai đoạn 4)
1. Chạy `ng build` (production) xác nhận không lỗi biên dịch và không có nút đăng nhập nhanh.
2. Chạy lại Playwright duyệt toàn bộ trang × 5 role × 3 kích thước (`1440px`, `768px`, `375px`), chụp ảnh "sau" và đối chiếu ảnh "trước".
3. Xác nhận: `0` lỗi console, `0` lỗi tràn ngang (`scrollWidth <= innerWidth`), `roleGuard` chặn đúng URL trái quyền, đăng nhập nhanh hoạt động, chatbot gửi/nhận tin nhắn đúng theo role.
