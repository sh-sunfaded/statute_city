# Characters kept in the font subsets: ASCII/Latin-1, general punctuation, arrows, geometric shapes, CJK symbols,
# kana, full/half-width forms, and every character of JIS X 0208 (JIS level 1 and 2 kanji and symbols).
import sys
chars=set()
def rng(a,b):
    for c in range(a,b+1): chars.add(c)
rng(0x20,0x7E); rng(0xA0,0xFF); rng(0x2000,0x206F); rng(0x2190,0x21FF); rng(0x2200,0x22FF)
rng(0x2460,0x24FF); rng(0x2500,0x257F); rng(0x25A0,0x25FF); rng(0x2600,0x26FF)
rng(0x3000,0x303F); rng(0x3040,0x309F); rng(0x30A0,0x30FF); rng(0x31F0,0x31FF); rng(0xFF00,0xFFEF)
for hi in range(0xA1,0xFF):
    for lo in range(0xA1,0xFF):
        try:
            s=bytes([hi,lo]).decode('euc_jp')
        except UnicodeDecodeError:
            continue
        for ch in s: chars.add(ord(ch))
sys.stdout.write(",".join("U+%04X"%c for c in sorted(chars)))
