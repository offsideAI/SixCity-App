"""Prints each Unity test result, with the message of anything that did not pass."""
import pathlib, sys
import xml.etree.ElementTree as E
bad = 0
for f in ("editmode", "play1mode", "play2mode", "play3mode", "play4mode"):
    p = pathlib.Path(__file__).parents[1] / f"qa/reports/{f}.xml"
    if not p.exists():
        print(f, "NO RESULTS"); bad = 1
        continue
    cases = list(E.parse(p).getroot().iter("test-case"))
    if not cases:
        print(f, "RAN NO TESTS"); bad = 1
    for t in cases:
        m, ok = t.find(".//message"), t.get("result") == "Passed"
        bad |= not ok
        print(f, t.get("name")[:70], t.get("result"), f"{float(t.get('duration')):.1f}s", "" if ok or m is None else m.text.strip()[:600])
sys.exit(bad)
