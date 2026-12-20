import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppIconComponent } from '../../../shared/components/app-icon/app-icon.component';
import { PackIllustrationComponent } from '../../../shared/components/pack-illustration/pack-illustration.component';
import { BadgeComponent } from '../../../shared/components/badge/badge.component';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { ToastService } from '../../../core/services/toast.service';

interface StockItem {
  id: string;
  sku: string;
  name: string;
  category: string;
  quantity: number;
  unit: string;
  minimum: number;
  updatedAt: string;
  costPrice?: number;
  sellPrice?: number;
  isManual?: boolean;
}

type StatusFilter = 'all' | 'low' | 'out' | 'safe';

const STOCK_KEY = 'minimart_stock_items';
const RECEIPTS_KEY = 'minimart_stock_receipts';

@Component({
  selector: 'app-stock-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AppIconComponent,
    PackIllustrationComponent,
    BadgeComponent,
    ModalComponent,
    EmptyStateComponent,
    PaginationComponent,
  ],
  templateUrl: './stock-list.component.html',
  styleUrls: ['./stock-list.component.scss'],
})
export class StockListComponent {
  private readonly defaults: StockItem[] = [
    { id: 'milk-1l', sku: 'SKU-MILK-01', name: 'Sữa tươi tiệt trùng Vinamilk 100% 1L', category: 'Đồ uống', quantity: 18, unit: 'hộp', minimum: 20, updatedAt: '01/11/2026 21:15' },
    { id: 'noodle', sku: 'SKU-NOOD-05', name: 'Mì gói Hảo Hảo tôm chua cay', category: 'Đồ ăn liền', quantity: 145, unit: 'gói', minimum: 50, updatedAt: '01/11/2026 19:40' },
    { id: 'water', sku: 'SKU-WATER-02', name: 'Nước khoáng thiên nhiên Lavie 500ml', category: 'Đồ uống', quantity: 0, unit: 'chai', minimum: 30, updatedAt: '01/11/2026 18:22' },
    { id: 'apple', sku: 'SKU-FRUIT-01', name: 'Táo đỏ nhập khẩu', category: 'Trái cây', quantity: 12, unit: 'kg', minimum: 15, updatedAt: '01/11/2026 17:30' },
  ];

  readonly items = signal<StockItem[]>(this.loadItems());
  readonly searchQuery = signal('');
  readonly statusFilter = signal<StatusFilter>('all');
  readonly page = signal(1);
  readonly pageSize = 10;

  // Modal tạo phiếu nhập kho
  readonly receiptOpen = signal(false);
  readonly urgentReceipt = signal(false);
  readonly selectedProductId = signal('');
  readonly quantityToReceive = signal(1);
  readonly supplier = signal('');
  readonly receiptNote = signal('');

  // Modal điều chỉnh tồn kho (theo kiểu bản React)
  readonly adjustOpen = signal(false);
  readonly adjustProductId = signal('');
  readonly adjustQuantity = signal(0);
  readonly adjustReason = signal('');
  readonly adjustError = signal('');

  // Modal thêm/sửa sản phẩm kho
  readonly productModalOpen = signal(false);
  readonly editingProductId = signal<string | null>(null);
  readonly productError = signal('');
  readonly productForm = signal({
    name: '',
    sku: '',
    category: 'Đồ uống',
    unit: 'cái',
    quantity: 0,
    costPrice: 0,
    sellPrice: 0,
    minimum: 10,
  });

  readonly receivedCount = computed(() => this.items().length);
  readonly safeCount = computed(() => this.items().filter((item) => item.quantity > item.minimum).length);
  readonly lowCount = computed(() => this.items().filter((item) => item.quantity > 0 && item.quantity <= item.minimum).length);
  readonly outCount = computed(() => this.items().filter((item) => item.quantity === 0).length);
  readonly alertCount = computed(() => this.items().filter((item) => item.quantity <= item.minimum).length);

