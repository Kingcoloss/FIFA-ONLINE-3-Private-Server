"""Add a World Cup button to the game's Single menu (Single > World Cup). An opt-in edit of the
client's data/ui/MenuScreen.big that you run by hand, like tools/fo4_season.py install; play.bat
never runs it.

The client has the whole World Cup mode (WCFrontScreen .. WCRewardScreen, zone "WORLDCUP"), but
this build's main menu (MenuScreen.gfx, MainMenuInfoDefines) lists only League, Cup and Road to
World under Single, and no other screen opens the zone (2026-12-06). install adds a fourth entry
to that list, built like Road to World's, with the zone's first screen as Cup's entry has it:
    new MenuData({at: "/mainmenu/singlemode", name: "worldcup",
                  label: Localization.getLocalizedString("MENU_SCENE_WORLDCUP"),
                  zoneData: new MenuZoneData({zoneID: "WORLDCUP", Screen: "WCFrontScreen.swf",
                                              attachScreen: null, userArgs: null})})
("WORLDCUP" = Enums.ZONE_WC, "WCFrontScreen.swf" = Enums.SCREEN_WC_FRONT.) The Screen matters:
MenuScreen calls ZoneManager.switchZoneTo(zoneID, Screen, userArgs), which turns the menu off and
builds the zone with Screen as its first screen; that screen's configUI turns the menu on again.
Road to World's and League's entries get their screen from CommonSubMenu.ProcessClick, which has
no case for "singlemode/worldcup", so the first build of this tool (Screen null, 2026-12-06) left
a blank zone and a dead menu (reported 2026-12-10). install replaces that old entry: it puts the
backup back first, then adds the entry again. The menu shows an entry
only when the account's features have it (features.mainmenu.singlemode.worldcup), which
http_config.py sends while the World Cup is on (FO3_WORLDCUP=1 or the admin page's World Cup
tab), so the button follows that setting without installing again.

The first install copies MenuScreen.big to backup/wcmenu/; restore puts that copy back.

Usage:  python tools/wc_menu.py status|install|restore [--game <client folder>]
        python tools/wc_menu.py selftest   (run_tests.py: the edit on this PC's client, in memory)
status exits 0 with the button, 1 without, 3 with no client (the admin page's World Cup tab).
"""
import argparse, os, shutil, sys, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
sys.path.insert(0, ROOT)
from fo4_season import _Abc, _Bits, _u30  # noqa: E402  (also puts tools/re on sys.path)

MENU_BIG, MENU_GFX = "data/ui/MenuScreen.big", "data/ui/MenuScreen.gfx"
BACKUP = os.path.join(ROOT, "backup", "wcmenu")
LABEL, ZONE = "MENU_SCENE_WORLDCUP", "WORLDCUP"  # the client's "World Cup" string; Enums.ZONE_WC
SCREEN = "WCFrontScreen.swf"  # Enums.SCREEN_WC_FRONT: the zone's first screen


