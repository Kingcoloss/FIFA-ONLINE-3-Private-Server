"""Start the servers the game needs: http_config.py on 443 (https://APSEODESK172, plus the
admin page on :8088), messenger.py on :28002 and the PvP relay (tools/re/relay_emu.py) on
udp 28010.

Streams their outputs prefixed, and on Ctrl-C (or --selftest) terminates them all so
nothing is left listening. (It used to also start server.py and a second http_config.py
on 8080; the client uses neither, and the two http_config.py fought over the admin port.)

A default port that another program already holds moves to the next free one before they
start (the admin page from 8088, messenger.py from 28002 with its UDP push port next to it, the
relay from udp 28010); the children get the ports through FO3_ADMIN_PORT, FO3_MESSENGER_PORT and
FO3_RELAY_PORT (http_config.py hands the messenger and relay ports to the game). 443 is built into
fifazf.exe and cannot move, so a clash there is only reported, with the 127.0.0.2 way round it.

Usage:
    python start_all.py
    python start_all.py --selftest         # start, verify alive ~3s, stop, exit
    python start_all.py --ports-selftest   # the port finder only (run_tests.py)
"""
import os, socket, subprocess, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
selftest = "--selftest" in sys.argv

procs = []
PORT_TRIES = 100  # how far past a taken default port to look


def port_free(port, host="127.0.0.1", udp=False):
    """True when no program holds `port`: nothing accepts a TCP connection there and an exclusive
    bind on `host` (the address the server binds) succeeds."""
    if not udp:  # a wildcard bind is reached on 127.0.0.1; 127.0.0.2 (FO3_HTTP_BIND) on itself
        try:
            with socket.create_connection(("127.0.0.1" if host in ("0.0.0.0", "") else host, port), 0.3):
                return False
        except OSError:
            pass
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM if udp else socket.SOCK_STREAM)
    try:
        if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):  # Windows: fail on a port held on any address
            s.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        s.bind((host, port))
        return True
    except OSError:
        return False
    finally:
        s.close()


def free_port(want, host="127.0.0.1", udp_next=False, udp=False):
    """`want`, or the next free port after it (with udp_next, the port after it free for UDP
    too: messenger.py's push port; with udp, a UDP port free on `host` and 127.0.0.1: the relay);
    None when none is free within PORT_TRIES."""
    for port in range(want, min(65535, want + PORT_TRIES)):
        if udp:
            if port_free(port, host, udp=True) and port_free(port, "127.0.0.1", udp=True):
                return port
            continue
        if port_free(port, host) and (not udp_next or port_free(port + 1, "127.0.0.1", udp=True)):
            return port
    return None


def pick_ports(env):
    """Set FO3_ADMIN_PORT, FO3_MESSENGER_PORT and FO3_RELAY_PORT in `env` to free ports; [(line, ok)]
    to print."""
    import fo3conf
    out = []
    admin = int(env.get("FO3_ADMIN_PORT") or fo3conf.ADMIN_PORT)  # else fo3.local.env's, else 8088
    if admin:  # 0 = no admin page
        p = free_port(admin)
        if p is None:
            out.append((f"no free port for the admin page from {admin}: it stays off", False))
            p = 0
        elif p != admin:
            out.append((f"port {admin} is taken: admin page on http://127.0.0.1:{p}/", True))
        env["FO3_ADMIN_PORT"] = str(p)
    msg = fo3conf.MESSENGER_PORT
    p = free_port(msg, "0.0.0.0", udp_next=True)
    if p is None:
        out.append((f"no free port for messenger.py from {msg}: chat and friends will not work", False))
    else:
        if p != msg:
            out.append((f"port {msg} or {msg + 1} is taken: messenger on {p} (push {p + 1})", True))
        env["FO3_MESSENGER_PORT"] = str(p)
    relay = int(env.get("FO3_RELAY_PORT") or fo3conf.RELAY_PORT)
    p = free_port(relay, "0.0.0.0", udp=True)  # relay_emu.py binds 0.0.0.0
    if p is None:
        out.append((f"no free udp port for the PvP relay from {relay}: Rank matches may close after 5 minutes", False))
        env.pop("FO3_RELAY_PORT", None)
    else:
        if p != relay:
            out.append((f"udp port {relay} is taken: PvP relay on {p}", True))
        env["FO3_RELAY_PORT"] = str(p)
    if not port_free(443, fo3conf.HTTP_BIND):
        out.append((f"port 443 on {fo3conf.HTTP_BIND} is taken by another program; the game only uses 443. "
                    f"Stop that program, or add the hosts line \"127.0.0.2 APSEODESK172\" (as administrator) "
                    f"and FO3_HTTP_BIND=127.0.0.2 to fo3.local.env, then run play.bat again", False))
    return out


