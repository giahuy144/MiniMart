
import {
  Component,
  HostListener,
  computed,
  signal,
  OnInit
} from '@angular/core';

import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';

import {
  CartService,
  StoreProduct
} from '../../../core/services/cart.service';

import { AuthService } from '../../../core/services/auth.service';
import { ProductService } from '../../../core/services/product.service';

interface ProductForm {
  barcode: string;
  sku: string;
  name: string;
  description: string;
  unit: string;
  costPrice: number;
  sellingPrice: number;
  imageUrl: string;
  categoryId: number;
  supplierId: number | null;
  status: string;
}

interface CategoryOption {
  id: number;
  name: string;
}

@Component({
  selector: 'app-product-list',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './product-list.component.html',
  styleUrls: ['./product-list.component.scss']
})
export class ProductListComponent implements OnInit {

  readonly search = signal('');
  readonly selectedCategory = signal('Tất cả');
  readonly addedProduct = signal('');

  categories: string[] = ['Tất cả'];
  categoryOptions: CategoryOption[] = [];

  readonly products = signal<StoreProduct[]>([]);

  readonly selectedProduct = signal<StoreProduct | null>(null);
  readonly detailQty = signal(1);
  readonly showAddForm = signal(false);

  readonly imagePreview = signal('');
  readonly imagePreviews = signal<string[]>([]);
  readonly activeImageIndex = signal(0);

  readonly isAdmin = computed(
    () => this.auth.userRole() === 'Admin'
  );

  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly errorMessage = signal('');

  editingProductId: number | null = null;

  newProduct: ProductForm = this.emptyProduct();

  readonly filteredProducts = computed(() => {
    const q = this.search().trim().toLocaleLowerCase('vi');
    const category = this.selectedCategory();

    return this.products().filter(product => {
      const matchCategory =
        category === 'Tất cả' || product.category === category;

      const text =
        `${product.name} ${product.category} ${product.barcode ?? ''} ${product.sku ?? ''}`
          .toLocaleLowerCase('vi');

      const matchSearch = !q || text.includes(q);

      return matchCategory && matchSearch;
    });
  });

  constructor(
    readonly cart: CartService,
    readonly auth: AuthService,
    private readonly productService: ProductService
  ) {}

  ngOnInit(): void {
    this.loadCategories();
    this.loadProductsFromApi();
  }

  // Đọc dữ liệu API có thể nằm trong ApiResponse hoặc PagedResponse
  private extractData(response: any): any {
    if (response == null) return null;

    return response.data ??
      response.Data ??
      response;
  }

  private extractList(response: any): any[] {
    const data = this.extractData(response);

    if (Array.isArray(data)) {
      return data;
    }

    if (Array.isArray(data?.items)) {
      return data.items;
    }

    if (Array.isArray(data?.Items)) {
      return data.Items;
    }

    if (Array.isArray(data?.data)) {
      return data.data;
    }

    if (Array.isArray(data?.Data)) {
      return data.Data;
    }

    return [];
  }

  // Lấy danh mục từ backend
  loadCategories(): void {
    this.productService.getCategories().subscribe({
      next: response => {
        const categories = this.extractList(response);

        if (categories.length > 0) {
          this.categoryOptions = categories.map(item => ({
            id: Number(item.id ?? item.Id),
            name: item.name ?? item.Name
          }));
        }

        this.categories = [
          'Tất cả',
          ...this.categoryOptions.map(item => item.name)
        ];
      },
      error: error => {
        console.error('Lỗi tải danh mục:', error);
        this.categoryOptions = [];
        this.categories = ['Tất cả'];
      }
    });
  }

  // Lấy danh sách sản phẩm từ MySQL
  loadProductsFromApi(): void {
    this.loading.set(true);
    this.errorMessage.set('');

    this.productService.getProducts().subscribe({
      next: response => {
        const data = this.extractList(response);

        const products: StoreProduct[] = data.map(item => ({
          id: String(item.id ?? item.Id),
          barcode: item.barcode ?? item.Barcode,
          sku: item.sku ?? item.Sku,
          name: item.name ?? item.Name,
          category: item.categoryName ?? item.CategoryName ?? 'Chưa phân loại',
          categoryId: Number(item.categoryId ?? item.CategoryId),
          supplierId: item.supplierId ?? item.SupplierId ?? null,
          price: Number(item.sellingPrice ?? item.SellingPrice ?? 0),
          costPrice: Number(item.costPrice ?? item.CostPrice ?? 0),
          unit: item.unit ?? item.Unit ?? 'Cái',
          mark: (item.name ?? item.Name ?? 'SP').slice(0, 12),
          tone: 'mint',
          description: item.description ?? item.Description ?? '',
          imageUrl: item.imageUrl ?? item.ImageUrl ?? '',
          status: item.status ?? item.Status ?? 'Active'
        }));

        this.products.set(products);
        this.loading.set(false);
      },
      error: error => {
        console.error('Lỗi lấy sản phẩm từ API:', error);
        this.products.set([]);
        this.errorMessage.set(
          'Không thể tải sản phẩm. Hãy kiểm tra ProductService và kết nối MySQL.'
        );
        this.loading.set(false);
      }
    });
  }

  // Tìm kiếm
  onSearchChange(value: string): void {
    this.search.set(value);
  }

  // Mở chi tiết
  openProductDetail(product: StoreProduct): void {
    this.selectedProduct.set(product);
    this.detailQty.set(1);
    this.activeImageIndex.set(0);
  }

  getProductImages(product: StoreProduct): string[] {
    return product.imageUrl ? [product.imageUrl] : [];
  }

