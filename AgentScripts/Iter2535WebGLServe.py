from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer


class Handler(SimpleHTTPRequestHandler):
    def guess_type(self, path):
        if path.endswith(".data.gz"):
            return "application/octet-stream"
        if path.endswith(".wasm.gz"):
            return "application/wasm"
        if path.endswith(".js.gz"):
            return "application/javascript"
        return super().guess_type(path)

    def end_headers(self):
        if self.path.endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        super().end_headers()


server = ThreadingHTTPServer(
    ("127.0.0.1", 49341),
    partial(
        Handler,
        directory=r"C:\Users\thoma\space-and-crafts\Builds\Iter2535-ResponsiveCanvas-Profiled-WebGL",
    ),
)
print("Serving Iter2535 at http://127.0.0.1:49341/", flush=True)
server.serve_forever()

