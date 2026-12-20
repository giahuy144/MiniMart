import { Component, computed, input } from '@angular/core';

type PackShape = 'carton' | 'can' | 'bottle' | 'water' | 'eggs' | 'yogurt' | 'tissue' | 'bag';

interface PackVisual {
  shape: PackShape;
  color: string;
  label: string;
  sub: string;
}

/**
 * Minh hoạ bao bì sản phẩm SVG cho các role nội bộ (không trùng shared/pack.ts).
 * Ưu tiên hiển thị ảnh thật nếu có `imageUrl`, ngược lại fallback sang SVG.
 */
@Component({
  selector: 'app-pack-illustration',
  standalone: true,
  styles: [
    `
      :host {
        display: block;
        width: 100%;
        height: 100%;
      }
      img,
      svg {
        display: block;
        width: 100%;
        height: 100%;
      }
      img {
        object-fit: cover;
        border-radius: inherit;
      }
    `,
  ],
  template: `
    @if (imageUrl()) {
      <img [src]="imageUrl()!" [alt]="name()" loading="lazy" />
    } @else {
      <svg viewBox="0 0 200 145" role="img" [attr.aria-label]="name()">
        <defs>
          <linearGradient [attr.id]="gradientId" x1="0" y1="0" x2="1" y2="0">
            <stop stop-color="white" stop-opacity="0.5" />
            <stop offset="0.45" stop-color="white" stop-opacity="0" />
            <stop offset="1" stop-color="black" stop-opacity="0.14" />
          </linearGradient>
        </defs>
        <ellipse cx="100" cy="131" rx="43" ry="5" fill="black" opacity="0.07" />
        @switch (visual().shape) {
          @case ('carton') {
            <path d="M72 31 83 14h41l10 17v96H72Z" fill="#fdfefe" stroke="#d4dde1" />
            <path d="M72 31h62v20H72Z" [attr.fill]="visual().color" />
            <path d="m83 14 5 17h46l-10-17Z" fill="#d7e6ee" />
            <path d="M124 31v96h10V31" fill="#d5e0e6" />
            <circle cx="104" cy="25" r="6" fill="#fff" stroke="#ced9df" />
            <text x="99" y="79" fill="#387ba7" font-family="'Be Vietnam Pro', sans-serif" [attr.font-size]="visual().label.length > 5 ? 11 : 18" font-weight="700" text-anchor="middle">{{ visual().label }}</text>
            <text x="99" y="92" fill="#387ba7" font-family="'Be Vietnam Pro', sans-serif" font-size="7.5" text-anchor="middle">{{ visual().sub }}</text>
            <path d="M73 112q20-20 51-5v20H73" fill="#68a15f" />
            <path d="M73 119q32-14 51-5v13H73" fill="#367849" />
          }
          @case ('can') {
            <rect x="77" y="18" width="47" height="111" rx="9" [attr.fill]="visual().color" />
            <rect x="77" y="18" width="47" height="111" rx="9" [attr.fill]="'url(#' + gradientId + ')'" />
            <ellipse cx="100.5" cy="20" rx="22" ry="4" fill="#d4d5d6" />
            <ellipse cx="100" cy="20" rx="13" ry="2" fill="#b7babc" />
            <path d="M78 117q23 7 45 0v6q-23 7-45 0" fill="#e9e3dd" />
            <text x="101" y="74" transform="rotate(-12 101 74)" font-style="italic" font-family="Georgia, serif" font-size="16" font-weight="bold" fill="white" text-anchor="middle">{{ visual().label }}</text>
            <text x="100" y="98" font-size="5" fill="white" text-anchor="middle">{{ visual().sub }}</text>
          }
          @case ('bottle') {
            <rect x="89" y="8" width="23" height="14" rx="3" fill="#478454" />
            <path d="M89 22h23v18q18 12 18 27v57q0 7-8 7H79q-8 0-8-7V67q0-15 18-27Z" [attr.fill]="visual().color" />
            <path d="M89 22h23v18q18 12 18 27v57q0 7-8 7H79q-8 0-8-7V67q0-15 18-27Z" [attr.fill]="'url(#' + gradientId + ')'" />
            <rect x="72" y="64" width="57" height="45" rx="2" fill="#fff9de" />
            <path d="M72 64h57v10H72" fill="#3e8047" />
            <text x="101" y="89" font-family="'Be Vietnam Pro', sans-serif" [attr.font-size]="visual().label.length > 6 ? 9 : 11" font-weight="700" fill="#3e6f39" text-anchor="middle">{{ visual().label }}</text>
            <text x="101" y="100" font-family="'Be Vietnam Pro', sans-serif" font-size="5" fill="#68572f" text-anchor="middle">{{ visual().sub }}</text>
          }
          @case ('water') {
            <rect x="89" y="9" width="22" height="13" rx="3" fill="#cf405e" />
            <path d="M90 22h20v15q14 8 14 24v62q0 9-10 9H85q-10 0-10-9V61q0-16 15-24Z" fill="#d8eff0" stroke="#a5cbd1" />
            <path d="M79 55h41M78 62h43M78 113h43M78 120h43" stroke="#a5cbd1" stroke-width="2" />
            <rect x="75" y="68" width="49" height="36" rx="2" fill="#f4faf7" />
            <path d="m78 79 14-9 8 8 8-6 13 10" fill="#70aaa1" />
            <text x="100" y="93" font-size="14" font-weight="bold" font-style="italic" fill="#d23856" text-anchor="middle">{{ visual().label }}</text>
            <text x="100" y="101" font-size="4.5" fill="#44786e" text-anchor="middle">{{ visual().sub }}</text>
          }
          @case ('eggs') {
            <path d="m48 81 12-26h78l15 26-8 42H55Z" fill="#c9b69b" />
            @for (x of [68, 89, 110, 131]; track x) {
              <ellipse [attr.cx]="x" cy="77" rx="12" ry="18" fill="#e7c69a" stroke="#d4ad7f" />
              <ellipse [attr.cx]="x" cy="96" rx="12" ry="17" fill="#efd6b3" stroke="#d4ad7f" />
            }
            <path d="M87 54h32v70H87Z" fill="#fbf4d3" />
            <text x="103" y="84" font-size="6.5" text-anchor="middle" fill="#ad3e2a" font-weight="bold">{{ visual().label }}</text>
            <text x="103" y="96" font-size="5" text-anchor="middle" fill="#4c6335">{{ visual().sub }}</text>
          }
          @case ('yogurt') {
            <path d="M51 73h42l-5 51H58ZM105 73h43l-6 51h-30Z" fill="#f5f8f7" stroke="#d4dde1" />
            <path d="M49 71h46v9H49ZM103 71h47v9h-47Z" fill="#77a9d1" />
            <path d="M56 91h34l-2 24H58ZM109 91h36l-3 24h-30Z" fill="#4d8dbe" />
            <text x="103" y="63" font-size="8" text-anchor="middle" fill="#38628b">{{ visual().label }}</text>
          }
          @case ('tissue') {
            <path d="m46 58 87-11 24 19-9 58H51Z" fill="#f7f6e9" stroke="#d5d9c5" />
            <path d="m47 79 107-7-7 46-96 4Z" [attr.fill]="visual().color" />
            <text x="101" y="100" font-family="Georgia, serif" font-size="20" font-style="italic" fill="white" text-anchor="middle">{{ visual().label }}</text>
            <text x="101" y="112" font-size="5" fill="white" text-anchor="middle">{{ visual().sub }}</text>
            <path d="M91 51q-5-25 10-27t13 25" fill="#fff" stroke="#e0e3d9" />
          }
          @default {
            <path d="m53 34 9-5 12 3 13-3 13 3 13-3 13 3 13-3 8 5-5 42 5 46-10 4-12-3-13 3-13-3-13 3-13-3-11 3Z" [attr.fill]="visual().color" />
            <path d="m53 34 9-5 12 3 13-3 13 3 13-3 13 3 13-3 8 5-5 42 5 46-10 4-12-3-13 3-13-3-13 3-13-3-11 3Z" [attr.fill]="'url(#' + gradientId + ')'" />
            <path d="M57 39h87M57 117h87" stroke="white" opacity="0.3" stroke-width="3" />
            <ellipse cx="100" cy="78" rx="37" ry="22" fill="#fff4b8" opacity="0.95" />
            <text x="100" y="80" font-family="'Be Vietnam Pro', sans-serif" [attr.font-size]="visual().label.length > 6 ? 11 : 14" font-weight="700" fill="#234f33" text-anchor="middle">{{ visual().label }}</text>
            <text x="100" y="93" font-family="'Be Vietnam Pro', sans-serif" font-size="5.5" fill="#5c6b61" text-anchor="middle">{{ visual().sub }}</text>
          }
        }
      </svg>
    }
  `,
})
export class PackIllustrationComponent {
  readonly name = input<string>('Sản phẩm');
  readonly category = input<string>('');
  readonly imageUrl = input<string | undefined>(undefined);
  readonly mark = input<string>('');
  readonly tone = input<string>('');

