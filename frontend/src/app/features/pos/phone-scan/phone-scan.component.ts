import {
  AfterViewInit,
  Component,
  ElementRef,
  OnDestroy,
  ViewChild,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { BrowserMultiFormatReader, IScannerControls } from '@zxing/browser';
import { BarcodeFormat, DecodeHintType } from '@zxing/library';
import { HttpErrorResponse } from '@angular/common/http';
import { Subscription } from 'rxjs';
import {
  PhoneScanSessionService,
} from '../../../core/services/phone-scan-session.service';

const DEDUPE_MS = 1800;

export interface CameraDeviceOption {
  deviceId: string;
  label: string;
}

/**
 * Trang dành cho điện thoại: quét mã vạch bằng camera sau (ZXing đa nền tảng iOS & Android)
 * và gửi về phiên POS đang mở qua `/api/scan-sessions`.
 */
@Component({
  selector: 'app-phone-scan',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './phone-scan.component.html',
  styleUrl: './phone-scan.component.scss',
})
export class PhoneScanComponent implements AfterViewInit, OnDestroy {
  @ViewChild('video') videoRef?: ElementRef<HTMLVideoElement>;

  private readonly route = inject(ActivatedRoute);
  private readonly sessionApi = inject(PhoneScanSessionService);

  readonly token = signal('');
  readonly status = signal<'idle' | 'starting' | 'scanning' | 'error'>('idle');
  readonly error = signal('');
  readonly sending = signal(false);
  readonly manualCode = signal('');
  readonly lastSent = signal<{ code: string; message: string; time: string } | null>(null);
  readonly sendCount = signal(0);

  readonly cameras = signal<CameraDeviceOption[]>([]);
  readonly selectedDeviceId = signal<string>('');
  readonly torchSupported = signal(false);
  readonly torchEnabled = signal(false);

  private controls: IScannerControls | null = null;
  private destroyed = false;
  private processing = false;
  private cameraRequested = false;
  private lastCode = '';
  private lastSentAt = 0;
  private pushSub?: Subscription;
  private audioCtx: AudioContext | null = null;

  private readonly onVisibilityChange = (): void => {
    if (this.destroyed || !this.cameraRequested || !this.token()) return;
    if (document.visibilityState === 'visible') {
      const video = this.videoRef?.nativeElement;
      const stream = video?.srcObject as MediaStream | null;
      const activeTrack = stream?.getVideoTracks().find((t) => t.readyState === 'live');
      if (!this.controls || !activeTrack) {
        void this.retryCamera();
      }
    }
  };

  private readonly onOnline = (): void => {
    if (this.destroyed || !this.cameraRequested || !this.token()) return;
    if (this.status() === 'error') {
      void this.retryCamera();
    }
  };

  ngAfterViewInit(): void {
    const params = this.route.snapshot.queryParamMap;
    const token = params.get('token')?.trim() ?? '';
    if (!token) {
      this.token.set('');
      this.status.set('error');
      this.error.set('Thiếu mã phiên quét. Hãy quét lại mã QR trên màn hình POS.');
      return;
    }
    this.token.set(token);
    this.syncVideoElementProperties();
    document.addEventListener('visibilitychange', this.onVisibilityChange);
    window.addEventListener('online', this.onOnline);
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    document.removeEventListener('visibilitychange', this.onVisibilityChange);
    window.removeEventListener('online', this.onOnline);
    this.pushSub?.unsubscribe();
    this.stopCamera();
    if (this.audioCtx) {
      void this.audioCtx.close().catch(() => undefined);
      this.audioCtx = null;
    }
  }

  /** Kích hoạt camera theo thao tác bấm nút của người dùng (bắt buộc để unlock AudioContext và ổn định trên iOS Safari). */
  onEnableCameraClick(): void {
    this.cameraRequested = true;
    this.unlockAudio();
    void this.startCamera();
  }

  async startCamera(deviceId?: string): Promise<void> {
    this.error.set('');
    this.status.set('starting');
    this.stopCamera();

    const video = this.videoRef?.nativeElement;
    if (!video) {
      this.status.set('error');
      this.error.set('Không tìm thấy vùng hiển thị camera.');
      return;
    }
    this.syncVideoElementProperties(video);

    if (!navigator.mediaDevices?.getUserMedia) {
      this.status.set('error');
      this.error.set(
        'Trình duyệt không cho phép mở camera. Hãy mở trang qua HTTPS và cấp quyền camera.',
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
        delayBetweenScanSuccess: 500,
      });

      const targetDeviceId = deviceId ?? (this.selectedDeviceId() || undefined);
      const videoConstraints: MediaTrackConstraints = targetDeviceId
        ? {
            deviceId: { ideal: targetDeviceId },
            width: { ideal: 1280 },
            height: { ideal: 720 },
          }
        : {
            facingMode: { ideal: 'environment' },
            width: { ideal: 1280 },
            height: { ideal: 720 },
          };

      const controls = await reader.decodeFromConstraints(
        { video: videoConstraints, audio: false },
        video,
        (result, _error) => {
          if (!result || this.processing) return;
          this.processing = true;
          void this.handleDetection(result.getText()).finally(() => {
            this.processing = false;
          });
        },
      );

      if (this.destroyed) {
        controls.stop();
        this.stopStreamTracks(video);
        return;
      }

      this.controls = controls;
      this.status.set('scanning');
      this.detectTorchCapability(video);
      await this.loadCameraDevices(video);
    } catch (err) {
      if (this.destroyed) return;
      this.status.set('error');
      const name = (err as { name?: string } | null)?.name;
      if (name === 'NotAllowedError' || name === 'SecurityError') {
        this.error.set('Bạn chưa cấp quyền camera. Hãy cho phép trình duyệt truy cập camera rồi thử lại.');
      } else if (name === 'NotReadableError' || name === 'AbortError') {
        this.error.set('Camera đang được ứng dụng khác sử dụng hoặc chưa sẵn sàng. Hãy đóng ứng dụng khác rồi thử lại.');
      } else if (name === 'NotFoundError' || name === 'OverconstrainedError') {
        this.error.set('Không tìm thấy camera phù hợp trên thiết bị này.');
      } else {
        this.error.set('Không mở được camera. Vui lòng kiểm tra quyền camera và kết nối HTTPS.');
      }
    }
  }

  async onCameraSelected(deviceId: string): Promise<void> {
    if (!deviceId || deviceId === this.selectedDeviceId()) return;
    this.selectedDeviceId.set(deviceId);
    await this.startCamera(deviceId);
  }

  async toggleTorch(): Promise<void> {
    const track = this.getActiveVideoTrack();
    if (!track || !this.torchSupported()) return;
    const next = !this.torchEnabled();
    try {
      await track.applyConstraints({
        advanced: [{ torch: next } as MediaTrackConstraintSet],
      });
      this.torchEnabled.set(next);
    } catch {
      this.torchSupported.set(false);
      this.torchEnabled.set(false);
    }
  }

  async retryCamera(): Promise<void> {
    this.cameraRequested = true;
    this.unlockAudio();
    await this.startCamera();
  }

  /** Xử lý mã quét được từ camera hoặc nhập tay. */
  async handleDetection(rawBarcode: string): Promise<void> {
    const barcode = (rawBarcode ?? '').replace(/\s+/g, '').trim();
    if (!barcode) return;

    const now = Date.now();
    if (barcode === this.lastCode && now - this.lastSentAt < DEDUPE_MS) {
      return;
    }
    this.lastCode = barcode;
    this.lastSentAt = now;
    this.triggerFeedback();
    await this.sendBarcode(barcode);
  }

  submitManual(): void {
    const code = this.manualCode().replace(/\s+/g, '').trim();
    if (!code) return;
    this.manualCode.set('');
    this.unlockAudio();
    void this.sendBarcode(code);
  }

  private sendBarcode(barcode: string): Promise<void> {
    const token = this.token();
    if (!token) return Promise.resolve();
    this.sending.set(true);

    return new Promise((resolve) => {
      this.pushSub?.unsubscribe();
      this.pushSub = this.sessionApi.pushBarcode(token, barcode).subscribe({
        next: (res) => {
          this.sending.set(false);
          const data = res?.data;
          if (res?.success && data?.accepted) {
            this.sendCount.update((n) => n + 1);
            this.lastSent.set({
              code: barcode,
              message: data.deduped ? 'Đã gửi (mã trùng, POS đã nhận trước đó)' : 'Đã gửi tới POS',
              time: new Date().toLocaleTimeString('vi-VN'),
            });
          } else {
            this.lastSent.set({
              code: barcode,
              message: res?.message || 'POS chưa nhận được mã, thử lại.',
              time: new Date().toLocaleTimeString('vi-VN'),
            });
          }
          resolve();
        },
        error: (err: HttpErrorResponse) => {
          this.sending.set(false);
          if (err.status === 404) {
            this.cameraRequested = false;
            this.stopCamera();
            this.status.set('error');
            this.error.set(
              'Phiên quét đã hết hạn hoặc bị đóng. Hãy quét lại mã QR mới trên màn hình POS.',
            );
          } else {
            this.error.set('');
            this.lastSent.set({
              code: barcode,
              message: 'Không kết nối được máy chủ POS. Kiểm tra Wi‑Fi rồi thử lại.',
              time: new Date().toLocaleTimeString('vi-VN'),
            });
          }
          resolve();
        },
      });
    });
  }

  private syncVideoElementProperties(videoEl?: HTMLVideoElement): void {
    const video = videoEl ?? this.videoRef?.nativeElement;
    if (!video) return;
    video.autoplay = true;
    video.playsInline = true;
    video.muted = true;
    video.setAttribute('autoplay', '');
    video.setAttribute('playsinline', '');
    video.setAttribute('muted', '');
  }

  private async loadCameraDevices(video: HTMLVideoElement): Promise<void> {
    if (!navigator.mediaDevices?.enumerateDevices) return;
    try {
      const devices = await navigator.mediaDevices.enumerateDevices();
      const videoInputs = devices
        .filter((d) => d.kind === 'videoinput')
        .map((d, idx) => ({
          deviceId: d.deviceId,
          label: d.label?.trim() || `Camera ${idx + 1}`,
        }));
      this.cameras.set(videoInputs);

      const activeId = this.getActiveVideoTrack(video)?.getSettings?.().deviceId;
      if (activeId) {
        this.selectedDeviceId.set(activeId);
      } else if (!this.selectedDeviceId() && videoInputs.length > 0) {
        this.selectedDeviceId.set(videoInputs[0].deviceId);
      }
    } catch {
      // Bỏ qua nếu trình duyệt không cho liệt kê thiết bị
    }
  }

  private detectTorchCapability(video: HTMLVideoElement): void {
    const track = this.getActiveVideoTrack(video);
    try {
      const caps = track?.getCapabilities?.() as { torch?: boolean } | undefined;
      this.torchSupported.set(caps?.torch === true);
    } catch {
      this.torchSupported.set(false);
    }
    this.torchEnabled.set(false);
  }

  private getActiveVideoTrack(videoEl?: HTMLVideoElement): MediaStreamTrack | undefined {
    const video = videoEl ?? this.videoRef?.nativeElement;
    const stream = video?.srcObject as MediaStream | null;
    return stream?.getVideoTracks?.()[0];
  }

  private triggerFeedback(): void {
    if (typeof navigator !== 'undefined' && typeof navigator.vibrate === 'function') {
      try {
        navigator.vibrate(70);
      } catch {
        // Bỏ qua trên thiết bị/trình duyệt không hỗ trợ rung
      }
    }
    this.playBeep();
  }

  private unlockAudio(): void {
    if (typeof window === 'undefined') return;
    const Ctor =
      window.AudioContext ||
      (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctor) return;
    try {
      if (!this.audioCtx) {
        this.audioCtx = new Ctor();
      }
      if (this.audioCtx.state === 'suspended') {
        void this.audioCtx.resume().catch(() => undefined);
      }
    } catch {
      // Bỏ qua nếu trình duyệt chặn AudioContext
    }
  }

  private playBeep(): void {
    if (!this.audioCtx) return;
    try {
      if (this.audioCtx.state === 'suspended') {
        void this.audioCtx.resume().catch(() => undefined);
      }
      const now = this.audioCtx.currentTime;
      const osc = this.audioCtx.createOscillator();
      const gain = this.audioCtx.createGain();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(880, now);
      gain.gain.setValueAtTime(0.08, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.09);
      osc.connect(gain);
      gain.connect(this.audioCtx.destination);
      osc.start(now);
      osc.stop(now + 0.09);
    } catch {
      // Bỏ qua lỗi phát âm thanh
    }
  }

  private stopCamera(): void {
    this.torchSupported.set(false);
    this.torchEnabled.set(false);
    try {
      this.controls?.stop();
    } catch {
      // bỏ qua lỗi khi dừng camera
    }
    this.controls = null;
    this.stopStreamTracks(this.videoRef?.nativeElement);
  }

  private stopStreamTracks(video?: HTMLVideoElement): void {
    if (video?.srcObject) {
      const stream = video.srcObject as MediaStream;
      stream.getTracks().forEach((track) => track.stop());
      video.srcObject = null;
    }
  }
}
