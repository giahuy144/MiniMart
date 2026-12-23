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
import {
  InventoryApiService,
  ImportStockBatchApiRequest,
  StockApiDto,
  DisposalRecordApiDto,
  DisposalRecordStatus,
  StockBatchApiDto,
  StockBatchStatus,
} from '../../../core/services/inventory-api.service';
import { CategoryApiDto, ProductApiService } from '../../../core/services/product-api.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';
import { AuthService } from '../../../core/services/auth.service';
import { environment } from '../../../../environments/environment';
import { forkJoin } from 'rxjs';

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
  nearestExpiryDate?: string;
  expiryStatus?: StockBatchStatus;
}

type StatusFilter = 'all' | 'low' | 'out' | 'safe';
type ExpiryFilter = 'all' | 'expiring' | 'urgent' | 'expired';

const STOCK_KEY = 'minimart_stock_items';
const RECEIPTS_KEY = 'minimart_stock_receipts';
const BATCHES_KEY = 'minimart_stock_batches';
const DISPOSAL_RECORDS_KEY = 'minimart_disposal_records';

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

  readonly isDemoMode = environment.demoMode;
  readonly isLoading = signal(false);
  readonly errorMsg = signal('');
  readonly items = signal<StockItem[]>(this.isDemoMode ? this.loadItems() : []);
  readonly searchQuery = signal('');
  readonly statusFilter = signal<StatusFilter>('all');
  readonly expiryFilter = signal<ExpiryFilter>('all');
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly today = this.toLocalDateInputValue(new Date());
  readonly stockBatches = signal<StockBatchApiDto[]>(this.isDemoMode ? this.loadBatches() : []);
  readonly activeTab = signal<'stock' | 'records'>('stock');
  readonly disposalRecords = signal<DisposalRecordApiDto[]>(
    this.isDemoMode ? this.loadDisposalRecords() : [],
  );
  readonly printRecordId = signal<number | null>(null);
  readonly productCategories = signal<CategoryApiDto[]>([]);

  // Modal tạo phiếu nhập kho
  readonly receiptOpen = signal(false);
  readonly urgentReceipt = signal(false);
  readonly selectedProductId = signal('');
  readonly quantityToReceive = signal(1);
  readonly supplier = signal('');
  readonly receiptNote = signal('');
  readonly batchCode = signal('');
  readonly manufactureDate = signal('');
  readonly expiryDate = signal('');
  readonly importCostPrice = signal(0);

  // Modal quản lý lô
  readonly batchModalOpen = signal(false);
  readonly batchProductId = signal('');
  readonly disposalReason = signal('Hàng hết hạn/không còn khả năng tiêu thụ');
  readonly batchActionLoading = signal<number | null>(null);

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
    batchCode: '',
    manufactureDate: '',
    expiryDate: '',
  });

  readonly requiresInitialBatch = computed(() =>
    !this.editingProductId() && Number(this.productForm().quantity) > 0,
  );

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
      const expiryStatus = item.expiryStatus;
      if (this.expiryFilter() === 'expiring' &&
          expiryStatus !== 'NEAR_EXPIRY_20' && expiryStatus !== 'NEAR_EXPIRY_50') return false;
      if (this.expiryFilter() === 'urgent' && expiryStatus !== 'NEAR_EXPIRY_50') return false;
      if (this.expiryFilter() === 'expired' && expiryStatus !== 'EXPIRED') return false;
      if (!q) return true;
      return `${item.name} ${item.sku} ${item.category}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly pagedItems = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredItems().slice(start, start + this.pageSize);
  });

  constructor(
    private readonly toast: ToastService,
    private readonly inventoryApi: InventoryApiService,
    private readonly catalogFacade: CatalogFacadeService,
    private readonly productApi: ProductApiService,
    private readonly auth: AuthService,
  ) {
    if (!this.isDemoMode) {
      this.loadStockFromApi();
      this.loadDisposalRecordsFromApi();
      this.productApi.getCategories().subscribe({
        next: (categories) => {
          this.productCategories.set(categories);
          if (categories.length > 0 &&
              !categories.some((category) => category.name === this.productForm().category)) {
            this.updateProductField('category', categories[0].name);
          }
        },
        error: (err) => this.toast.show(
          err?.error?.message || 'Không thể tải danh mục sản phẩm.',
          'danger',
        ),
      });
    }
  }

  private loadStockFromApi(): void {
    this.isLoading.set(true);
    this.errorMsg.set('');
    forkJoin({
      catalog: this.catalogFacade.refresh(),
      batches: this.inventoryApi.getBatches(),
    }).subscribe({
      next: ({ catalog, batches }) => {
        if (!batches.success || batches.data === null) {
          const message = batches.message || 'Không thể tải danh sách lô hàng.';
          this.isLoading.set(false);
          this.errorMsg.set(message);
          this.toast.show(message, 'danger');
          return;
        }
        const batchList = batches.data;
        this.stockBatches.set(batchList);
        const mapped: StockItem[] = catalog.map((c) => {
          const productBatches = batchList.filter((b) => b.productId === c.id);
          const nearest = productBatches
            .filter((b) => b.remainingQuantity > 0)
            .sort((a, b) => (a.expiryDate ?? '9999').localeCompare(b.expiryDate ?? '9999'))[0];
          return {
            id: String(c.id),
            sku: c.sku,
            name: c.missingInProduct ? `${c.name} (thiếu SP)` : c.name,
            category: c.missingInInventory ? `${c.category} (thiếu kho)` : c.category,
            quantity: c.quantity ?? 0,
            unit: c.unit,
            minimum: c.minStockLevel,
            updatedAt: new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }),
            costPrice: c.costPrice,
            sellPrice: c.price,
            nearestExpiryDate: nearest?.expiryDate ?? undefined,
            expiryStatus: nearest?.status,
          };
        });
        this.items.set(mapped);
        this.isLoading.set(false);
      },
      error: (err) => {
        this.isLoading.set(false);
        const msg = err?.error?.message || 'Không thể tải dữ liệu tồn kho từ máy chủ.';
        this.errorMsg.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  private mapStockDto(s: StockApiDto): StockItem {
    return {
      id: String(s.productId),
      sku: s.barcode || `SP-${s.productId}`,
      name: s.productName,
      category: 'Kho hàng',
      quantity: s.quantity,
      unit: 'đơn vị',
      minimum: s.minStockLevel,
      updatedAt: s.lastUpdated ? new Date(s.lastUpdated).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }) : '',
    };
  }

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

  onExpiryFilterChange(value: ExpiryFilter): void {
    this.expiryFilter.set(value);
    this.page.set(1);
  }

  clearFilters(): void {
    this.searchQuery.set('');
    this.statusFilter.set('all');
    this.expiryFilter.set('all');
    this.page.set(1);
  }

  // ─── Phiếu nhập kho ────────────────────────────────────────────────────────
  openReceipt(item?: StockItem, urgent = false): void {
    this.selectedProductId.set(item?.id ?? '');
    this.quantityToReceive.set(1);
    this.supplier.set('');
    this.receiptNote.set('');
    this.batchCode.set('');
    this.manufactureDate.set('');
    this.expiryDate.set('');
    this.importCostPrice.set(item?.costPrice ?? 0);
    this.urgentReceipt.set(urgent);
    this.receiptOpen.set(true);
  }

  onReceiptProductChange(id: string): void {
    this.selectedProductId.set(id);
    const item = this.items().find((candidate) => candidate.id === id);
    this.importCostPrice.set(item?.costPrice ?? 0);
  }

  submitReceipt(): void {
    const id = this.selectedProductId();
    const amount = Number(this.quantityToReceive());
    if (!id || !Number.isInteger(amount) || amount < 1) return;
    const manufactureDate = this.manufactureDate();
    const expiryDate = this.expiryDate();
    const costPrice = Number(this.importCostPrice());
    if (!expiryDate) {
      this.toast.show('Vui lòng nhập hạn sử dụng.', 'warning');
      return;
    }
    if (manufactureDate && manufactureDate > this.today) {
      this.toast.show('Ngày sản xuất không được lớn hơn hôm nay.', 'warning');
      return;
    }
    if (manufactureDate && expiryDate <= manufactureDate) {
      this.toast.show('Hạn sử dụng phải sau ngày sản xuất.', 'warning');
      return;
    }
    if (!Number.isFinite(costPrice) || costPrice < 0) {
      this.toast.show('Giá vốn nhập phải là số không âm.', 'warning');
      return;
    }
    if (!this.isDemoMode) {
      const target = this.items().find((i) => i.id === id);
      const productId = Number(id);
      if (!target || !Number.isInteger(productId) || productId <= 0) {
        this.toast.show('Mã sản phẩm không hợp lệ để tạo phiếu nhập API.', 'warning');
        return;
      }
      this.inventoryApi.createImportReceipt({
        supplierName: this.supplier().trim() || 'Nhà cung cấp',
        createdBy: this.auth.fullName() || this.auth.userRole() || 'Thủ kho',
        note: this.receiptNote().trim(),
        items: [{
          productId,
          productName: target.name,
          barcode: target.sku,
          quantity: amount,
          importPrice: costPrice,
          batchCode: this.batchCode().trim() || undefined,
          manufactureDate: manufactureDate ? this.toDateTimeOffset(manufactureDate) : null,
          expiryDate: this.toDateTimeOffset(expiryDate),
        }],
      }).subscribe({
        next: () => {
          this.receiptOpen.set(false);
          this.toast.show(`Đã tạo phiếu nhập +${amount} ${this.unitFor(id)}.`, 'success');
          this.loadStockFromApi();
        },
        error: (err) => {
          this.toast.show(err?.error?.message || 'Không thể tạo phiếu nhập kho.', 'danger');
        },
      });
      return;
    }
    const timestamp = new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' });
    const updated = this.items().map((item) =>
      item.id === id ? { ...item, quantity: item.quantity + amount, updatedAt: timestamp } : item,
    );
    const target = this.items().find((item) => item.id === id);
    const generatedCode = this.batchCode().trim() ||
      `LO-${this.today.replace(/-/g, '')}-${String(this.stockBatches().length + 1).padStart(3, '0')}`;
    const newBatch: StockBatchApiDto = {
      id: Date.now(),
      productId: Number.isInteger(Number(id)) ? Number(id) : -1,
      batchCode: generatedCode,
      manufactureDate: manufactureDate || null,
      expiryDate,
      initialQuantity: amount,
      remainingQuantity: amount,
      costPrice,
      discountPercent: this.discountForExpiry(expiryDate),
      status: this.statusForExpiry(expiryDate),
      supplier: this.supplier().trim(),
      receivedAt: new Date().toISOString(),
    };
    const updatedBatches = [newBatch, ...this.stockBatches()];
    this.stockBatches.set(updatedBatches);
    localStorage.setItem(BATCHES_KEY, JSON.stringify(updatedBatches));
    this.items.set(updated);
    localStorage.setItem(STOCK_KEY, JSON.stringify(updated));
    const receipts = JSON.parse(localStorage.getItem(RECEIPTS_KEY) ?? '[]') as unknown[];
    receipts.unshift({
      productId: id,
      quantity: amount,
      supplier: this.supplier().trim(),
      note: this.receiptNote().trim(),
      urgent: this.urgentReceipt(),
      batchCode: generatedCode,
      manufactureDate,
      expiryDate,
      costPrice,
      createdAt: timestamp,
    });
    localStorage.setItem(RECEIPTS_KEY, JSON.stringify(receipts));
    this.receiptOpen.set(false);
    this.toast.show(`Đã lưu phiếu nhập +${amount} ${this.unitFor(id)}.`, 'success');
  }

  openBatches(item: StockItem): void {
    this.batchProductId.set(item.id);
    this.disposalReason.set('Hàng hết hạn/không còn khả năng tiêu thụ');
    this.batchModalOpen.set(true);
  }

  isAdmin(): boolean {
    return this.auth.userRole().toLocaleLowerCase('en') === 'admin';
  }

  recordStatusLabel(status: DisposalRecordStatus): string {
    return status === 'APPROVED' ? 'Đã duyệt' : 'Chờ duyệt';
  }

  recordTypeLabel(type: DisposalRecordApiDto['type']): string {
    return type === 'DISPOSAL' ? 'Tiêu hủy' : 'Trả NCC';
  }

  visibleDisposalRecords(): DisposalRecordApiDto[] {
    return this.disposalRecords();
  }

  approveDisposalRecord(record: DisposalRecordApiDto): void {
    if (!this.isAdmin() || record.status !== 'PENDING') return;
    if (this.isDemoMode) {
      const updatedRecords = this.disposalRecords().map((entry) =>
        entry.id === record.id
          ? {
              ...entry,
              status: 'APPROVED' as const,
              approvedBy: this.auth.fullName() || 'Admin',
              approvedAt: new Date().toISOString(),
            }
          : entry,
      );
      this.disposalRecords.set(updatedRecords);
      localStorage.setItem(DISPOSAL_RECORDS_KEY, JSON.stringify(updatedRecords));
      const updatedBatches = this.stockBatches().map((batch) =>
        batch.id === record.batchId
          ? {
              ...batch,
              remainingQuantity: Math.max(0, batch.remainingQuantity - record.quantity),
              discountPercent: 0,
              status: record.type === 'DISPOSAL' ? 'DISPOSED' as const : 'RETURNED_TO_SUPPLIER' as const,
            }
          : batch,
      );
      this.stockBatches.set(updatedBatches);
      localStorage.setItem(BATCHES_KEY, JSON.stringify(updatedBatches));
      this.toast.show('Đã duyệt biên bản.', 'success');
      return;
    }

    this.inventoryApi.approveDisposalRecord(record.id).subscribe({
      next: (response) => {
        this.toast.show(response.message || 'Đã duyệt biên bản.', 'success');
        this.loadDisposalRecordsFromApi();
        this.loadStockFromApi();
      },
      error: (err) => this.toast.show(err?.error?.message || 'Không thể duyệt biên bản.', 'danger'),
    });
  }

  printDisposalRecord(record: DisposalRecordApiDto): void {
    this.printRecordId.set(record.id);
    window.addEventListener('afterprint', () => this.printRecordId.set(null), { once: true });
    window.setTimeout(() => window.print());
  }

  batchesForSelectedProduct(): StockBatchApiDto[] {
    return this.stockBatches()
      .filter((batch) => String(batch.productId) === this.batchProductId())
      .sort((a, b) => (a.expiryDate ?? '9999').localeCompare(b.expiryDate ?? '9999'));
  }

  hasExpiredBatches(): boolean {
    return this.batchesForSelectedProduct()
      .some((batch) => batch.status === 'EXPIRED' && batch.remainingQuantity > 0);
  }

  batchProductName(): string {
    return this.items().find((item) => item.id === this.batchProductId())?.name ?? 'Chi tiết lô hàng';
  }

  expiryLabel(status?: StockBatchStatus): string {
    switch (status) {
      case 'NORMAL': return 'Còn hạn';
      case 'NEAR_EXPIRY_20': return 'Cận date -20%';
      case 'NEAR_EXPIRY_50': return 'Gấp -50%';
      case 'EXPIRED': return 'Hết hạn - Đã khóa bán';
      case 'RETURNED_TO_SUPPLIER': return 'Đã trả NCC';
      case 'DISPOSED': return 'Đã tiêu hủy';
      default: return 'Chưa có lô';
    }
  }

  async processBatchAction(batch: StockBatchApiDto, action: 'dispose' | 'return'): Promise<void> {
    if (this.batchActionLoading() !== null) return;
    this.batchActionLoading.set(batch.id);
    if (this.isDemoMode) {
      const createdAt = new Date().toISOString();
      const record: DisposalRecordApiDto = {
        id: Date.now(),
        recordCode: `${action === 'dispose' ? 'HUY' : 'TRA'}-${this.today.replace(/-/g, '')}-${String(this.disposalRecords().length + 1).padStart(2, '0')}`,
        batchId: batch.id,
        batchCode: batch.batchCode,
        productId: batch.productId,
        type: action === 'dispose' ? 'DISPOSAL' : 'RETURN_SUPPLIER',
        quantity: batch.remainingQuantity,
        costPrice: batch.costPrice,
        lossAmount: action === 'dispose' ? batch.remainingQuantity * batch.costPrice : 0,
        reason: action === 'dispose' ? this.disposalReason().trim() : 'Trả nhà cung cấp',
        createdBy: this.auth.fullName() || 'Thủ kho',
        approvedBy: '',
        status: 'PENDING',
        createdAt,
        approvedAt: null,
      };
      const records = [record, ...this.disposalRecords()];
      this.disposalRecords.set(records);
      localStorage.setItem(DISPOSAL_RECORDS_KEY, JSON.stringify(records));
      this.toast.show('Đã lập biên bản, đang chờ Admin duyệt.', 'success');
      this.batchActionLoading.set(null);
      return;
    }

    const request$ = action === 'dispose'
      ? this.inventoryApi.disposeBatch(batch.id, this.disposalReason().trim())
      : this.inventoryApi.returnBatchToSupplier(batch.id);
    request$.subscribe({
      next: (response) => {
        this.batchActionLoading.set(null);
        this.toast.show(response.message || 'Đã lập biên bản, đang chờ Admin duyệt.', 'success');
        this.loadDisposalRecordsFromApi();
      },
      error: (err) => {
        this.batchActionLoading.set(null);
        this.toast.show(err?.error?.message || 'Không thể xử lý lô hàng.', 'danger');
      },
    });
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
    if (!this.isDemoMode) {
      const productId = Number(id);
      if (!Number.isInteger(productId) || productId <= 0) {
        this.adjustError.set('Mã sản phẩm không hợp lệ.');
        return;
      }
      if (qty < 1) {
        this.adjustError.set('API điều chỉnh tồn kho hiện yêu cầu số lượng >= 1.');
        return;
      }
      this.inventoryApi.adjustStock(productId, {
        quantity: qty,
        reason,
        performedBy: this.auth.fullName() || this.auth.userRole() || 'Stockkeeper',
      }).subscribe({
        next: (res) => {
          if (res.data) {
            const mapped = this.mapStockDto(res.data);
            this.items.update((list) => list.map((item) => (item.id === id ? mapped : item)));
          } else {
            this.loadStockFromApi();
          }
          this.adjustOpen.set(false);
          this.toast.show('Đã điều chỉnh tồn kho trên máy chủ.', 'success');
        },
        error: (err) => {
          this.adjustError.set(err?.error?.message || 'Không thể điều chỉnh tồn kho.');
        },
      });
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
        batchCode: '',
        manufactureDate: '',
        expiryDate: '',
      });
    } else {
      this.editingProductId.set(null);
      this.productForm.set({
        name: '',
        sku: '',
        category: this.productCategories()[0]?.name ?? 'Đồ uống',
        unit: 'cái',
        quantity: 0,
        costPrice: 0,
        sellPrice: 0,
        minimum: 10,
        batchCode: '',
        manufactureDate: '',
        expiryDate: '',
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
      !Number.isInteger(quantity) || quantity < 0 ||
      Number.isNaN(costPrice) || costPrice < 0 ||
      Number.isNaN(sellPrice) || sellPrice < 0 ||
      !Number.isInteger(minimum) || minimum < 0
    ) {
      this.productError.set('Số lượng, giá nhập, giá bán và ngưỡng cảnh báo phải là số không âm.');
      return;
    }

    const sku = (f.sku || '').trim().normalize('NFC') || `SKU-${Date.now().toString().slice(-6)}`;
    const category = (f.category || '').trim().normalize('NFC') || 'Khác';
    const unit = (f.unit || '').trim().normalize('NFC') || 'cái';
    const timestamp = new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' });
    const editId = this.editingProductId();
    const manufactureDate = f.manufactureDate.trim();
    const expiryDate = f.expiryDate.trim();
    const needsInitialBatch = !editId && quantity > 0;

    if (needsInitialBatch && !expiryDate) {
      this.productError.set('Vui lòng nhập hạn sử dụng cho lô hàng ban đầu.');
      return;
    }
    if (needsInitialBatch && manufactureDate && manufactureDate > this.today) {
      this.productError.set('Ngày sản xuất không được lớn hơn hôm nay.');
      return;
    }
    if (needsInitialBatch && manufactureDate && expiryDate && expiryDate <= manufactureDate) {
      this.productError.set('Hạn sử dụng phải sau ngày sản xuất.');
      return;
    }

    if (!editId && !this.isDemoMode) {
      const selectedCategory = this.productCategories().find(
        (entry) => entry.name.toLocaleLowerCase('vi') === category.toLocaleLowerCase('vi'),
      );
      if (!selectedCategory) {
        this.productError.set('Danh mục không hợp lệ. Hãy chọn một danh mục có sẵn.');
        return;
      }

      this.productApi.createProduct({
        barcode: sku,
        sku,
        name,
        description: '',
        unit,
        costPrice,
        sellingPrice: sellPrice,
        imageUrl: '',
        categoryId: selectedCategory.id,
      }).subscribe({
        next: (response) => {
          if (!response.success || !response.data) {
            this.productError.set(response.message || 'Không thể tạo sản phẩm.');
            return;
          }
          const createdProduct = response.data;
          if (!needsInitialBatch) {
            this.productModalOpen.set(false);
            this.toast.show('Đã thêm sản phẩm mới vào danh mục.', 'success');
            this.loadStockFromApi();
            return;
          }

          const batchRequest: ImportStockBatchApiRequest = {
            productId: createdProduct.id,
            batchCode: f.batchCode.trim() || undefined,
            manufactureDate: manufactureDate ? this.toDateTimeOffset(manufactureDate) : null,
            expiryDate: this.toDateTimeOffset(expiryDate),
            quantity,
            costPrice,
            minStockLevel: minimum,
            supplier: '',
            referenceCode: `INIT-${createdProduct.id}`,
            note: 'Tồn kho ban đầu khi tạo sản phẩm',
          };
          this.inventoryApi.importBatch(batchRequest).subscribe({
            next: (batchResponse) => {
              this.productModalOpen.set(false);
              if (!batchResponse.success || !batchResponse.data) {
                this.toast.show(
                  `Đã tạo sản phẩm, nhưng chưa nhập được lô đầu tiên: ${batchResponse.message || 'Không có phản hồi hợp lệ.'} Hãy tạo phiếu nhập hàng để bổ sung lô.`,
                  'danger',
                );
                this.loadStockFromApi();
                return;
              }
              this.toast.show('Đã tạo sản phẩm và nhập lô hàng ban đầu.', 'success');
              this.loadStockFromApi();
            },
            error: (err) => {
              this.productModalOpen.set(false);
              this.toast.show(
                `Đã tạo sản phẩm, nhưng chưa nhập được lô đầu tiên: ${err?.error?.message || 'Lỗi InventoryService.'} Hãy tạo phiếu nhập hàng để bổ sung lô.`,
                'danger',
              );
              this.loadStockFromApi();
            },
          });
        },
        error: (err) => {
          this.productError.set(err?.error?.message || 'Không thể tạo sản phẩm trên máy chủ.');
        },
      });
      return;
    }

    const updated = editId
      ? this.items().map((item) =>
          item.id === editId
            ? { ...item, name, sku, category, unit, quantity, costPrice, sellPrice, minimum, updatedAt: timestamp }
            : item,
        )
      : [
          {
            id: String(Date.now()),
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
    if (!editId && quantity > 0) {
      const batchCode = f.batchCode.trim() || this.generateLocalBatchCode();
      const status = this.statusForExpiry(expiryDate);
      const batch: StockBatchApiDto = {
        id: Date.now(),
        productId: Number(updated[0].id),
        batchCode,
        manufactureDate: manufactureDate || null,
        expiryDate,
        initialQuantity: quantity,
        remainingQuantity: quantity,
        costPrice,
        discountPercent: this.discountForExpiry(expiryDate),
        status,
        supplier: '',
        receivedAt: new Date().toISOString(),
      };
      const batches = [batch, ...this.stockBatches()];
      this.stockBatches.set(batches);
      localStorage.setItem(BATCHES_KEY, JSON.stringify(batches));
      if (status === 'EXPIRED') {
        this.items.update((items) => items.map((item) =>
          item.id === updated[0].id ? { ...item, quantity: 0 } : item,
        ));
        localStorage.setItem(STOCK_KEY, JSON.stringify(this.items()));
      }
    }
    this.productModalOpen.set(false);
    this.toast.show(
      editId ? 'Đã cập nhật sản phẩm kho.' : quantity > 0
        ? 'Đã thêm sản phẩm và ghi nhận lô hàng ban đầu.'
        : 'Đã thêm sản phẩm mới vào kho.',
      'success',
    );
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

  private loadBatches(): StockBatchApiDto[] {
    try {
      const saved = localStorage.getItem(BATCHES_KEY);
      return saved ? JSON.parse(saved) as StockBatchApiDto[] : [];
    } catch {
      return [];
    }
  }

  private loadDisposalRecords(): DisposalRecordApiDto[] {
    try {
      const saved = localStorage.getItem(DISPOSAL_RECORDS_KEY);
      return saved ? JSON.parse(saved) as DisposalRecordApiDto[] : [];
    } catch {
      return [];
    }
  }

  private loadDisposalRecordsFromApi(): void {
    this.inventoryApi.getDisposalRecords().subscribe({
      next: (response) => {
        if (!response.success || response.data === null) {
          this.toast.show(response.message || 'Không thể tải biên bản hủy/trả NCC.', 'danger');
          return;
        }
        this.disposalRecords.set(response.data);
      },
      error: (err) => this.toast.show(err?.error?.message || 'Không thể tải biên bản hủy/trả NCC.', 'danger'),
    });
  }

  private generateLocalBatchCode(): string {
    const prefix = `LO-${this.today.replace(/-/g, '')}-`;
    const sequences = this.stockBatches()
      .map((batch) => batch.batchCode)
      .filter((code) => code.startsWith(prefix))
      .map((code) => Number(code.slice(prefix.length)))
      .filter((sequence) => Number.isInteger(sequence) && sequence > 0);
    const sequence = Math.max(0, ...sequences) + 1;
    return `${prefix}${String(sequence).padStart(3, '0')}`;
  }

  private toLocalDateInputValue(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  private toDateTimeOffset(date: string): string {
    return `${date}T00:00:00+07:00`;
  }

  private statusForExpiry(date: string): StockBatchStatus {
    const daysLeft = Math.floor(
      (new Date(`${date}T00:00:00`).getTime() - new Date(`${this.today}T00:00:00`).getTime()) / 86_400_000,
    );
    if (daysLeft <= 0) return 'EXPIRED';
    if (daysLeft <= 7) return 'NEAR_EXPIRY_50';
    if (daysLeft <= 30) return 'NEAR_EXPIRY_20';
    return 'NORMAL';
  }

  private discountForExpiry(date: string): number {
    const status = this.statusForExpiry(date);
    return status === 'NEAR_EXPIRY_20' ? 20 : status === 'NEAR_EXPIRY_50' ? 50 : 0;
  }
}
