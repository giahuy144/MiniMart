import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ApiResponse } from '../models/api-response.model';

export interface ScanSessionCreated {
  sessionId: string;
  phoneToken: string;
  phoneUrlPath: string;
  createdAtUtc: string;
  expiresAtUtc: string;
  lanAddresses: string[];
}

export interface ScanSessionEvent {
  sequence: number;
  barcode: string;
  scannedAtUtc: string;
}

export interface ScanSessionEvents {
  sessionId: string;
  expiresAtUtc: string;
  events: ScanSessionEvent[];
}

export interface PushScanBarcodeResult {
  accepted: boolean;
  deduped: boolean;
  sequence: number;
  message: string;
  expiresAtUtc?: string | null;
}

/**
 * Giao tiếp với phiên quét mã vạch từ xa (ProductService qua Gateway).
 * Dùng đường dẫn tương đối `/api/...` để trang điện thoại gọi qua proxy HTTPS của dev server
 * (tránh lỗi mixed-content và không phụ thuộc localhost trên điện thoại).
 */
@Injectable({ providedIn: 'root' })
export class PhoneScanSessionService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/scan-sessions';

  createSession(ttlMinutes = 10): Observable<ApiResponse<ScanSessionCreated>> {
    return this.http.post<ApiResponse<ScanSessionCreated>>(this.base, { ttlMinutes });
  }

  getBarcodes(sessionId: string, afterSequence = 0): Observable<ApiResponse<ScanSessionEvents>> {
    return this.http.get<ApiResponse<ScanSessionEvents>>(
      `${this.base}/${encodeURIComponent(sessionId)}/barcodes`,
      { params: { after: afterSequence } },
    );
  }

  closeSession(sessionId: string): Observable<ApiResponse<boolean>> {
    return this.http.delete<ApiResponse<boolean>>(`${this.base}/${encodeURIComponent(sessionId)}`);
  }

  pushBarcode(phoneToken: string, barcode: string): Observable<ApiResponse<PushScanBarcodeResult>> {
    return this.http.post<ApiResponse<PushScanBarcodeResult>>(
      `${this.base}/phone/${encodeURIComponent(phoneToken)}/barcodes`,
      { barcode },
    );
  }
}
