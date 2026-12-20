"""Tes: apakah launch dengan -app "roblox-player:1+launchmode:play+..." (URI join game)
menghentikan instance lama, atau bisa berdampingan?"""
import base64
import os
import subprocess
import time
import urllib.parse

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOT2 = os.path.join(CWD, "RobloxPlayerBeta_s2.exe")
SLOT3 = os.path.join(CWD, "RobloxPlayerBeta_s3.exe")


def make_uri(place_id=920587237, ticket=b"fake-ticket-for-format-test"):
    gi = base64.b64encode(ticket).decode()
    place_url = (f"https://assetgame.roblox.com/game/PlaceLauncher.ashx?"
                 f"placeId={place_id}&request=RequestGame&browserTrackerId=1234567890123"
                 f"&isPlayTogetherGame=false")
    parts = [
        "roblox-player:1",
        "launchmode:play",
        f"gameinfo:{gi}",
        f"launchtime:{int(time.time()*1000)}",
        "placelauncherurl:" + urllib.parse.quote(place_url, safe=""),
        "browsertrackerid:1234567890123",
        "robloxLocale:en_us",
        "gameLocale:en_US",
        "channel:",
        "LaunchExp:InApp",
    ]
    return "+".join(parts)


def alive(p):
    return p.poll() is None


def run(label, use_uri):
    print(f"\n== {label} ==")
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    time.sleep(8)
    print(f"  inst1 alive after 8s: {alive(p1)}")
    args = ["-app", make_uri()] if use_uri else []
    p2 = subprocess.Popen([SLOT2] + args, cwd=CWD)
    print(f"  launched slot2 args={'URI' if use_uri else 'none'}")
    for t in (4, 8, 14):
        time.sleep(4)
        print(f"  t+{t}s  inst1 alive={alive(p1)}  inst2 alive={alive(p2)}")
    for p in (p1, p2):
        if alive(p):
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2)


if __name__ == "__main__":
    for s in (SLOT2, SLOT3):
        if not os.path.exists(s):
            os.link(CLIENT, s)
    print("uri sample:", make_uri()[:160], "...")
    try:
        run("S1: inst2 dengan -app URI join game", use_uri=True)
        run("S0: inst2 tanpa argumen (kontrol)", use_uri=False)
    finally:
        for s in (SLOT2, SLOT3):
            if os.path.exists(s):
                os.remove(s)
