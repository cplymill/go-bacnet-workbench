"""Check repository-relative Markdown links and heading fragments, offline."""
from collections import Counter
from html import unescape
from pathlib import Path
import re
import subprocess
from urllib.parse import unquote, urlsplit


LINK = re.compile(r"!?\[[^\]\n]*\]\(\s*(?:<([^>\n]+)>|([^\s)]+))(?:\s+\"[^\"]*\")?\s*\)")
FENCE = re.compile(r"^\s*(\x60{3,}|~{3,})(.*)$")
HEADING = re.compile(r"^\s{0,3}#{1,6}\s+(.+?)\s*#*\s*$")


def markdown_lines(path):
    fence = ""
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
        match = FENCE.match(line)
        if match:
            marker, tail = match.groups()
            if not fence:
                fence = marker
                continue
            if marker.startswith(fence) and not tail.strip():
                fence = ""
                continue
        if not fence:
            yield number, line


def heading_ids(path):
    used = Counter()
    for _, line in markdown_lines(path):
        if match := HEADING.match(line):
            title = unescape(re.sub(r"<[^>]*>", "", match[1]))
            slug = re.sub(r"[^\w\- ]", "", title).strip().lower().replace(" ", "-")
            index = used[slug]
            used[slug] += 1
            yield f"{slug}-{index}" if index else slug


def check_links(root, files):
    fragments = {}
    failures = []
    for name in files:
        source = root / name
        for number, line in markdown_lines(source):
            for match in LINK.finditer(line):
                href = match[1] or match[2]
                url = urlsplit(href)
                if url.scheme or url.netloc:
                    continue
                target = (source.parent / unquote(url.path)).resolve() if url.path else source
                if not target.is_relative_to(root) or not target.exists():
                    failures.append(f"{name}:{number}: missing relative link target {href}")
                elif url.fragment and target.suffix.lower() == ".md":
                    if target not in fragments:
                        fragments[target] = set(heading_ids(target))
                    if unquote(url.fragment) not in fragments[target]:
                        failures.append(f"{name}:{number}: missing Markdown heading {href}")
    return failures


def main():
    root = Path(__file__).resolve().parents[1]
    entries = subprocess.check_output(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "*.md"],
        cwd=root,
    ).decode("utf-8").split("\0")
    files = sorted(set(entries) - {""})
    failures = check_links(root, files)
    if failures:
        raise SystemExit("\n".join(failures))
    print(f"PASS: relative documentation links in {len(files)} Markdown files")


if __name__ == "__main__":
    main()
