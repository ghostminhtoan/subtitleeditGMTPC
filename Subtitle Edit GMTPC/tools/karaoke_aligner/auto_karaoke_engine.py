import os
import sys

# Đảm bảo Windows luôn nạp đầy đủ các DLL CUDA/cuDNN từ torch/lib
for candidate_dir in [
    os.path.join(os.path.dirname(sys.executable), "Lib", "site-packages", "torch", "lib"),
    os.path.join(os.path.dirname(os.path.dirname(sys.executable)), "lib", "site-packages", "torch", "lib"),
    os.path.join(os.path.dirname(__file__), "..", "..", "python", "Lib", "site-packages", "torch", "lib"),
]:
    if os.path.isdir(candidate_dir):
        try:
            if hasattr(os, "add_dll_directory"):
                os.add_dll_directory(candidate_dir)
        except Exception:
            pass
        os.environ["PATH"] = candidate_dir + os.pathsep + os.environ.get("PATH", "")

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
import scipy.signal as signal
import torch

# Phòng vệ triệt để lỗi cuDNN trên mọi GPU/driver khi thiếu file precompiled DLL:
if torch.cuda.is_available():
    try:
        _t_x = torch.zeros(1, 1, 160, device="cuda")
        _t_c = torch.nn.Conv1d(1, 1, 3).to("cuda")
        _ = _t_c(_t_x)
    except Exception:
        torch.backends.cudnn.enabled = False

# Tự động trỏ MELBAND_ROFORMER_MODELS_PATH đến thư mục models nội bộ của AutoKaraoke (nếu có)
_engine_dir = os.path.dirname(os.path.abspath(__file__))
for _m_cand in [
    os.path.join(_engine_dir, "models"),
    os.path.join(_engine_dir, "..", "models"),
    os.path.join(os.path.dirname(sys.executable), "models"),
    os.path.join(os.path.dirname(sys.executable), "..", "models")
]:
    if os.path.isdir(_m_cand) and not os.environ.get("MELBAND_ROFORMER_MODELS_PATH"):
        os.environ["MELBAND_ROFORMER_MODELS_PATH"] = os.path.abspath(_m_cand)
        break

from transformers import Wav2Vec2Processor, Wav2Vec2ForCTC
from collections import defaultdict
import pyphen
import jaconv

try:
    from zh_trans import trad_to_simp, is_traditional_chinese
except Exception:
    def trad_to_simp(t): return t
    def is_traditional_chinese(t): return False

dic_en = pyphen.Pyphen(lang='en_US')

