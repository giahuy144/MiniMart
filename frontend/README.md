# MinimartClient

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 21.2.27.

## Development server

To start a local development server, run:

```bash
ng serve
```

Once the server is running, open your browser and navigate to `http://localhost:4200/`. The application will automatically reload whenever you modify any of the source files.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Vitest](https://vitest.dev/) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

For end-to-end (e2e) testing, run:

```bash
ng e2e
```

Angular CLI does not come with an end-to-end testing framework by default. You can choose one that suits your needs.

## Additional Resources

For more information on using the Angular CLI, including detailed command references, visit the [Angular CLI Overview and Command Reference](https://angular.dev/tools/cli) page.

## Chatbot AI local (MiniMart)

Chatbot nằm ở góc dưới bên phải giao diện (`src/app/shared/components/chatbot/chatbot.component.ts`).
UI gọi `ChatbotApiService` (`src/app/core/services/chatbot-api.service.ts`) → `POST /chatbot-api/chat`,
được dev server chuyển tiếp qua `proxy.conf.json` tới bridge Python `chatbot-lab/chatbot_api.py`
(`http://localhost:5099`) → `chatbot-lab/chatbot_lab.py` → Ollama + API Gateway.

Để chatbot trả lời thật, cần chạy trước khi `npm start`:
```powershell
# Cửa sổ 1: API Gateway + Product/Inventory/Promotion services (cổng 5000-5004)
# Cửa sổ 2: HTTP bridge của chatbot-lab
$env:MINIMART_TOKEN = "<JWT_ADMIN_OR_CASHIER>"   # cần cho câu hỏi tồn kho / khuyến mãi
$env:OLLAMA_MODEL = "qwen3.5:4b"
python chatbot-lab/chatbot_api.py --port 5099
# Cửa sổ 3
cd frontend
npm start
```
Kiểm tra bridge: `GET http://localhost:5099/chatbot-api/health` hoặc
`GET http://localhost:4200/chatbot-api/health` (qua proxy).
Chi tiết đầy đủ về chatbot xem mục 13 trong `README.md` ở thư mục gốc và `chatbot-lab/README.md`.
