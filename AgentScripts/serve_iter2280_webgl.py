import http.server
import os
import socketserver

ROOT = r"C:\Users\thoma\space-and-crafts\Builds\Iter2280-SplatBackwardCapBill-WebGL"
PORT = 8083

class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)
    def guess_type(self, path):
        if path.endswith(".js.gz"):
            return "application/javascript"
        if path.endswith(".wasm.gz"):
            return "application/wasm"
        if path.endswith(".data.gz"):
            return "application/octet-stream"
        if path.endswith(".js"):
            return "application/javascript"
        if path.endswith(".wasm"):
            return "application/wasm"
        return super().guess_type(path)
    def end_headers(self):
        if self.path.split("?", 1)[0].endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Access-Control-Allow-Origin", "*")
        super().end_headers()

with socketserver.TCPServer(("", PORT), Handler) as httpd:
    print(f"serving {ROOT} on {PORT}", flush=True)
    httpd.serve_forever()
