"""Patch an existing published Unity build without rebuilding its game content.

Usage: python deployment/prepare-github-pages.py Build/github-pages-hotfix
The argument is a local checkout of DenniXDReal/nyp-cloud-game.
"""
import gzip
import pathlib
import re
import shutil
import sys


def prepare(root):
    root = pathlib.Path(root).resolve()
    index = root / 'index.html'
    data_file = root / 'Build/WebBuild.data.unityweb'
    if not index.is_file() or not data_file.is_file():
        raise SystemExit('Expected index.html and Build/WebBuild.data.unityweb in the supplied checkout')
    original = data_file.read_bytes()
    data = gzip.decompress(original)
    # Preserve binary offsets: scrub embedded credentials with an equal-length
    # placeholder, then regenerate the gzip container and its checksum.
    data, count = re.subn(rb'sk-or-[A-Za-z0-9_-]{16,}', lambda match: b'x' * len(match[0]), data)
    data, wide_count = re.subn(rb's\x00k\x00-\x00o\x00r\x00-\x00(?:[A-Za-z0-9_-]\x00){16,}',
                            lambda match: b'x\x00' * (len(match[0]) // 2), data)
    if count + wide_count:
        compressed = gzip.compress(data, mtime=0)
        # Unity's decompression fallback identifies gzip by this comment.
        compressed = compressed[:3] + bytes([compressed[3] | 16]) + compressed[4:10] + \
            b'UnityWeb Compressed Content (gzip)\0' + compressed[10:]
        assert gzip.decompress(compressed) == data
        data_file.write_bytes(compressed)
    text = index.read_text(encoding='utf-8')
    tag = '    <script src="ai-bridge.js?v=1"></script>\n'
    if 'src="ai-bridge.js' not in text:
        text = text.replace('    <script>', tag + '    <script>', 1)
        index.write_text(text, encoding='utf-8')
    # A new URL also bypasses Unity's IndexedDB cache of the exposed old asset.
    text = index.read_text(encoding='utf-8').replace('"/WebBuild.data.unityweb"', '"/WebBuild.data.unityweb?ai=backend-v1"')
    index.write_text(text, encoding='utf-8')
    shutil.copyfile(pathlib.Path(__file__).parent / 'github-pages/ai-bridge.js', root / 'ai-bridge.js')
    print(f'Prepared {root}; removed {count + wide_count} embedded provider credential occurrence(s).')


if __name__ == '__main__':
    prepare(sys.argv[1])