  readonly gradientId = `pack-shine-${Math.random().toString(36).slice(2, 9)}`;

  readonly visual = computed<PackVisual>(() => {
    const lower = `${this.name()} ${this.category()}`.toLowerCase();
    const label = (this.mark() || this.name().split(' ').slice(0, 2).join(' ')).slice(0, 10);

    if (lower.includes('sữa chua') || lower.includes('yogurt')) {
      return { shape: 'yogurt', color: '#79a9d1', label: 'SỮA CHUA', sub: 'MINIMART' };
    }
    if (lower.includes('trứng')) {
      return { shape: 'eggs', color: '#a57848', label: 'TRỨNG', sub: 'TƯƠI SẠCH' };
    }
    if (lower.includes('sữa')) {
      return { shape: 'carton', color: '#367ca8', label: label || 'MILK', sub: 'SỮA TƯƠI' };
    }
    if (lower.includes('cola') || lower.includes('lon')) {
      return { shape: 'can', color: '#c93936', label: 'Cola', sub: 'MÁT LẠNH' };
    }
    if (lower.includes('nước khoáng') || lower.includes('lavie') || lower.includes('la vie')) {
      return { shape: 'water', color: '#71afba', label: 'La Vie', sub: 'NƯỚC KHOÁNG' };
    }
    if (lower.includes('mắm') || lower.includes('dầu ăn') || lower.includes('chai') || lower.includes('trà')) {
      return { shape: 'bottle', color: lower.includes('mắm') ? '#9e4e28' : '#78a449', label, sub: 'CHÍNH HÃNG' };
    }
    if (lower.includes('giấy')) {
      return { shape: 'tissue', color: '#4d9672', label: 'Pulppy', sub: 'MỀM MỊN' };
    }

    const toneColor: Record<string, string> = {
      mint: '#4d9672',
      peach: '#d98a5f',
      rose: '#d46b82',
      blue: '#3b74a8',
      sand: '#c99f4c',
      sage: '#6c8754',
    };
    return {
      shape: 'bag',
      color: toneColor[this.tone()] ?? '#548261',
      label,
      sub: (this.category() || 'MINIMART').toUpperCase().slice(0, 14),
    };
  });
}