def worldcup_abc(d, p):
    """(start, end, new bytes) of the ABC block at p with the World Cup entry after Road to
    World's in MainMenuInfoDefines' Single list, or None when it has the entry already."""
    a = _Abc(d, p)
    if LABEL in a.strs:
        return None
    first = {}
    for i, s in enumerate(a.strs):
        first.setdefault(s, i)
    ps = lambda s: b"\x2c" + _u30(first[s])  # pushstring
    for m, (start, end, head, (c0, c1), exc, (t0, t1)) in a.bodies.items():
        code = a.d[c0:c1]
        r = code.find(ps("MENU_SCENE_SUB_RTW")) if "MENU_SCENE_SUB_RTW" in first else -1
        if r < 0 or ps("/mainmenu/singlemode") not in code:
            continue
        # the Road to World entry: from its findpropstrict MenuData to the list's newarray 3
        menudata = [b"\x5d" + _u30(i) for i, x in enumerate(a.mn) if x and a.name(i) == "MenuData"]
        e0 = max(code.rfind(f, 0, r) for f in menudata)
        tail = code.find(b"\x56\x03\x4a", r)  # newarray 3, constructprop (CommonSubMenu)
        assert e0 >= 0 and tail > r, "MainMenuInfoDefines' Single list moved (unknown client version)"
        seg = code[e0:tail]
        z0, z1 = seg.index(ps("zoneID")) + len(ps("zoneID")), seg.index(ps("Screen"))
        assert seg.count(ps("rtw")) == 1 and seg[:z0].count(ps("MENU_SCENE_SUB_RTW")) == 1, "unexpected Road to World entry"
        new_strs = [s for s in ("worldcup", LABEL, ZONE, SCREEN) if s not in first]
        for k, s in enumerate(new_strs):
            first[s] = len(a.strs) + k
        s0 = z1 + len(ps("Screen"))
        assert seg[s0:s0 + 1] == b"\x20", "Road to World's Screen is not null"  # pushnull
        entry = (seg[:z0].replace(ps("rtw"), ps("worldcup")).replace(ps("MENU_SCENE_SUB_RTW"), ps(LABEL))
                 + ps(ZONE) + ps("Screen") + ps(SCREEN) + seg[s0 + 1:])
        code = code[:tail] + entry + b"\x56\x04" + code[tail + 2:]
        grow = len(entry)  # the cinit has no branches; an exception range after the list moves
        body = (_u30(m) + _u30(head[0] + 1) + _u30(head[1]) + _u30(head[2]) + _u30(head[3])
                + _u30(len(code)) + code + _u30(len(exc))
                + b"".join(_u30(v + (grow if k < 3 and v > tail else 0)) for e in exc for k, v in enumerate(e))
                + a.d[t0:t1])
        strs = b"".join(_u30(len(s.encode())) + s.encode() for s in new_strs)
        out = (a.d[p:a.str_count_at] + _u30(len(a.strs) + len(new_strs)) + a.d[a.str_start:a.str_end] + strs
               + a.d[a.str_end:start] + body + a.d[end:a.end])
        return p, a.end, out
    raise SystemExit(f"{MENU_GFX}: the Single menu list was not found (unknown client version)")


def menu_with_worldcup(gfx):
    """MenuScreen.gfx (CFX) with the World Cup entry, or None when it has the entry."""
    assert gfx[:3] == b"CFX", gfx[:3]
    body = zlib.decompress(gfx[8:])
    r = _Bits(body, 0); r.u(4 * r.u(5)); p = r.end() + 4
    while p < len(body):  # the DoABC tag (82: flags, name, ABC) that holds MainMenuInfoDefines
        h = int.from_bytes(body[p:p + 2], "little"); code, ln, hdr = h >> 6, h & 0x3F, 2
        if ln == 0x3F:
            ln, hdr = int.from_bytes(body[p + 2:p + 6], "little"), 6
        q = p + hdr
        abc = body.index(b"\x00", q + 4) + 1 if code == 82 else None
        if abc is not None and any(c[0] == "MainMenuInfoDefines" for c in _Abc(body, abc).classes):
            hit = worldcup_abc(body, abc)
            if hit is None:
                return None
            _, end, new = hit
            assert end == q + ln, "the ABC block does not end its tag"
            payload = body[q:abc] + new
            old = len(body)
            body = body[:p] + (((82 << 6) | 0x3F).to_bytes(2, "little") + len(payload).to_bytes(4, "little")
                               + payload + body[q + ln:])
            # the header's length stops short of the data after the End tag: keep that gap
            size = int.from_bytes(gfx[4:8], "little") + len(body) - old
            return b"CFX" + gfx[3:4] + size.to_bytes(4, "little") + zlib.compress(body, 9)
        p = q + ln
    raise SystemExit(f"{MENU_GFX}: MainMenuInfoDefines not found (unknown client version)")


def _state(gfx):
    """"new": the entry with its screen; "old": the entry of 2026-12-06 (Screen null, a blank
    zone); "none": no entry."""
    body = zlib.decompress(gfx[8:])
    return "none" if LABEL.encode() not in body else "new" if SCREEN.encode() in body else "old"


def _source(gfx):
    """The menu to add the entry to: the client's, or the backup's when it has the old entry."""
    if _state(gfx) != "old":
        return gfx
    import bigdir
    copy = os.path.join(BACKUP, "MenuScreen.big")
    if not os.path.isfile(copy):
        raise SystemExit("the menu has the old World Cup button (blank screen) and no backup/wcmenu copy")
    return bigdir.read(copy, MENU_GFX)


def installed(game):
    """True / False: whether the client's menu has the working World Cup entry (the old one,
    with no screen, counts as False); None without a client."""
    big = os.path.join(game or "", MENU_BIG)
    if not os.path.isfile(big):
        return None
    import bigdir
    return _state(bigdir.read(big, MENU_GFX)) == "new"


