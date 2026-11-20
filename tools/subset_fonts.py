"""Build the game's regular and emphasis fonts from the OFL originals."""
from pathlib import Path
import shutil
from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
SOURCE = Path(r"D:\WorkSpace\Avalonia\WUZIQI.Avalonia\src\WUZIQI\Assets\Fonts")
OUTPUT = ROOT / "src/Mahjong.App/Assets/Fonts"
characters = set(chr(code) for code in range(32, 127))

for directory in [ROOT / "src", ROOT / "tests"]:
    for path in directory.rglob("*"):
        if path.suffix in [".cs", ".axaml", ".xml"]:
            characters.update(path.read_text(encoding="utf-8-sig"))

# 除固定界面文字外，保留常用简体中文字，供菜单动态文字和输入使用。
for first in range(0xB0, 0xF8):
    for second in range(0xA1, 0xFF):
        characters.update(bytes([first, second]).decode("gb2312", errors="ignore"))

characters.update("☰↵→–−福發")
OUTPUT.mkdir(parents=True, exist_ok=True)

for weight in ["Regular", "Bold"]:
    font = TTFont(SOURCE / ("NotoSansCJKsc-" + weight + ".otf"))
    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.name_legacy = True
    options.name_languages = ["*"]
    selection = subset.Subsetter(options=options)
    selection.populate(unicodes=[ord(character) for character in characters])
    selection.subset(font)

    family = "Keaiduo Sans" if weight == "Regular" else "Keaiduo Sans Emphasis"
    full_name = f"{family} Regular"
    postscript_name = f"{family.replace(' ', '')}-Regular"

    # 保留原有笔画粗细，每个字族都按常规字重加载。
    font["OS/2"].usWeightClass = 400
    font["OS/2"].fsSelection = (font["OS/2"].fsSelection & ~(1 << 5)) | (1 << 6)
    font["head"].macStyle &= ~1
    cff = font["CFF "].cff
    cff.fontNames[0] = postscript_name
    top_dict = cff.topDictIndex[0]
    top_dict.FamilyName = family
    top_dict.FullName = full_name
    top_dict.Weight = "Regular"

    for record in font["name"].names:
        if record.nameID in [1, 16, 21]:
            record.string = family.encode(record.getEncoding())
        elif record.nameID in [2, 17, 22]:
            record.string = "Regular".encode(record.getEncoding())
        elif record.nameID in [4, 18]:
            record.string = full_name.encode(record.getEncoding())
        elif record.nameID in [3, 6]:
            record.string = postscript_name.encode(record.getEncoding())

    font.save(OUTPUT / ("KeaiduoSans-" + weight + ".otf"))

shutil.copyfile(SOURCE / "LICENSE.txt", OUTPUT / "LICENSE.txt")
print("Bundled", len(characters), "UI characters as renamed OFL font subsets")
