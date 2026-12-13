# Kế hoạch Chẩn đoán Lỗi & Nâng cấp Thị giác MiniMart (`feature/ui-polish`)

> **Trạng thái:** Chờ duyệt (Kết thúc Giai đoạn 1–3 — chưa sửa code ứng dụng)  
> **Nhánh hiện tại:** `feature/ui-polish` (tạo từ `feature/ui-redesign`)  
> **Lưu ý Git:** Phát hiện một số file chưa commit từ trước trên workspace (`frontend/package.json`, `frontend/pnpm-lock.yaml`, `frontend/pnpm-workspace.yaml` và log/bin trong `backend/`) — chưa tự ý stash hay chỉnh sửa.

---

## Giai đoạn 1 & Mục A: Chẩn đoán 3 lỗi tương tác

### Lỗi 1: Bấm vào các ô/chữ trong bảng hiện con trỏ nhấp nháy (Caret)
- **Kết quả tái hiện bằng Playwright** trên cả 6 trang (`/pos`, `/inventory`, `/reports`, `/products`, `/orders`, `/cart`):
  - `document.designMode = "off"`, `contenteditable = 0`, `tabindex` trên `td/th/tr/div = 0`, `user-select = auto`, `cursor = auto`.
  - Khi bấm vào `<th>`/`<td>`, `window.getSelection().type` là `"Caret"`.
- **Nguyên nhân gốc:** Trong trình duyệt bình thường (Chrome/Edge/Firefox), click vào `<td>`/`<th>` không hiện caret nhấp nháy **trừ khi chế độ Caret Browsing (phím `F7`) đang bật**.
  - Ở `pos-checkout.component.html` (dòng 51), thanh phím tắt hiển thị `<kbd>F7</kbd> Khuyến mãi` nhưng không có listener chặn phím. Khi người dùng bấm `F7` để thử mở Khuyến mãi, trình duyệt đã bật **Caret Browsing** toàn cục, khiến mọi trang có bảng/text sau đó đều hiện caret khi bấm chuột!
- **Cách sửa đề xuất:**
  1. **Phía trình duyệt:** Bấm `F7` lại một lần nữa (hoặc tắt *Navigate pages with a text cursor* trong Cài đặt Trợ năng của Chrome/Edge).
  2. **Phía code:**
     - Bỏ phím `F7` khỏi POS (đổi sang `F8`), đồng thời gọi `event.preventDefault()` cho mọi phím tắt POS.
     - Trong `styles.scss` (`.mm-table th`), `pos-checkout.component.scss` (`.pos-table th, .pos-table td:not(:has(input))`), `stock-list.component.scss` (`.inventory-table th, .inventory-table td`), đặt `user-select: none; caret-color: transparent; cursor: default;` cho tiêu đề bảng và các ô thao tác/trạng thái (giữ `user-select: text; caret-color: transparent;` cho cột mã SKU/tên sản phẩm nếu cần copy text mà vẫn không hiện caret).

### Lỗi 2: Các phím F ở thanh dưới bảng POS không hoạt động

| Phím | Nhãn hiển thị | Hành động mong muốn | Bấm chuột | Bàn phím | Nguyên nhân (File & Dòng) |
| :---: | :--- | :--- | :---: | :---: | :--- |
| `F2` | Tìm mặt hàng | Focus vào ô tìm/quét mã vạch ở POS | ❌ Không | ❌ Không | `pos-checkout.component.html` L49 là `<span>` tĩnh, không có `(click)`; `pos-checkout.component.ts` L1–22 không có `keydown` listener |
| `F4` | Khách thành viên | Focus vào ô nhập SĐT khách thành viên | ❌ Không | ❌ Không | `pos-checkout.component.html` L50 là `<span>` tĩnh; không có handler focus |
| `F7` *(đổi sang `F8`)* | Khuyến mãi | Mở/chuyển nhanh mục khuyến mãi áp dụng | ❌ Không | ⚠️ Bật Caret Browsing trình duyệt | `pos-checkout.component.html` L51 dùng `F7` trùng phím Caret Browsing và không có `preventDefault()` |
| `F9` | Thanh toán & In Bill | Thực hiện thanh toán đơn POS | ❌ Không | ❌ Không | `pos-checkout.component.html` L52 là `<span>` tĩnh; không có listener `F9` |

