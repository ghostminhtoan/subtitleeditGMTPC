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

    # If user explicitly specified syllables using '/', respect that boundary
    if '/' in raw_token_clean:
        parts = [p for p in raw_token_clean.split('/') if p]
        res = []
        for p in parts:
            core = re.sub(r"[^A-Za-z0-9]", "", p)
            hira = jaconv.kata2hira(jaconv.alphabet2kana(core.lower())) if core else ""
            res.append({"original": p, "phonemes": hira})
        return res

    # If word has hyphens (e.g. Juunen-go, kakushi-nagara), split and recursively tokenize each part
    if '-' in raw_token_clean:
        sub_words = raw_token_clean.split('-')
        res = []
        for idx, sub_w in enumerate(sub_words):
            sub_res = split_into_syllables_ja(sub_w)
            if idx < len(sub_words) - 1 and sub_res:
                sub_res[-1]["original"] += "-"
            res.extend(sub_res)
        return res

    # Extract punctuation prefix & suffix (quotes, parentheses, commas, etc.)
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
        # Restore quote if the original core had a leading or trailing quote (e.g. 'ta or sakende')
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

def run_karaoke_pipeline(input_media, lyrics_path, output_ass, lang="auto", ffmpeg_path="ffmpeg"):
    with open(lyrics_path, "r", encoding="utf-8") as f:
        raw_lines = [l.strip() for l in f.readlines() if l.strip()]
    full_lyrics_text = " ".join(raw_lines)

    detected = detect_language(full_lyrics_text)
    if lang == "auto" or (lang == "en" and detected in ("ja", "vi")):
        if detected != lang:
            print(f"[!] Language auto-detected/corrected from '{lang}' to '{detected}' based on lyrics content.", flush=True)
            lang = detected

    temp_dir = os.path.join(os.path.dirname(output_ass), "_temp_karaoke_" + str(os.getpid()))
    os.makedirs(temp_dir, exist_ok=True)
    
    try:
        log_progress(5, "Extracting audio from media file...")
        raw_16k_wav = os.path.join(temp_dir, "extracted_16k.wav")
        cmd_extract = [
            ffmpeg_path, "-y", "-i", input_media,
            "-vn", "-ar", "16000", "-ac", "1", raw_16k_wav
        ]
        subprocess.run(cmd_extract, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

        log_progress(15, "Separating vocals with Demucs AI...")
        separated_dir = os.path.join(temp_dir, "separated")
        cmd_demucs = [
            sys.executable, "-m", "demucs",
            "--two-stems=vocals", "-d", "cuda" if torch.cuda.is_available() else "cpu",
            "-o", separated_dir, raw_16k_wav
        ]
        proc = subprocess.Popen(cmd_demucs, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, bufsize=1)
        for line in proc.stdout:
            # Parse progress bar from demucs
            m = re.search(r"(\d+)%\|", line)
            if m:
                p_val = 15 + int(int(m.group(1)) * 0.45) # 15% -> 60%
                log_progress(p_val, f"Separating vocals: {m.group(1)}%")
        proc.wait()

        vocals_raw = os.path.join(separated_dir, "htdemucs", "extracted_16k", "vocals.wav")
        if not os.path.exists(vocals_raw):
            log_progress(60, "Using extracted audio directly...")
            clean_vocals_16k = raw_16k_wav
        else:
            log_progress(60, "Normalizing vocal audio...")
            clean_vocals_16k = os.path.join(temp_dir, "vocals_16k.wav")
            subprocess.run([ffmpeg_path, "-y", "-i", vocals_raw, "-vn", "-ar", "16000", "-ac", "1", clean_vocals_16k],
                           check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

        log_progress(65, "Loading acoustic forced alignment model...")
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

        lines_hierarchy = []
        tokens = []
        token_meta = []

        for line_idx, line in enumerate(raw_lines):
            words = line.split()
            line_words = []
            for word_idx, w in enumerate(words):
                if lang == "ja":
                    syl_items = split_into_syllables_ja(w)
                    syl_objs = []
                    for syl_idx, item in enumerate(syl_items):
                        syl_text = item["original"]
                        phonemes = item["phonemes"]
                        syl_tokens = []
                        for char_idx, ch in enumerate(phonemes):
                            tok_id = vocab.get(ch, None)
                            if tok_id is not None:
                                syl_tokens.append(tok_id)
                                token_meta.append((line_idx, word_idx, syl_idx, char_idx, ch, False))
                        syl_objs.append({
                            "original": syl_text,
                            "clean": phonemes,
                            "token_count": len(syl_tokens)
                        })
                        tokens.extend(syl_tokens)
                else:
                    syl_list = split_into_syllables_en(w) if lang == "en" else [w]
                    syl_objs = []
                    for syl_idx, syl in enumerate(syl_list):
                        clean_syl = clean_token(syl)
                        syl_tokens = []
                        for char_idx, ch in enumerate(clean_syl):
                            tok_id = vocab.get(ch, None)
                            if tok_id is not None:
                                syl_tokens.append(tok_id)
                                token_meta.append((line_idx, word_idx, syl_idx, char_idx, ch, False))
                        syl_objs.append({
                            "original": syl,
                            "clean": clean_syl,
                            "token_count": len(syl_tokens)
                        })
                        tokens.extend(syl_tokens)
                
                if space_id is not None and word_idx < len(words) - 1:
                    tokens.append(space_id)
                    token_meta.append((line_idx, word_idx, -1, -1, " ", True))
                
                line_words.append({"original_word": w, "syllables": syl_objs})
            lines_hierarchy.append({"original_line": line, "words": line_words})

        num_tokens = len(tokens)
        log_progress(75, f"Computing phoneme emission probabilities ({num_tokens} tokens)...")

        input_values = torch.tensor(waveform, dtype=torch.float32).unsqueeze(0).to(device)
        with torch.no_grad():
            logits = model(input_values).logits
            log_probs = torch.nn.functional.log_softmax(logits, dim=-1)[0].cpu()

        num_frames, vocab_size = log_probs.shape
        audio_duration = len(waveform) / sample_rate
        time_per_frame = audio_duration / num_frames

        log_progress(82, "Aligning syllable-level CTC Trellis matrix...")
        num_states = 2 * num_tokens + 1
        state_tokens = torch.zeros(num_states, dtype=torch.long)
        for i in range(num_tokens):
            state_tokens[2 * i] = blank_id
            state_tokens[2 * i + 1] = tokens[i]
        state_tokens[2 * num_tokens] = blank_id

        trellis = torch.full((num_frames, num_states), -float("inf"), dtype=torch.float32)
        trellis[0, 0] = log_probs[0, blank_id]
        trellis[0, 1] = log_probs[0, tokens[0]]

        mask_adv2 = torch.zeros(num_states, dtype=torch.bool)
        for i in range(1, num_tokens):
            s = 2 * i + 1
            if tokens[i] != tokens[i - 1]:
                mask_adv2[s] = True

        for t in range(1, num_frames):
            emits = log_probs[t, state_tokens]
            c_stay = trellis[t - 1]
            c_adv1 = torch.cat([torch.tensor([-float("inf")]), trellis[t - 1, :-1]])
            c_adv2 = torch.cat([torch.tensor([-float("inf"), -float("inf")]), trellis[t - 1, :-2]])
            c_adv2 = torch.where(mask_adv2, c_adv2, torch.tensor(-float("inf")))
            
            max_prev = torch.maximum(torch.maximum(c_stay, c_adv1), c_adv2)
            trellis[t] = max_prev + emits

        log_progress(90, "Backtracking optimal Viterbi path...")
        candidates_end = [num_states - 1, num_states - 2]
        best_s = candidates_end[0] if trellis[-1, candidates_end[0]] > trellis[-1, candidates_end[1]] else candidates_end[1]
        
        cur_s = best_s
        path = []
        for t in range(num_frames - 1, -1, -1):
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

        token_frames = defaultdict(list)
        for t, s in path:
            if s % 2 == 1:
                tok_idx = (s - 1) // 2
                token_frames[tok_idx].append(t)

        line_syl_frames = defaultdict(list)
        cur_syl_key = None
        cur_syl_frames = []
        cur_syl_text = ""
        cur_is_word_end = False

        for tok_idx, (l_idx, w_idx, s_idx, c_idx, ch, is_space) in enumerate(token_meta):
            if is_space:
                continue
            syl_key = (l_idx, w_idx, s_idx)
            if syl_key != cur_syl_key:
                if cur_syl_key is not None and cur_syl_frames:
                    line_syl_frames[cur_syl_key[0]].append({
                        "text": cur_syl_text,
                        "frames": cur_syl_frames,
                        "is_word_end": cur_is_word_end
                    })
                cur_syl_key = syl_key
                cur_syl_frames = []
                syl_obj = lines_hierarchy[l_idx]["words"][w_idx]["syllables"][s_idx]
                cur_syl_text = syl_obj["original"]
                cur_is_word_end = (s_idx == len(lines_hierarchy[l_idx]["words"][w_idx]["syllables"]) - 1)
            
            frames = token_frames.get(tok_idx, [])
            cur_syl_frames.extend(frames)

        if cur_syl_key is not None and cur_syl_frames:
            line_syl_frames[cur_syl_key[0]].append({
                "text": cur_syl_text,
                "frames": cur_syl_frames,
                "is_word_end": cur_is_word_end
            })

        log_progress(95, "Generating 2-Style ASS Karaoke subtitles...")
        line_raw_bounds = []
        for l_idx in range(len(lines_hierarchy)):
            syl_items = line_syl_frames.get(l_idx, [])
            valid_frames = [s["frames"] for s in syl_items if s["frames"]]
            if valid_frames:
                start_f = valid_frames[0][0]
                end_f = valid_frames[-1][-1] + 1
                line_raw_bounds.append({"idx": l_idx, "start_f": start_f, "end_f": end_f, "syls": syl_items})
            else:
                line_raw_bounds.append({"idx": l_idx, "start_f": -1, "end_f": -1, "syls": []})

        for k in range(len(line_raw_bounds) - 1):
            cur = line_raw_bounds[k]
            nxt = line_raw_bounds[k + 1]
            if cur["end_f"] > 0 and nxt["start_f"] > 0:
                gap_seconds = (nxt["start_f"] - cur["end_f"]) * time_per_frame
                if 0 < gap_seconds <= 1.2:
                    cur["end_f"] = nxt["start_f"]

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

        for item in line_raw_bounds:
            l_idx = item["idx"]
            syl_items = item["syls"]
            if not syl_items or item["start_f"] < 0:
                continue

            line_start_f = item["start_f"]
            line_end_f = item["end_f"]

            boundaries = [line_start_f]
            for i in range(len(syl_items) - 1):
                f_cur = syl_items[i]["frames"]
                f_next = syl_items[i + 1]["frames"]
                if f_cur and f_next:
                    b_f = max(f_cur[-1] + 1, min(f_next[0], (f_cur[-1] + f_next[0] + 1) // 2))
                elif f_next:
                    b_f = f_next[0]
                elif f_cur:
                    b_f = f_cur[-1] + 1
                else:
                    b_f = boundaries[-1] + 10
                boundaries.append(b_f)
            boundaries.append(line_end_f)

            kara_tokens = []
            for i, s_info in enumerate(syl_items):
                f_start = boundaries[i]
                f_end = max(f_start + 1, boundaries[i + 1])
                duration_cs = max(1, int(round((f_end - f_start) * time_per_frame * 100)))
                
                syl_text = s_info["text"]
                space_suffix = " " if s_info["is_word_end"] else ""
                kara_tokens.append(f"{{\\k{duration_cs}}}{syl_text}{space_suffix}")

            line_start_time = line_start_f * time_per_frame
            line_end_time = line_end_f * time_per_frame
            if line_end_time <= line_start_time:
                line_end_time = line_start_time + 1.2

            raw_line_text = lines_hierarchy[l_idx]["original_line"]
            is_backing_line = raw_line_text.strip().startswith("(") and raw_line_text.strip().endswith(")")
            
            if is_backing_line:
                style_name = "Karaoke_Backing"
                layer = 1
            else:
                style_name = "Karaoke_Top" if (l_idx % 2 == 0) else "Karaoke_Bottom"
                layer = 0

            kara_text = "".join(kara_tokens).strip()
            start_str = format_ass_time(line_start_time)
            end_str = format_ass_time(line_end_time)
            
            dialogue_line = f"Dialogue: {layer},{start_str},{end_str},{style_name},,0,0,0,,{kara_text}"
            ass_lines.append(dialogue_line)

        with open(output_ass, "w", encoding="utf-8") as f:
            f.write("\n".join(ass_lines))

        log_progress(100, f"Sync complete! Generated {len(ass_lines)-18} Karaoke ASS dialogue lines.")
        print(f"[✓] SUCCESS: {output_ass}")

    finally:
        try:
            shutil.rmtree(temp_dir, ignore_errors=True)
        except Exception:
            pass

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Subtitle Edit GMTPC Auto Karaoke Aligner Engine")
    parser.add_argument("--input", required=True, help="Input media file (video or audio)")
    parser.add_argument("--lyrics", required=True, help="Input text lyrics file")
    parser.add_argument("--output", required=True, help="Output .ass file")
    parser.add_argument("--lang", default="auto", choices=["auto", "en", "vi", "ja"], help="Language: auto, en, vi or ja")
    parser.add_argument("--ffmpeg", default="ffmpeg", help="Path to ffmpeg executable")
    args = parser.parse_args()

    run_karaoke_pipeline(args.input, args.lyrics, args.output, args.lang, args.ffmpeg)
