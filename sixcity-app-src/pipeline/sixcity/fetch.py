"""Stage 1: download each raw source once and record its checksum."""
import datetime, hashlib, json, pathlib, ssl, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor

try:
    import certifi
    TLS = ssl.create_default_context(cafile=certifi.where())
except ImportError:
    TLS = ssl.create_default_context()

ROOT = pathlib.Path(__file__).resolve().parents[2]
RAW, MANIFEST = ROOT / "data/raw", ROOT / "data/sources.json"


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        while chunk := f.read(1 << 20):
            h.update(chunk)
    return h.hexdigest()


def fetch(src):
    dest = RAW / src["file"]
    if not dest.exists():
        part = dest.with_suffix(dest.suffix + ".part")
        req = urllib.request.Request(src["url"], headers={"User-Agent": "map-data-fetch/1.0"})
        with urllib.request.urlopen(req, timeout=120, context=TLS) as r, open(part, "wb") as f:
            while chunk := r.read(1 << 20):
                f.write(chunk)
        part.rename(dest)
        src["fetched"] = datetime.date.today().isoformat()
    digest = sha256(dest)
    if src.get("sha256") and src["sha256"] != digest:
        raise SystemExit(f"checksum mismatch: {dest.name}")
    src["sha256"], src["bytes"] = digest, dest.stat().st_size
    print(f"ok {dest.name} {src['bytes'] / 1e6:.0f} MB", flush=True)
    return src


def main():
    RAW.mkdir(parents=True, exist_ok=True)
    sources = json.loads(MANIFEST.read_text())
    with ThreadPoolExecutor(3) as ex:
        sources["sources"] = list(ex.map(fetch, sources["sources"]))
    MANIFEST.write_text(json.dumps(sources, indent=2) + "\n")


if __name__ == "__main__":
    sys.exit(main())