- **Phím xung đột trình duyệt & đề xuất thay thế:**
  - `F1` (Trợ giúp), `F5` (Tải lại), `F7` (Caret Browsing), `F11` (Toàn màn hình), `F12` (DevTools) dễ xung đột hoặc bị trình duyệt chặn.
  - **Đề xuất:** Dùng `F2` (Tìm/quét hàng), `F4` (Khách thành viên), `F8` (Khuyến mãi — thay `F7`), `F9` (Thanh toán), kèm `event.preventDefault()` + kiểm tra không kích hoạt nhầm khi đang mở modal khác, và tự động gỡ listener qua `@HostListener` / `DestroyRef`.

### Lỗi 3: Các lỗi tương tác khác trong POS
1. **Không tự focus ô quét khi vào POS:** `barcodeFocusedOnLoad = false` (`pos-checkout.component.html` L6).
2. **Dữ liệu gán cứng (hardcoded):** `value="8934567890123"` (L6), `value="0912.345.678"` (L61), tên `"Phan Nguyễn Gia Huy"` và khuyến mãi `-4.000₫` / `-1.125₫` (L64–79) luôn hiển thị kể cả khi đơn POS đang `0₫`.
3. **Nhấn `Enter` trong ô barcode không thêm hàng:** Chưa có `(keydown.enter)` và chưa có danh mục sản phẩm để tra cứu ngay tại POS.
4. **Nút `"Tìm"` (`btn-cust-check`, L62) và nút `"Tiền mặt"` (`pay-btn`, L102)** thiếu `type="button"` và chưa có handler.
5. **Thanh toán dùng `window.alert(...)`** (`pos-checkout.component.ts` L19) gây khựng trải nghiệm thu ngân, nên đổi sang thông báo inline/toast gọn nhẹ.

---

## Giai đoạn 2: Audit giao diện hiện tại (Chấm điểm 1–5)

| Trang | Phân cấp thị giác | Bản sắc / Thương hiệu | Khoảng cách & Nhịp | Độ phong phú (Icon/Biểu đồ) | Trạng thái rỗng/tải/lỗi | Hiệu ứng tương tác | Mật độ thông tin | Tính nhất quán | Điểm TB |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Báo cáo Admin** (`/reports`) | 3 | 2 | 3 | **2** | **1** | **2** | 3 | 3 | **2.4 / 5** |
| **Giỏ hàng** (`/cart`) | 3 | 3 | 3 | **2** | 3 | 3 | 3 | 3 | **2.9 / 5** |
| **POS** (`/pos`) | 4 | 3 | 4 | 3 | 3 | **2** | 4 | 4 | **3.4 / 5** |
| **Sản phẩm** (`/products`) | 4 | 3 | 4 | 3 | 3 | 3 | 4 | 4 | **3.5 / 5** |
| **Đơn hàng** (`/orders`) | 4 | 3 | 4 | 3 | 4 | 3 | 4 | 3 | **3.5 / 5** |
| **Tồn kho** (`/inventory`) | 4 | 3 | 4 | 3 | 3 | 3 | 4 | 4 | **3.5 / 5** |

### Các điểm "đơn giản quá, xấu hoặc chưa hợp với siêu thị mini":
1. **Trang Báo cáo Admin (`dashboard.component.html`, `dashboard.component.scss` — yếu nhất, 2.4/5):**
   - Chỉ có 4 KPI tĩnh + 3 thanh progress ngang + 4 dòng danh mục chữ thuần. Thiếu biểu đồ xu hướng doanh thu theo ngày, thiếu bộ lọc thời gian (Hôm nay / 7 ngày / 30 ngày), thiếu cảnh báo tồn kho thấp & bảng đơn hàng gần đây.
   - Hai nút `Xuất Excel` / `Xuất PDF` dùng nền đen `#0f172a` lệch tông thương hiệu xanh siêu thị `#176b42` và dùng emoji (`📅`, `📊`, `📄`) thiếu chuyên nghiệp.
2. **Trang Giỏ hàng (`cart.component.html`, `cart.component.scss`):**
   - Nút `"Xem sản phẩm"` trong trạng thái giỏ trống vẫn bị gạch chân (`text-decoration: underline` mặc định của thẻ `<a>`), chưa có icon/minh họa giỏ hàng trống.
3. **Trang Đơn hàng (`order-history.component.ts`):**
   - Trạng thái `"Hoàn thành"` và `"Đang giao"` dùng chung 1 màu badge xanh lá, chưa phân biệt trực quan (`Đang giao` nên dùng màu xanh dương/hổ phách).
4. **Hệ thống Icon & Bản sắc (`app.html`, `pos-checkout`, `reports`, `chatbot`):**
   - Đang trộn lẫn emoji (`📅`, `📊`, `💵`, `💬`) với chữ thuần; thiếu bộ icon SVG tối giản đồng bộ cho siêu thị mini.

---

