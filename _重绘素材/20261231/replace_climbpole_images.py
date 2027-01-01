# -*- coding: utf-8 -*-
"""
清除重绘 PNG 中的文本/AIGC 元数据块，并替换 Unity ClimbPole 目录图片。

注意：本脚本只做无损 PNG 容器级元数据清除，不重编码像素；
不会擦除已经烘焙进画面的可见像素内容。
"""

from __future__ import annotations

import hashlib
import json
import shutil
import struct
import sys
from datetime import datetime
from pathlib import Path

from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")

TIMESTAMP = datetime.now().strftime("%Y%m%d_%H%M%S")
SOURCE_DIR = Path(r"E:\diangongUnity\_重绘素材\20261231\最终")
UNITY_DIR = Path(r"E:\diangongUnity\Assets\Resources\ClimbPole")
SOURCE_BACKUP_DIR = Path(rf"E:\diangongUnity\_重绘素材\20261231\备份_替换前源图_{TIMESTAMP}")
UNITY_BACKUP_DIR = Path(rf"E:\diangongUnity\Backups\ClimbPole_before_redraw_replace_{TIMESTAMP}")

# 源文件名 -> Unity 资源名
MAPPING = {
    "safety_belt_redraw.png": "safety_belt.png",
    "safety_rope_redraw.png": "safety_rope.png",
    "foot_clasp_redraw.png": "foot_clasp.png",
    "fence_telescopic_redraw.png": "fence_telescopic.png",
    "sign_no_close_warning_redraw.png": "sign_no_close_warning.png",
}

# PNG 元数据/内容凭证相关块。保留 IHDR、IDAT、IEND、透明通道和色彩相关块。
REMOVE_CHUNK_TYPES = {
    b"tEXt",
    b"zTXt",
    b"iTXt",
    b"eXIf",
    b"caBX",
    b"jUMBF",
}

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as f:
        for block in iter(lambda: f.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def strip_png_metadata(source: Path, destination: Path) -> list[str]:
    """按原始字节复制 PNG 数据块，跳过文本/凭证类元数据块，像素数据完全不变。"""
    data = source.read_bytes()
    if not data.startswith(PNG_SIGNATURE):
        raise ValueError(f"不是合法 PNG：{source}")

    output = bytearray(PNG_SIGNATURE)
    removed: list[str] = []
    pos = len(PNG_SIGNATURE)

    while pos < len(data):
        if pos + 8 > len(data):
            raise ValueError(f"PNG 块头损坏：{source}")

        length = struct.unpack(">I", data[pos:pos + 4])[0]
        chunk_type = data[pos + 4:pos + 8]
        chunk_end = pos + 12 + length

        if chunk_end > len(data):
            raise ValueError(f"PNG 块长度越界：{source} / {chunk_type!r}")

        if chunk_type in REMOVE_CHUNK_TYPES:
            removed.append(chunk_type.decode("latin1"))
        else:
            output.extend(data[pos:chunk_end])

        pos = chunk_end

    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(output)
    return removed


def assert_pixels_identical(source: Path, cleaned: Path) -> tuple[tuple[int, int], str]:
    with Image.open(source) as a, Image.open(cleaned) as b:
        if a.size != b.size:
            raise AssertionError(f"尺寸不一致：{source} {a.size} != {cleaned} {b.size}")
        if a.mode != b.mode:
            raise AssertionError(f"颜色模式不一致：{source} {a.mode} != {cleaned} {b.mode}")

        source_pixels = a.convert("RGBA").tobytes()
        cleaned_pixels = b.convert("RGBA").tobytes()
        if source_pixels != cleaned_pixels:
            raise AssertionError(f"清除元数据后像素发生变化：{source}")

        return a.size, a.mode


def list_metadata_chunks(path: Path) -> list[str]:
    data = path.read_bytes()
    pos = len(PNG_SIGNATURE)
    found: list[str] = []
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        chunk_type = data[pos + 4:pos + 8]
        if chunk_type in REMOVE_CHUNK_TYPES:
            found.append(chunk_type.decode("latin1"))
        pos += 12 + length
    return found


def main() -> int:
    SOURCE_BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    UNITY_BACKUP_DIR.mkdir(parents=True, exist_ok=True)

    manifest = {
        "timestamp": TIMESTAMP,
        "source_dir": str(SOURCE_DIR),
        "unity_dir": str(UNITY_DIR),
        "source_backup_dir": str(SOURCE_BACKUP_DIR),
        "unity_backup_dir": str(UNITY_BACKUP_DIR),
        "files": [],
    }

    for source_name, target_name in MAPPING.items():
        source = SOURCE_DIR / source_name
        target = UNITY_DIR / target_name
        meta_target = target.with_suffix(".png.meta")

        if not source.is_file():
            raise FileNotFoundError(f"缺少源图：{source}")
        if not target.is_file():
            raise FileNotFoundError(f"缺少 Unity 目标图：{target}")
        if not meta_target.is_file():
            raise FileNotFoundError(f"缺少 Unity meta，停止以避免导入设置丢失：{meta_target}")

        source_hash_before = sha256_file(source)
        target_hash_before = sha256_file(target)
        meta_hash_before = sha256_file(meta_target)

        # 备份源图、Unity 旧图和 meta。
        shutil.copy2(source, SOURCE_BACKUP_DIR / source_name)
        shutil.copy2(target, UNITY_BACKUP_DIR / target_name)
        shutil.copy2(meta_target, UNITY_BACKUP_DIR / meta_target.name)

        # 先写到 Unity 目录旁的临时文件，校验通过后原子替换。
        temp_target = target.with_name(f".{target.stem}.cleaning{target.suffix}")
        removed_chunks = strip_png_metadata(source, temp_target)
        size, mode = assert_pixels_identical(source, temp_target)

        cleaned_hash = sha256_file(temp_target)
        shutil.move(str(temp_target), str(target))

        target_hash_after = sha256_file(target)
        meta_hash_after = sha256_file(meta_target)
        remaining_metadata = list_metadata_chunks(target)

        if target_hash_after != cleaned_hash:
            raise AssertionError(f"目标文件哈希与临时文件不一致：{target}")
        if meta_hash_after != meta_hash_before:
            raise AssertionError(f"Unity meta 被改动：{meta_target}")
        if remaining_metadata:
            raise AssertionError(f"仍存在应清除的元数据块：{target} {remaining_metadata}")

        item = {
            "source": str(source),
            "unity_target": str(target),
            "size": list(size),
            "mode": mode,
            "removed_chunks": removed_chunks,
            "source_sha256": source_hash_before,
            "unity_old_sha256": target_hash_before,
            "unity_new_sha256": target_hash_after,
            "meta_preserved": meta_hash_before == meta_hash_after,
        }
        manifest["files"].append(item)
        print(
            f"OK {source_name} -> {target_name} "
            f"{size[0]}x{size[1]} {mode} removed={','.join(removed_chunks) or 'none'}"
        )

    manifest_path = UNITY_BACKUP_DIR / "replace_manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"\nUnity 旧图备份：{UNITY_BACKUP_DIR}")
    print(f"源图备份：{SOURCE_BACKUP_DIR}")
    print(f"替换清单：{manifest_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
