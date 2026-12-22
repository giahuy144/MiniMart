import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { PhoneScanSessionService } from './phone-scan-session.service';

describe('PhoneScanSessionService', () => {
  let service: PhoneScanSessionService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PhoneScanSessionService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('createSession posts ttlMinutes to /api/scan-sessions', () => {
    let sessionId = '';
    service.createSession(15).subscribe((res) => {
      sessionId = res.data?.sessionId ?? '';
    });

    const req = httpMock.expectOne('/api/scan-sessions');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ ttlMinutes: 15 });
    req.flush({
      success: true,
      data: {
        sessionId: 'sess-1',
        phoneToken: 'tok-1',
        phoneUrlPath: '/phone-scan?token=tok-1',
        createdAtUtc: '2026-12-22T05:00:00Z',
        expiresAtUtc: '2026-12-22T05:15:00Z',
        lanAddresses: ['192.168.1.10'],
      },
    });
    expect(sessionId).toBe('sess-1');
  });

  it('getBarcodes requests events after sequence', () => {
    let count = 0;
    service.getBarcodes('sess/1', 3).subscribe((res) => {
      count = res.data?.events.length ?? 0;
    });

    const req = httpMock.expectOne(
      (r) => r.url === '/api/scan-sessions/sess%2F1/barcodes' && r.params.get('after') === '3',
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      data: {
        sessionId: 'sess/1',
        expiresAtUtc: '2026-12-22T05:15:00Z',
        events: [{ sequence: 4, barcode: '8934673123456', scannedAtUtc: '2026-12-22T05:01:00Z' }],
      },
    });
    expect(count).toBe(1);
  });

  it('pushBarcode posts barcode for phone token', () => {
    let accepted = false;
    service.pushBarcode('tok-1', '8934673123456').subscribe((res) => {
      accepted = res.data?.accepted ?? false;
    });

    const req = httpMock.expectOne('/api/scan-sessions/phone/tok-1/barcodes');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ barcode: '8934673123456' });
    req.flush({
      success: true,
      data: { accepted: true, deduped: false, sequence: 1, message: 'OK' },
    });
    expect(accepted).toBe(true);
  });

  it('closeSession sends DELETE request', () => {
    let closed = false;
    service.closeSession('sess-1').subscribe((res) => {
      closed = res.data ?? false;
    });

    const req = httpMock.expectOne('/api/scan-sessions/sess-1');
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true, data: true });
    expect(closed).toBe(true);
  });
});