def ports_selftest():
    """The finder skips a port a program listens on, a messenger port whose push port is held,
    and keeps a free one."""
    tcp = socket.socket(); tcp.bind(("127.0.0.1", 0)); tcp.listen(1)
    held = tcp.getsockname()[1]
    udp = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); udp.bind(("127.0.0.1", 0))
    push = udp.getsockname()[1]
    try:
        p = free_port(held)
        assert p is not None and p != held and port_free(p), (held, p)
        q = free_port(push - 1, "0.0.0.0", udp_next=True)
        assert q is not None and q != push - 1 and q + 1 != push, (push, q)  # push port held
        r = free_port(push, "0.0.0.0", udp=True)  # the relay: a UDP port held on 127.0.0.1 is taken
        assert r is not None and r != push and port_free(r, "0.0.0.0", udp=True), (push, r)
        env = {"FO3_RELAY_PORT": str(push)}
        assert any("PvP relay on" in l for l, _ in pick_ports(env)) and env["FO3_RELAY_PORT"] != str(push), env
        assert free_port(p) == p
        env = {"FO3_ADMIN_PORT": str(held)}
        lines = pick_ports(env)
        assert env["FO3_ADMIN_PORT"] != str(held) and any("admin page on" in l for l, _ in lines), (env, lines)
        assert pick_ports({"FO3_ADMIN_PORT": "0"}) is not None
        import fo3conf  # no FO3_ADMIN_PORT in the environment: the port from fo3.local.env is the start
        saved, fo3conf.ADMIN_PORT = fo3conf.ADMIN_PORT, held
        try:
            env = {}
            pick_ports(env)
            assert env["FO3_ADMIN_PORT"] not in ("8088", str(held)) and int(env["FO3_ADMIN_PORT"]) > held, env
        finally:
            fo3conf.ADMIN_PORT = saved
    finally:
        tcp.close(); udp.close()
    print("[start_all] ports selftest OK")


def pump(name, proc):
    for line in proc.stdout:
        sys.stdout.write(f"[{name}] {line}")
        sys.stdout.flush()


def start(name, extra):
    p = subprocess.Popen([sys.executable, "-u", os.path.join(HERE, name), *extra],
                         cwd=HERE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                         text=True, bufsize=1)
    threading.Thread(target=pump, args=(name, p), daemon=True).start()
    procs.append((name, p))


def shutdown():
    for name, p in procs:
        if p.poll() is None:
            p.terminate()
    for name, p in procs:
        try:
            p.wait(timeout=5)
        except subprocess.TimeoutExpired:
            p.kill()


def main():
    if "--ports-selftest" in sys.argv:
        ports_selftest()
        return
    for line, ok in pick_ports(os.environ):  # the children inherit the ports
        print(f"[start_all] {'' if ok else 'WARNING: '}{line}")
    admin = int(os.environ.get("FO3_ADMIN_PORT") or 0)
    start("http_config.py", ["443", "--tls"])  # https://APSEODESK172 (hardcoded in fifazf.exe)
    start("messenger.py", [])  # FO3_MESSENGER_PORT (28002), address handed out by /info/my/services/messenger/2
    # the PvP relay a Rank / Friendly match names (http_config ladder_match relayServer, FO3_RELAY_PORT).
    # With nothing on this port the 3Sea client quit every Rank match 300 s after it was made
    # (MATCH_USERCLOSE_ABNORMAL_CONNECTION, 2026-12-05/06); captures/relay.log shows what it sends.
    relay = os.environ.get("FO3_RELAY_PORT")
    if relay:
        start(os.path.join("tools", "re", "relay_emu.py"), [relay, os.path.join(HERE, "captures", "relay.log")])
    print(f"[start_all] http_config.py (:443 https, admin {f':{admin}' if admin else 'off'}) + messenger.py "
          f":{os.environ.get('FO3_MESSENGER_PORT')} + relay (udp {relay or 'off'}) up. Ctrl-C to stop.")

    if selftest:
        time.sleep(3)
        alive = all(p.poll() is None for _, p in procs)
        shutdown()
        print("[start_all] selftest", "OK" if alive else "FAILED")
        sys.exit(0 if alive else 1)

    try:
        while all(p.poll() is None for _, p in procs):
            time.sleep(0.5)
    except KeyboardInterrupt:
        pass
    finally:
        shutdown()
        print("[start_all] stopped.")


if __name__ == "__main__":
    main()
