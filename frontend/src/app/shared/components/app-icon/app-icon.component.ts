import { Component, input } from '@angular/core';

const ICON_PATHS: Record<string, string> = {
  store: 'M3 10h18M4 10v11h16V10M3 3h18l1 7c-1 3-4 3-5 0-1 3-4 3-5 0-1 3-4 3-5 0-1 3-4 3-5 0l1-7ZM9 21v-7h6v7',
  grid: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  cart: 'M2 3h3l3 12h11l3-9H6M9 20h.01M18 20h.01',
  box: 'm12 3 9 5v9l-9 5-9-5V8l9-5Zm0 9v10M3 8l9 5 9-5M7 5l10 6',
  warehouse: 'M3 21V7l9-5 9 5v14M7 21V11h10v10M7 15h10M7 18h10',
  tag: 'M3 3h8l10 10-8 8L3 11V3ZM7 7h.01',
  users: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM22 21v-2a4 4 0 0 0-3-3.87M16 3a4 4 0 0 1 0 8',
  receipt: 'M5 3l2 1 2-1 3 1 3-1 2 1 2-1v19l-3-2-4 2-4-2-3 2V3Zm3 5h8M8 12h8M8 16h5',
  chart: 'M3 3v18h18M7 16v-4M12 16V7M17 16v-7',
  settings: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8ZM9 3h6l1 3 3 1 2 5-2 5-3 1-1 3H9l-1-3-3-1-2-5 2-5 3-1 1-3Z',
  search: 'm21 21-5-5M10 18a8 8 0 1 0 0-16 8 8 0 0 0 0 16',
  chevron: 'm9 5 7 7-7 7',
  down: 'm6 9 6 6 6-6',
  plus: 'M12 5v14M5 12h14',
  minus: 'M5 12h14',
  close: 'm6 6 12 12M6 18 18 6',
  trash: 'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7',
  bell: 'M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4',
  mail: 'M4 4h16c1.1 0 2 .9 2 2v12c0 1.1-.9 2-2 2H4c-1.1 0-2-.9-2-2V6c0-1.1.9-2 2-2zM22 6l-10 7L2 6',
  help: 'M9 9a3 3 0 0 1 6 0c0 2-3 2-3 4M12 17h.01M22 12a10 10 0 1 0-20 0 10 10 0 0 0 20 0',
  logout: 'M9 3H3v18h6M9 12h13m-5-5 5 5-5 5',
  scan: 'M8 3H3v5M16 3h5v5M3 16v5h5M16 21h5v-5M7 7v10M10 7v10M14 7v10M17 7v10',
  card: 'M2 5h20v14H2zM2 10h20M6 15h3',
  cash: 'M2 6h20v13H2zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6M5 9h.01M19 16h.01',
  bank: 'm3 8 9-5 9 5H3Zm2 3v7M10 11v7M15 11v7M20 11v7M2 21h20',
  check: 'm5 12 4 4L19 6',
  clock: 'M12 7v5l3 2M22 12a10 10 0 1 0-20 0 10 10 0 0 0 20 0',
  menu: 'M4 6h16M4 12h16M4 18h16',
  list: 'M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01',
  leaf: 'M20 3C7 2 1 8 5 15s16 4 15-12ZM3 21 16 8',
  arrow: 'M5 12h14m-5-5 5 5-5 5',
  print: 'M6 9V3h12v6M6 18H3v-8h18v8h-3M6 14h12v8H6z',
  download: 'M12 3v12m-5-5 5 5 5-5M3 16v5h18v-5',
  alert: 'M12 9v4M12 17h.01M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z',
};

/**
 * Component hiển thị icon SVG outline tái sử dụng (không trùng shared/icon.ts).
 */
@Component({
  selector: 'app-icon',
  standalone: true,
  host: {
    class: 'app-icon',
    '[style.width.px]': 'size()',
    '[style.height.px]': 'size()',
  },
  styles: [
    `
      :host {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        flex-shrink: 0;
        vertical-align: middle;
      }
      svg {
        width: 100%;
        height: 100%;
      }
    `,
  ],
  template: `
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="1.65"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
    >
      <path [attr.d]="pathFor(name())" />
    </svg>
  `,
})
export class AppIconComponent {
  readonly name = input<string>('box');
  readonly size = input<number>(20);

  pathFor(name: string): string {
    return ICON_PATHS[name] ?? ICON_PATHS['box'];
  }
}
