"""WebGL のビルドを手元で開くためのサーバー。

Decompression Fallback を使わない（unityroom の決まり）ので、.gz のファイルに
Content-Encoding: gzip を付けて返す。unityroom と同じ条件で確かめられる。
使い方：python3 tools/serve.py [フォルダ] [ポート]
"""
import http.server
import mimetypes
import os
import sys

ROOT = sys.argv[1] if len(sys.argv) > 1 else "build/webgl"
PORT = int(os.environ.get("PORT") or (sys.argv[2] if len(sys.argv) > 2 else 8123))

TYPES = {".wasm": "application/wasm", ".js": "application/javascript", ".data": "application/octet-stream"}


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=ROOT, **k)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def guess_type(self, path):
        if path.endswith(".gz"):
            base = path[:-3]
            for ext, t in TYPES.items():
                if base.endswith(ext):
                    return t
            return mimetypes.guess_type(base)[0] or "application/octet-stream"
        return super().guess_type(path)

    def send_head(self):
        path = self.translate_path(self.path)
        if path.endswith(".gz") and os.path.isfile(path):
            f = open(path, "rb")
            self.send_response(200)
            self.send_header("Content-Type", self.guess_type(path))
            self.send_header("Content-Encoding", "gzip")
            self.send_header("Content-Length", str(os.fstat(f.fileno()).st_size))
            self.end_headers()
            return f
        return super().send_head()


if __name__ == "__main__":
    print(f"http://localhost:{PORT}/  ({ROOT})")
    http.server.ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
