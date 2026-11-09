#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Upload Release Beta via Microsoft Edge (Playwright)
Direct-to-S3 Multi-part Accelerated Upload (~100+ Mbps)
Persistent Automation Profile - Tu dong duy tri phien dang nhap vinh vien
Speed Guard (< 10 Mbps sau 7 giay: Auto-Kill & Retry vo han) + Co che Backup an toan
Subtitle Edit GMTPC
"""

import os
import sys
import time
import argparse
import requests
import ctypes
import subprocess
import json
import re

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(line_buffering=True)
if hasattr(sys.stderr, 'reconfigure'):
    sys.stderr.reconfigure(line_buffering=True)
from pathlib import Path
from playwright.sync_api import sync_playwright

REPO_OWNER = "ghostminhtoan"
REPO_NAME = "subtitleeditGMTPC"
RELEASE_TAG = "beta"
EDIT_URL = f"https://github.com/{REPO_OWNER}/{REPO_NAME}/releases/edit/{RELEASE_TAG}"
VIEW_URL = f"https://github.com/{REPO_OWNER}/{REPO_NAME}/releases/tag/{RELEASE_TAG}"

BASE_DIR = Path(__file__).resolve().parent
PUBLISH_DIR = BASE_DIR / "Subtitle Edit GMTPC" / "publish"
if not PUBLISH_DIR.exists():
    if (BASE_DIR / "publish").exists():
        PUBLISH_DIR = BASE_DIR / "publish"

PROFILE_DIR = BASE_DIR / ".edge_profile"
TOKEN_FILE = BASE_DIR / "github_token.txt"

TARGET_FILES = [
    PUBLISH_DIR / "SubtitleEdit.exe",
]

# Cau hinh giam sat toc do va retry vo han theo yeu cau cua nguoi dung
MIN_UPLOAD_SPEED_MBPS = 10.0  # Nguong toc do toi thieu 10 Mbps
GRACE_PERIOD_SEC = 7         # Dung 7 giay theo yeu cau: neu duoi 10 Mbps thi tu dong huy va retry vo han


def disable_quick_edit_mode():
    """Vo hieu hoa QuickEdit Mode tren Windows Console chong viec click chuot lam freeze tien trinh"""
    try:
        kernel32 = ctypes.windll.kernel32
        h_stdin = kernel32.GetStdHandle(-10)  # STD_INPUT_HANDLE = -10
        mode = ctypes.c_uint32()
        if kernel32.GetConsoleMode(h_stdin, ctypes.byref(mode)):
            ENABLE_QUICK_EDIT_MODE = 0x0040
            ENABLE_EXTENDED_FLAGS = 0x0080
            new_mode = (mode.value & ~ENABLE_QUICK_EDIT_MODE) | ENABLE_EXTENDED_FLAGS
            kernel32.SetConsoleMode(h_stdin, new_mode)
    except Exception:
        pass


def cleanup_edge_profile_locks(profile_dir):
    """
    Don dep triet de cac tien trinh msedge mo coi va file lock Chromium tren profile
    de triet tieu hoan toan loi 'ProcessSingleton: Lock file can not be created!'.
    """
    p_dir = Path(profile_dir).resolve()
    if not p_dir.exists():
        return

    p_str = str(p_dir).lower()
    # 1. Quet va terminate cac tien trinh msedge.exe mo coi dang gan voi profile_dir
    try:
        cmd = ["wmic", "process", "where", "name='msedge.exe'", "get", "ProcessId,CommandLine", "/format:csv"]
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=8)
        killed = []
        for line in res.stdout.splitlines():
            line = line.strip()
            if not line or line.startswith("Node,"):
                continue
            parts = line.rsplit(",", 1)
            if len(parts) == 2:
                pid = parts[1].strip()
                cmdline = parts[0].lower()
                if pid.isdigit() and p_str in cmdline:
                    try:
                        subprocess.run(["taskkill", "/F", "/PID", pid], capture_output=True, timeout=5)
                        killed.append(pid)
                    except Exception:
                        pass
        if killed:
            print(f"[CLEANUP] Da giai phong {len(killed)} tien trinh Edge chay ngam tren profile: PID {', '.join(killed)}")
            time.sleep(1.0)
    except Exception:
        pass

    # 2. Xoa cac file lock Chromium ton dong
    lock_names = [
        "lockfile",
        "SingletonLock",
        "SingletonCookie",
        "SingletonSocket",
        "SingletonPort",
    ]
    for root_or_def in [p_dir, p_dir / "Default"]:
        if not root_or_def.exists():
            continue
        for l_name in lock_names:
            f_path = root_or_def / l_name
            if f_path.exists() or f_path.is_symlink():
                try:
                    f_path.unlink(missing_ok=True)
                except Exception:
                    pass


def launch_edge_context_safe(p, profile_dir, headless, max_retries=3):
    """
    Khoi chay Microsoft Edge Persistent Context co phong thu xung dot ProcessSingleton.
    Neu gap loi lock file, tu dong don dep tien trinh ngam va retry.
    """
    p_dir = Path(profile_dir).resolve()
    p_dir.mkdir(parents=True, exist_ok=True)

    cleanup_edge_profile_locks(p_dir)

    for attempt in range(1, max_retries + 1):
        try:
            context = p.chromium.launch_persistent_context(
                user_data_dir=str(p_dir),
                channel="msedge",
                headless=headless,
                args=[
                    "--disable-blink-features=AutomationControlled",
                    "--no-first-run",
                    "--no-default-browser-check",
                    "--disable-dev-shm-usage",
                    "--no-sandbox"
                ]
            )
            return context
        except Exception as ex:
            err_str = str(ex).lower()
            if "processsingleton" in err_str or "lock file" in err_str or "cannot be created" in err_str:
                print(f"[CANH BAO] Phat hien xung dot ProcessSingleton tren Edge profile (Lan {attempt}/{max_retries}).")
                print("[CANH BAO] Dang tu dong giai phong tien trinh va go lock file...")
                cleanup_edge_profile_locks(p_dir)
                time.sleep(1.5)
                if attempt == max_retries:
                    raise
            else:
                raise


def get_git_credential_token():
    """Lay GitHub token tu Windows Git Credential Manager"""
    try:
        proc = subprocess.run(
            ["git", "credential", "fill"],
            input="protocol=https\nhost=github.com\n\n",
            capture_output=True,
            text=True,
            timeout=5
        )
        for line in proc.stdout.splitlines():
            if line.startswith("password="):
                return line.split("=", 1)[1].strip()
    except Exception:
        pass
    return ""


def load_github_token():
    if TOKEN_FILE.exists():
        try:
            t = TOKEN_FILE.read_text(encoding="utf-8").strip()
            if t:
                return t
        except Exception:
            pass
    env_token = os.environ.get("GITHUB_TOKEN", "").strip()
    if env_token:
        return env_token
    return get_git_credential_token()


def rotate_and_backup_existing_assets(target_names, release_tag=RELEASE_TAG):
    """
    Co che backup:
    Neu da ton tai file (vd: SubtitleEdit.exe), rename file cu thanh:
    zbackup.SubtitleEdit.exe (tien to zbackup + ten goc).
    Neu da ton tai asset backup cu thi xoa asset backup cu do truoc,
    roi rename asset goc thanh ban backup de giai phong ten upload ban moi.
    """
    token = load_github_token()
    if not token:
        print("[BACKUP] Khong tim thay GitHub token (Git Credential), bo qua buoc API rename backup.")
        return

    headers = {
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
    }

    try:
        url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/tags/{release_tag}"
        res = requests.get(url, headers=headers, timeout=30)
        if res.status_code != 200:
            print(f"[BACKUP] Khong lay duoc release {release_tag}: status {res.status_code}")
            return

        assets = res.json().get("assets", [])

        for target_name in target_names:
            new_backup_name = f"zbackup.{target_name}"

            old_backup_assets = []
            exact_target_asset = None

            for a in assets:
                a_name = a.get("name", "")
                if a_name.lower() == target_name.lower():
                    exact_target_asset = a
                elif a_name.lower() == new_backup_name.lower() or a_name.lower() == f"backup.{target_name.lower()}":
                    old_backup_assets.append(a)

            # Xoa asset backup cu neu co
            for old_a in old_backup_assets:
                old_name = old_a.get("name")
                old_id = old_a.get("id")
                print(f"[BACKUP] Phat hien asset backup cu '{old_name}' (ID: {old_id}). Dang xoa...")
                del_url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/assets/{old_id}"
                try:
                    del_res = requests.delete(del_url, headers=headers, timeout=30)
                    print(f"[BACKUP] -> Da xoa asset backup cu '{old_name}' (Status: {del_res.status_code}).")
                except Exception as ex:
                    print(f"[BACKUP] Loi khi xoa asset backup cu '{old_name}': {ex}")

            # Rename asset goc thanh zbackup.<target_name>
            if exact_target_asset:
                target_id = exact_target_asset.get("id")
                target_curr_name = exact_target_asset.get("name")
                print(f"[BACKUP] Dang rename asset goc '{target_curr_name}' (ID: {target_id}) -> '{new_backup_name}'...")
                patch_url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/assets/{target_id}"
                try:
                    patch_res = requests.patch(patch_url, headers=headers, json={"name": new_backup_name}, timeout=30)
                    if patch_res.status_code == 200:
                        print(f"[BACKUP] -> Da rename thanh '{new_backup_name}' thanh cong! Asset backup da duoc bao toan o cuoi danh sach.")
                    else:
                        print(f"[BACKUP] Rename asset that bai: status {patch_res.status_code} - {patch_res.text}")
                except Exception as ex:
                    print(f"[BACKUP] Loi khi rename asset goc '{target_curr_name}': {ex}")

    except Exception as ex:
        print(f"[BACKUP] Chu y trong qua trinh rotate va backup asset: {ex}")


def reverse_to_backup_assets(target_names):
    """
    Option rollback: Khoi phuc ban backup.<name> thanh <name> tren Release Beta
    """
    token = load_github_token()
    if not token:
        print("[REVERSE] Khong tim thay GitHub token, khong the reverse to backup.")
        return False

    headers = {
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
    }

    try:
        url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/tags/{RELEASE_TAG}"
        res = requests.get(url, headers=headers, timeout=15)
        if res.status_code != 200:
            print(f"[REVERSE] Khong lay duoc release beta: status {res.status_code}")
            return False

        assets = res.json().get("assets", [])
        reversed_count = 0

        for target_name in target_names:
            backup_name = f"zbackup.{target_name}"
            exact_target_asset = None
            backup_asset = None

            for a in assets:
                a_name = a.get("name", "")
                if a_name.lower() == target_name.lower():
                    exact_target_asset = a
                elif a_name.lower() == backup_name.lower() or a_name.lower() == f"backup.{target_name}".lower():
                    backup_asset = a

            if not backup_asset:
                print(f"[REVERSE] Khong tim thay ban backup '{backup_name}' tren Release tag {RELEASE_TAG}.")
                continue

            if exact_target_asset:
                orig_id = exact_target_asset.get("id")
                print(f"[REVERSE] Dang xoa ban goc hien tai '{target_name}' (ID: {orig_id})...")
                del_url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/assets/{orig_id}"
                try:
                    requests.delete(del_url, headers=headers, timeout=15)
                    print(f"[REVERSE] -> Da xoa '{target_name}'.")
                except Exception as ex:
                    print(f"[REVERSE] Loi xoa '{target_name}': {ex}")

            backup_id = backup_asset.get("id")
            print(f"[REVERSE] Dang khoi phuc '{backup_name}' (ID: {backup_id}) -> '{target_name}'...")
            patch_url = f"https://api.github.com/repos/{REPO_OWNER}/{REPO_NAME}/releases/assets/{backup_id}"
            try:
                patch_res = requests.patch(patch_url, headers=headers, json={"name": target_name}, timeout=15)
                if patch_res.status_code == 200:
                    print(f"[REVERSE] -> Thanh cong! '{target_name}' da duoc khoi phuc ve ban backup.")
                    reversed_count += 1
                else:
                    print(f"[REVERSE] Loi doi ten: status {patch_res.status_code} - {patch_res.text}")
            except Exception as ex:
                print(f"[REVERSE] Loi rename: {ex}")

        return reversed_count > 0

    except Exception as ex:
        print(f"[REVERSE] Loi tong quat khi reverse to backup: {ex}")
        return False


def verify_files_exist():
    missing = []
    print("====================================================================")
    print("  Kiem tra file can upload trong thu muc \\publish\\:")
    print("====================================================================")
    for p in TARGET_FILES:
        if not p.exists():
            missing.append(p.name)
            print(f" [THIEU] {p.name}")
        else:
            sz_mb = p.stat().st_size / (1024 * 1024)
            print(f" [OK]    {p.name} ({sz_mb:.2f} MB)")
    print("====================================================================")

    if missing:
        print(f"[LOI] Thieu {len(missing)} file! Vui long build day du truoc khi upload.")
        sys.exit(1)


def is_authenticated_context(context):
    """Kiem tra xem context da co cookie dang nhap GitHub (user_session) hay chua"""
    try:
        for c in context.cookies():
            if c.get("name") == "user_session" and c.get("value"):
                return True
    except Exception:
        pass
    return False


JS_UPLOAD_TRACKER = """
(() => {
    window.__uploadTracker = {
        files: {},
        totalLoaded: 0,
        totalBytes: 0,
        activeCount: 0,
        completedCount: 0,
        failedCount: 0,
        startTime: 0
    };

    const origOpen = XMLHttpRequest.prototype.open;
    const origSend = XMLHttpRequest.prototype.send;

    XMLHttpRequest.prototype.open = function(method, url) {
        this.__reqUrl = url || '';
        this.__isS3Upload = (
            this.__reqUrl.includes('s3.amazonaws.com') ||
            this.__reqUrl.includes('github-production-release-asset') ||
            this.__reqUrl.includes('/upload/')
        );
        return origOpen.apply(this, arguments);
    };

    XMLHttpRequest.prototype.send = function(body) {
        const isPayload = this.__isS3Upload || (body && (
            (body instanceof Blob) ||
            (body instanceof File) ||
            (body instanceof FormData)
        ));

        if (isPayload) {
            const reqId = 'req_' + Math.random().toString(36).substring(2, 9);
            this.__reqId = reqId;

            if (!window.__uploadTracker.startTime) {
                window.__uploadTracker.startTime = Date.now();
            }
            window.__uploadTracker.activeCount++;

            let approxSize = 0;
            let filename = '';
            if (body instanceof Blob || body instanceof File) {
                approxSize = body.size;
                filename = body.name || '';
            } else if (body instanceof FormData) {
                try {
                    for (let [k, v] of body.entries()) {
                        if (v instanceof File || v instanceof Blob) {
                            approxSize = v.size;
                            filename = v.name || k;
                            break;
                        }
                    }
                } catch(e) {}
            }

            const rec = {
                id: reqId,
                url: this.__reqUrl,
                filename: filename,
                loaded: 0,
                total: approxSize,
                done: false
            };
            window.__uploadTracker.files[reqId] = rec;

            if (this.upload) {
                this.upload.addEventListener('progress', (e) => {
                    rec.loaded = e.loaded;
                    if (e.total && e.total > 0) rec.total = e.total;

                    let sumLoaded = 0;
                    let sumTotal = 0;
                    for (const id in window.__uploadTracker.files) {
                        sumLoaded += window.__uploadTracker.files[id].loaded;
                        sumTotal += window.__uploadTracker.files[id].total;
                    }
                    window.__uploadTracker.totalLoaded = sumLoaded;
                    if (sumTotal > window.__uploadTracker.totalBytes) {
                        window.__uploadTracker.totalBytes = sumTotal;
                    }
                });
            }

            this.addEventListener('load', () => {
                rec.loaded = rec.total;
                rec.done = true;
                window.__uploadTracker.activeCount = Math.max(0, window.__uploadTracker.activeCount - 1);
                window.__uploadTracker.completedCount++;
            });

            this.addEventListener('error', () => {
                window.__uploadTracker.activeCount = Math.max(0, window.__uploadTracker.activeCount - 1);
                window.__uploadTracker.failedCount++;
            });

            this.addEventListener('abort', () => {
                window.__uploadTracker.activeCount = Math.max(0, window.__uploadTracker.activeCount - 1);
            });
        }
        return origSend.apply(this, arguments);
    };
})();
"""


def perform_browser_upload(force_login=False, min_speed_mbps=MIN_UPLOAD_SPEED_MBPS, grace_period_sec=GRACE_PERIOD_SEC, max_wait_sec=900, release_tag=RELEASE_TAG, custom_files=None):
    disable_quick_edit_mode()

    if custom_files:
        target_files = [Path(f).resolve() for f in custom_files]
        for p in target_files:
            if not p.exists():
                print(f"[LOI] Khong tim thay file can upload: {p}")
                sys.exit(1)
            sz_mb = p.stat().st_size / (1024 * 1024)
            print(f" [OK]    {p.name} ({sz_mb:.2f} MB)")
    else:
        verify_files_exist()
        target_files = TARGET_FILES

    target_names = [p.name for p in target_files]
    total_target_bytes = sum(p.stat().st_size for p in target_files)
    total_target_mb = total_target_bytes / (1024 * 1024)

    edit_url = f"https://github.com/{REPO_OWNER}/{REPO_NAME}/releases/edit/{release_tag}"
    view_url = f"https://github.com/{REPO_OWNER}/{REPO_NAME}/releases/tag/{release_tag}"

    PROFILE_DIR.mkdir(parents=True, exist_ok=True)

    browser_succeeded = False
    final_elapsed = 0
    final_speed = 0

    try:
        with sync_playwright() as p:
            print("[PROFILE] Su dung Persistent Profile tai: .edge_profile")
            initial_headless = not force_login

            context = launch_edge_context_safe(p, PROFILE_DIR, headless=initial_headless)
            page = context.pages[0] if context.pages else context.new_page()

            # Inject real-time XHR upload tracker ngay khi trang khoi tao
            page.add_init_script(JS_UPLOAD_TRACKER)

            # Kiem tra xac thuc
            page.goto("https://github.com", wait_until="domcontentloaded", timeout=45000)
            has_session = is_authenticated_context(context)

            if not has_session:
                if initial_headless:
                    print("\n[LOGIN] Chua co session dang nhap GitHub trong Profile.")
                    print("[LOGIN] Dang mo Microsoft Edge truc quan de ban dang nhap 1 LAN DUY NHAT...")
                    try:
                        context.close()
                    except Exception:
                        pass

                    context = launch_edge_context_safe(p, PROFILE_DIR, headless=False)
                    page = context.pages[0] if context.pages else context.new_page()
                    page.add_init_script(JS_UPLOAD_TRACKER)
                    page.goto("https://github.com/login", wait_until="domcontentloaded")

                print("\n>>> VUI LONG DANG NHAP GITHUB TREN CUA SO MICROSOFT EDGE VUA MO <<<")
                print(">>> HE THONG SE TU DONG NHAN DIEN NGAY KHI DANG NHAP XONG <<<")
                print("[LOGIN] Dang cho ban dang nhap...")

                logged_in = False
                for sec in range(240):
                    time.sleep(0.5)
                    if is_authenticated_context(context):
                        logged_in = True
                        break
                    cur_url = page.url.lower()
                    if "github.com/login" not in cur_url and "session" not in cur_url and "github.com" in cur_url:
                        time.sleep(1)
                        if is_authenticated_context(context) or sec >= 10:
                            logged_in = True
                            break

                if not logged_in:
                    print("[LOI] Het thoi gian cho dang nhap. Vui long thu lai.")
                    try:
                        context.close()
                    except Exception:
                        pass
                    sys.exit(1)

                print("[LOGIN] -> XAC NHAN DANG NHAP THANH CONG!")

            # BƯỚC 1: ROTATE VÀ BACKUP ASSET TRƯỚC KHI BẮT ĐẦU UPLOAD
            print(f"\n[BACKUP] Kiem tra va rename asset cu thanh ban zbackup.<name> tren Release '{release_tag}'...")
            rotate_and_backup_existing_assets(target_names, release_tag=release_tag)

            # BƯỚC 2: VONG LAP VO TAN UPLOAD S3 + TRACE SPEED REAL TIME
            attempt = 0
            while True:
                attempt += 1
                effective_min = min_speed_mbps if min_speed_mbps is not None and min_speed_mbps > 0 else MIN_UPLOAD_SPEED_MBPS
                print("\n====================================================================")
                print(f"  [LAN THU {attempt}] Upload Direct-to-S3 (Speed Guard: >= {effective_min:.1f} Mbps sau {grace_period_sec}s, Retry vo han)...")
                print("====================================================================")

                print(f"[NAVIGATE] Dang truy cap trang Release Edit: {edit_url}...")
                page.goto(edit_url, wait_until="domcontentloaded", timeout=60000)

                if "github.com/login" in page.url.lower():
                    print("[CANH BAO] Phien dang nhap het han. Vui long chay lai voi tham so --login.")
                    try:
                        context.close()
                    except Exception:
                        pass
                    sys.exit(1)

                print("[WAIT] Dang tim khu vuc tai file Releases Upload (#releases-upload)...")
                try:
                    page.wait_for_selector("#releases-upload", state="attached", timeout=15000)
                    file_input = page.locator("#releases-upload")
                except Exception:
                    print("[WAIT] Fallback: Tim input file asset khong thuoc ve release body...")
                    page.wait_for_selector('input[type="file"]:not(#fc-release_body)', state="attached", timeout=15000)
                    file_input = page.locator('input[type="file"]:not(#fc-release_body)').first

                # Reset tracker
                page.evaluate("""() => {
                    if (window.__uploadTracker) {
                        window.__uploadTracker.startTime = 0;
                        window.__uploadTracker.totalLoaded = 0;
                        window.__uploadTracker.totalBytes = 0;
                        window.__uploadTracker.files = {};
                        window.__uploadTracker.activeCount = 0;
                        window.__uploadTracker.completedCount = 0;
                        window.__uploadTracker.failedCount = 0;
                    }
                }""")

                file_paths = [str(p) for p in target_files]
                print(f"[UPLOAD] Bat dau truyen {len(file_paths)} file ({total_target_mb:.2f} MB) truc tiep len AWS S3...")
                file_input.set_input_files(file_paths)

                start_time = time.time()
                prev_loaded = 0
                retry_needed = False

                for sec in range(1, max_wait_sec + 1):
                    time.sleep(1.0)
                    elapsed = time.time() - start_time

                    tracker = page.evaluate("() => window.__uploadTracker || {}")
                    total_loaded = tracker.get("totalLoaded", 0)

                    avg_mbps = (total_loaded * 8) / (elapsed * 1_000_000) if elapsed > 0 else 0.0
                    instant_delta = max(0, total_loaded - prev_loaded)
                    instant_mbps = (instant_delta * 8) / (1.0 * 1_000_000)
                    prev_loaded = total_loaded

                    loaded_mb = total_loaded / (1024 * 1024)
                    pct = min(100.0, (total_loaded / total_target_bytes) * 100) if total_target_bytes > 0 else 0

                    ul_text = ""
                    try:
                        ul_loc = page.locator("ul.uploaded-files")
                        if ul_loc.count() > 0:
                            ul_text = ul_loc.inner_text()
                    except Exception:
                        pass

                    all_files_in_ul = all(p.name in ul_text for p in target_files)

                    uploading_count = 0
                    try:
                        uploading_count = page.locator(
                            "ul.uploaded-files .upload-progress:not(.d-none), ul.uploaded-files .is-uploading, file-attachment.is-uploading"
                        ).count()
                    except Exception:
                        pass

                    update_btn = page.locator('button:has-text("Update release")').first
                    btn_ready = update_btn.is_visible() and update_btn.is_enabled()

                    # In tien do real time tung giay
                    status_desc = f"{loaded_mb:.1f}/{total_target_mb:.1f} MB ({pct:.1f}%) | TB: {avg_mbps:.1f} Mbps | Tuc thoi: {instant_mbps:.1f} Mbps | {elapsed:.1f}s"
                    print(f" [TIEN DO] {status_desc}")

                    # 1. SPEED GUARD: Dung 7 giay, neu upload speed < 10 Megabit -> Huy va retry vo han
                    if elapsed >= grace_period_sec:
                        is_stalled = (total_loaded == 0)
                        is_below_threshold = (effective_min > 0 and avg_mbps < effective_min)

                        if is_stalled or is_below_threshold:
                            print(f"\n[CANH BAO TOC DO] Sau {elapsed:.1f}s, toc do upload {avg_mbps:.2f} Mbps (< nguong yeu cau {effective_min:.1f} Mbps)!")
                            print(f"[KILL & RETRY] Tu dong huy upload (window.stop) va retry vo han den khi toc do >= {effective_min:.1f} Mbps moi thoi...")
                            try:
                                page.evaluate("() => window.stop()")
                            except Exception:
                                pass
                            retry_needed = True
                            break

                    # 2. FINISH GUARD: Nhan dien hoan tat
                    is_tracker_done = (
                        tracker.get("completedCount", 0) >= len(target_files) or
                        (total_loaded >= total_target_bytes * 0.99 and tracker.get("activeCount", 0) == 0)
                    )

                    if (is_tracker_done or all_files_in_ul) and uploading_count == 0 and btn_ready and elapsed >= 3:
                        final_elapsed = elapsed
                        final_speed = avg_mbps if avg_mbps > 0 else (total_target_mb * 8 / final_elapsed)
                        print(f"\n[XAC NHAN HOAN TAT] 100% du lieu ({total_target_mb:.2f} MB) da truyen len AWS S3 trong {final_elapsed:.1f}s (Toc do: {final_speed:.1f} Mbps)!")
                        browser_succeeded = True
                        break

                if browser_succeeded:
                    break
                elif retry_needed:
                    print(f"[RETRY] Cho 2 giay de he thong on dinh truoc khi thu lai lan {attempt + 1}...")
                    time.sleep(2)
                else:
                    print(f"[TIMEOUT] Luot upload thu {attempt} qua thoi gian cho. Thu lai lan {attempt + 1}...")

            if browser_succeeded:
                # Bam nut "Update release"
                print("[SUBMIT] Dang bam nut 'Update release' de luu ban phat hanh...")
                update_btn = page.locator('button:has-text("Update release")').first
                update_btn.click()

                print(f"[SUBMIT] Dang cho GitHub xac nhan luu release ({view_url})...")
                try:
                    page.wait_for_url("**/releases/tag/**", timeout=30000)
                    print(f"[THANH CONG] Release da cap nhat hoan tat tai: {page.url}")
                except Exception:
                    time.sleep(4)
                    print("[SUBMIT] Da gui lenh cap nhat thanh cong.")

            try:
                context.close()
            except Exception:
                pass

    except Exception as ex:
        print(f"\n[LOI TRINH DUYET] {ex}")
        sys.exit(1)

    print("\n====================================================================")
    print(f"  [HOAN TAT 100%] Da upload thanh cong {len(target_files)} file len Release '{release_tag}'!")
    if browser_succeeded and final_elapsed > 0:
        print(f"  Dung luong: {total_target_mb:.2f} MB | Thoi gian: {final_elapsed:.1f}s | Toc do TB: {final_speed:.1f} Mbps")
    print(f"  URL: {view_url}")
    print("====================================================================")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Upload Release via Persistent Microsoft Edge Direct-to-S3")
    parser.add_argument("--login", action="store_true", help="Mo trinh duyet de dang nhap lai GitHub")
    parser.add_argument("--no-pause", action="store_true", help="Khong dung man hinh sau khi upload")
    parser.add_argument("--skip-pause", action="store_true", help="Khong dung man hinh sau khi upload")
    parser.add_argument("--tag", type=str, default="beta", help="Release tag tren GitHub (mac dinh: beta)")
    parser.add_argument("--file", "--files", nargs="+", help="Danh sach file can upload")
    parser.add_argument("--min-speed", "--min-speed-mbps", type=float, default=10.0, help="Nguong toc do toi thieu (Mbps), mac dinh 10.0 Mbps")
    parser.add_argument("--grace-period", type=int, default=7, help="So giay theo doi toc do truoc khi huy (mac dinh 7s)")
    parser.add_argument("--max-wait", type=int, default=900, help="Thoi gian cho toi da (giay), mac dinh 900s")
    parser.add_argument("--reverse", "--reverse-to-backup", action="store_true", help="Reverse to backup: Khoi phuc ban backup tren Release")
    args, _ = parser.parse_known_args()

    if args.reverse:
        print("========================================================")
        print(f"  REVERSE TO BACKUP: KHOI PHUC BAN BACKUP TREN RELEASE {args.tag}")
        print("========================================================")
        target_files = [Path(f).resolve() for f in args.file] if args.file else TARGET_FILES
        target_names = [p.name for p in target_files]
        ok = reverse_to_backup_assets(target_names)
        sys.exit(0 if ok else 1)

    try:
        perform_browser_upload(
            force_login=args.login,
            min_speed_mbps=args.min_speed,
            grace_period_sec=args.grace_period,
            max_wait_sec=args.max_wait,
            release_tag=args.tag,
            custom_files=args.file
        )
    except KeyboardInterrupt:
        print("\n[HUY] Nguoi dung da huy thao tac.")
        sys.exit(1)
    except Exception as e:
        print(f"\n[LOI] Xay ra loi trong qua trinh upload: {e}")
        sys.exit(1)
