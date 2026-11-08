import os
import sys

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(encoding='utf-8')
if hasattr(sys.stderr, 'reconfigure'):
    sys.stderr.reconfigure(encoding='utf-8')

import re
import argparse
import subprocess
import shutil
import numpy as np
import scipy.io.wavfile as wavfile
import torch
from transformers import Wav2Vec2Processor, Wav2Vec2ForCTC
from collections import defaultdict
import pyphen
import jaconv

dic_en = pyphen.Pyphen(lang='en_US')

JAPANESE_LOANWORDS = {
    'listen': (['Lis', 'ten'], ['り', 'すん']),
    'to': (['to'], ['と']),
    'my': (['my'], ['まい']),
    'love': (['love'], ['らぶ']),
    'heart': (['heart'], ['はあと']),
    'kisu': (['KI', 'SU'], ['き', 'す']),
    'kiss': (['kiss'], ['きす']),
    'yeah': (['yeah'], ['いえ']),
    'baby': (['ba', 'by'], ['べい', 'びー']),
    'one': (['one'], ['わん']),
    'two': (['two'], ['つー']),
    'three': (['three'], ['すりー']),
    'go': (['go'], ['ごー']),
    'no': (['no'], ['のー']),
    'oh': (['oh'], ['おー']),
    'you': (['you'], ['ゆー']),
    'me': (['me'], ['みー']),
}

def detect_language(text):
    vi_chars = set("àáảãạăắằẳẵặâấầẩẫậèéẻẽẹêếềểễệìíỉĩịòóỏõọôốồổỗộơớờởỡợùúủũụưứừửữựỳýỷỹỵđÀÁẢÃẠĂẮẰẲẴẶÂẤẦẨẪẬÈÉẺẼẸÊẾỀỂỄỆÌÍỈĨỊÒÓỎÕỌÔỐỒỔỖỘƠỚỜỞỠỢÙÚỦŨỤƯỨỪỬỮỰỲÝỶỸỴĐ")
    if any(c in vi_chars for c in text):
        return "vi"

    if re.search(r'[\u3040-\u309F\u30A0-\u30FF\u4E00-\u9FAF]', text):
        return "ja"

    ja_romaji_markers = {
        "kimi", "natsu", "owari", "shourai", "yume", "kibou", "wasurenai", "deaeru",
        "shinjite", "saikou", "omoide", "deai", "kousaten", "issho", "kaerou",
        "hontou", "totemo", "ureshiku", "hanabi", "yozora", "setsunaku", "kaze",
        "jikan", "tomo", "nagareru", "bouken", "iroiro", "futari", "himitsu",
        "kichi", "naka", "saigo", "arigatou", "sakende", "namida", "egao",
        "sayounara", "natsuyasumi", "taiyou", "tsuki", "nakayoku", "kanashiku",
        "sabishiku", "kenka", "totsuzen", "tegami", "denwa", "boku", "watashi",
        "anata", "kono", "sono", "ano", "dake", "kara", "demo", "kokoro", "sekai",
        "shunkan", "tsukisasaru", "tsumetai", "kodoku", "kurushindeta", "junpaku",
        "tsubasa", "yasumete", "yasashiku", "nemutte", "ikitai", "negai", "umareta",
        "deshou", "kane", "kirei", "fukaku", "jiyuu", "kiseki", "azukete", "saisho",
        "kisu", "tsutawaru", "kodou", "mune", "aisuru", "kimochi", "hikiyosete",
        "machigai", "kizutsuite", "tatakai", "soredemo", "owaranai", "dareka",
        "mata", "wo", "wa", "ga", "ni", "de", "mo", "to", "te", "ta", "no"
    }

    words = re.findall(r'[A-Za-z]+', text.lower())
    if words:
        ja_count = sum(1 for w in words if w in ja_romaji_markers)
        if ja_count >= 3 or (len(words) > 0 and (ja_count / len(words)) >= 0.15):
            return "ja"

    return "en"

