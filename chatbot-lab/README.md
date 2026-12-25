# MiniMart Chatbot Lab (AI Local với Ollama)

Thư mục thử nghiệm độc lập (**ngoài `tools/`**), không sửa code hiện có, không ghi database.

## 1. Phần cứng & khuyến nghị model
- CPU: Intel Core i5-10300H (4C/8T)
- RAM: 15.84 GB (lúc kiểm tra trống ~3.54 GB)
- GPU: NVIDIA GeForce GTX 1650 (4 GB VRAM, trống 3935 MiB)
- Dung lượng trống: `C:` 35.85 GB, `D:` 62.74 GB
- Đề xuất: **`qwen3.5:4b`** (nhẹ hơn, vừa sát 4 GB VRAM; `9b` sẽ phải offload mạnh sang RAM/CPU và chạy rất chậm).

## 2. Chạy thử nghiệm (sau khi đã duyệt và cài Ollama)
```powershell
# 1. Cài Ollama (chưa cài) và tải model đã duyệt:
ollama pull qwen3.5:4b

# 2. Đảm bảo ApiGateway + ProductService + InventoryService + PromotionService đang chạy ở cổng 5000-5004

# 3. (Tuỳ chọn) Đặt JWT để gọi /api/inventory/stock/{id} và /api/promotions:
$env:MINIMART_TOKEN = "<JWT_CASHIER_OR_ADMIN>"
$env:OLLAMA_MODEL = "qwen3.5:4b"

# 4. Chạy 40 câu kiểm thử tiếng Việt (1–20, 21–30 và 31–40 chấm riêng):
python chatbot-lab/chatbot_lab.py
```

Unit test (không cần Ollama/DB):
```powershell
python -m unittest discover -s chatbot-lab -v
```

Kết quả Markdown + JSON được lưu trong `chatbot-lab/results/`.

## 3. Gắn vào giao diện Angular

Phần này chỉ thêm lớp cầu nối HTTP tạm để UI gọi `chatbot_lab.ask_once`, không sửa
logic nghiệp vụ/backend/frontend hiện có.

Luồng gọi:
`ChatbotComponent` -> `ChatbotApiService` (`POST /chatbot-api/chat`)
-> Angular dev proxy (`frontend/proxy.conf.json`) -> `chatbot_api.py` (`http://localhost:5099`)
-> `chatbot_lab.ask_once()` -> Ollama + ApiGateway (5000).

Chạy bridge (cửa sổ PowerShell 1):
```powershell
# (Tuỳ chọn) JWT của Admin/Cashier để chatbot gọi được tồn kho / khuyến mãi.
# Lấy nhanh: đăng nhập UI bằng admin@gmail.com / 123456 (nút "Đăng nhập nhanh" ở trang /login)
# rồi copy token trong localStorage, hoặc gọi API:
# POST http://localhost:5000/api/auth/login {"usernameOrEmail":"admin","password":"123456"}
$env:MINIMART_TOKEN = "<JWT_ADMIN_OR_CASHIER>"
$env:OLLAMA_MODEL = "qwen3.5:4b"
python chatbot-lab/chatbot_api.py --port 5099
```

Kiểm tra bridge:
```powershell
Invoke-RestMethod http://localhost:5099/chatbot-api/health
Invoke-RestMethod -Method Post -Uri http://localhost:5099/chatbot-api/chat `
  -ContentType "application/json; charset=utf-8" `
  -Body ([System.Text.Encoding]::UTF8.GetBytes('{"message":"Tìm sữa tươi"}'))
```

Chạy giao diện (cửa sổ PowerShell 2):
```powershell
cd frontend
npm start
```
Mở `http://localhost:4200`, đăng nhập nhanh Admin (`admin@gmail.com` / `123456`) rồi bấm nút chatbot ở góc
dưới bên phải. Gợi ý nhanh đổi theo vai trò; khi gửi câu hỏi UI hiển thị "Đang trả lời...".
Nếu bridge chưa chạy, bong bóng chat sẽ báo lỗi kết nối kèm lệnh cần chạy.

Lưu ý:
- Endpoint bridge: `GET /chatbot-api/health`, `POST /chatbot-api/chat` với body
  `{"message": "..."}` (tối đa 1000 ký tự). Trả về dạng `ApiResponse`:
  `{ success, message, data: { answer, elapsed_s, tools }, errors }`.
- `MINIMART_TOKEN` chỉ cần cho các câu hỏi tồn kho (`check_stock`) và khuyến mãi
  (`get_promotions`); thiếu token các câu này sẽ báo lỗi/không có dữ liệu.
- `chatbot_api.py` là bridge local phục vụ thử nghiệm UI, không dùng cho production.
