import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { of, throwError } from 'rxjs';
import { PhoneScanComponent } from './phone-scan.component';
import { PhoneScanSessionService } from '../../../core/services/phone-scan-session.service';

describe('PhoneScanComponent', () => {
  let pushBarcodeMock: ReturnType<typeof vi.fn>;

  function createWithToken(token: string | null): ComponentFixture<PhoneScanComponent> {
    pushBarcodeMock = vi.fn().mockReturnValue(
      of({
        success: true,
        data: { accepted: true, deduped: false, sequence: 1, message: 'Đã gửi' },
      }),
    );

    TestBed.configureTestingModule({
      imports: [PhoneScanComponent],
      providers: [
        { provide: PhoneScanSessionService, useValue: { pushBarcode: pushBarcodeMock } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(token ? { token } : {}) } },
        },
      ],
    });

    const fixture = TestBed.createComponent(PhoneScanComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    TestBed.resetTestingModule();
  });

  it('shows error when token query param is missing', () => {
    const fixture = createWithToken(null);
    const component = fixture.componentInstance;

    expect(component.token()).toBe('');
    expect(component.status()).toBe('error');
    expect(component.error()).toContain('Thiếu mã phiên quét');
  });

  it('starts in idle state with iOS-compatible video properties and does not auto-start camera', () => {
    const fixture = createWithToken('tok-abc');
    const component = fixture.componentInstance;
    const video = fixture.nativeElement.querySelector('video') as HTMLVideoElement;

    expect(component.status()).toBe('idle');
    expect(video.autoplay).toBe(true);
    expect(video.playsInline).toBe(true);
    expect(video.muted).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Bật camera quét mã');
  });

  it('triggers camera start only when user clicks enable camera button', () => {
    const fixture = createWithToken('tok-abc');
    const component = fixture.componentInstance;
    const startSpy = vi.spyOn(component, 'startCamera').mockResolvedValue();

    const btn = fixture.nativeElement.querySelector('.btn-enable-camera') as HTMLButtonElement;
    btn.click();

    expect(startSpy).toHaveBeenCalledTimes(1);
  });

  it('pushes manual barcode and updates sendCount and lastSent', async () => {
    const fixture = createWithToken('tok-abc');
    const component = fixture.componentInstance;

    component.manualCode.set(' 893 4673123456 ');
    component.submitManual();
    await Promise.resolve();

    expect(pushBarcodeMock).toHaveBeenCalledWith('tok-abc', '8934673123456');
    expect(component.manualCode()).toBe('');
    expect(component.sendCount()).toBe(1);
    expect(component.lastSent()?.code).toBe('8934673123456');
  });

  it('dedupes identical camera detections within dedupe window', async () => {
    const fixture = createWithToken('tok-abc');
    const component = fixture.componentInstance;

    await component.handleDetection('8934673123456');
    await component.handleDetection('8934673123456');

    expect(pushBarcodeMock).toHaveBeenCalledTimes(1);
  });

  it('marks session expired when server returns 404', async () => {
    const fixture = createWithToken('tok-expired');
    const component = fixture.componentInstance;

    pushBarcodeMock.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 404, statusText: 'Not Found' })),
    );

    await component.handleDetection('8934673123456');

    expect(component.status()).toBe('error');
    expect(component.error()).toContain('hết hạn');
  });
});