## Mục B: Phương án "Đưa hàng vào POS nhanh" (Chọn 1)

### Phương án 1: Quét mã / Tìm kiếm tức thì + Kệ bán chạy bấm nhanh *(Khuyến nghị)*
- **Luồng thao tác của thu ngân:**
  1. Vào `/pos`, con trỏ tự động focus vào ô quét mã vạch/tìm kiếm.
  2. Thu ngân quét barcode hoặc gõ mã SKU / tên sản phẩm -> hiện danh sách gợi ý tức thì (autocomplete), nhấn `Enter` để thêm ngay vào đơn (nếu trùng món thì tự tăng SL `+1`).
  3. Bên dưới/cạnh bảng đơn có thanh **"Mặt hàng bán chạy"** (6–8 nút bấm to gồm tên ngắn + giá) để chạm/click 1 lần là thêm vào đơn.
  4. Dùng `F2` (focus ô quét), `F4` (focus SĐT khách), `F8` (bật/tắt áp dụng khuyến mãi), `F9` (thanh toán) + phím `+`/`-` chỉnh SL nhanh.
- **Ưu điểm:** Đúng nghiệp vụ thu ngân siêu thị mini (nhanh, ít thao tác, không lẫn quyền kho), không đụng API backend (tận dụng danh sách sản phẩm sẵn có).
- **Nhược điểm:** Chưa hỗ trợ nhập kho trực tiếp tại quầy POS.
- **Độ khó:** Trung bình (~120–150 dòng code).
- **File ảnh hưởng:** `pos-checkout.component.ts`, `pos-checkout.component.html`, `pos-checkout.component.scss`, `cart.service.ts` (nếu cần helper tăng/giảm).

### Phương án 2: Nhập kho nhanh ngay từ POS (dành cho `Stockkeeper` / `Admin`)
- **Luồng thao tác:** Khi role là `Admin` (hoặc `Stockkeeper` được mở tab), có thêm tab/chế độ **"Nhập kho nhanh"** ngay trên POS: quét mã vạch + nhập SL -> cộng thẳng vào tồn kho.
- **Ưu điểm:** Tiện cho cửa hàng nhỏ kiêm nhiệm 1 người vừa bán vừa nhập.
- **Nhược điểm:** `Stockkeeper` hiện bị `roleGuard` chặn khỏi `/pos`; gộp nhập kho vào POS dễ làm thu ngân thao tác nhầm giữa bán hàng và nhập hàng; trang `/inventory` đã có sẵn modal `"Tạo phiếu nhập hàng"`.
- **Độ khó:** Trung bình – Cao.
- **File ảnh hưởng:** `pos-checkout.component.*`, `stock-list` / shared inventory state, `app.routes.ts`.

### Phương án 3: Thanh tìm kiếm inline tối giản (chỉ ô quét + Enter)
- **Luồng thao tác:** Chỉ giữ ô barcode có `Enter` để khớp SKU/tên và thêm vào đơn, không có kệ nút bấm nhanh hay autocomplete.
- **Ưu điểm:** Rất ít code (~40 dòng).
- **Nhược điểm:** Thu ngân phải nhớ chính xác tên/SKU nếu không có máy quét, kém trực quan với các món không mã vạch (trái cây cân ký, bánh tươi).
- **Độ khó:** Thấp.

> **Khuyến nghị:** Chọn **Phương án 1** — giải quyết triệt để tốc độ bán hàng tại quầy cho thu ngân siêu thị mini mà vẫn giữ ranh giới rõ ràng với nghiệp vụ kho ở `/inventory`.

---

## Mục C: Thiết kế lại trang Báo cáo Admin

### 1. Bố cục đề xuất (Wireframe)
```text
+-----------------------------------------------------------------------+
| Báo cáo hoạt động & doanh thu        [Hôm nay | 7 ngày | 30 ngày] [Xuất]|
+-----------------------------------------------------------------------+
| [Doanh thu thực]  [Số hóa đơn]      [Chiết khấu KM]   [Khách mới]     |
|  14.850.000₫       184 đơn           1.240.000₫        +23 khách      |
|  ▲ +12,4%          ▲ +8 đơn          ▼ -4,2%           ▲ +18%         |
+-----------------------------------------------------------------------+
| Doanh thu theo thời gian (Biểu đồ cột/đường)  | Cơ cấu thanh toán     |
| [|||||||||||||]  (7 ngày / theo giờ)          | • Tiền mặt: 68%       |
|                                               | • Chuyển khoản: 32%   |
+-----------------------------------------------------------------------+
| Top mặt hàng bán chạy (5 món)  | Cảnh báo tồn kho thấp (liên kết kho) |
| 1. Sữa Vinamilk 1L - 148 hộp   | • Lavie 500ml: 0 chai (Hết hàng)     |
| 2. Mì Hảo Hảo - 320 gói        | • Sữa Vinamilk: 18 hộp (Sắp hết)     |
+-----------------------------------------------------------------------+
| Đơn hàng gần đây (Mã đơn | Thời gian | Thu ngân/Khách | TT | Tổng)   |
+-----------------------------------------------------------------------+
```