def split_into_syllables_ja(raw_token):
    raw_token_clean = raw_token.strip()
    if not raw_token_clean:
        return []

    if '/' in raw_token_clean:
        parts = [p for p in raw_token_clean.split('/') if p]
        res = []
        for p in parts:
            core = re.sub(r"[^A-Za-z0-9]", "", p)
            hira = jaconv.kata2hira(jaconv.alphabet2kana(core.lower())) if core else ""
            res.append({"original": p, "phonemes": hira})
        return res

    if '-' in raw_token_clean:
        sub_words = raw_token_clean.split('-')
        res = []
        for idx, sub_w in enumerate(sub_words):
            sub_res = split_into_syllables_ja(sub_w)
            if idx < len(sub_words) - 1 and sub_res:
                sub_res[-1]["original"] += "-"
            res.extend(sub_res)
        return res

    m = re.match(r'^([^A-Za-z0-9]*)([A-Za-z0-9\']+)([^A-Za-z0-9]*)$', raw_token_clean)
    if not m:
        return [{"original": raw_token_clean, "phonemes": ""}]

    prefix, core, suffix = m.groups()
    core_clean = core.replace("'", "")
    core_lower = core_clean.lower()

    if core_lower in JAPANESE_LOANWORDS:
        syls, hiras = JAPANESE_LOANWORDS[core_lower]
        res = []
        for i, (s, h) in enumerate(zip(syls, hiras)):
            txt = (prefix if i == 0 else "") + s + (suffix if i == len(syls) - 1 else "")
            res.append({"original": txt, "phonemes": h})
        return res

    pattern = re.compile(
        r'(?i)'
        r'(?:tcha|tchu|tcho|kya|kyu|kyo|gya|gyu|gyo|sha|shu|sho|ja|ju|jo|cha|chu|cho|nya|nyu|nyo|hya|hyu|hyo|bya|byu|byo|pya|pyu|pyo|mya|myu|myo|rya|ryu|ryo|tsu|chi|shi|sya|syu|syo|tya|tyu|tyo|dza|dzu|dzo)'
        r'|'
        r'(?:kka|kki|kku|kke|kko|ssa|sshi|ssu|sse|sso|tta|tchi|ttsu|tte|tto|ppa|ppi|ppu|ppe|ppo)'
        r'|'
        r'(?:[ksthnhmrygwzdbpvfcj][aiueo])'
        r'|'
        r'[aiueo]'
        r'|'
        r'n(?=[^aiueoy]|$)'
    )
    matches = list(pattern.finditer(core_clean))
    moras = []
    last_end = 0
    for match in matches:
        if match.start() > last_end:
            extra = core_clean[last_end:match.start()]
            if moras:
                moras[-1] += extra
            else:
                moras.append(extra)
        moras.append(match.group())
        last_end = match.end()

    if last_end < len(core_clean):
        extra = core_clean[last_end:]
        if moras:
            moras[-1] += extra
        else:
            moras.append(extra)

    if not moras:
        moras = [core_clean]

    res = []
    for i, mora in enumerate(moras):
        mora_txt = mora
        if i == 0 and core.startswith("'"):
            mora_txt = "'" + mora_txt
        if i == len(moras) - 1 and core.endswith("'") and not mora_txt.endswith("'"):
            mora_txt = mora_txt + "'"

        txt = (prefix if i == 0 else "") + mora_txt + (suffix if i == len(moras) - 1 else "")
        hira = jaconv.kata2hira(jaconv.alphabet2kana(mora.lower()))
        res.append({"original": txt, "phonemes": hira})
    return res

CUSTOM_SYLLABLES_EN = {
    'fireflies': ['Fire', 'flies'],
    'pieces': ['pie', 'ces'],
    'forever': ['for', 'ev', 'er'],
    'into': ['in', 'to'],
    'someone': ['some', 'one'],
    'everything': ['ev', 'ery', 'thing'],
    'nobody': ['No', 'bod', 'y'],
    'searching': ['search', 'ing'],
    'thinking': ['think', 'ing'],
    'smiling': ['smi', 'ling'],
    'feeling': ['feel', 'ing'],
    'holding': ['hold', 'ing'],
    'courage': ['cour', 'age'],
    'letting': ['let', 'ting'],
    'easy': ['ea', 'sy'],
    'inside': ['in', 'side'],
    'sooner': ['soon', 'er'],
    'later': ['la', 'ter'],
    'apart': ['a', 'part'],
    'beautiful': ['beau', 'ti', 'ful'],
    'temperature': ['tem', 'per', 'a', 'ture'],
    'starship': ['star', 'ship'],
    'speeding': ['speed', 'ing'],
    'infinite': ['in', 'fi', 'nite'],
    'monumental': ['mon', 'u', 'men', 'tal'],
    'particles': ['par', 'ti', 'cles'],
    'heartache': ['heart', 'ache'],
    'mistake': ['mis', 'take'],
    'desire': ['de', 'sire'],
    'falling': ['fal', 'ling'],
    'distance': ['dis', 'tance'],
    'believe': ['be', 'lieve'],
}

def log_progress(percent, msg):
    print(f"PROGRESS:{percent}:{msg}", flush=True)

def split_into_syllables_en(raw_token):
    prefix_match = re.match(r"^([^A-Za-z0-9']*)([A-Za-z0-9']+)([^A-Za-z0-9']*)$", raw_token)
    if not prefix_match:
        return [raw_token]
    
    prefix, core, suffix = prefix_match.groups()
    core_lower = core.lower()
    
    if core_lower in CUSTOM_SYLLABLES_EN:
        syls = list(CUSTOM_SYLLABLES_EN[core_lower])
        if core[0].isupper() and syls:
            syls[0] = syls[0].capitalize()
    else:
        inserted = dic_en.inserted(core)
        if '-' in inserted:
            syls = inserted.split('-')
        else:
            syls = [core]
            
    if syls:
        if prefix:
            syls[0] = prefix + syls[0]
        if suffix:
            syls[-1] = syls[-1] + suffix
            
    return syls

