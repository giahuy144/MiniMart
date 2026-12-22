import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname } from 'node:path';

/**
 * Script chụp ảnh màn hình bằng Chrome headless qua CDP (WebSocket có sẵn của Node 22+),
 * hỗ trợ đăng nhập qua API Gateway để nạp `minimart_token` & `minimart_user` vào `localStorage`.
 *
 * Cách chạy:
 *   node tools/ui-check/cdp-check.mjs <url> <output-png> [width] [height] [email] [password]
 */
const url = process.argv[2] || 'http://127.0.0.1:4200/register';
const outPath = process.argv[3] || 'docs/ui-parity/angular-check.png';
const width = Number(process.argv[4] || 1366);
const height = Number(process.argv[5] || 900);
const email = process.argv[6] || process.env.CDP_EMAIL || '';
const password = process.argv[7] || process.env.CDP_PASSWORD || '';
const apiBase = process.env.API_BASE || 'http://localhost:5000';
const chromePath = process.env.CHROME_PATH || 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
const port = 9222;

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

let authData = null;
if (email && password) {
  const loginRes = await fetch(`${apiBase}/api/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  });
  const loginJson = await loginRes.json();
  if (!loginRes.ok || !loginJson?.success || !loginJson?.data) {
    throw new Error(`Đăng nhập thất bại cho ${email}: ${JSON.stringify(loginJson)}`);
  }
  authData = loginJson.data;
}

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

  let nextId = 3;
  const blockUrlsRaw = process.env.CDP_BLOCK_URLS || '';
  if (blockUrlsRaw) {
    const urls = blockUrlsRaw.split(',').map((u) => u.trim()).filter(Boolean);
    await cdpCall(ws, nextId++, 'Network.enable');
    await cdpCall(ws, nextId++, 'Network.setBlockedURLs', { urls });
  }
  const extraCart = process.env.CDP_SEED_CART || '';
  const rawToken = process.env.CDP_RAW_TOKEN || '';
  const rawUser = process.env.CDP_RAW_USER || '';
  if (authData || extraCart || rawToken) {
    const origin = new URL(url).origin;
    await cdpCall(ws, nextId++, 'Page.navigate', { url: `${origin}/login` });
    await sleep(800);
    const token = authData ? (authData.accessToken || authData.token) : rawToken;
    const storedUser = authData ? JSON.stringify({ ...authData, token }) : rawUser;
    const injectExpr = `
      ${token ? `localStorage.setItem('minimart_token', ${JSON.stringify(token)});` : ''}
      ${storedUser ? `localStorage.setItem('minimart_user', ${JSON.stringify(storedUser)});` : ''}
      ${extraCart ? `localStorage.setItem('minimart_cart', ${JSON.stringify(extraCart)});` : ''}
      'OK';
    `;
    await cdpCall(ws, nextId++, 'Runtime.evaluate', { expression: injectExpr });
  }

  await cdpCall(ws, nextId++, 'Page.navigate', { url });
  await sleep(2600);

  const evalRes = await cdpCall(ws, nextId++, 'Runtime.evaluate', {
    expression: `JSON.stringify({
      href: location.href,
      overflowX: document.documentElement.scrollWidth > document.documentElement.clientWidth,
      scrollWidth: document.documentElement.scrollWidth,
      clientWidth: document.documentElement.clientWidth,
      bodyTextLen: document.body.innerText.trim().length,
      bodySample: document.body.innerText.trim().slice(0, 220)
    })`,
  });
  console.log('DOM:', evalRes?.result?.value);

  const shot = await cdpCall(ws, nextId++, 'Page.captureScreenshot', { format: 'png' });
  mkdirSync(dirname(outPath), { recursive: true });
  writeFileSync(outPath, Buffer.from(shot.data, 'base64'));
  console.log('SAVED:', outPath);

  ws.close();
} finally {
  chrome.kill();
}