### 2. Dữ liệu hiện có vs Dữ liệu thiếu (Demo Mock & Đề xuất Backend)
- **Đã có sẵn:** Bộ đếm mock trên `dashboard.component.html`, danh sách đơn hàng mẫu trong `demo-mock.interceptor.ts` (`GET /api/orders`), danh sách tồn kho trong `stock-list`.
- **Còn thiếu (tạm dùng dữ liệu demo theo kỳ lọc `Hôm nay / 7 ngày / 30 ngày` ở frontend; đề xuất endpoint backend khi nối thật):**
  - `GET /api/reports/summary?range=today|7d|30d` (KPI + % so sánh kỳ trước)
  - `GET /api/reports/revenue-series?range=today|7d|30d` (chuỗi doanh thu theo giờ/ngày)
  - `GET /api/reports/top-products?range=...` & `GET /api/reports/payment-breakdown?range=...`

### 3. Phương án vẽ biểu đồ (Chọn 1 để duyệt)
- **Lựa chọn A: SVG + CSS thuần (Khuyến nghị):** Vẽ biểu đồ cột/đường doanh thu và donut cơ cấu thanh toán bằng `<svg>` + Angular `@for` + tooltip hover CSS. **0 KB thư viện thêm**, tải tức thì, kiểm soát hoàn toàn màu sắc thương hiệu `#176b42` và responsive `375px`–`1440px`.
- **Lựa chọn B: Thư viện `chart.js` / `ng2-charts`:** Cần cài thêm ~65–80 KB (gzipped) vào bundle, phù hợp nếu cần zoom/pan phức tạp, nhưng dư thừa cho 2 biểu đồ tổng quan của MiniMart.

---

## Mục D: Nâng cấp thị giác toàn app (theo kết quả Audit)
1. **Hệ thống icon SVG đồng bộ:** Thay toàn bộ emoji (`📅`, `📊`, `📄`, `💵`, `💬`) bằng SVG line-icon mảnh, sắc nét cùng tông `--color-primary` / `--text-secondary`.
2. **Trang Giỏ hàng (`/cart`):** Bỏ gạch chân nút `"Xem sản phẩm"`, thêm icon giỏ hàng SVG tinh tế cho trạng thái trống, làm rõ phần tóm tắt đơn hàng.
3. **Trang Đơn hàng (`/orders`):** Phân biệt màu badge trạng thái (`Hoàn thành` = xanh lá, `Đang giao` = xanh dương/hổ phách).
4. **Trang Sản phẩm (`/products`):** Thêm nhãn nhỏ phân loại/nổi bật tinh tế và hiệu ứng hover nhẹ trên card (`translateY(-2px)` + `border-color`).
5. **Tương tác & An toàn Caret:** Giữ mọi trang đạt tương phản `>= 4.5:1`, không tràn ngang ở `375px`, `768px`, `1440px`.

---

## Mục E: Thứ tự công việc (Giai đoạn 4)
1. **Commit 1 — Sửa lỗi Caret bảng:** Thêm `user-select: none; caret-color: transparent;` cho tiêu đề/ô điều khiển bảng và bỏ phím `F7` gây bật Caret Browsing.
2. **Commit 2 — Sửa phím F & tương tác POS:** Chuyển thanh phím tắt POS thành `<button>` có `(click)`, gắn listener `window:keydown` (`F2`, `F4`, `F8`, `F9`) có `preventDefault()`, auto-focus ô quét, bỏ dữ liệu hardcode, thay `window.alert` bằng thông báo inline.
3. **Commit 3 — Tính năng đưa hàng vào POS nhanh:** Triển khai theo phương án đã duyệt ở mục B.
4. **Commit 4 — Thiết kế lại trang Báo cáo Admin:** Triển khai wireframe, bộ lọc thời gian, biểu đồ, cảnh báo tồn kho & đơn gần đây theo mục C.
5. **Commit 5 — Nâng cấp thị giác các trang còn lại:** Icon SVG đồng bộ, sửa nút giỏ trống `/cart`, badge trạng thái `/orders`, card hover `/products`.
