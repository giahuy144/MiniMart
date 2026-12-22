import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { ApiResponse } from '../../../core/models/api-response.model';
import { PosProductDto, isProductExpired } from '../../../core/services/pos-scan.service';
import { GeneratedBarcode, buildBarcodeData } from './barcode-svg';

interface PagedProductsResponse extends ApiResponse<PosProductDto[]> {
  totalItems: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface PrintableBarcodeCard {
  id: number;
  name: string;
  barcode: string;
  sku: string;
  unit: string;
  sellingPrice: number;
  status: string;
  expiryDate: string | null;
  expired: boolean;
  generated: GeneratedBarcode | null;
}

@Component({
  selector: 'app-barcode-sheet',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './barcode-sheet.component.html',
  styleUrl: './barcode-sheet.component.scss',
})
export class BarcodeSheetComponent implements OnInit {
  private readonly http = inject(HttpClient);

  readonly loading = signal(true);
  readonly error = signal('');
  readonly cards = signal<PrintableBarcodeCard[]>([]);
  readonly includeUnknownTestCard = signal(true);
  readonly unknownTestBarcode: GeneratedBarcode | null = buildBarcodeData('9990001112229');

  ngOnInit(): void {
    this.loadProducts();
  }

  loadProducts(): void {
    this.loading.set(true);
    this.error.set('');
    this.http
      .get<PagedProductsResponse>(`${environment.apiUrl}/api/products`, {
        params: { page: 1, pageSize: 200 },
      })
      .subscribe({
        next: (res) => {
          this.loading.set(false);
          const items = res?.data ?? [];
          this.cards.set(
            items.map((p) => ({
              id: p.id,
              name: p.name,
              barcode: p.barcode,
              sku: p.sku,
              unit: p.unit,
              sellingPrice: p.sellingPrice,
              status: p.status,
              expiryDate: p.expiryDate ?? null,
              expired: isProductExpired(p.expiryDate),
              generated: buildBarcodeData(p.barcode),
            })),
          );
        },
        error: () => {
          this.loading.set(false);
          this.error.set('Không tải được danh sách sản phẩm từ API (/api/products). Hãy kiểm tra Backend đang chạy.');
        },
      });
  }

  printSheet(): void {
    window.print();
  }

  toggleUnknownTestCard(): void {
    this.includeUnknownTestCard.update((v) => !v);
  }
}
