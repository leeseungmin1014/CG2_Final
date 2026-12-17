"""Web 빌드 화면 캡처 · 플레이 GIF — Chrome DevTools 프로토콜(표준 라이브러리 WebSocket) + Pillow.
사용: python Tools/capture_web.py http://127.0.0.1:8080 Docs
  1) 새 프로필 Chrome(1280×720)으로 연다  2) 로딩 뒤 캔버스를 눌러 포커스  3) 화면 캡처 web_screen.png
  4) WASD로 움직이며 20초 녹화 → play.gif (640px · 10fps)
"""
import base64, io, json, os, random, socket, struct, subprocess, sys, tempfile, time, urllib.request
from PIL import Image

CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
PORT = 9333


class WS:
    def __init__(self, url):
        host_port, path = url[len("ws://"):].split("/", 1)
        host, port = host_port.split(":")
        self.s = socket.create_connection((host, int(port)))
        key = base64.b64encode(os.urandom(16)).decode()
        self.s.sendall((f"GET /{path} HTTP/1.1\r\nHost: {host_port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                        f"Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n").encode())
        resp = b""
        while b"\r\n\r\n" not in resp:
            resp += self.s.recv(1)
        assert b" 101 " in resp.split(b"\r\n")[0], resp
        self.id = 0
        self.events = []

    def _recv_exact(self, n):
        b = b""
        while len(b) < n:
            chunk = self.s.recv(n - len(b))
            if not chunk:
                raise ConnectionError
            b += chunk
        return b

    def _recv_msg(self):
        data = b""
        while True:
            h = self._recv_exact(2)
            fin, ln = h[0] & 0x80, h[1] & 0x7F
            if ln == 126:
                ln = struct.unpack(">H", self._recv_exact(2))[0]
            elif ln == 127:
                ln = struct.unpack(">Q", self._recv_exact(8))[0]
            data += self._recv_exact(ln)
            if fin:
                return json.loads(data)

    def send(self, method, params=None, wait=True):
        self.id += 1
        payload = json.dumps({"id": self.id, "method": method, "params": params or {}}).encode()
        mask = os.urandom(4)
        n = len(payload)
        head = bytes([0x81]) + (bytes([0x80 | n]) if n < 126 else
                                bytes([0x80 | 126]) + struct.pack(">H", n) if n < 65536 else
                                bytes([0x80 | 127]) + struct.pack(">Q", n))
        self.s.sendall(head + mask + bytes(b ^ mask[i % 4] for i, b in enumerate(payload)))
        if not wait:
            return None
        while True:
            m = self._recv_msg()
            if m.get("id") == self.id:
                return m.get("result", m)
            self.events.append(m)

    def poll(self, timeout):
        self.s.settimeout(timeout)
        try:
            m = self._recv_msg()
            self.events.append(m)
        except (socket.timeout, TimeoutError):
            pass
        finally:
            self.s.settimeout(None)


KEYS = {"w": ("KeyW", 87), "a": ("KeyA", 65), "s": ("KeyS", 83), "d": ("KeyD", 68)}


def key(ws, k, down):
    code, vk = KEYS[k]
    ws.send("Input.dispatchKeyEvent", {"type": "keyDown" if down else "keyUp", "key": k, "code": code,
                                       "windowsVirtualKeyCode": vk, "nativeVirtualKeyCode": vk,
                                       **({"text": k} if down else {})}, wait=False)


def main(url, out):
    os.makedirs(out, exist_ok=True)
    prof = tempfile.mkdtemp(prefix="cg2_cap_")
    chrome = subprocess.Popen([CHROME, f"--user-data-dir={prof}", f"--remote-debugging-port={PORT}", "--no-first-run",
                               "--no-default-browser-check", "--disable-extensions", "--window-position=0,0",
                               "--window-size=1280,720", "--new-window", url])
    try:
        for _ in range(50):
            try:
                tabs = json.load(urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json"))
                page = next(t for t in tabs if t["type"] == "page" and t["url"].startswith(url))
                break
            except Exception:
                time.sleep(0.3)
        ws = WS(page["webSocketDebuggerUrl"])
        ws.send("Page.enable")
        time.sleep(8)  # 로딩 + 게임 시작
        rect = ws.send("Runtime.evaluate", {"expression": "JSON.stringify(document.querySelector('#unity-canvas').getBoundingClientRect())",
                                            "returnByValue": True})["result"]["value"]
        r = json.loads(rect)
        cx, cy = r["x"] + r["width"] / 2, r["y"] + r["height"] / 2
        for t in ("mousePressed", "mouseReleased"):
            ws.send("Input.dispatchMouseEvent", {"type": t, "x": cx, "y": cy, "button": "left", "clickCount": 1})
        clip = {"x": r["x"], "y": r["y"], "width": r["width"], "height": r["height"], "scale": 1}

        # 녹화: 스크린캐스트 프레임을 받으며 WASD 입력
        ws.send("Page.startScreencast", {"format": "jpeg", "quality": 80, "everyNthFrame": 2})
        frames, rng = [], random.Random(7)
        t0 = time.time(); next_move = t0; held = None; shot_done = False
        while time.time() - t0 < 20:
            if time.time() >= next_move:
                if held:
                    key(ws, held, False)
                held = rng.choice("wasd"); key(ws, held, True)
                next_move = time.time() + rng.uniform(0.6, 1.4)
            ws.poll(0.05)
            while ws.events:
                e = ws.events.pop(0)
                if e.get("method") == "Page.screencastFrame":
                    p = e["params"]
                    frames.append((p["metadata"]["timestamp"], base64.b64decode(p["data"])))
                    ws.send("Page.screencastFrameAck", {"sessionId": p["sessionId"]}, wait=False)
            if not shot_done and time.time() - t0 > 8:
                png = ws.send("Page.captureScreenshot", {"format": "png", "clip": clip})["data"]
                open(os.path.join(out, "web_screen.png"), "wb").write(base64.b64decode(png))
                shot_done = True
        if held:
            key(ws, held, False)
        ws.send("Page.stopScreencast")

        # GIF: 10fps로 고르게 뽑고 캔버스만 잘라 640px로
        dpr = ws.send("Runtime.evaluate", {"expression": "window.devicePixelRatio", "returnByValue": True})["result"]["value"]
        print(f"frames {len(frames)} · dpr {dpr}")
        start, end = frames[0][0], frames[-1][0]
        picked, i, t = [], 0, start
        while t <= end:
            while i + 1 < len(frames) and frames[i + 1][0] <= t:
                i += 1
            picked.append(frames[i][1]); t += 0.1
        vw = ws.send("Runtime.evaluate", {"expression": "innerWidth", "returnByValue": True})["result"]["value"]
        imgs = []
        for b in picked:
            im = Image.open(io.BytesIO(b)).convert("RGB")
            scale = im.width / vw   # 스크린캐스트 = 뷰포트 전체 이미지 → 캔버스 영역만 자른다
            box = tuple(int(v * scale) for v in (r["x"], r["y"], r["x"] + r["width"], r["y"] + r["height"]))
            im = im.crop(box).resize((640, int(640 * r["height"] / r["width"])), Image.LANCZOS)
            imgs.append(im.quantize(colors=128, method=Image.Quantize.MEDIANCUT))
        imgs[0].save(os.path.join(out, "play.gif"), save_all=True, append_images=imgs[1:], duration=100, loop=0, optimize=True)
        print(f"gif {len(imgs)} frames · {os.path.getsize(os.path.join(out, 'play.gif')) / 1e6:.1f} MB · png {os.path.getsize(os.path.join(out, 'web_screen.png')) / 1e3:.0f} KB")
    finally:
        subprocess.run(["taskkill", "/T", "/F", "/PID", str(chrome.pid)], capture_output=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "Docs")
