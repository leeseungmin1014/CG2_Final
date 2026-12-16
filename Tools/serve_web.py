"""Unity Web 빌드용 로컬 서버 — Build And Run 대신 쓴다.
Brotli(.br) · gzip(.gz) 파일에 Content-Encoding 헤더를 붙여야 Decompression Fallback 없이 열린다.
사용: python Tools/serve_web.py Builds/Web_A_release 8080
"""
import http.server, os, sys

TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream",
         ".json": "application/json", ".html": "text/html", ".css": "text/css", ".png": "image/png", ".ico": "image/x-icon"}

class Handler(http.server.SimpleHTTPRequestHandler):
    def guess_type(self, path):
        base, ext = os.path.splitext(path)
        if ext in (".br", ".gz"):
            ext = os.path.splitext(base)[1]
        return TYPES.get(ext, super().guess_type(path))

    def end_headers(self):
        p = self.path.split("?")[0]
        if p.endswith(".br"):
            self.send_header("Content-Encoding", "br")
        elif p.endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cache-Control", "no-store")   # 첫 화면 시간을 매번 캐시 없이
        super().end_headers()

    def do_GET(self):
        # 측정용: 첫 화면(Unity 인스턴스 준비 = 첫 프레임 그린 뒤) 시각을 콘솔에 남긴다. 빌드 파일은 바꾸지 않는다.
        if self.path.split("?")[0] in ("/", "/index.html"):
            html = open("index.html", encoding="utf-8").read().replace(
                ".then((unityInstance) => {",
                ".then((unityInstance) => { console.log('[CG2FIRST] ' + performance.now().toFixed(0));", 1)
            body = html.encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        super().do_GET()

    def log_message(self, *a):
        pass

if __name__ == "__main__":
    root, port = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 8080
    os.chdir(root)
    http.server.ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
