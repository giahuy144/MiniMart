import {
  AfterViewInit,
  Component,
  ElementRef,
  OnDestroy,
  ViewChild,
  inject,
  output,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { BrowserMultiFormatReader, IScannerControls } from '@zxing/browser';
import { BarcodeFormat, DecodeHintType } from '@zxing/library';
import * as QRCode from 'qrcode';
import { PhoneScanSessionService } from '../../../../core/services/phone-scan-session.service';

type ScanMode = 'pc' | 'phone';

/**
 * Modal quét mã vạch gồm 2 chế độ:
 *  - "Camera máy tính": dùng webcam/máy quét ảnh trên trình duyệt (ZXing, hỗ trợ mọi trình duyệt).
 *  - "Camera điện thoại": tạo phiên trên server, hiển thị QR để điện thoại mở trang /phone-scan;
 *    mã vạch điện thoại gửi lên sẽ được POS nhận qua polling.
 */
@Component({
  selector: 'app-barcode-camera-scanner',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './barcode-camera-scanner.component.html',
  styleUrl: './barcode-camera-scanner.component.scss',
})
export class BarcodeCameraScannerComponent implements AfterViewInit, OnDestroy {
  @ViewChild('video') videoRef?: ElementRef<HTMLVideoElement>;

  private readonly sessionApi = inject(PhoneScanSessionService);

  readonly detected = output<string>();
  readonly phoneDetected = output<string>();
  readonly closed = output<void>();

  readonly mode = signal<ScanMode>('pc');

  // Chế độ camera máy tính
  readonly pcStatus = signal<'starting' | 'scanning' | 'error'>('starting');
  readonly pcError = signal('');
  private controls: IScannerControls | null = null;
  private pcHandling = false;

  // Chế độ camera điện thoại
  readonly creatingSession = signal(false);
  readonly phoneError = signal('');
  readonly qrDataUrl = signal('');
  readonly phoneUrl = signal('');
  readonly phoneExpiresAt = signal<Date | null>(null);
  readonly phoneWarning = signal('');
  readonly receivedCount = signal(0);
  readonly lastPhoneBarcode = signal('');

  private sessionId: string | null = null;
  private phoneToken: string | null = null;
  private pollTimer?: ReturnType<typeof setInterval>;
  private polling = false;
  private lastSequence = 0;
  private destroyed = false;

  private readonly onVisibilityOrOnline = (): void => {
    if (this.destroyed || this.mode() !== 'phone' || !this.sessionId) return;
    if (document.visibilityState === 'visible') {
      this.pollOnce();
    }
  };

  ngAfterViewInit(): void {
    document.addEventListener('visibilitychange', this.onVisibilityOrOnline);
    window.addEventListener('online', this.onVisibilityOrOnline);
    setTimeout(() => this.startPcScanner(), 30);
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    document.removeEventListener('visibilitychange', this.onVisibilityOrOnline);
    window.removeEventListener('online', this.onVisibilityOrOnline);
    this.stopPcScanner();
    this.stopPhoneSession(true);
  }

  close(): void {
    this.stopPcScanner();
    this.stopPhoneSession(true);
    this.closed.emit();
  }

  switchMode(next: ScanMode): void {
    if (this.mode() === next) return;
    this.mode.set(next);
    if (next === 'pc') {
      this.stopPhoneSession(true);
      this.phoneError.set('');
      this.creatingSession.set(false);
      setTimeout(() => this.startPcScanner(), 30);
    } else {
      this.stopPcScanner();
      this.startPhoneSession();
    }
  }

  refreshPhoneSession(): void {
    this.startPhoneSession();
  }

  copyPhoneUrl(): void {
    const url = this.phoneUrl();
    if (!url) return;
    navigator.clipboard?.writeText(url).catch(() => undefined);
  }

  // ───────────────────────── Camera máy tính ─────────────────────────

  private async startPcScanner(): Promise<void> {
    if (this.destroyed || this.mode() !== 'pc') return;
    this.stopPcScanner();
    this.pcHandling = false;
    this.pcStatus.set('starting');
    this.pcError.set('');

    const video = this.videoRef?.nativeElement;
    if (!video) {
      this.pcStatus.set('error');
      this.pcError.set('Không tìm thấy vùng hiển thị camera.');
      return;
    }
    video.autoplay = true;
    video.playsInline = true;
    video.muted = true;
    if (!navigator.mediaDevices?.getUserMedia) {
      this.pcStatus.set('error');
      this.pcError.set(
        'Trình duyệt không hỗ trợ camera hoặc trang không chạy HTTPS. Vui lòng dùng đầu đọc mã vạch USB hoặc nhập mã bằng bàn phím.',
      );
      return;
    }

    try {
      const hints = new Map<DecodeHintType, unknown>();
      hints.set(DecodeHintType.POSSIBLE_FORMATS, [
        BarcodeFormat.EAN_13,
        BarcodeFormat.EAN_8,
        BarcodeFormat.UPC_A,
        BarcodeFormat.UPC_E,
        BarcodeFormat.CODE_128,
        BarcodeFormat.CODE_39,
        BarcodeFormat.ITF,
        BarcodeFormat.QR_CODE,
      ]);
      const reader = new BrowserMultiFormatReader(hints, {
        delayBetweenScanAttempts: 180,
        delayBetweenScanSuccess: 400,
      });

      const controls = await reader.decodeFromConstraints(
        {
          video: {
            facingMode: { ideal: 'environment' },
            width: { ideal: 1280 },
            height: { ideal: 720 },
          },
          audio: false,
        },
        video,
        (result) => {
          if (!result || this.pcHandling || this.destroyed) return;
          this.pcHandling = true;
          const value = result.getText();
          this.stopPcScanner();
          this.detected.emit(value);
        },
      );

      if (this.destroyed || this.mode() !== 'pc') {
        controls.stop();
        return;
      }
      this.controls = controls;
      if (!this.pcHandling) {
        this.pcStatus.set('scanning');
      }
    } catch (err) {
      if (this.destroyed || this.mode() !== 'pc') return;
      this.pcStatus.set('error');
      const name = (err as { name?: string } | null)?.name;
      if (name === 'NotAllowedError' || name === 'SecurityError') {
        this.pcError.set('Bạn chưa cấp quyền camera cho trình duyệt. Hãy cho phép rồi thử lại.');
      } else if (name === 'NotFoundError' || name === 'OverconstrainedError') {
        this.pcError.set('Không tìm thấy camera trên máy tính. Hãy dùng đầu đọc USB hoặc camera điện thoại.');
      } else {
        this.pcError.set('Không mở được camera. Vui lòng dùng đầu đọc USB, nhập tay hoặc camera điện thoại.');
      }
    }
  }

  private stopPcScanner(): void {
    try {
      this.controls?.stop();
    } catch {
      // bỏ qua
    }
    this.controls = null;
    const video = this.videoRef?.nativeElement;
    if (video?.srcObject) {
      const stream = video.srcObject as MediaStream;
      stream.getTracks().forEach((track) => track.stop());
      video.srcObject = null;
    }
  }

  // ───────────────────────── Camera điện thoại ─────────────────────────

  private startPhoneSession(): void {
    this.stopPhoneSession(true);
    this.phoneError.set('');
    this.qrDataUrl.set('');
    this.phoneUrl.set('');
    this.phoneExpiresAt.set(null);
    this.receivedCount.set(0);
    this.lastPhoneBarcode.set('');
    this.lastSequence = 0;
    this.creatingSession.set(true);

    // Kiểm tra ngữ cảnh HTTPS: điện thoại chỉ mở được camera trên HTTPS.
    if (window.location.protocol !== 'https:') {
      this.phoneWarning.set(
        'Điện thoại chỉ mở được camera trên HTTPS. Hãy chạy "npm run start:phone" và mở POS trên máy tính bằng https://<IP-LAN>:4200 (chấp nhận cảnh báo chứng chỉ), sau đó thử lại.',
      );
    } else if (this.isLocalHost(window.location.hostname)) {
      this.phoneWarning.set(
        'Bạn đang mở POS bằng localhost nên QR dùng IP mạng LAN của máy tính; hãy chắc chắn điện thoại cùng Wi‑Fi và chấp nhận cảnh báo chứng chỉ khi mở lần đầu.',
      );
    } else {
      this.phoneWarning.set('');
    }

    this.sessionApi.createSession(10).subscribe({
      next: async (res) => {
        if (this.destroyed || this.mode() !== 'phone') return;
        if (!res?.success || !res.data) {
          this.creatingSession.set(false);
          this.phoneError.set(res?.message || 'Không tạo được phiên quét. Vui lòng thử lại.');
          return;
        }
        const data = res.data;
        this.sessionId = data.sessionId;
        this.phoneToken = data.phoneToken;
        this.phoneExpiresAt.set(new Date(data.expiresAtUtc));

        const url = `${this.buildPhoneBase(data.lanAddresses)}${data.phoneUrlPath}`;
        this.phoneUrl.set(url);

        try {
          const qr = await QRCode.toDataURL(url, {
            width: 300,
            margin: 1,
            color: { dark: '#1e3527ff', light: '#ffffffff' },
          });
          if (!this.destroyed && this.mode() === 'phone') {
            this.qrDataUrl.set(qr);
          }
        } catch {
          this.phoneError.set('Không tạo được mã QR. Bạn có thể sao chép đường dẫn bên dưới và mở trên điện thoại.');
        }

        this.creatingSession.set(false);
        this.startPolling();
      },
      error: () => {
        if (this.destroyed) return;
        this.creatingSession.set(false);
        this.phoneError.set('Không kết nối được máy chủ để tạo phiên quét. Vui lòng thử lại.');
      },
    });
  }

  private startPolling(): void {
    this.stopPolling();
    this.pollTimer = setInterval(() => this.pollOnce(), 700);
  }

  private pollOnce(): void {
    if (!this.sessionId || this.polling || this.destroyed) return;
    this.polling = true;
    const sessionId = this.sessionId;
    this.sessionApi.getBarcodes(sessionId, this.lastSequence).subscribe({
      next: (res) => {
        this.polling = false;
        if (this.destroyed || this.mode() !== 'phone' || !res?.success || !res.data) return;
        const events = res.data.events;
        if (events.length > 0) {
          const newest = events[events.length - 1];
          this.lastSequence = newest.sequence;
          this.lastPhoneBarcode.set(newest.barcode);
          this.receivedCount.update((n) => n + events.length);
          // Giữ phiên mở để điện thoại quét tiếp nhiều sản phẩm trong cùng một phiên.
          for (const event of events) {
            this.phoneDetected.emit(event.barcode);
          }
        }
      },
      error: (err: { status?: number }) => {
        this.polling = false;
        if (err?.status === 404) {
          this.stopPolling();
          this.sessionId = null;
          this.phoneToken = null;
          this.qrDataUrl.set('');
          this.phoneError.set('Phiên quét đã hết hạn. Bấm "Tạo mã QR mới" để tiếp tục.');
        }
      },
    });
  }

  private stopPolling(): void {
    if (this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = undefined;
    }
    this.polling = false;
  }

  private stopPhoneSession(closeOnServer: boolean): void {
    this.stopPolling();
    if (closeOnServer && this.sessionId) {
      const id = this.sessionId;
      this.sessionApi.closeSession(id).subscribe({ error: () => undefined });
    }
    this.sessionId = null;
    this.phoneToken = null;
  }

  private buildPhoneBase(lanAddresses: string[]): string {
    const loc = window.location;
    if (!this.isLocalHost(loc.hostname)) {
      // Camera điện thoại bắt buộc HTTPS (trừ localhost); dùng origin nếu đang chạy HTTPS (vd: Cloudflare Tunnel).
      if (loc.protocol === 'https:') {
        return loc.origin;
      }
      const port = loc.port || '4200';
      return `https://${loc.hostname}:${port}`;
    }
    const port = loc.port || '4200';
    const lan = lanAddresses?.find((ip) => /^\d{1,3}(\.\d{1,3}){3}$/.test(ip));
    return lan ? `https://${lan}:${port}` : loc.origin;
  }

  private isLocalHost(host: string): boolean {
    return host === 'localhost' || host === '127.0.0.1' || host === '::1' || host === '[::1]';
  }
}