def clean_token(s):
    return re.sub(r"[^A-Za-z0-9']", "", s).upper()

def format_ass_time(seconds):
    hours = int(seconds // 3600)
    minutes = int((seconds % 3600) // 60)
    secs = seconds % 60
    return f"{hours}:{minutes:02d}:{secs:05.2f}"

def remux_multitrack_video(input_media, raw_audio_wav, vocals_raw, no_vocals_raw,
                           output_path, remux_tracks, ffmpeg_path="ffmpeg"):
    """
    Remux video with selectable audio tracks:
      Track 1: background + vocal (raw extracted audio)
      Track 2: vocal (extracted acapella)
      Track 3: background (instrumental / beat)
    """
    if isinstance(remux_tracks, str):
        tracks = [int(t.strip()) for t in remux_tracks.split(",") if t.strip().isdigit()]
    elif isinstance(remux_tracks, (list, tuple, set)):
        tracks = [int(t) for t in remux_tracks]
    else:
        tracks = [1, 2]

    if not tracks:
        print("[!] No tracks selected for remuxing. Skipping remux.", flush=True)
        return

    cmd = [ffmpeg_path, "-y", "-i", input_media]
    input_indices = {}

    curr_input_idx = 1
    if 1 in tracks and os.path.exists(raw_audio_wav):
        cmd.extend(["-i", raw_audio_wav])
        input_indices[1] = curr_input_idx
        curr_input_idx += 1
    if 2 in tracks and os.path.exists(vocals_raw):
        cmd.extend(["-i", vocals_raw])
        input_indices[2] = curr_input_idx
        curr_input_idx += 1
    if 3 in tracks and os.path.exists(no_vocals_raw):
        cmd.extend(["-i", no_vocals_raw])
        input_indices[3] = curr_input_idx
        curr_input_idx += 1

    # Map video stream (optional, tolerates audio-only input)
    cmd.extend(["-map", "0:v:0?"])

    track_metadata = {
        1: "Full (Vocal + Background)",
        2: "Vocal",
        3: "Background (Instrumental)"
    }

    stream_audio_idx = 0
    for t in sorted(input_indices.keys()):
        inp_idx = input_indices[t]
        cmd.extend(["-map", f"{inp_idx}:a:0"])
        cmd.extend([
            f"-metadata:s:a:{stream_audio_idx}", f"title={track_metadata[t]}",
            f"-metadata:s:a:{stream_audio_idx}", f"handler_name={track_metadata[t]}"
        ])
        stream_audio_idx += 1

    cmd.extend(["-c:v", "copy", "-c:a", "aac", "-b:a", "320k"])
    os.makedirs(os.path.dirname(os.path.abspath(output_path)), exist_ok=True)
    cmd.append(output_path)

    print(f"[*] Executing FFmpeg remux: {' '.join(cmd)}", flush=True)
    res = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
    if res.returncode != 0:
        print(f"[!] FFmpeg remux stderr: {res.stderr}", flush=True)
        res.check_returncode()
    print(f"[✓] Remuxed Multi-Track Video: {output_path}", flush=True)

def run_karaoke_pipeline(input_media, lyrics_path=None, output_ass=None, lang="auto", ffmpeg_path="ffmpeg",
                         export_vocal=None, export_background=None, stems_only=False,
                         remux_output=None, remux_tracks=None, remux_only=False):
    """
    3-Tier Hierarchical Auto Karaoke Pipeline with Vocal/Background Stems Export:
      1. Vocal Separation: Demucs AI extracts high-fidelity vocals & no_vocals (background).
      2. Optional Stems Export: Save vocal track and background/instrumental track to user destinations.
      3. Stage 1 (Sentence-Level): Detect song sections / major interludes via vocal RMS & DP,
         run section-level acoustic CTC Trellis to fix exact sentence boundaries without interlude-stretching.
      4. Stage 2 (Word-Level): Within each fixed sentence, determine start & end of each word.
      5. Stage 3 (Syllable-Level): Within each fixed word duration, distribute centiseconds to syllables,
         capping sokuon and guaranteeing sum(\\k) == total_word_cs.
    """
    temp_dir = os.path.join(os.path.dirname(output_ass) if output_ass else os.path.dirname(os.path.abspath(input_media)),
                            "_temp_karaoke_" + str(os.getpid()))
    os.makedirs(temp_dir, exist_ok=True)
    
    try:
        log_progress(5, "Extracting audio from media file (44.1kHz stereo)...")
        raw_audio_wav = os.path.join(temp_dir, "extracted_audio.wav")
        cmd_extract = [
            ffmpeg_path, "-y", "-i", input_media,
            "-vn", "-ar", "44100", "-ac", "2", raw_audio_wav
        ]
        subprocess.run(cmd_extract, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

        log_progress(15, "Separating vocals with Demucs AI...")
        separated_dir = os.path.join(temp_dir, "separated")
        cmd_demucs = [
            sys.executable, "-m", "demucs",
            "--two-stems=vocals", "-d", "cuda" if torch.cuda.is_available() else "cpu",
            "-o", separated_dir, raw_audio_wav
        ]
        proc = subprocess.Popen(cmd_demucs, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, bufsize=1)
        for line in proc.stdout:
            m = re.search(r"(\d+)%\|", line)
            if m:
                p_val = 15 + int(int(m.group(1)) * 0.45) # 15% -> 60%
                log_progress(p_val, f"Separating vocals: {m.group(1)}%")
        proc.wait()

        vocals_raw = os.path.join(separated_dir, "htdemucs", "extracted_audio", "vocals.wav")
        no_vocals_raw = os.path.join(separated_dir, "htdemucs", "extracted_audio", "no_vocals.wav")

        # Fallback if htdemucs folder name varies
        if not os.path.exists(vocals_raw):
            for root, dirs, files in os.walk(separated_dir):
                if "vocals.wav" in files:
                    vocals_raw = os.path.join(root, "vocals.wav")
                if "no_vocals.wav" in files:
                    no_vocals_raw = os.path.join(root, "no_vocals.wav")

        # --- EXPORT VOCAL STEM IF REQUESTED ---
        if export_vocal and os.path.exists(vocals_raw):
            log_progress(61, f"Exporting vocal track to: {os.path.basename(export_vocal)}...")
            os.makedirs(os.path.dirname(os.path.abspath(export_vocal)), exist_ok=True)
            subprocess.run([ffmpeg_path, "-y", "-i", vocals_raw, export_vocal],
                           check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            print(f"[✓] Exported Vocal Track: {export_vocal}", flush=True)

        # --- EXPORT BACKGROUND / INSTRUMENTAL STEM IF REQUESTED ---
        if export_background and os.path.exists(no_vocals_raw):
            log_progress(63, f"Exporting background track to: {os.path.basename(export_background)}...")
            os.makedirs(os.path.dirname(os.path.abspath(export_background)), exist_ok=True)
            subprocess.run([ffmpeg_path, "-y", "-i", no_vocals_raw, export_background],
                           check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            print(f"[✓] Exported Background Track: {export_background}", flush=True)

        # --- REMUX MULTI-TRACK VIDEO IF REQUESTED ---
        if remux_output and remux_tracks:
            log_progress(65, f"Remuxing video with audio tracks ({remux_tracks})...")
            remux_multitrack_video(
                input_media=input_media,
                raw_audio_wav=raw_audio_wav,
                vocals_raw=vocals_raw,
                no_vocals_raw=no_vocals_raw,
                output_path=remux_output,
                remux_tracks=remux_tracks,
                ffmpeg_path=ffmpeg_path
            )

        # If stems-only or remux-only mode was requested, we are done
        if stems_only or remux_only:
            log_progress(100, "Processing complete!")
            print("[✓] Process completed successfully.", flush=True)
            return

        if not lyrics_path or not os.path.exists(lyrics_path):
            raise ValueError("Lyrics file is required for Karaoke alignment mode.")
        if not output_ass:
            raise ValueError("Output ASS path is required for Karaoke alignment mode.")

        with open(lyrics_path, "r", encoding="utf-8") as f:
            raw_lines = [l.strip() for l in f.readlines() if l.strip()]
        full_lyrics_text = " ".join(raw_lines)

        detected = detect_language(full_lyrics_text)
        if lang == "auto" or (lang == "en" and detected in ("ja", "vi")):
            if detected != lang:
                print(f"[!] Language auto-detected/corrected from '{lang}' to '{detected}' based on lyrics content.", flush=True)
                lang = detected

        if not os.path.exists(vocals_raw):
            log_progress(65, "Using extracted audio directly...")
            clean_vocals_16k = os.path.join(temp_dir, "vocals_16k.wav")
            subprocess.run([ffmpeg_path, "-y", "-i", raw_audio_wav, "-vn", "-ar", "16000", "-ac", "1", clean_vocals_16k],
                           check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        else:
            log_progress(65, "Normalizing vocal audio for alignment (16kHz mono)...")
            clean_vocals_16k = os.path.join(temp_dir, "vocals_16k.wav")
            subprocess.run([ffmpeg_path, "-y", "-i", vocals_raw, "-vn", "-ar", "16000", "-ac", "1", clean_vocals_16k],
                           check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

        log_progress(68, "Loading acoustic forced alignment model...")
        device = "cuda" if torch.cuda.is_available() else "cpu"
        if lang == "en":
            model_name = "facebook/wav2vec2-base-960h"
        elif lang == "vi":
            model_name = "nguyenvulebinh/wav2vec2-base-vietnamese-250h"
        elif lang == "ja":
            model_name = "vumichien/wav2vec2-large-xlsr-japanese-hiragana"
        else:
            model_name = "facebook/wav2vec2-base-960h"
        
        processor = Wav2Vec2Processor.from_pretrained(model_name)
        model = Wav2Vec2ForCTC.from_pretrained(model_name).to(device)
        model.eval()

        sample_rate, waveform = wavfile.read(clean_vocals_16k)
        if waveform.dtype != np.float32:
            waveform = waveform.astype(np.float32) / 32768.0
        if len(waveform.shape) > 1:
            waveform = waveform.mean(axis=1)

        vocab = processor.tokenizer.get_vocab()
        blank_id = processor.tokenizer.pad_token_id if processor.tokenizer.pad_token_id is not None else 0
        space_token = "|" if "|" in vocab else " "
        space_id = vocab.get(space_token, None)

        # Parse lyrics into structured words and syllables
        lines_info = []
        line_moras = []
        for l_idx, line in enumerate(raw_lines):
            words = line.split()
            words_data = []
            l_mora_count = 0
            for w_idx, w in enumerate(words):
                if lang == "ja":
                    syl_items = split_into_syllables_ja(w)
                elif lang == "en":
                    syl_items = [{"original": s, "phonemes": clean_token(s)} for s in split_into_syllables_en(w)]
                else:
                    syl_items = [{"original": w, "phonemes": clean_token(w)}]

                syl_objs = []
                for s_idx, item in enumerate(syl_items):
                    syl_toks = []
                    for ch in item["phonemes"]:
                        tid = vocab.get(ch, None)
                        if tid is not None:
                            syl_toks.append(tid)
                    is_sokuon = item["original"] in ("tta", "tte", "tto", "kka", "kki", "kku", "kke", "kko", "ppa", "ppi", "ppu", "ppe", "ppo", "ssa", "sshi", "ssu", "sse", "sso")
                    syl_objs.append({
                        "original": item["original"],
                        "tokens": syl_toks,
                        "is_sokuon": is_sokuon
                    })
                    l_mora_count += 1
                words_data.append({"original": w, "syllables": syl_objs})
            lines_info.append({"line": line, "words": words_data})
            line_moras.append(max(1, l_mora_count))

        # --- TIER 1: STAGE 1 (SENTENCE-LEVEL ALIGNMENT) ---
        log_progress(72, "[Stage 1/3] Detecting song sections and musical interludes...")
        total_audio_dur = len(waveform) / sample_rate
        hop_rms = int(0.05 * sample_rate)
        win_rms = int(0.10 * sample_rate)
        energy = [np.sqrt(np.mean(waveform[i:i+win_rms]**2)) for i in range(0, len(waveform) - win_rms, hop_rms)]
        energy = np.array(energy)
        t_axis = np.arange(len(energy)) * 0.05

        silence_thresh = 0.015
        is_silent = energy < silence_thresh

        clean_silent = is_silent.copy()
        for i in range(len(clean_silent)):
            if not clean_silent[i]:
                left_s = np.where(clean_silent[:i])[0]
                right_s = np.where(clean_silent[i:])[0]
                if len(left_s) > 0 and len(right_s) > 0:
                    l_idx = left_s[-1]
                    r_idx = i + right_s[0]
                    if (r_idx - l_idx) * 0.05 < 3.0:
                        clean_silent[i] = True

        interludes = []
        in_silence = False
        s_start = 0
        for i, silent in enumerate(clean_silent):
            if silent and not in_silence:
                in_silence = True
                s_start = t_axis[i]
            elif not silent and in_silence:
                in_silence = False
                s_end = t_axis[i]
                if (s_end - s_start) >= 9.0:
                    interludes.append((s_start, s_end))
        if in_silence and (t_axis[-1] - s_start) >= 9.0:
            interludes.append((s_start, t_axis[-1]))

        windows = []
        for k in range(len(interludes) - 1):
            ws = max(0.0, interludes[k][1] - 0.5)
            we = min(total_audio_dur, interludes[k + 1][0] + 0.5)
            if (we - ws) >= 5.0:
                windows.append((ws, we))

        if not windows:
            windows = [(0.0, total_audio_dur)]

        num_lines = len(line_moras)
        num_wins = len(windows)
        total_moras = sum(line_moras)
        total_dur = sum(we - ws for ws, we in windows)
        avg_rate = total_moras / max(1.0, total_dur)

        print(f"[!] Detected {num_wins} song sections separated by major interludes.", flush=True)
        for idx, (ws, we) in enumerate(windows):
            print(f"    Section {idx}: {ws:05.1f}s - {we:05.1f}s (dur: {we-ws:04.1f}s)", flush=True)

        # Dynamic Programming to partition sentences across sections
        dp = np.full((num_wins + 1, num_lines + 1), float("inf"))
        parent = np.zeros((num_wins + 1, num_lines + 1), dtype=int)
        dp[0, 0] = 0.0

        for w in range(1, num_wins + 1):
            w_dur = windows[w - 1][1] - windows[w - 1][0]
            for i in range(1, num_lines + 1):
                for j in range(0, i):
                    if dp[w - 1, j] < float("inf"):
                        m_count = sum(line_moras[j:i])
                        sec_rate = m_count / max(0.5, w_dur)
                        cost = ((sec_rate - avg_rate) / avg_rate)**2 * w_dur
                        if dp[w - 1, j] + cost < dp[w, i]:
                            dp[w, i] = dp[w - 1, j] + cost
                            parent[w, i] = j

        cur = num_lines
        cuts = [cur]
        for w in range(num_wins, 0, -1):
            cur = parent[w, cur]
            cuts.append(cur)
        cuts.reverse()

        for w in range(num_wins):
            ls = cuts[w]
            le = cuts[w + 1]
            print(f"    Section {w} assigned Lines {ls:02d}..{le-1:02d} ({le-ls} lines)", flush=True)

        log_progress(78, "[Stage 1/3] Performing Section-level CTC Trellis for exact sentence timing...")
        all_sentences = []

        for w in range(num_wins):
            start_line = cuts[w]
            end_line = cuts[w + 1]
            if start_line >= end_line:
                continue
            ws, we = windows[w]
            wav_sec = waveform[int(ws * sample_rate):int(we * sample_rate)]
            with torch.no_grad():
                logits_sec = model(torch.tensor(wav_sec).unsqueeze(0).to(device)).logits
                log_probs_sec = torch.nn.functional.log_softmax(logits_sec, dim=-1)[0].cpu()

            num_frames_sec = log_probs_sec.shape[0]
            time_per_frame = (len(wav_sec) / sample_rate) / num_frames_sec

            tokens = []
            token_meta = []
            for l_idx in range(start_line, end_line):
                words = lines_info[l_idx]["words"]
                for w_idx, w_obj in enumerate(words):
                    for s_idx, s_obj in enumerate(w_obj["syllables"]):
                        for tid in s_obj["tokens"]:
                            tokens.append(tid)
                            token_meta.append((l_idx, w_idx, s_idx, tid, False))
                    if space_id is not None and w_idx < len(words) - 1:
                        tokens.append(space_id)
                        token_meta.append((l_idx, w_idx, -1, space_id, True))

            num_tokens = len(tokens)
            num_states = 2 * num_tokens + 1
            state_tokens = torch.zeros(num_states, dtype=torch.long)
            for i in range(num_tokens):
                state_tokens[2 * i] = blank_id
                state_tokens[2 * i + 1] = tokens[i]
            state_tokens[2 * num_tokens] = blank_id

            mask_adv2 = torch.zeros(num_states, dtype=torch.bool)
            for i in range(1, num_tokens):
                if tokens[i] != tokens[i - 1]:
                    mask_adv2[2 * i + 1] = True

            trellis = torch.full((num_frames_sec, num_states), -float("inf"))
            trellis[0, 0] = log_probs_sec[0, blank_id]
            trellis[0, 1] = log_probs_sec[0, tokens[0]]

            for t in range(1, num_frames_sec):
                emits = log_probs_sec[t, state_tokens]
                c_stay = trellis[t - 1]
                c_adv1 = torch.cat([torch.tensor([-float("inf")]), trellis[t - 1, :-1]])
                c_adv2 = torch.cat([torch.tensor([-float("inf"), -float("inf")]), trellis[t - 1, :-2]])
                c_adv2 = torch.where(mask_adv2, c_adv2, torch.tensor(-float("inf")))
                max_prev = torch.maximum(torch.maximum(c_stay, c_adv1), c_adv2)
                trellis[t] = max_prev + emits

            candidates_end = [num_states - 1, num_states - 2]
            best_s = candidates_end[0] if trellis[-1, candidates_end[0]] > trellis[-1, candidates_end[1]] else candidates_end[1]
            cur_s = best_s
            path = []
            for t in range(num_frames_sec - 1, -1, -1):
                path.append((t, cur_s))
                if t == 0:
                    break
                s = cur_s
                score_stay = trellis[t - 1, s]
                score_adv1 = trellis[t - 1, s - 1] if s > 0 else -float("inf")
                score_adv2 = trellis[t - 1, s - 2] if s > 1 and mask_adv2[s] else -float("inf")
                best_cand = max(score_stay, score_adv1, score_adv2)
                if best_cand == score_stay:
                    cur_s = s
                elif best_cand == score_adv1:
                    cur_s = s - 1
                else:
                    cur_s = s - 2
            path.reverse()

            line_frames = defaultdict(list)
            word_frames = defaultdict(lambda: defaultdict(list))
            syl_frames = defaultdict(lambda: defaultdict(lambda: defaultdict(list)))

            for t_rel, s in path:
                if s % 2 == 1:
                    tok_idx = (s - 1) // 2
                    l_idx, w_idx, s_idx, tid, is_sp = token_meta[tok_idx]
                    if not is_sp:
                        line_frames[l_idx].append(t_rel)
                        word_frames[l_idx][w_idx].append(t_rel)
                        syl_frames[l_idx][w_idx][s_idx].append(t_rel)

            for l_idx in range(start_line, end_line):
                lf = line_frames[l_idx]
                l_start = ws + lf[0] * time_per_frame
                l_end = ws + (lf[-1] + 1) * time_per_frame

                words_data = []
                for w_idx, w_obj in enumerate(lines_info[l_idx]["words"]):
                    wf = word_frames[l_idx][w_idx]
                    syl_data = []
                    for s_idx, s_obj in enumerate(w_obj["syllables"]):
                        sf = syl_frames[l_idx][w_idx][s_idx]
                        syl_data.append({
                            "original": s_obj["original"],
                            "frames": sf,
                            "is_sokuon": s_obj["is_sokuon"],
                            "tpf": time_per_frame
                        })
                    words_data.append({
                        "word_idx": w_idx,
                        "original": w_obj["original"],
                        "frames": wf,
                        "syllables": syl_data,
                        "tpf": time_per_frame,
                        "sec_ws": ws
                    })

                all_sentences.append({
                    "line_idx": l_idx,
                    "text": lines_info[l_idx]["line"],
                    "start_time": l_start,
                    "end_time": l_end,
                    "words": words_data
                })
                print(f"  Sentence {l_idx:02d}: {format_ass_time(l_start)} -> {format_ass_time(l_end)} ({l_end-l_start:04.2f}s) | {lines_info[l_idx]['line']}", flush=True)

        # Smooth small breath pauses (< 0.6s) between lines in the same section
        for i in range(len(all_sentences) - 1):
            cur = all_sentences[i]
            nxt = all_sentences[i + 1]
            gap = nxt["start_time"] - cur["end_time"]
            if 0 < gap <= 0.6:
                cur["end_time"] = nxt["start_time"]

        # --- TIER 2: STAGE 2 (WORD-LEVEL ALIGNMENT) ---
        log_progress(88, "[Stage 2/3] Performing Word-level timing within fixed sentence boundaries...")
        for sent in all_sentences:
            l_start = sent["start_time"]
            l_end = sent["end_time"]
            words = sent["words"]
            num_words = len(words)

            word_boundaries = [l_start]
            for w_i in range(num_words - 1):
                w_cur = words[w_i]
                w_nxt = words[w_i + 1]
                wf_cur = w_cur["frames"]
                wf_next = w_nxt["frames"]
                tpf = w_cur["tpf"]
                sec_ws = w_cur["sec_ws"]
                if wf_cur and wf_next:
                    t_cur_end = sec_ws + (wf_cur[-1] + 1) * tpf
                    t_nxt_start = sec_ws + wf_next[0] * tpf
                    b_t = (t_cur_end + t_nxt_start) / 2.0 if t_nxt_start >= t_cur_end else t_cur_end
                elif wf_next:
                    b_t = sec_ws + wf_next[0] * tpf
                elif wf_cur:
                    b_t = sec_ws + (wf_cur[-1] + 1) * tpf
                else:
                    b_t = word_boundaries[-1] + 0.3
                b_t = max(word_boundaries[-1] + 0.08, min(l_end - 0.08 * (num_words - 1 - w_i), b_t))
                word_boundaries.append(b_t)
            word_boundaries.append(l_end)

            for w_i in range(num_words):
                w_st = word_boundaries[w_i]
                w_et = word_boundaries[w_i + 1]
                words[w_i]["start_time"] = w_st
                words[w_i]["end_time"] = w_et
                words[w_i]["dur_cs"] = max(1, int(round((w_et - w_st) * 100)))

        # --- TIER 3: STAGE 3 (SYLLABLE-LEVEL ALIGNMENT & ASS GENERATION) ---
        log_progress(95, "[Stage 3/3] Performing Syllable/Mora timing within fixed word boundaries...")
        ass_lines = [
            "[Script Info]",
            "Title: Auto Transcript Karaoke - Subtitle Edit GMTPC",
            "ScriptType: v4.00+",
            "WrapStyle: 0",
            "ScaledBorderAndShadow: yes",
            "YCbCr Matrix: TV.601",
            "PlayResX: 1920",
            "PlayResY: 1080",
            "",
            "[V4+ Styles]",
            "Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding",
            "Style: Karaoke_Top,Arial,56,&H00FFFFFF,&H0000FFFF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,3,2,8,30,30,70,1",
            "Style: Karaoke_Bottom,Arial,56,&H00FFFFFF,&H0000FFFF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,3,2,2,30,30,40,1",
            "Style: Karaoke_Backing,Arial,48,&H00E0E0E0,&H00FF8000,&H00000000,&H80000000,-1,1,0,0,100,100,0,0,1,3,2,2,30,30,110,1",
            "",
            "[Events]",
            "Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text"
        ]

        for sent in all_sentences:
            l_idx = sent["line_idx"]
            kara_tokens = []

            for w_idx, w_data in enumerate(sent["words"]):
                syls = w_data["syllables"]
                num_syls = len(syls)
                total_word_cs = w_data["dur_cs"]
                is_word_end = (w_idx < len(sent["words"]) - 1)
                tpf = w_data["tpf"]

                if num_syls == 1:
                    dur_cs = total_word_cs
                    s_txt = syls[0]["original"]
                    space_suffix = " " if is_word_end else ""
                    kara_tokens.append(f"{{\\k{dur_cs}}}{s_txt}{space_suffix}")
                else:
                    raw_durations = []
                    for s_info in syls:
                        sf = s_info["frames"]
                        dur_s = max(0.08, len(sf) * tpf) if sf else 0.18
                        if s_info["is_sokuon"]:
                            dur_s = min(dur_s, 0.12)
                        raw_durations.append(dur_s)
                    sum_raw = sum(raw_durations)
                    dur_cs_list = [max(1, int(round((d / sum_raw) * total_word_cs))) for d in raw_durations]
                    diff = total_word_cs - sum(dur_cs_list)
                    dur_cs_list[-1] = max(1, dur_cs_list[-1] + diff)

                    for s_idx, s_info in enumerate(syls):
                        dur_cs = dur_cs_list[s_idx]
                        s_txt = s_info["original"]
                        space_suffix = " " if (s_idx == num_syls - 1 and is_word_end) else ""
                        kara_tokens.append(f"{{\\k{dur_cs}}}{s_txt}{space_suffix}")

            raw_line_text = sent["text"]
            is_backing = raw_line_text.strip().startswith("(") and raw_line_text.strip().endswith(")")
            if is_backing:
                style_name = "Karaoke_Backing"
                layer = 1
            else:
                style_name = "Karaoke_Top" if (l_idx % 2 == 0) else "Karaoke_Bottom"
                layer = 0

            kara_text = "".join(kara_tokens).strip()
            start_str = format_ass_time(sent["start_time"])
            end_str = format_ass_time(sent["end_time"])
            dia = f"Dialogue: {layer},{start_str},{end_str},{style_name},,0,0,0,,{kara_text}"
            ass_lines.append(dia)

        with open(output_ass, "w", encoding="utf-8") as f:
            f.write("\n".join(ass_lines))

        log_progress(100, f"Sync complete! Generated {len(all_sentences)} Karaoke ASS dialogue lines.")
        print(f"[✓] SUCCESS: {output_ass}", flush=True)

    finally:
        try:
            shutil.rmtree(temp_dir, ignore_errors=True)
        except Exception:
            pass

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Subtitle Edit GMTPC Auto Karaoke Aligner Engine (3-Tier Hierarchical with Stems Export & Remux)")
    parser.add_argument("--input", required=True, help="Input media file (video or audio)")
    parser.add_argument("--lyrics", default=None, help="Input text lyrics file")
    parser.add_argument("--output", default=None, help="Output .ass file")
    parser.add_argument("--lang", default="auto", choices=["auto", "en", "vi", "ja"], help="Language: auto, en, vi or ja")
    parser.add_argument("--ffmpeg", default="ffmpeg", help="Path to ffmpeg executable")
    parser.add_argument("--export-vocal", default=None, help="Path to export extracted vocal file")
    parser.add_argument("--export-background", default=None, help="Path to export background/instrumental file")
    parser.add_argument("--stems-only", action="store_true", help="Only separate and export vocal/background without lyrics alignment")
    parser.add_argument("--remux-output", default=None, help="Path to export remuxed multi-track video file")
    parser.add_argument("--remux-tracks", default=None, help="Comma-separated track numbers to remux: 1 (BG+Vocal), 2 (Vocal), 3 (BG)")
    parser.add_argument("--remux-only", action="store_true", help="Only remux multi-track video without lyrics alignment")
    args = parser.parse_args()

    run_karaoke_pipeline(
        input_media=args.input,
        lyrics_path=args.lyrics,
        output_ass=args.output,
        lang=args.lang,
        ffmpeg_path=args.ffmpeg,
        export_vocal=args.export_vocal,
        export_background=args.export_background,
        stems_only=args.stems_only,
        remux_output=args.remux_output,
        remux_tracks=args.remux_tracks,
        remux_only=args.remux_only
    )
