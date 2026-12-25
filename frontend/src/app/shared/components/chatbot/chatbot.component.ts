import { CommonModule } from '@angular/common';
import { Component, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../../core/services/auth.service';
import { ChatbotApiService } from '../../../core/services/chatbot-api.service';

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
            @if (isSending()) {
              <div class="chat-msg bot">
                <div class="chat-bubble chat-typing">Đang trả lời...</div>
              </div>
            }
          </div>

          <div class="chat-suggestions">
            @for (q of quickSuggestions(); track q) {
              <button type="button" class="chip" (click)="sendQuery(q)" [disabled]="isSending()">{{ q }}</button>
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
              [disabled]="isSending()"
            />
            <button
              type="submit"
              class="mm-btn mm-btn-primary chat-send"
              [disabled]="!draft.trim() || isSending()"
            >
              {{ isSending() ? 'Đang trả lời' : 'Gửi' }}
            </button>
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
    .chat-bubble { max-width: 85%; padding: 9px 12px; border-radius: 12px; font-size: 13px; line-height: 1.45; white-space: pre-line; }
    .chat-msg.bot .chat-bubble { background: var(--bg-surface); color: var(--text-primary); border: 1px solid var(--border-color); }
    .chat-msg.user .chat-bubble { background: var(--color-primary); color: #fff; }
    .chat-typing { color: var(--text-muted); font-style: italic; }
    .chat-suggestions { display: flex; flex-wrap: wrap; gap: 6px; padding: 8px 12px; border-top: 1px solid var(--border-color); background: var(--bg-surface); }
    .chip { padding: 4px 10px; border: 1px solid var(--color-primary-border); border-radius: 999px; background: var(--bg-subtle); color: var(--color-primary); font-size: 12px; font-weight: 600; cursor: pointer; }
    .chip:hover { background: var(--color-primary-soft); }
    .chip:disabled { opacity: 0.55; cursor: default; }
    .chat-input-row { display: flex; gap: 8px; padding: 10px 12px; border-top: 1px solid var(--border-color); background: var(--bg-surface); }
    .chat-input { min-height: 38px; padding: 6px 10px; }
    .chat-send { min-height: 38px; padding: 0 14px; white-space: nowrap; }
  `],
})
export class ChatbotComponent {
  readonly isOpen = signal(false);
  readonly isSending = signal(false);
  readonly messages = signal<ChatMessage[]>([
    { sender: 'bot', text: 'Xin chào! Tôi là trợ lý MiniMart. Bạn cần hỗ trợ gì hôm nay?' },
  ]);
  draft = '';

  readonly quickSuggestions = computed(() => {
    switch (this.auth.userRole()) {
      case 'Cashier':
        return ['Tìm sữa tươi', 'Nước ngọt dưới 15000', 'Sản phẩm ID 3 còn hàng không?'];
      case 'Stockkeeper':
        return ['Có nước mắm nào bán không?', 'Sản phẩm ID 2 còn hàng không?', 'Có khuyến mãi nào không?'];
      case 'Admin':
        return ['Tìm mì gói dưới 10.000đ', 'Cho xem vài món bánh kẹo', 'Chương trình khuyến mãi đang chạy'];
      default:
        return ['Tìm sữa tươi', 'Nước ngọt dưới 15000', 'Có khuyến mãi nào không?'];
    }
  });

  constructor(
    private readonly auth: AuthService,
    private readonly chatbotApi: ChatbotApiService,
  ) {}

  toggleOpen(): void {
    this.isOpen.update((v) => !v);
  }

  onSend(): void {
    const text = this.draft.trim();
    if (!text || this.isSending()) return;
    this.draft = '';
    this.sendQuery(text);
  }

  sendQuery(query: string): void {
    const text = query.trim();
    if (!text || this.isSending()) return;
    this.messages.update((list) => [...list, { sender: 'user', text }]);
    this.isSending.set(true);
    this.chatbotApi.ask(text).subscribe({
      next: (res) => {
        const answer =
          res.success && res.data?.answer
            ? res.data.answer
            : res.message || 'Xin lỗi, trợ lý chưa có câu trả lời.';
        this.messages.update((list) => [...list, { sender: 'bot', text: answer }]);
        this.isSending.set(false);
      },
      error: () => {
        this.messages.update((list) => [
          ...list,
          {
            sender: 'bot',
            text: 'Chưa kết nối được trợ lý AI local. Hãy chạy "python chatbot-lab/chatbot_api.py --port 5099" rồi thử lại.',
          },
        ]);
        this.isSending.set(false);
      },
    });
  }
}
