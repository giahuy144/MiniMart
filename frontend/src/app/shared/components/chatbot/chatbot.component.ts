import { CommonModule } from '@angular/common';
import { Component, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../../core/services/auth.service';
import { CartService } from '../../../core/services/cart.service';

interface ChatMessage {
  sender: 'bot' | 'user';
  text: string;
}

@Component({
  selector: 'app-chatbot',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="chatbot-root">
      @if (isOpen()) {
        <section class="chat-window" role="dialog" aria-label="Trợ lý MiniMart">
          <header class="chat-header">
            <div>
              <strong>Trợ lý MiniMart</strong>
              <small>Hỗ trợ nhanh theo vai trò</small>
            </div>
            <button type="button" class="chat-close" aria-label="Đóng chat" (click)="isOpen.set(false)">×</button>
          </header>

          <div class="chat-messages">
            @for (msg of messages(); track $index) {
              <div class="chat-msg" [class.user]="msg.sender === 'user'" [class.bot]="msg.sender === 'bot'">
                <div class="chat-bubble">{{ msg.text }}</div>
              </div>
            }
          </div>

          <div class="chat-suggestions">
            @for (q of quickSuggestions(); track q) {
              <button type="button" class="chip" (click)="sendQuery(q)">{{ q }}</button>
            }
          </div>

          <form class="chat-input-row" (ngSubmit)="onSend()">
            <input
              type="text"
              class="mm-input chat-input"
              placeholder="Nhập câu hỏi..."
              [(ngModel)]="draft"
              name="chatDraft"
              aria-label="Nhập câu hỏi"
            />
            <button type="submit" class="mm-btn mm-btn-primary chat-send" [disabled]="!draft.trim()">Gửi</button>
          </form>
        </section>
      }

      <button
        type="button"
        class="chat-fab"
        [attr.aria-label]="isOpen() ? 'Đóng trợ lý MiniMart' : 'Mở trợ lý MiniMart'"
        (click)="toggleOpen()"
      >
        @if (isOpen()) {
          <span>×</span>
        } @else {
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
            <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
          </svg>
        }
      </button>
    </div>
  `,
  styles: [`
    .chatbot-root { position: fixed; right: 20px; bottom: 20px; z-index: 60; font-family: var(--font-family); }
    .chat-fab { width: 52px; height: 52px; border-radius: 50%; border: none; background: var(--color-primary); color: #fff; font-size: 22px; font-weight: 700; cursor: pointer; box-shadow: var(--shadow-md); display: grid; place-items: center; transition: background-color var(--transition-fast), transform var(--transition-fast); }
    .chat-fab:hover { background: var(--color-primary-dark); transform: scale(1.04); }
    .chat-window { position: absolute; right: 0; bottom: 64px; width: min(350px, calc(100vw - 24px)); height: min(460px, calc(100dvh - 110px)); background: var(--bg-surface); border: 1px solid var(--border-color); border-radius: var(--radius-lg); box-shadow: var(--shadow-md); display: flex; flex-direction: column; overflow: hidden; }
    .chat-header { display: flex; justify-content: space-between; align-items: center; padding: 12px 16px; background: var(--color-primary); color: #fff; }
    .chat-header strong { display: block; font-size: 14px; }
    .chat-header small { font-size: 11px; opacity: 0.9; }
    .chat-close { width: 28px; height: 28px; border: none; border-radius: 6px; background: rgba(255,255,255,0.18); color: #fff; font-size: 18px; cursor: pointer; }
    .chat-messages { flex: 1; overflow-y: auto; padding: 12px; display: flex; flex-direction: column; gap: 10px; background: var(--bg-page); }
    .chat-msg { display: flex; }
    .chat-msg.user { justify-content: flex-end; }
    .chat-msg.bot { justify-content: flex-start; }
    .chat-bubble { max-width: 85%; padding: 9px 12px; border-radius: 12px; font-size: 13px; line-height: 1.45; }
    .chat-msg.bot .chat-bubble { background: var(--bg-surface); color: var(--text-primary); border: 1px solid var(--border-color); }
    .chat-msg.user .chat-bubble { background: var(--color-primary); color: #fff; }
    .chat-suggestions { display: flex; flex-wrap: wrap; gap: 6px; padding: 8px 12px; border-top: 1px solid var(--border-color); background: var(--bg-surface); }
    .chip { padding: 4px 10px; border: 1px solid var(--color-primary-border); border-radius: 999px; background: var(--bg-subtle); color: var(--color-primary); font-size: 12px; font-weight: 600; cursor: pointer; }
    .chip:hover { background: var(--color-primary-soft); }
    .chat-input-row { display: flex; gap: 8px; padding: 10px 12px; border-top: 1px solid var(--border-color); background: var(--bg-surface); }
    .chat-input { min-height: 38px; padding: 6px 10px; }
    .chat-send { min-height: 38px; padding: 0 14px; white-space: nowrap; }
  `],
})
export class ChatbotComponent {
  readonly isOpen = signal(false);
  readonly messages = signal<ChatMessage[]>([
    { sender: 'bot', text: 'Xin chào! Tôi là trợ lý MiniMart. Bạn cần hỗ trợ gì hôm nay?' },
  ]);
  draft = '';

  readonly quickSuggestions = computed(() => {
    switch (this.auth.userRole()) {
      case 'Cashier':
        return ['Phím tắt POS', 'Tìm khách thành viên', 'Tra cứu sản phẩm'];
      case 'Stockkeeper':
        return ['Xem hàng sắp hết', 'Cách tạo phiếu nhập kho'];
      case 'Admin':
        return ['Xem báo cáo hôm nay', 'Kiểm tra tồn kho', 'Mở quầy POS'];
      default:
        return ['Tra sản phẩm', 'Kiểm tra giỏ hàng', 'Chính sách giao hàng', 'Xem đơn hàng'];
    }
  });

  constructor(
    private readonly auth: AuthService,
    private readonly cart: CartService,
  ) {}

  toggleOpen(): void {
    this.isOpen.update((v) => !v);
  }

  onSend(): void {
    const text = this.draft.trim();
    if (!text) return;
    this.draft = '';
    this.sendQuery(text);
  }

  sendQuery(query: string): void {
    const reply = this.buildReply(query);
    this.messages.update((list) => [
      ...list,
      { sender: 'user', text: query },
      { sender: 'bot', text: reply },
    ]);
  }

  private buildReply(raw: string): string {
    const q = raw.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
    if (q.includes('gio hang')) {
      const count = this.cart.itemCount();
      return count > 0
        ? `Giỏ hàng của bạn hiện có ${count} sản phẩm với tạm tính ${this.cart.subtotal().toLocaleString('vi-VN')}₫. Bạn có thể vào mục "Giỏ hàng" để xem chi tiết.`
        : 'Giỏ hàng của bạn đang trống. Hãy chọn sản phẩm ở trang "Sản phẩm" để thêm vào giỏ nhé.';
    }
    if (q.includes('san pham') || q.includes('tim')) {
      return 'Bạn có thể vào mục "Sản phẩm", dùng ô tìm kiếm hoặc lọc theo danh mục (Đồ uống, Bánh tươi, Đồ ăn liền, Gia vị, Trái cây).';
    }
    if (q.includes('giao hang') || q.includes('van chuyen')) {
      return 'MiniMart miễn phí giao hàng cho đơn từ 300.000₫. Phí giao hàng cụ thể được hiển thị khi đặt hàng.';
    }
    if (q.includes('don hang')) {
      return 'Bạn có thể theo dõi trạng thái các đơn đã đặt tại mục "Đơn hàng" trên thanh điều hướng.';
    }
    if (q.includes('phim tat') || q.includes('pos')) {
      return 'Phím tắt POS: F2 (Tìm mặt hàng), F4 (Khách thành viên), F7 (Khuyến mãi), F9 (Thanh toán & In hóa đơn).';
    }
    if (q.includes('thanh vien')) {
      return 'Tại quầy POS, nhập số điện thoại khách hàng ở khung bên phải rồi bấm "Tìm" để áp dụng ưu đãi hạng thành viên.';
    }
    if (q.includes('kho') || q.includes('nhap') || q.includes('sap het')) {
      return 'Vào mục "Tồn kho", lọc theo "Chỉ hàng sắp hết" hoặc "Hết hàng", sau đó bấm "Nhập kho" / "Nhập khẩn cấp" để tạo phiếu nhập.';
    }
    if (q.includes('bao cao') || q.includes('doanh thu')) {
      return 'Mục "Báo cáo" hiển thị doanh thu, số hóa đơn, chiết khấu và mặt hàng bán chạy nhất trong ngày.';
    }
    return 'Tôi đã ghi nhận câu hỏi của bạn. Bạn có thể chọn nhanh các gợi ý bên dưới hoặc dùng thanh menu để chuyển tới chức năng cần thiết.';
  }
}
