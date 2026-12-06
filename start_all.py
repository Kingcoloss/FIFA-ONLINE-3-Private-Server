"""Start the servers the game needs: http_config.py on 443 (https://APSEODESK172, plus the
admin page on :8088), messenger.py on :28002 and the PvP relay (tools/re/relay_emu.py) on
udp 28010.

Streams their outputs prefixed, and on Ctrl-C (or --selftest) terminates them all so
nothing is left listening. (It used to also start server.py and a second http_config.py
on 8080; the client uses neither, and the two http_config.py fought over the admin port.)

Usage:
    python start_all.py
    python start_all.py --selftest   # start, verify alive ~3s, stop, exit
"""
import os, subprocess, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
selftest = "--selftest" in sys.argv

procs = []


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
    start("http_config.py", ["443", "--tls"])  # https://APSEODESK172 (hardcoded in fifazf.exe)
    start("messenger.py", [])  # FO3_MESSENGER_PORT (28002), address handed out by /info/my/services/messenger/2
    # the PvP relay a Rank / Friendly match names (http_config ladder_match relayServer 127.0.0.1:28010).
    # With nothing on this port the 3Sea client quit every Rank match 300 s after it was made
    # (MATCH_USERCLOSE_ABNORMAL_CONNECTION, 2026-12-05/06); captures/relay.log shows what it sends.
    start(os.path.join("tools", "re", "relay_emu.py"), ["28010", os.path.join(HERE, "captures", "relay.log")])
    print("[start_all] http_config.py (:443 https, admin :8088) + messenger.py + relay (udp 28010) up. Ctrl-C to stop.")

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
