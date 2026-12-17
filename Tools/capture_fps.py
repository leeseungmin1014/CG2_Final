"""수업 대안 측정: Chrome F12 → Rendering → Frame Rendering Stats 오버레이를 켜고 화면을 찍는다.
사용: python Tools/capture_fps.py http://127.0.0.1:8081 Docs/fps_A.png [--uncapped]
"""
import base64, json, os, subprocess, sys, tempfile, time, urllib.request
sys.path.insert(0, os.path.dirname(__file__))
from capture_web import WS, CHROME

url, out = sys.argv[1], sys.argv[2]
extra = ["--disable-gpu-vsync", "--disable-frame-rate-limit"] if "--uncapped" in sys.argv else []
PORT = 9334
prof = tempfile.mkdtemp(prefix="cg2_fps_")
ch = subprocess.Popen([CHROME, f"--user-data-dir={prof}", f"--remote-debugging-port={PORT}", "--no-first-run",
                       "--no-default-browser-check", "--disable-extensions", "--window-position=0,0",
                       "--window-size=1280,720", "--new-window", *extra, url])
try:
    for _ in range(50):
        try:
            page = next(t for t in json.load(urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json"))
                        if t["type"] == "page" and t["url"].startswith(url)); break
        except Exception:
            time.sleep(0.3)
    ws = WS(page["webSocketDebuggerUrl"])
    ws.send("Overlay.enable")
    ws.send("Overlay.setShowFPSCounter", {"show": True})
    time.sleep(25)   # 로딩 + 측정 중반(10초 폭발 이후)
    png = ws.send("Page.captureScreenshot", {"format": "png"})["data"]
    open(out, "wb").write(base64.b64decode(png))
    print(out, os.path.getsize(out))
finally:
    subprocess.run(["taskkill", "/T", "/F", "/PID", str(ch.pid)], capture_output=True)
