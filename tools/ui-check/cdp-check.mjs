import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname } from 'node:path';

/**
 * Script chụp ảnh màn hình bằng Chrome headless qua CDP (WebSocket có sẵn của Node 22+),
 * không cần cài Playwright hay thư viện ngoài vào dự án.
 *
 * Cách chạy:
 *   node tools/ui-check/cdp-check.mjs <url> <output-png> [width] [height]
 */
const url = process.argv[2] || 'http://localhost:4200/register';
const outPath = process.argv[3] || 'docs/ui-parity/angular-register-phone-1366.png';
const width = Number(process.argv[4] || 1366);
const height = Number(process.argv[5] || 900);
const chromePath = process.env.CHROME_PATH || 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
const port = 9222;

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const chrome = spawn(
  chromePath,
  [
    '--headless=new',
    '--disable-gpu',
    '--no-sandbox',
    `--remote-debugging-port=${port}`,
    `--window-size=${width},${height}`,
    'about:blank',
  ],
  { stdio: 'ignore' },
);

async function cdpCall(ws, id, method, params = {}) {
  ws.send(JSON.stringify({ id, method, params }));
  return new Promise((resolve, reject) => {
    const onMsg = (evt) => {
      const msg = JSON.parse(evt.data);
      if (msg.id === id) {
        ws.removeEventListener('message', onMsg);
        if (msg.error) reject(new Error(JSON.stringify(msg.error)));
        else resolve(msg.result);
      }
    };
    ws.addEventListener('message', onMsg);
  });
}

try {
  let target;
  for (let i = 0; i < 20; i++) {
    try {
      const res = await fetch(`http://127.0.0.1:${port}/json/list`);
      const list = await res.json();
      target = list.find((t) => t.type === 'page') || list[0];
      if (target) break;
    } catch {}
    await sleep(300);
  }
  if (!target) throw new Error('Không kết nối được Chrome DevTools.');

  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((res, rej) => {
    ws.addEventListener('open', res, { once: true });
    ws.addEventListener('error', rej, { once: true });
  });

  await cdpCall(ws, 1, 'Page.enable');
  await cdpCall(ws, 2, 'Emulation.setDeviceMetricsOverride', {
    width, height, deviceScaleFactor: 1, mobile: false,
  });
  await cdpCall(ws, 3, 'Page.navigate', { url });
  await sleep(2500);

  const evalRes = await cdpCall(ws, 4, 'Runtime.evaluate', {
    expression: `JSON.stringify({
      href: location.href,
      title: document.title,
      hasPhoneInput: !!document.querySelector('input[name="phoneNumber"]'),
      bodyTextLen: document.body.innerText.trim().length,
      bodySample: document.body.innerText.trim().slice(0, 200)
    })`,
  });
  console.log('DOM:', evalRes?.result?.value);

  const shot = await cdpCall(ws, 5, 'Page.captureScreenshot', { format: 'png' });
  mkdirSync(dirname(outPath), { recursive: true });
  writeFileSync(outPath, Buffer.from(shot.data, 'base64'));
  console.log('SAVED:', outPath);

  ws.close();
} finally {
  chrome.kill();
}