def extract_acoustic_features(waveform, sample_rate=16000):
    """
    Extracts acoustic dynamics from vocal waveform:
    1. Short-Time RMS Energy Envelope (100 fps = 10ms hop) for vocal release / pause detection.
    2. Spectral Flux + High-Frequency Content Onset Detection Function (ODF) for note attack detection.
    """
    if len(waveform) == 0:
        return np.array([]), [], -60.0

    hop_length = int(sample_rate * 0.01) # 160 samples = 10ms
    win_length = int(sample_rate * 0.032) # 512 samples = 32ms

    num_frames = max(1, (len(waveform) - win_length) // hop_length + 1)
    rms_env = np.zeros(num_frames, dtype=np.float32)

    for i in range(num_frames):
        seg = waveform[i * hop_length : i * hop_length + win_length]
        rms_env[i] = np.sqrt(np.mean(seg ** 2) + 1e-12)

    rms_db = 20.0 * np.log10(rms_env + 1e-6)
    peak_db = float(np.max(rms_db)) if len(rms_db) > 0 else -60.0
    silence_thresh_db = max(peak_db - 34.0, -42.0)

    try:
        f, t_stft, Zxx = signal.stft(waveform, fs=sample_rate, nperseg=win_length, noverlap=win_length - hop_length)
        mag = np.abs(Zxx)

        # Spectral flux: positive difference between successive spectral frames
        diff = np.maximum(0.0, mag[:, 1:] - mag[:, :-1])
        sf = np.sum(diff, axis=0)

        # High Frequency Content: emphasize consonant and plosive attacks
        freq_weights = np.linspace(1.0, 4.0, mag.shape[0])[:, None]
        hfc = np.sum(mag[:, 1:] * freq_weights, axis=0)

        # Vectorized Harmonic Product Spectrum (HPS) for Pitch / F0 note change detection
        # Singing vocal fundamental frequency range: 65 Hz (C2) to 900 Hz (A5)
        bin_freq = sample_rate / win_length
        min_bin = max(1, int(65 / bin_freq))
        max_bin = min(mag.shape[0] // 3, int(900 / bin_freq))

        pitch_odf = np.zeros_like(sf)
        if max_bin > min_bin:
            hps_prod = mag[:max_bin, :].copy()
            hps_prod[:max_bin // 2, :] *= mag[::2, :][:max_bin // 2, :]
            hps_prod[:max_bin // 3, :] *= mag[::3, :][:max_bin // 3, :]
            peak_bins = np.argmax(hps_prod[min_bin:max_bin, :], axis=0) + min_bin
            f0 = peak_bins * bin_freq

            # Mask low energy / unvoiced frames
            frame_rms = rms_env[:len(f0)]
            voiced = (frame_rms > (np.max(frame_rms) * 0.05)) & (f0 > 50.0)
            midi = np.where(voiced, 69.0 + 12.0 * np.log2(np.maximum(1.0, f0) / 440.0), 0.0)

            # Note change: semitone jump >= 0.5 (half-step or more in musical pitch)
            both_voiced = voiced[1:] & voiced[:-1]
            delta_midi = np.where(both_voiced, np.abs(midi[1:] - midi[:-1]), 0.0)
            delta_midi = delta_midi[:len(sf)]
            if len(delta_midi) < len(sf):
                delta_midi = np.pad(delta_midi, (0, len(sf) - len(delta_midi)))
            pitch_odf = np.maximum(0.0, delta_midi - 0.4)
            if np.std(pitch_odf) > 1e-4:
                pitch_odf = (pitch_odf - np.mean(pitch_odf)) / (np.std(pitch_odf) + 1e-6)

        # Normalize and blend: Consonant attack + Energy flux + Pitch transition
        sf_norm = (sf - np.mean(sf)) / (np.std(sf) + 1e-6)
        hfc_norm = (hfc - np.mean(hfc)) / (np.std(hfc) + 1e-6)
        odf = np.maximum(0.0, sf_norm + 0.6 * hfc_norm + 0.8 * pitch_odf)

        odf_thresh = np.mean(odf) + 0.5 * np.std(odf)
        peaks, _ = signal.find_peaks(odf, height=odf_thresh, distance=5) # min 50ms distance
        onset_times = [float(p * 0.01) for p in peaks]
    except Exception as e:
        print(f"[!] Warning: Onset extraction fallback: {e}", flush=True)
        onset_times = []

    return rms_db, onset_times, silence_thresh_db

def snap_to_onset(target_t, onset_times, window_left=0.06, window_right=0.04):
    """
    Snaps target timestamp to nearest acoustic onset within [target_t - window_left, target_t + window_right].
    """
    if not onset_times:
        return target_t
    valid = [o for o in onset_times if (target_t - window_left) <= o <= (target_t + window_right)]
    if not valid:
        return target_t
    return min(valid, key=lambda o: abs(o - target_t))

def find_vocal_release(start_t, max_end_t, rms_db, silence_thresh_db, frame_dur=0.01):
    """
    Scans backward from max_end_t to find where vocal energy actually stopped before pause/breath.
    """
    if len(rms_db) == 0 or max_end_t <= start_t:
        return max_end_t
    start_frame = max(0, int(start_t / frame_dur))
    end_frame = min(len(rms_db) - 1, int(max_end_t / frame_dur))
    if end_frame <= start_frame:
        return max_end_t

    consecutive_silent = 0
    cutoff_frame = end_frame
    for f in range(end_frame, start_frame, -1):
        if rms_db[f] < silence_thresh_db:
            consecutive_silent += 1
            if consecutive_silent >= 4: # 40ms of silence
                cutoff_frame = f
        else:
            if consecutive_silent >= 4:
                break
            consecutive_silent = 0

    release_t = (cutoff_frame + 2) * frame_dur
    return max(start_t + 0.1, min(max_end_t, release_t))

def find_vocal_sustain_end(ctc_end_t, max_allowed_end_t, rms_db, silence_thresh_db, frame_dur=0.01):
    """
    Scans forward from ctc_end_t to trace sustained singing vowels until real breath/pause silence.
    Prevents singer's final notes from getting cut short prematurely.
    """
    if len(rms_db) == 0 or max_allowed_end_t <= ctc_end_t:
        return ctc_end_t
    start_frame = max(0, int(ctc_end_t / frame_dur))
    max_frame = min(len(rms_db) - 1, int(max_allowed_end_t / frame_dur))
    if max_frame <= start_frame:
        return ctc_end_t

    consecutive_silent = 0
    cutoff_frame = start_frame
    for f in range(start_frame, max_frame):
        if rms_db[f] < silence_thresh_db:
            consecutive_silent += 1
            if consecutive_silent >= 12: # 120ms of real pause / silence
                cutoff_frame = max(start_frame, f - consecutive_silent)
                break
        else:
            consecutive_silent = 0
            cutoff_frame = f

    release_t = (cutoff_frame + 2) * frame_dur
    return max(ctc_end_t, min(max_allowed_end_t, release_t))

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

PINYIN_TONE_MAP = {
    'ā': 'a', 'á': 'a', 'ǎ': 'a', 'à': 'a',
    'ē': 'e', 'é': 'e', 'ě': 'e', 'è': 'e',
    'ī': 'i', 'í': 'i', 'ǐ': 'i', 'ì': 'i',
    'ō': 'o', 'ó': 'o', 'ǒ': 'o', 'ò': 'o',
    'ū': 'u', 'ú': 'u', 'ǔ': 'u', 'ù': 'u',
    'ǖ': 'v', 'ǘ': 'v', 'ǚ': 'v', 'ǜ': 'v', 'ü': 'v', 'v': 'v'
}

def normalize_pinyin_text(s: str) -> str:
    return ''.join(PINYIN_TONE_MAP.get(c, c) for c in s.lower())

def detect_language(text):
    vi_chars = set("àáảãạăắằẳẵặâấầẩẫậèéẻẽẹêếềểễệìíỉĩịòóỏõọôốồổỗộơớờởỡợùúủũụưứừửữựỳýỷỹỵđÀÁẢÃẠĂẮẰẲẴẶÂẤẦẨẪẬÈÉẺẼẸÊẾỀỂỄỆÌÍỈĨỊÒÓỎÕỌÔỐỒỔỖỘƠỚỜỞỠỢÙÚỦŨỤƯỨỪỬỮỰỲÝỶỸỴĐ")
    if any(c in vi_chars for c in text):
        return "vi"

    # Nếu có Hiragana hoặc Katakana -> Chắc chắn là Tiếng Nhật
    if re.search(r'[\u3040-\u309F\u30A0-\u30FF]', text):
        return "ja"

    # Nếu có chữ Hán Hanzi (không có Kana) -> Tiếng Trung Giản thể hoặc Phồn thể
    if re.search(r'[\u4E00-\u9FAF]', text):
        if is_traditional_chinese(text):
            return "zh-tw"
        return "zh-cn"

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

    zh_pinyin_markers = {
        "wo", "ni", "ta", "men", "shi", "bu", "de", "le", "ma", "zai",
        "you", "ai", "hen", "hao", "shuo", "dao", "xiang", "qu", "lai",
        "zhe", "na", "ge", "zhong", "guo", "dou", "yao", "kan", "hui",
        "yi", "xin", "sheng", "shang", "xia", "tian", "di", "ren", "zuo", "shou", "jian"
    }

    norm_text = normalize_pinyin_text(text)
    words = re.findall(r'[a-z]+', norm_text)
    if words:
        ja_count = sum(1 for w in words if w in ja_romaji_markers)
        if ja_count >= 3 or (len(words) > 0 and (ja_count / len(words)) >= 0.15):
            return "ja"
        zh_count = sum(1 for w in words if w in zh_pinyin_markers)
        if zh_count >= 2 or (len(words) > 0 and (zh_count / len(words)) >= 0.10):
            return "zh-pinyin"

    return "en"

PINYIN_SYLLABLES_BASE = frozenset([
    'a', 'ai', 'an', 'ang', 'ao', 'ba', 'bai', 'ban', 'bang', 'bao', 'bei', 'ben', 'beng', 'bi', 'bian', 'biao', 'bie', 'bin', 'bing', 'bo', 'bu',
    'ca', 'cai', 'can', 'cang', 'cao', 'ce', 'cen', 'ceng', 'cha', 'chai', 'chan', 'chang', 'chao', 'che', 'chen', 'cheng', 'chi', 'chong', 'chou', 'chu', 'chua', 'chuai', 'chuan', 'chuang', 'chui', 'chun', 'chuo', 'ci', 'cong', 'cou', 'cu', 'cuan', 'cui', 'cun', 'cuo',
    'da', 'dai', 'dan', 'dang', 'dao', 'de', 'dei', 'den', 'deng', 'di', 'dia', 'dian', 'diao', 'die', 'ding', 'diu', 'dong', 'dou', 'du', 'duan', 'dui', 'dun', 'duo',
    'e', 'ei', 'en', 'eng', 'er',
    'fa', 'fan', 'fang', 'fei', 'fen', 'feng', 'fo', 'fou', 'fu',
    'ga', 'gai', 'gan', 'gang', 'gao', 'ge', 'gei', 'gen', 'geng', 'gong', 'gou', 'gu', 'gua', 'guai', 'guan', 'guang', 'gui', 'gun', 'guo',
    'ha', 'hai', 'han', 'hang', 'hao', 'he', 'hei', 'hen', 'heng', 'hong', 'hou', 'hu', 'hua', 'huai', 'huan', 'huang', 'hui', 'hun', 'huo',
    'ji', 'jia', 'jian', 'jiang', 'jiao', 'jie', 'jin', 'jing', 'jiong', 'jiu', 'ju', 'juan', 'jue', 'jun',
    'ka', 'kai', 'kan', 'kang', 'kao', 'ke', 'kei', 'ken', 'keng', 'kong', 'kou', 'ku', 'kua', 'kuai', 'kuan', 'kuang', 'kui', 'kun', 'kuo',
    'la', 'lai', 'lan', 'lang', 'lao', 'le', 'lei', 'leng', 'li', 'lia', 'lian', 'liang', 'liao', 'lie', 'lin', 'ling', 'liu', 'lo', 'long', 'lou', 'lu', 'luan', 'lun', 'luo', 'lv', 'lve',
    'ma', 'mai', 'man', 'mang', 'mao', 'me', 'mei', 'men', 'meng', 'mi', 'mian', 'miao', 'mie', 'min', 'ming', 'miu', 'mo', 'mou', 'mu',
    'na', 'nai', 'nan', 'nang', 'nao', 'ne', 'nei', 'nen', 'neng', 'ni', 'nian', 'niang', 'niao', 'nie', 'nin', 'ning', 'niu', 'nong', 'nou', 'nu', 'nuan', 'nun', 'nuo', 'nv', 'nve',
    'o', 'ou',
    'pa', 'pai', 'pan', 'pang', 'pao', 'pei', 'pen', 'peng', 'pi', 'pian', 'piao', 'pie', 'pin', 'ping', 'po', 'pou', 'pu',
    'qi', 'qia', 'qian', 'qiang', 'qiao', 'qie', 'qin', 'qing', 'qiong', 'qiu', 'qu', 'quan', 'que', 'qun',
    'ran', 'rang', 'rao', 're', 'ren', 'reng', 'ri', 'rong', 'rou', 'ru', 'ruan', 'rui', 'run', 'ruo',
    'sa', 'sai', 'san', 'sang', 'sao', 'se', 'sen', 'seng', 'sha', 'shai', 'shan', 'shang', 'shao', 'she', 'shei', 'shen', 'sheng', 'shi', 'shou', 'shu', 'shua', 'shuai', 'shuan', 'shuang', 'shui', 'shun', 'shuo', 'si', 'song', 'sou', 'su', 'suan', 'sui', 'sun', 'suo',
    'ta', 'tai', 'tan', 'tang', 'tao', 'te', 'tei', 'teng', 'ti', 'tian', 'tiao', 'tie', 'ting', 'tong', 'tou', 'tu', 'tuan', 'tui', 'tun', 'tuo',
    'wa', 'wai', 'wan', 'wang', 'wei', 'wen', 'weng', 'wo', 'wu',
    'xi', 'xia', 'xian', 'xiang', 'xiao', 'xie', 'xin', 'xing', 'xiong', 'xiu', 'xu', 'xuan', 'xue', 'xun',
    'ya', 'yan', 'yang', 'yao', 'ye', 'yi', 'yin', 'ying', 'yo', 'yong', 'you', 'yu', 'yuan', 'yue', 'yun',
    'za', 'zai', 'zan', 'zang', 'zao', 'ze', 'zei', 'zen', 'zeng', 'zha', 'zhai', 'zhan', 'zhang', 'zhao', 'zhe', 'zhei', 'zhen', 'zheng', 'zhi', 'zhong', 'zhou', 'zhu', 'zhua', 'zhuai', 'zhuan', 'zhuang', 'zhui', 'zhun', 'zhuo', 'zi', 'zong', 'zou', 'zu', 'zuan', 'zui', 'zun', 'zuo'
])

PINYIN_TONE_MAP = {
    'ā': 'a', 'á': 'a', 'ǎ': 'a', 'à': 'a',
    'ē': 'e', 'é': 'e', 'ě': 'e', 'è': 'e',
    'ī': 'i', 'í': 'i', 'ǐ': 'i', 'ì': 'i',
    'ō': 'o', 'ó': 'o', 'ǒ': 'o', 'ò': 'o',
    'ū': 'u', 'ú': 'u', 'ǔ': 'u', 'ù': 'u',
    'ǖ': 'v', 'ǘ': 'v', 'ǚ': 'v', 'ǜ': 'v', 'ü': 'v', 'v': 'v'
}

def normalize_pinyin_text(s: str) -> str:
    return ''.join(PINYIN_TONE_MAP.get(c, c) for c in s.lower())

def split_pinyin_compound_word(word: str):
    """
    Splits compound Pinyin words into individual syllables (e.g. Zuǒshǒu -> ['Zuǒ', 'shǒu']).
    Preserves case and punctuation.
    """
    m_lead = re.match(r'^[^\w\u4e00-\u9fff]+', word)
    leading = m_lead.group(0) if m_lead else ''
    core_with_trail = word[len(leading):]
    m_trail = re.search(r'[^\w\u4e00-\u9fff]+$', core_with_trail)
    trailing = m_trail.group(0) if m_trail else ''
    core = core_with_trail[:-len(trailing)] if trailing else core_with_trail

    if not core:
        return [word]

    norm = normalize_pinyin_text(core)
    n = len(norm)
    memo = {}
    def solve(i):
        if i == n:
            return [[]]
        if i in memo:
            return memo[i]
        paths = []
        for length in range(min(6, n - i), 0, -1):
            sub = norm[i:i+length]
            if sub in PINYIN_SYLLABLES_BASE:
                for p in solve(i + length):
                    paths.append([i + length] + p)
        memo[i] = paths
        return paths

    paths = solve(0)
    if not paths:
        return [word]

    cuts = [0] + paths[0]
    res = []
    for k in range(len(cuts) - 1):
        syl = core[cuts[k]:cuts[k+1]]
        if k == 0 and leading: syl = leading + syl
        if k == len(cuts) - 2 and trailing: syl = syl + trailing
        res.append(syl)
    return res

def split_into_syllables_zh(raw_token):
    raw_token_clean = raw_token.strip('\ufeff \t\r\n')
    if not raw_token_clean:
        return []

    if '/' in raw_token_clean:
        parts = [p for p in raw_token_clean.split('/') if p]
        res = []
        for p in parts:
            simp = trad_to_simp(p)
            res.append({"original": p, "phonemes": simp})
        return res

    # Nếu token chứa chữ Hán: mỗi chữ Hán là 1 âm tiết
    if re.search(r'[\u4e00-\u9fff]', raw_token_clean):
        res = []
        # Tách chữ Hán kèm chữ Latinh hoặc dấu câu nếu có
        parts = re.findall(r'[\u4e00-\u9fff]|[^\u4e00-\u9fff\s]+', raw_token_clean)
        for part in parts:
            if re.match(r'[\u4e00-\u9fff]', part):
                simp = trad_to_simp(part)
                res.append({"original": part, "phonemes": simp})
            else:
                p_syls = split_pinyin_compound_word(part)
                for s in p_syls:
                    clean_s = re.sub(r'[.,?!;:\"\'()\-–\ufeff]', '', s)
                    norm_s = normalize_pinyin_text(clean_s).upper()
                    res.append({"original": s, "phonemes": norm_s})
        return res

    # Nếu token là Pinyin (ký tự Latin có thể có dấu thanh điệu ā, á, ǎ, à...)
    pinyin_syls = split_pinyin_compound_word(raw_token_clean)
    res = []
    for s in pinyin_syls:
        clean_s = re.sub(r'[.,?!;:\"\'()\-–\ufeff]', '', s)
        norm_s = normalize_pinyin_text(clean_s).upper()
        res.append({"original": s, "phonemes": norm_s})
    return res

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
    vowels = set("aiueo")
    for i, mora in enumerate(moras):
        mora_txt = mora
        if i == 0 and core.startswith("'"):
            mora_txt = "'" + mora_txt
        if i == len(moras) - 1 and core.endswith("'") and not mora_txt.endswith("'"):
            mora_txt = mora_txt + "'"

        txt = (prefix if i == 0 else "") + mora_txt + (suffix if i == len(moras) - 1 else "")
        hira = jaconv.kata2hira(jaconv.alphabet2kana(mora.lower()))

        is_elongation = False
        mora_lower = mora.lower()
        if i > 0 and mora_lower in vowels:
            prev_mora = moras[i - 1].lower()
            if prev_mora and prev_mora[-1] == mora_lower:
                is_elongation = True
        elif mora in ("ー", "〜", "~"):
            is_elongation = True

        res.append({"original": txt, "phonemes": hira, "is_elongation": is_elongation})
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

def separate_audio_stems(raw_audio_wav, temp_dir, separator_model="mel_band_roformer"):
    """
    Separates raw audio into vocals and instrumental (background) stems.
    Supports:
      1. 'mel_band_roformer' (Kimberley Jensen Vocals - SOTA, SDR ~13dB)
      2. 'demucs' (HTDemucs - Fallback)
    Returns: (vocals_wav_path, no_vocals_wav_path)
    """
    separated_dir = os.path.join(temp_dir, "separated")
    os.makedirs(separated_dir, exist_ok=True)

    use_melband = (separator_model in ("mel_band_roformer", "melband", "roformer", "auto"))

    if use_melband:
        try:
            log_progress(15, "Separating vocals with Mel-Band RoFormer (Kim Vocals SOTA)...")
            in_dir = os.path.join(separated_dir, "melband_in")
            out_dir = os.path.join(separated_dir, "melband_out")
            os.makedirs(in_dir, exist_ok=True)
            os.makedirs(out_dir, exist_ok=True)

            in_wav = os.path.join(in_dir, "track.wav")
            if not os.path.exists(in_wav):
                try:
                    os.link(raw_audio_wav, in_wav)
                except Exception:
                    shutil.copy2(raw_audio_wav, in_wav)

            device_str = "cuda" if torch.cuda.is_available() else "cpu"
            cmd_melband = [
                sys.executable, "-c",
                "import sys, mel_band_roformer.inference as mbi; mbi.proc_folder(sys.argv[1:])",
                "--input_folder", in_dir,
                "--store_dir", out_dir,
                "--device", device_str
            ]
            models_dir_env = os.environ.get("MELBAND_ROFORMER_MODELS_PATH")
            if models_dir_env and os.path.isdir(models_dir_env):
                cmd_melband.extend(["--models_dir", models_dir_env])
            print(f"[*] Running Mel-Band RoFormer vocal separation (device={device_str})...", flush=True)
            proc = subprocess.Popen(cmd_melband, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, bufsize=1)
            for line in proc.stdout:
                line_str = line.strip()
                if line_str and not line_str.startswith("Tracks:"):
                    print(f"[MelBand] {line_str}", flush=True)
                m = re.search(r"(\d+)%\|", line)
                if m:
                    pct = 15 + int(int(m.group(1)) * 0.45)
                    log_progress(pct, f"Separating vocals (Mel-Band RoFormer): {m.group(1)}%")
            proc.wait()

            mel_vocals = os.path.join(out_dir, "track_vocals.wav")
            mel_bg = os.path.join(out_dir, "track_instrumental.wav")
            if proc.returncode == 0 and os.path.exists(mel_vocals) and os.path.getsize(mel_vocals) > 1000:
                log_progress(60, "Mel-Band RoFormer separation complete.")
                return mel_vocals, mel_bg
            else:
                print(f"[!] Mel-Band RoFormer exited with code {proc.returncode}, falling back to Demucs AI...", flush=True)
        except Exception as ex:
            print(f"[!] Mel-Band RoFormer error ({ex}), falling back to Demucs AI...", flush=True)

    # Fallback to Demucs AI
    log_progress(15, "Separating vocals with Demucs AI...")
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
            log_progress(p_val, f"Separating vocals (Demucs): {m.group(1)}%")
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

    return vocals_raw, no_vocals_raw

def run_karaoke_pipeline(input_media, lyrics_path=None, output_ass=None, lang="auto", ffmpeg_path="ffmpeg",
                         export_vocal=None, export_background=None, stems_only=False,
                         remux_output=None, remux_tracks=None, remux_only=False,
                         aligner_model="auto", separator_model="mel_band_roformer"):
    """
    3-Tier Hierarchical Auto Karaoke Pipeline with Vocal/Background Stems Export:
      1. Vocal Separation: Mel-Band RoFormer SOTA (or Demucs) extracts high-fidelity vocals & background.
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

        vocals_raw, no_vocals_raw = separate_audio_stems(raw_audio_wav, temp_dir, separator_model=separator_model)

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
        if lang == "auto" or (lang == "en" and detected in ("ja", "vi", "zh", "zh-cn", "zh-tw", "zh-pinyin", "pinyin")):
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
        use_mms = (aligner_model == "mms")

        if use_mms:
            model_name = "facebook/mms-1b-all"
            mms_lang_map = {
                "vi": "vie",
                "en": "eng",
                "ja": "jpn",
                "zh": "cmn-script_simplified",
                "zh-cn": "cmn-script_simplified",
                "zh-tw": "cmn-script_traditional",
                "zh-pinyin": "cmn-script_simplified",
                "pinyin": "cmn-script_simplified"
            }
            target_lang = mms_lang_map.get(lang, "eng")
            log_progress(68, f"Loading Meta MMS 1B acoustic model ({target_lang})...")
            print(f"[*] Loading Meta MMS 1B ({model_name}) with adapter '{target_lang}'...", flush=True)
            from transformers import AutoProcessor
            processor = AutoProcessor.from_pretrained(model_name)
            processor.tokenizer.set_target_lang(target_lang)
            model = Wav2Vec2ForCTC.from_pretrained(model_name).to(device)
            model.load_adapter(target_lang)
            model.eval()
            vocab = processor.tokenizer.get_vocab()
            blank_id = processor.tokenizer.pad_token_id if processor.tokenizer.pad_token_id is not None else 0
            space_id = getattr(processor.tokenizer, "word_delimiter_token_id", None)
            if space_id is None:
                space_id = vocab.get(" ", vocab.get("|", None))
        else:
            if lang == "en":
                model_name = "facebook/wav2vec2-base-960h"
            elif lang == "vi":
                model_name = "nguyenvulebinh/wav2vec2-base-vietnamese-250h"
            elif lang == "ja":
                model_name = "vumichien/wav2vec2-large-xlsr-japanese-hiragana"
            elif lang in ("zh", "zh-cn", "zh-tw", "zh-pinyin", "pinyin"):
                model_name = "jonatasgrosman/wav2vec2-large-xlsr-53-chinese-zh-cn"
            else:
                model_name = "facebook/wav2vec2-base-960h"

            log_progress(68, f"Loading Wav2Vec2 acoustic forced alignment model ({model_name})...")
            print(f"[*] Loading Wav2Vec2 acoustic model: {model_name}...", flush=True)
            processor = Wav2Vec2Processor.from_pretrained(model_name)
            model = Wav2Vec2ForCTC.from_pretrained(model_name).to(device)
            model.eval()
            vocab = processor.tokenizer.get_vocab()
            blank_id = processor.tokenizer.pad_token_id if processor.tokenizer.pad_token_id is not None else 0
            space_token = "|" if "|" in vocab else " "
            space_id = vocab.get(space_token, None)

        sample_rate, waveform = wavfile.read(clean_vocals_16k)
        if waveform.dtype != np.float32:
            waveform = waveform.astype(np.float32) / 32768.0
        if len(waveform.shape) > 1:
            waveform = waveform.mean(axis=1)

        log_progress(70, "Extracting acoustic dynamics (RMS Energy Envelope & Spectral Onset Peaks)...")
        rms_db, onset_times, silence_thresh_db = extract_acoustic_features(waveform, sample_rate)
        print(f"[*] Acoustic analysis: {len(onset_times)} onset peaks detected, dynamic silence threshold = {silence_thresh_db:.1f} dBFS", flush=True)

        # Parse lyrics into structured words and syllables
        lines_info = []
        line_moras = []
        for l_idx, line in enumerate(raw_lines):
            if lang in ("zh", "zh-cn", "zh-tw", "zh-pinyin", "pinyin"):
                words = line.split() if ' ' in line else [line]
            else:
                words = line.split()
            words_data = []
            l_mora_count = 0
            for w_idx, w in enumerate(words):
                if lang == "ja":
                    syl_items = split_into_syllables_ja(w)
                elif lang in ("zh", "zh-cn", "zh-tw", "zh-pinyin", "pinyin"):
                    syl_items = split_into_syllables_zh(w)
                elif lang == "en":
                    syl_items = [{"original": s, "phonemes": clean_token(s)} for s in split_into_syllables_en(w)]
                else:
                    # Vietnamese / other languages: Keep lowercase accented letters, remove punctuation
                    clean_w = re.sub(r'[.,?!;:\"\'()\-–]', '', w).lower()
                    syl_items = [{"original": w, "phonemes": clean_w}]

                syl_objs = []
                for s_idx, item in enumerate(syl_items):
                    syl_toks = []
                    if use_mms:
                        target_text = item["phonemes"].lower() if not re.search(r'[\u4e00-\u9fff]', item["phonemes"]) else item["phonemes"]
                        try:
                            syl_toks = processor.tokenizer(target_text).input_ids
                            syl_toks = [tid for tid in syl_toks if tid not in (0, 3)]
                        except Exception:
                            syl_toks = []
                    if not syl_toks:
                        for ch in item["phonemes"]:
                            tid = vocab.get(ch, vocab.get(ch.upper(), vocab.get(ch.lower(), None)))
                            if tid is not None:
                                syl_toks.append(tid)
                    orig_lower = item["original"].lower()
                    is_sokuon = orig_lower in ("tta", "tte", "tto", "kka", "kki", "kku", "kke", "kko", "ppa", "ppi", "ppu", "ppe", "ppo", "ssa", "sshi", "ssu", "sse", "sso", "っ")
                    is_elongation = item.get("is_elongation", False) or orig_lower in ("ー", "〜", "~")
                    syl_objs.append({
                        "original": item["original"],
                        "tokens": syl_toks,
                        "is_sokuon": is_sokuon,
                        "is_elongation": is_elongation
                    })
                    l_mora_count += 1
                words_data.append({"original": w, "syllables": syl_objs})
            lines_info.append({"line": line, "words": words_data})
            line_moras.append(max(1, l_mora_count))

        # --- TIER 1: STAGE 1 (SENTENCE-LEVEL ALIGNMENT WITH NON-LYRIC ABSORPTION) ---
        log_progress(72, "[Stage 1/3] Computing Acoustic Emission for Sentence-level Alignment...")
        total_audio_dur = len(waveform) / sample_rate

        with torch.no_grad():
            wav_tensor = torch.tensor(waveform).unsqueeze(0).to(device)
            try:
                logits = model(wav_tensor).logits
            except Exception as ex:
                print(f"[Warning] GPU cuDNN inference failed ({ex}). Retrying with cuDNN disabled...", file=sys.stderr)
                try:
                    torch.backends.cudnn.enabled = False
                    logits = model(wav_tensor).logits
                except Exception as ex2:
                    print(f"[Warning] GPU native inference failed ({ex2}). Falling back to CPU inference...", file=sys.stderr)
                    model_cpu = model.to("cpu")
                    wav_cpu = torch.tensor(waveform).unsqueeze(0).to("cpu")
                    logits = model_cpu(wav_cpu).logits
            log_probs = torch.nn.functional.log_softmax(logits, dim=-1)[0].cpu()

        num_frames = log_probs.shape[0]
        time_per_frame = total_audio_dur / num_frames

        # Build tokens with space tokens inside words and inter-sentence boundary tokens
        tokens = []
        token_meta = [] # (l_idx, w_idx, s_idx, tid, is_sp)

        for l_idx in range(len(raw_lines)):
            words = lines_info[l_idx]["words"]
            for w_idx, w_obj in enumerate(words):
                for s_idx, s_obj in enumerate(w_obj["syllables"]):
                    for tid in s_obj["tokens"]:
                        tokens.append(tid)
                        token_meta.append((l_idx, w_idx, s_idx, tid, False))
                if space_id is not None and w_idx < len(words) - 1:
                    tokens.append(space_id)
                    token_meta.append((l_idx, w_idx, -1, space_id, True))
            # Boundary token between sentences
            if space_id is not None and l_idx < len(raw_lines) - 1:
                tokens.append(space_id)
                token_meta.append((l_idx, -1, -1, space_id, True))

        num_tokens = len(tokens)
        num_states = 2 * num_tokens + 1
        state_tokens = torch.zeros(num_states, dtype=torch.long)
        is_inter_sentence = torch.zeros(num_states, dtype=torch.bool)

        for i in range(num_tokens):
            state_tokens[2 * i] = blank_id
            state_tokens[2 * i + 1] = tokens[i]
        state_tokens[2 * num_tokens] = blank_id

        # Flag intro, outro and inter-sentence states to absorb long ad-libs, backing vocals, interludes
        for i in range(num_tokens):
            l_idx, w_idx, s_idx, tid, is_sp = token_meta[i]
            if w_idx == -1: # inter-sentence boundary
                is_inter_sentence[2 * i] = True
                is_inter_sentence[2 * i + 1] = True
                is_inter_sentence[2 * i + 2] = True
        is_inter_sentence[0] = True # intro absorption
        is_inter_sentence[-1] = True # outro absorption

        mask_adv2 = torch.zeros(num_states, dtype=torch.bool)
        for i in range(1, num_tokens):
            if tokens[i] != tokens[i - 1]:
                mask_adv2[2 * i + 1] = True

        log_progress(78, "[Stage 1/3] Performing CTC Trellis Alignment (Absorbing ad-libs & interludes)...")
        trellis = torch.full((num_frames, num_states), -float("inf"))
        trellis[0, 0] = log_probs[0, blank_id]
        trellis[0, 1] = log_probs[0, tokens[0]]

        # CTC Trellis with non-lyric floor penalty
        for t in range(1, num_frames):
            emits = log_probs[t, state_tokens].clone()
            # In non-lyric / inter-sentence states, bound blank penalty to absorb backing vocals & instrumental
            emits = torch.where(is_inter_sentence, torch.maximum(emits, torch.tensor(-1.5)), emits)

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

        line_frames = defaultdict(list)
        word_frames = defaultdict(lambda: defaultdict(list))
        syl_frames = defaultdict(lambda: defaultdict(lambda: defaultdict(list)))

        for t_rel, s in path:
            if s % 2 == 1:
                tok_idx = (s - 1) // 2
                l_idx, w_idx, s_idx, tid, is_sp = token_meta[tok_idx]
                if not is_sp and w_idx >= 0:
                    line_frames[l_idx].append(t_rel)
                    word_frames[l_idx][w_idx].append(t_rel)
                    syl_frames[l_idx][w_idx][s_idx].append(t_rel)

        all_sentences = []
        for l_idx in range(len(raw_lines)):
            lf = line_frames[l_idx]
            if lf:
                raw_st = lf[0] * time_per_frame
                # Apply CTC latency lookback (-30ms) and snap to nearest acoustic onset
                st_lookback = max(0.0, raw_st - 0.03)
                l_start = snap_to_onset(st_lookback, onset_times, window_left=0.06, window_right=0.04)

                raw_et = (lf[-1] + 1) * time_per_frame
                # Determine maximum search boundary before next sentence begins or audio ends
                nxt_lf = None
                for n_idx in range(l_idx + 1, len(raw_lines)):
                    if line_frames[n_idx]:
                        nxt_lf = line_frames[n_idx]
                        break
                if nxt_lf:
                    nxt_raw_st = nxt_lf[0] * time_per_frame
                    max_allowed_et = max(raw_et, nxt_raw_st - 0.12)
                else:
                    max_allowed_et = min(total_audio_dur, raw_et + 8.0)

                # Scan forward for vocal sustain (captures long singing notes without early cut-off)
                l_end = find_vocal_sustain_end(raw_et, max_allowed_et, rms_db, silence_thresh_db)
            else:
                # Fallback if no frames were mapped to this line
                prev_end = all_sentences[-1]["end_time"] if all_sentences else 0.0
                l_start = prev_end + 0.3
                l_end = l_start + max(1.5, len(lines_info[l_idx]["words"]) * 0.4)

            # Ensure monotonic ordering with previous sentence
            if all_sentences:
                prev_end = all_sentences[-1]["end_time"]
                if l_start < prev_end + 0.04:
                    l_start = prev_end + 0.04
                    if l_end <= l_start:
                        l_end = l_start + max(1.0, len(lines_info[l_idx]["words"]) * 0.3)

            # Compute sentence alignment confidence from Trellis emissions
            sent_lps = [log_probs[t, state_tokens[s]].item() for t, s in path if (s % 2 == 1) and (token_meta[(s-1)//2][0] == l_idx)]
            conf = float(np.exp(np.mean(sent_lps)) * 100.0) if sent_lps else 80.0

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
                        "is_elongation": s_obj.get("is_elongation", False),
                        "tpf": time_per_frame
                    })
                words_data.append({
                    "word_idx": w_idx,
                    "original": w_obj["original"],
                    "frames": wf,
                    "syllables": syl_data,
                    "tpf": time_per_frame,
                    "sec_ws": 0.0
                })

            all_sentences.append({
                "line_idx": l_idx,
                "text": lines_info[l_idx]["line"],
                "start_time": l_start,
                "end_time": l_end,
                "confidence": conf,
                "words": words_data
            })
            print(f"  Sentence {l_idx:02d}: {format_ass_time(l_start)} -> {format_ass_time(l_end)} ({l_end-l_start:04.2f}s) | Conf: {conf:4.1f}% | {lines_info[l_idx]['line']}", flush=True)

        # Smooth only tiny jitter gaps (< 0.08s) between consecutive sentences, preserving natural breath pauses
        for i in range(len(all_sentences) - 1):
            cur = all_sentences[i]
            nxt = all_sentences[i + 1]
            gap = nxt["start_time"] - cur["end_time"]
            if 0 < gap <= 0.08:
                cur["end_time"] = nxt["start_time"]
            elif gap < 0: # Overlap protection
                mid = (cur["end_time"] + nxt["start_time"]) / 2.0
                cur["end_time"] = max(cur["start_time"] + 0.2, mid)
                nxt["start_time"] = max(cur["end_time"] + 0.04, mid + 0.02)

        # --- TIER 2: STAGE 2 (WORD-LEVEL ALIGNMENT WITH ONSET SNAPPING & SILENCE TRIMMING) ---
        log_progress(88, "[Stage 2/3] Performing Word-level timing within acoustic sentence boundaries...")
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
                if wf_cur and wf_next:
                    t_cur_end_raw = (wf_cur[-1] + 1) * tpf
                    t_nxt_start_raw = max(0.0, wf_next[0] * tpf - 0.03) # CTC lookback
                    t_nxt_start = snap_to_onset(t_nxt_start_raw, onset_times, window_left=0.06, window_right=0.04)

                    # If there's an acoustic gap between words, trim vocal release
                    if t_nxt_start > t_cur_end_raw + 0.06:
                        t_cur_release = find_vocal_release(word_boundaries[-1], t_cur_end_raw + 0.03, rms_db, silence_thresh_db)
                        b_t = min(t_cur_release, t_nxt_start - 0.04)
                    else:
                        b_t = t_nxt_start
                elif wf_next:
                    t_nxt_start_raw = max(0.0, wf_next[0] * tpf - 0.03)
                    b_t = snap_to_onset(t_nxt_start_raw, onset_times, window_left=0.06, window_right=0.04)
                elif wf_cur:
                    b_t = find_vocal_release(word_boundaries[-1], (wf_cur[-1] + 1) * tpf, rms_db, silence_thresh_db)
                else:
                    b_t = word_boundaries[-1] + 0.3

                remaining_min_dur = sum(max(0.10, len(words[k]["syllables"]) * 0.08) for k in range(w_i + 1, num_words))
                min_cur_dur = max(0.08, len(w_cur["syllables"]) * 0.06)
                b_t = max(word_boundaries[-1] + min_cur_dur, min(l_end - remaining_min_dur, b_t))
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
                        dur_s = max(0.06, len(sf) * tpf) if sf else 0.15
                        if s_info.get("is_sokuon", False):
                            dur_s = min(dur_s, 0.08) # Sokuon (っ) is a brief acoustic stop
                        elif s_info.get("is_elongation", False):
                            dur_s = dur_s * 1.3 # Prolonged / extended vowel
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
    parser.add_argument("--lang", default="auto", choices=["auto", "en", "vi", "ja", "zh", "zh-cn", "zh-tw", "zh-pinyin", "pinyin"], help="Language: auto, en, vi, ja, zh-cn, zh-tw, zh-pinyin")
    parser.add_argument("--ffmpeg", default="ffmpeg", help="Path to ffmpeg executable")
    parser.add_argument("--export-vocal", default=None, help="Path to export extracted vocal file")
    parser.add_argument("--export-background", default=None, help="Path to export background/instrumental file")
    parser.add_argument("--stems-only", action="store_true", help="Only separate and export vocal/background without lyrics alignment")
    parser.add_argument("--remux-output", default=None, help="Path to export remuxed multi-track video file")
    parser.add_argument("--remux-tracks", default=None, help="Comma-separated track numbers to remux: 1 (BG+Vocal), 2 (Vocal), 3 (BG)")
    parser.add_argument("--remux-only", action="store_true", help="Only remux multi-track video without lyrics alignment")
    parser.add_argument("--aligner-model", default="auto", choices=["auto", "wav2vec2", "mms"], help="Acoustic aligner backbone: 'auto', 'wav2vec2', or 'mms'")
    parser.add_argument("--separator-model", default="mel_band_roformer", choices=["mel_band_roformer", "demucs"], help="Vocal separator model: 'mel_band_roformer' (SOTA) or 'demucs'")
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
        remux_only=args.remux_only,
        aligner_model=args.aligner_model,
        separator_model=args.separator_model
    )