  readonly filteredItems = computed(() => {
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    const st = this.statusFilter();
    return this.items().filter((item) => {
      if (st === 'out' && item.quantity !== 0) return false;
      if (st === 'low' && !(item.quantity > 0 && item.quantity <= item.minimum)) return false;
      if (st === 'safe' && !(item.quantity > item.minimum)) return false;
      if (!q) return true;
      return `${item.name} ${item.sku} ${item.category}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly pagedItems = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredItems().slice(start, start + this.pageSize);
  });

  constructor(private readonly toast: ToastService) {}

  unitFor(id: string): string {
    return this.items().find((item) => item.id === id)?.unit ?? 'đơn vị';
  }

  onSearchChange(value: string): void {
    this.searchQuery.set(value);
    this.page.set(1);
  }

  onFilterChange(value: StatusFilter): void {
    this.statusFilter.set(value);
    this.page.set(1);
  }

  clearFilters(): void {
    this.searchQuery.set('');
    this.statusFilter.set('all');
    this.page.set(1);
  }

  // ─── Phiếu nhập kho ────────────────────────────────────────────────────────
  openReceipt(item?: StockItem, urgent = false): void {
    this.selectedProductId.set(item?.id ?? '');
    this.quantityToReceive.set(1);
    this.supplier.set('');
    this.receiptNote.set('');
    this.urgentReceipt.set(urgent);
    this.receiptOpen.set(true);
  }

  submitReceipt(): void {
    const id = this.selectedProductId();
    const amount = Number(this.quantityToReceive());
    if (!id || !Number.isInteger(amount) || amount < 1) return;
    const timestamp = new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' });
    const updated = this.items().map((item) =>
      item.id === id ? { ...item, quantity: item.quantity + amount, updatedAt: timestamp } : item,
    );
    this.items.set(updated);
    localStorage.setItem(STOCK_KEY, JSON.stringify(updated));
    const receipts = JSON.parse(localStorage.getItem(RECEIPTS_KEY) ?? '[]') as unknown[];
    receipts.unshift({
      productId: id,
      quantity: amount,
      supplier: this.supplier().trim(),
      note: this.receiptNote().trim(),
      urgent: this.urgentReceipt(),
      createdAt: timestamp,
    });
    localStorage.setItem(RECEIPTS_KEY, JSON.stringify(receipts));
    this.receiptOpen.set(false);
    this.toast.show(`Đã lưu phiếu nhập +${amount} ${this.unitFor(id)}.`, 'success');
  }

  // ─── Điều chỉnh tồn kho ────────────────────────────────────────────────────
  openAdjust(item?: StockItem): void {
    const target = item ?? this.items()[0];
    this.adjustProductId.set(target?.id ?? '');
    this.adjustQuantity.set(target?.quantity ?? 0);
    this.adjustReason.set('');
    this.adjustError.set('');
    this.adjustOpen.set(true);
  }

  onAdjustProductChange(id: string): void {
    this.adjustProductId.set(id);
    const found = this.items().find((item) => item.id === id);
    if (found) this.adjustQuantity.set(found.quantity);
  }

  submitAdjust(): void {
    const id = this.adjustProductId();
    const qty = Number(this.adjustQuantity());
    const reason = this.adjustReason().trim();
    if (!id) {
      this.adjustError.set('Vui lòng chọn sản phẩm cần điều chỉnh.');
      return;
    }
    if (!Number.isInteger(qty) || qty < 0) {
      this.adjustError.set('Số lượng tồn thực tế phải là số nguyên không âm.');
      return;
    }
    if (!reason) {
      this.adjustError.set('Vui lòng nhập lý do điều chỉnh tồn kho.');
      return;
    }
    const timestamp = new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' });
    const updated = this.items().map((item) =>
      item.id === id ? { ...item, quantity: qty, updatedAt: timestamp } : item,
    );
    this.items.set(updated);
    localStorage.setItem(STOCK_KEY, JSON.stringify(updated));
    this.adjustOpen.set(false);
    this.toast.show('Đã điều chỉnh tồn kho thành công.', 'success');
  }

  // ─── Thêm / Sửa / Xóa sản phẩm kho ─────────────────────────────────────────
  openProductModal(item?: StockItem): void {
    this.productError.set('');
    if (item) {
      this.editingProductId.set(item.id);
      this.productForm.set({
        name: item.name,
        sku: item.sku,
        category: item.category,
        unit: item.unit,
        quantity: item.quantity,
        costPrice: item.costPrice ?? 0,
        sellPrice: item.sellPrice ?? 0,
        minimum: item.minimum,
      });
    } else {
      this.editingProductId.set(null);
      this.productForm.set({
        name: '',
        sku: '',
        category: 'Đồ uống',
        unit: 'cái',
        quantity: 0,
        costPrice: 0,
        sellPrice: 0,
        minimum: 10,
      });
    }
    this.productModalOpen.set(true);
  }

  updateProductField<K extends keyof ReturnType<typeof this.productForm>>(
    field: K,
    value: ReturnType<typeof this.productForm>[K],
  ): void {
    this.productForm.update((f) => ({ ...f, [field]: value }));
  }

  saveProduct(): void {
    const f = this.productForm();
    const name = (f.name || '').trim().normalize('NFC');
    if (!name) {
      this.productError.set('Vui lòng nhập tên sản phẩm.');
      return;
    }
    const quantity = Number(f.quantity);
    const costPrice = Number(f.costPrice);
    const sellPrice = Number(f.sellPrice);
    const minimum = Number(f.minimum);

    if (
      Number.isNaN(quantity) || quantity < 0 ||
      Number.isNaN(costPrice) || costPrice < 0 ||
      Number.isNaN(sellPrice) || sellPrice < 0 ||
      Number.isNaN(minimum) || minimum < 0
    ) {
      this.productError.set('Số lượng, giá nhập, giá bán và ngưỡng cảnh báo phải là số không âm.');
      return;
    }

    const sku = (f.sku || '').trim().normalize('NFC') || `SKU-${Date.now().toString().slice(-6)}`;
    const category = (f.category || '').trim().normalize('NFC') || 'Khác';
    const unit = (f.unit || '').trim().normalize('NFC') || 'cái';
    const timestamp = new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' });
    const editId = this.editingProductId();

    const updated = editId
      ? this.items().map((item) =>
          item.id === editId
            ? { ...item, name, sku, category, unit, quantity, costPrice, sellPrice, minimum, updatedAt: timestamp }
            : item,
        )
      : [
          {
            id: `manual-${Date.now()}`,
            sku,
            name,
            category,
            quantity,
            unit,
            minimum,
            costPrice,
            sellPrice,
            updatedAt: timestamp,
            isManual: true,
          },
          ...this.items(),
        ];

    this.items.set(updated);
    localStorage.setItem(STOCK_KEY, JSON.stringify(updated));
    this.productModalOpen.set(false);
    this.toast.show(editId ? 'Đã cập nhật sản phẩm kho.' : 'Đã thêm sản phẩm mới vào kho.', 'success');
  }

  deleteProduct(id: string): void {
    const updated = this.items().filter((item) => item.id !== id);
    this.items.set(updated);
    localStorage.setItem(STOCK_KEY, JSON.stringify(updated));
    this.toast.show('Đã xóa sản phẩm khỏi danh sách kho.', 'info');
  }

  private loadItems(): StockItem[] {
    try {
      const saved = localStorage.getItem(STOCK_KEY);
      return saved ? (JSON.parse(saved) as StockItem[]) : this.defaults;
    } catch {
      return this.defaults;
    }
  }
}
