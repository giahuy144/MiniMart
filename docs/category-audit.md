# Kiểm kê & đối chiếu danh mục sản phẩm giao diện Customer

> Worktree `MiniMart-merge`, nhánh `feature/react-ui-api-wiring`. **Không sửa backend/DB.**
> Kiểm chứng trực tiếp trên API Gateway `http://localhost:5000` bằng cả **không token (guest)** và **token Customer (`customer@gmail.com`)**.

---

## 1. Kết quả kiểm tra endpoint API thật (Bước 1a)

| Endpoint | Không token (guest) | Token `Customer` | Dữ liệu trả về |
|---|---|---|---|
| `GET /api/products/categories` | **200 OK** | **200 OK** | Mảng trực tiếp `CategoryDto[]`, **bất thường: `productCount` luôn = `0`** cho cả 5 danh mục |
| `GET /api/categories` | **200 OK** | **200 OK** | `ApiResponse<CategoryDto[]>`, **có `productCount` đúng** (`1, 1, 2, 1, 0`) |
| `GET /api/products?page=1&pageSize=20` | **200 OK** | **200 OK** | `PagedResponse<ProductDto>`, có `categoryId` và `categoryName` |

### Danh sách danh mục thật (theo đúng thứ tự backend)
| `id` | `name` (chính xác từng ký tự) | `productCount` (`/api/categories`) | `productCount` (`/api/products/categories`) | Ghi chú |
|---:|---|---:|---:|---|
| 1 | `Sữa & Sản phẩm từ sữa` | **1** | 0 | `id=1` (Vinamilk 180ml) |
| 2 | `Mì ăn liền & Đồ khô` | **1** | 0 | `id=2` (Mì Hảo Hảo 75g) |
| 3 | `Nước giải khát` | **2** | 0 | `id=3` (Coca-Cola 330ml), `id=5` (Aquafina 500ml) |
| 4 | `Bánh kẹo & Ăn vặt` | **1** | 0 | `id=4` (Chocopie 12 cái) |
| 5 | `Gia vị & Đồ hộp` | **0** | 0 | Danh mục rỗng → **ẩn khỏi chip Customer** |

### Bất thường phát hiện
- Hai endpoint `/api/products/categories` và `/api/categories` trả **khác định dạng wrapper** và **khác giá trị `productCount`** (đề xuất backend thống nhất sau, không tự sửa trong PR này).
- Không có tên trùng, không có khoảng trắng thừa, không có sản phẩm nào thiếu danh mục hoặc trỏ tới `categoryId` không tồn tại.

---

## 2. Bảng chỗ lệch trước khi sửa (Bước 1b & 1c)

| Màn hình / Nơi dùng | Đang hiển thị gì | Dữ liệu thật | Cách sửa |
|---|---|---|---|
| **Chip lọc danh mục Customer (`/products`)** | Mảng cứng `categories` (`Tất cả`, `Đồ uống`, `Bánh tươi`, `Đồ ăn liền`, `Gia vị`, `Trái cây`) | 4 danh mục có sản phẩm thật (từ `apiProducts` / `GET /api/categories`) | Chuyển sang `customerCategories()` tính từ dữ liệu thật kèm số đếm; **ẩn danh mục rỗng**; giữ thứ tự backend |
| **Lọc sản phẩm Customer (`/products`)** | So sánh chuỗi tuyệt đối `p.category === this.selectedCategory()` | Có thể khác hoa/thường/dấu khi dữ liệu cũ | Chuẩn hoá khi so sánh (`trim`, bỏ dấu, lowercase) nhưng hiển thị đúng tên gốc của backend; tự reset về `"Tất cả"` nếu danh mục đang chọn không còn tồn tại |
| **Nhãn danh mục thiếu (`CatalogFacadeService`)** | Gán mặc định `'Khác'` | Quy tắc mới: `'Chưa phân loại'` | Đổi fallback thành `'Chưa phân loại'` |
| **`CartService.reconcileWithCatalog`** | Cập nhật `name`, `price`, `unit`, `imageUrl`, `quantity` — **chưa cập nhật `category`** | Nhãn `category` mới nhất từ API | Bổ sung cập nhật `category` khi đối chiếu giỏ cũ |

---

## 3. Quyết định thiết kế (Bước 2)
- **Nguồn danh mục cho Customer**: suy ra trực tiếp từ danh sách sản phẩm thật đang hiển thị (`CatalogFacadeService`, `includeStock = false`) để đảm bảo **số đếm khớp 100%** với số sản phẩm lọc được, **không gọi `/api/inventory/*`** (tránh 403), và vẫn hoạt động bình thường khi endpoint `/api/products/categories` bị chặn/lỗi.
- **Tiêu chí đếm**: đếm theo số sản phẩm đang bán/hiển thị (vì Customer không có quyền xem tồn kho).
- **Thứ tự chip**: `"Tất cả"` đầu tiên, sau đó giữ đúng thứ tự ổn định từ dữ liệu sản phẩm/backend; danh mục không có sản phẩm bị ẩn.
- **Sản phẩm thiếu danh mục**: hiển thị `"Chưa phân loại"`, vẫn xuất hiện ở `"Tất cả"`.