  onProductImageError(product: StoreProduct, event: Event): void {
    if (product.imageUrl === '/products/placeholder.svg') return;

    const image = event.target as HTMLImageElement;
    product.imageUrl = '/products/placeholder.svg';
    image.src = '/products/placeholder.svg';
    this.products.update(items => [...items]);
  }

  changeDetailQty(delta: number): void {
    this.detailQty.update(qty => Math.max(1, qty + delta));
  }

  addDetailToCart(product: StoreProduct): void {
    const quantity = this.detailQty();

    for (let i = 0; i < quantity; i++) {
      this.addToCart(product);
    }

    this.selectedProduct.set(null);
  }

  // Thêm vào giỏ hàng hoặc POS
  addToCart(product: StoreProduct): void {
    if (this.auth.userRole() === 'Cashier') {
      this.cart.addToPos(product);
    } else {
      this.cart.add(product);
    }

    this.addedProduct.set(product.id);

    setTimeout(() => {
      if (this.addedProduct() === product.id) {
        this.addedProduct.set('');
      }
    }, 1300);
  }

  // Mở form thêm
  openAddForm(): void {
    this.editingProductId = null;
    this.newProduct = this.emptyProduct();

    this.imagePreview.set('');
    this.imagePreviews.set([]);
    this.errorMessage.set('');

    this.showAddForm.set(true);
  }

  // Mở form sửa
  openEditForm(product: StoreProduct): void {
    this.editingProductId = Number(product.id);

    this.newProduct = {
      barcode: product.barcode ?? '',
      sku: product.sku ?? '',
      name: product.name,
      description: product.description ?? '',
      unit: product.unit,
      costPrice: product.costPrice ?? 0,
      sellingPrice: product.price,
      imageUrl: product.imageUrl ?? '',
      categoryId: product.categoryId ?? 0,
      supplierId: product.supplierId ?? null,
      status: product.status ?? 'Active'
    };

    this.imagePreview.set(product.imageUrl ?? '');
    this.imagePreviews.set(
      product.imageUrl ? [product.imageUrl] : []
    );

    this.errorMessage.set('');
    this.showAddForm.set(true);
  }

  // Chọn ảnh
  onImageSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? [])
      .filter(file => file.type.startsWith('image/'));

    if (files.length === 0) return;

    const file = files[0];
    const reader = new FileReader();

    reader.onload = () => {
      const image = String(reader.result ?? '');

      if (!image) return;

      this.imagePreview.set(image);
      this.imagePreviews.set([image]);

      this.newProduct.imageUrl = image;
    };

    reader.readAsDataURL(file);
    input.value = '';
  }

  removePreviewImage(index: number): void {
    this.imagePreviews.update(list =>
      list.filter((_, i) => i !== index)
    );

    const firstImage = this.imagePreviews()[0] ?? '';

    this.imagePreview.set(firstImage);
    this.newProduct.imageUrl = firstImage;
  }

  // Thêm mới hoặc cập nhật sản phẩm
  saveProduct(): void {
    if (this.saving()) return;

    if (
      !this.newProduct.barcode.trim() ||
      !this.newProduct.name.trim() ||
      !this.newProduct.unit.trim() ||
      this.newProduct.categoryId <= 0 ||
      this.newProduct.sellingPrice <= 0
    ) {
      this.errorMessage.set(
        'Vui lòng nhập đầy đủ mã Barcode, tên, danh mục, đơn vị và giá bán.'
      );
      return;
    }

    this.saving.set(true);
    this.errorMessage.set('');

    const body: ProductForm = {
      ...this.newProduct,
      barcode: this.newProduct.barcode.trim(),
      sku: this.newProduct.sku.trim(),
      name: this.newProduct.name.trim(),
      description: this.newProduct.description ?? '',
      unit: this.newProduct.unit.trim(),
      imageUrl: this.newProduct.imageUrl ?? ''
    };

    const request = this.editingProductId
      ? this.productService.updateProduct(this.editingProductId, body)
      : this.productService.createProduct(body);

    request.subscribe({
      next: () => {
        this.saving.set(false);
        this.showAddForm.set(false);
        this.editingProductId = null;
        this.loadProductsFromApi();
      },
      error: error => {
        console.error('Lỗi lưu sản phẩm:', error);

        const message =
          error.error?.message ??
          error.error?.Message ??
          error.error?.errors?.[0] ??
          'Không thể lưu sản phẩm. Hãy kiểm tra dữ liệu gửi lên backend.';

        this.errorMessage.set(message);
        this.saving.set(false);
      }
    });
  }

  // Xóa sản phẩm khỏi MySQL
  deleteProduct(product: StoreProduct): void {
    const confirmed = window.confirm(
      `Bạn có chắc muốn xóa sản phẩm "${product.name}" không?`
    );

    if (!confirmed) return;

    this.productService.deleteProduct(Number(product.id)).subscribe({
      next: () => {
        this.loadProductsFromApi();

        if (this.selectedProduct()?.id === product.id) {
          this.selectedProduct.set(null);
        }
      },
      error: error => {
        console.error('Lỗi xóa sản phẩm:', error);
        alert(
          error.error?.message ??
          error.error?.Message ??
          'Không thể xóa sản phẩm.'
        );
      }
    });
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.selectedProduct.set(null);
    this.showAddForm.set(false);
  }

  private emptyProduct(): ProductForm {
    return {
      barcode: '',
      sku: '',
      name: '',
      description: '',
      unit: 'Cái',
      costPrice: 0,
      sellingPrice: 0,
      imageUrl: '',
      categoryId: 0,
      supplierId: null,
      status: 'Active'
    };
  }
}