def install(game):
    import bigdir
    big = os.path.join(game, MENU_BIG)
    gfx = bigdir.read(big, MENU_GFX)
    new = menu_with_worldcup(_source(gfx))
    if new is None:
        print(f"{MENU_BIG}: the World Cup button is there already")
        return
    os.makedirs(BACKUP, exist_ok=True)
    copy = os.path.join(BACKUP, "MenuScreen.big")
    if not os.path.isfile(copy):
        shutil.copyfile(big, copy)
    if _state(gfx) == "old":  # the 2026-12-06 entry: start again from the original menu
        shutil.copyfile(copy, big)
        print(f"{MENU_BIG}: old World Cup button (blank screen) taken out")
    bigdir.patch(big, {MENU_GFX: new})
    assert menu_with_worldcup(bigdir.read(big, MENU_GFX)) is None
    print(f"{MENU_BIG}: Single > World Cup added (backup in {BACKUP}). The button shows while the World Cup "
          f"is on: FO3_WORLDCUP=1 in fo3.local.env or the admin page's World Cup tab.")


def restore(game):
    copy = os.path.join(BACKUP, "MenuScreen.big")
    if not os.path.isfile(copy):
        raise SystemExit("nothing to restore (no backup/wcmenu)")
    shutil.copyfile(copy, os.path.join(game, MENU_BIG))
    print(f"{MENU_BIG}: put back from {BACKUP}")


def selftest():
    """The edit on this PC's client MenuScreen.gfx, in memory: the new one parses, has the entry
    once, after Road to World's, and is not edited twice."""
    import fo3conf  # this PC's client, only read here
    import bigdir
    big = os.path.join(fo3conf.GAME, MENU_BIG)
    if not os.path.exists(big):
        print("wc_menu selftest skipped (no client MenuScreen.big)")
        return
    gfx = _source(bigdir.read(big, MENU_GFX))
    new = menu_with_worldcup(gfx)
    if new is None:
        gfx, new = None, gfx  # installed: check the installed one
    assert menu_with_worldcup(new) is None
    body = zlib.decompress(new[8:])
    assert body.count(LABEL.encode()) == 1 and (gfx is None or LABEL.encode() not in zlib.decompress(gfx[8:]))
    import importlib.util  # the cinit, disassembled: World Cup's entry after Road to World's, a list of 4
    spec = importlib.util.spec_from_file_location("abcdis", os.path.join(HERE, "re", "abc.py"))
    dis = importlib.util.module_from_spec(spec); spec.loader.exec_module(dis)
    import re
    for x in re.finditer(rb"\x10\x00\x2e\x00", body):
        try:
            A = dis.parse(body, x.start())
        except Exception:
            continue
        ci = next((c[4] for c in A["cls"] if c[0] == "MainMenuInfoDefines"), None)
        if ci is not None:
            break
    lines = dis.dis(A, A["body"][ci])
    text = "\n".join(lines)
    assert not any(op in text for op in (" jump ", " if", "lookupswitch")), "MainMenuInfoDefines' cinit branches"
    i = next(k for k, l in enumerate(lines) if '"MENU_SCENE_SUB_RTW"' in l)
    j = next(k for k, l in enumerate(lines) if f'"{LABEL}"' in l)
    n = next(k for k, l in enumerate(lines) if k > j and "newarray" in l)
    assert i < j and lines[n].split()[-1] == "4" and '"WORLDCUP"' in "\n".join(lines[j:n])
    k = next(k for k, l in enumerate(lines) if k > j and '"Screen"' in l)  # Screen: the front, not null
    assert f'"{SCREEN}"' in lines[k + 1], lines[k + 1]
    print("wc_menu selftest ok" + (" (installed)" if gfx is None else ""))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("cmd", choices=("status", "install", "restore", "selftest"))
    ap.add_argument("--game", help="the client folder (default: the one fo3conf.py found)")
    a = ap.parse_args()
    if a.cmd == "selftest":
        return selftest()
    import fo3conf
    game = a.game or fo3conf.GAME
    if a.cmd == "status":
        s = installed(game)
        old = s is False and _state(__import__("bigdir").read(os.path.join(game, MENU_BIG), MENU_GFX)) == "old"
        print(f"{game}: " + ("no client here" if s is None else "World Cup button installed" if s
                             else "old World Cup button (blank screen): run install again" if old
                             else "no World Cup button"))
        sys.exit(3 if s is None else 0 if s else 1)
    else:
        {"install": install, "restore": restore}[a.cmd](game)


if __name__ == "__main__":
    main()
