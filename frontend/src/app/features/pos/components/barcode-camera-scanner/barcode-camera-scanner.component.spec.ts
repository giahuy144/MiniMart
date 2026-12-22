import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { of } from 'rxjs';

vi.mock('qrcode', () => ({
  toDataURL: vi.fn().mockResolvedValue('data:image/png;base64,mock'),
}));

import { BarcodeCameraScannerComponent } from './barcode-camera-scanner.component';
import { PhoneScanSessionService } from '../../../../core/services/phone-scan-session.service';

describe('BarcodeCameraScannerComponent', () => {
  let fixture: ComponentFixture<BarcodeCameraScannerComponent>;
  let component: BarcodeCameraScannerComponent;
  let createSessionMock: ReturnType<typeof vi.fn>;
  let getBarcodesMock: ReturnType<typeof vi.fn>;
  let closeSessionMock: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    vi.useFakeTimers();
    createSessionMock = vi.fn().mockReturnValue(
      of({
        success: true,
        data: {
          sessionId: 'sess-1',
          phoneToken: 'tok-1',
          phoneUrlPath: '/phone-scan?token=tok-1',
          createdAtUtc: '2026-12-22T05:00:00Z',
          expiresAtUtc: '2026-12-22T05:10:00Z',
          lanAddresses: ['192.168.1.50'],
        },
      }),
    );
    getBarcodesMock = vi.fn().mockReturnValue(
      of({
        success: true,
        data: {
          sessionId: 'sess-1',
          expiresAtUtc: '2026-12-22T05:10:00Z',
          events: [
            { sequence: 1, barcode: '8934673123456', scannedAtUtc: '2026-12-22T05:00:01Z' },
          ],
        },
      }),
    );
    closeSessionMock = vi.fn().mockReturnValue(of({ success: true, data: true }));

    await TestBed.configureTestingModule({
      imports: [BarcodeCameraScannerComponent],
      providers: [
        {
          provide: PhoneScanSessionService,
          useValue: {
            createSession: createSessionMock,
            getBarcodes: getBarcodesMock,
            closeSession: closeSessionMock,
          },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BarcodeCameraScannerComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
    vi.useRealTimers();
  });

  it('creates phone scan session and emits barcodes received from polling', async () => {
    const emitted: string[] = [];
    component.phoneDetected.subscribe((code) => emitted.push(code));

    component.switchMode('phone');
    await Promise.resolve();

    expect(createSessionMock).toHaveBeenCalledWith(10);
    expect(component.phoneUrl()).toContain('/phone-scan?token=tok-1');

    vi.advanceTimersByTime(700);
    expect(getBarcodesMock).toHaveBeenCalledWith('sess-1', 0);
    expect(emitted).toEqual(['8934673123456']);
    expect(component.receivedCount()).toBe(1);
    expect(component.lastPhoneBarcode()).toBe('8934673123456');

    component.close();
    expect(closeSessionMock).toHaveBeenCalledWith('sess-1');
  });
});
