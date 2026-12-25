"""HTTP bridge tạm cho chatbot-lab để giao diện Angular gọi thử.

Chạy:
    $env:OLLAMA_MODEL = "qwen3.5:4b"
    $env:MINIMART_TOKEN = "<JWT tùy chọn>"  # cần cho tồn kho / khuyến mãi
    python chatbot-lab/chatbot_api.py --port 5099

API:
    GET  /chatbot-api/health
    POST /chatbot-api/chat   body: {"message": "..."}
"""

from __future__ import annotations

import argparse
import json
import os
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

sys.path.insert(0, str(Path(__file__).resolve().parent))
import chatbot_lab  # noqa: E402

MAX_MESSAGE_LENGTH = 1000
MAX_BODY_BYTES = 32 * 1024


def _json_bytes(payload: dict[str, Any]) -> bytes:
    return json.dumps(payload, ensure_ascii=False).encode("utf-8")


class ChatbotApiHandler(BaseHTTPRequestHandler):
    server_version = "MiniMartChatbotLab/1.0"
    protocol_version = "HTTP/1.1"

    def log_message(self, format: str, *args: Any) -> None:
        sys.stderr.write("[chatbot-api] " + (format % args) + "\n")

    def _send_json(self, status: int, payload: dict[str, Any]) -> None:
        body = _json_bytes(payload)
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Headers", "Content-Type, Authorization")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        self.end_headers()
        self.wfile.write(body)

    def do_OPTIONS(self) -> None:  # noqa: N802
        self.send_response(204)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Headers", "Content-Type, Authorization")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        self.send_header("Access-Control-Max-Age", "600")
        self.send_header("Content-Length", "0")
        self.end_headers()

    def do_GET(self) -> None:  # noqa: N802
        path = urlparse(self.path).path.rstrip("/")
        if path in ("/health", "/chatbot-api/health", "/api/chatbot/health"):
            self._send_json(
                200,
                {
                    "success": True,
                    "message": "OK",
                    "data": {
                        "service": "miniMart-chatbot-lab",
                        "model": chatbot_lab.OLLAMA_MODEL,
                        "ollama_url": chatbot_lab.OLLAMA_URL,
                        "gateway_url": chatbot_lab.GATEWAY_URL,
                    },
                    "errors": None,
                },
            )
            return
        self._send_json(
            404,
            {"success": False, "message": "Không tìm thấy endpoint.", "data": None, "errors": ["not_found"]},
        )

    def do_POST(self) -> None:  # noqa: N802
        path = urlparse(self.path).path.rstrip("/")
        if path not in ("/chat", "/chatbot-api/chat", "/api/chatbot/chat"):
            self._send_json(
                404,
                {"success": False, "message": "Không tìm thấy endpoint.", "data": None, "errors": ["not_found"]},
            )
            return

        try:
            length = int(self.headers.get("Content-Length") or "0")
        except ValueError:
            length = 0
        if length <= 0 or length > MAX_BODY_BYTES:
            self._send_json(
                400,
                {"success": False, "message": "Body JSON không hợp lệ.", "data": None, "errors": ["invalid_body"]},
            )
            return

        raw = self.rfile.read(length)
        try:
            payload = json.loads(raw.decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError):
            self._send_json(
                400,
                {"success": False, "message": "Body phải là JSON UTF-8.", "data": None, "errors": ["invalid_json"]},
            )
            return

        message = ""
        if isinstance(payload, dict):
            message = payload.get("message") or payload.get("question") or ""
        if not isinstance(message, str):
            message = ""
        message = message.strip()
        if not message:
            self._send_json(
                400,
                {"success": False, "message": "Vui lòng nhập câu hỏi.", "data": None, "errors": ["empty_message"]},
            )
            return
        if len(message) > MAX_MESSAGE_LENGTH:
            self._send_json(
                400,
                {
                    "success": False,
                    "message": f"Câu hỏi tối đa {MAX_MESSAGE_LENGTH} ký tự.",
                    "data": None,
                    "errors": ["message_too_long"],
                },
            )
            return

        try:
            result = chatbot_lab.ask_once(message)
        except Exception as exc:  # pragma: no cover - phòng thủ cho bridge local
            self._send_json(
                500,
                {"success": False, "message": f"Lỗi xử lý chatbot: {exc}", "data": None, "errors": ["internal_error"]},
            )
            return

        answer = (result.get("answer") or "").strip()
        error = result.get("error")
        if not answer:
            self._send_json(
                502,
                {
                    "success": False,
                    "message": str(error or "Trợ lý chưa trả lời được."),
                    "data": None,
                    "errors": ["empty_answer"],
                },
            )
            return

        self._send_json(
            200,
            {
                "success": True,
                "message": "OK",
                "data": {
                    "answer": answer,
                    "elapsed_s": result.get("elapsed_s", 0.0),
                    "tools": [c.get("name") for c in result.get("calls", [])],
                },
                "errors": None,
            },
        )


def _configure_stdio() -> None:
    """Tránh UnicodeEncodeError khi console/redirect dùng code page cp1258."""
    for stream in (sys.stdout, sys.stderr):
        reconfigure = getattr(stream, "reconfigure", None)
        if callable(reconfigure):
            reconfigure(encoding="utf-8", errors="replace")


def main() -> int:
    _configure_stdio()
    parser = argparse.ArgumentParser(description="HTTP bridge tạm cho chatbot-lab")
    parser.add_argument("--host", default=os.environ.get("CHATBOT_API_HOST", "127.0.0.1"))
    parser.add_argument("--port", type=int, default=int(os.environ.get("CHATBOT_API_PORT", "5099")))
    args = parser.parse_args()

    server = ThreadingHTTPServer((args.host, args.port), ChatbotApiHandler)
    print(
        f"Chatbot lab API đang chạy tại http://{args.host}:{args.port} "
        f"(model={chatbot_lab.OLLAMA_MODEL}, token={'có' if chatbot_lab.MINIMART_TOKEN else 'không'})",
        flush=True,
    )
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nĐang dừng chatbot lab API...", flush=True)
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
