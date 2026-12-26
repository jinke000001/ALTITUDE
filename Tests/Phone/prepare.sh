#!/bin/zsh
# Optional node-based regression dependencies, entirely in the project's scratch space.
# The Mac game and the iPhone client do not use npm, Bun or an external relay.
set -euo pipefail
cd "${0:A:h}/../.."
work="$PWD/.work/Phone"
mkdir -p "$work" Evidence/Phone
check_deps() {
  node - "$work" <<'JS'
const fs=require("node:fs"),path=require("node:path");
const wanted=JSON.parse(fs.readFileSync("Tests/Phone/package.json","utf8")).dependencies;
for(const [name,version] of Object.entries(wanted)) {
 const p=path.join(process.argv[2],"node_modules",name,"package.json");
 if(!fs.existsSync(p)||JSON.parse(fs.readFileSync(p,"utf8")).version!==version)process.exit(1);
 console.log(name,version);
}
JS
}
if [[ ! -d "$work/node_modules" ]]; then
  staging=$(mktemp -d "$work/packages.XXXXXXXX")
  cp Tests/Phone/package{,-lock}.json "$staging/"
  npm ci --prefix "$staging" --ignore-scripts --no-audit --no-fund --userconfig /dev/null --cache "$work/npm-cache"
  mv "$staging/node_modules" "$work/"
fi
check_deps || { echo 'Versions differ in .work/Phone, leaving existing files intact.'; exit 1; }
archive="$work/wand.tgz"
sha=16e0291b405d1064e36bc90f6b8bc837d69d0be61e2d52c901da5c9bcb7e8760
check_archive() {
  local candidate="$1"
  [[ "$(shasum -a 256 "$candidate" | cut -d ' ' -f 1)" == "$sha" ]]
}
if [[ ! -e "$archive" ]]; then
  fresh=$(mktemp "$work/archive.XXXXXXXX")
  curl --proto '=https' --tlsv1.2 -fsS 'https://codeload.github.com/wildwinter/phone-wand/tar.gz/refs/tags/v0.10.0' -o "$fresh"
  check_archive "$fresh" || { echo 'Unexpected version archive. Nothing extracted.'; exit 1; }
  mv "$fresh" "$archive"
fi
check_archive "$archive" || { echo 'Checksum mismatch. Nothing extracted.'; exit 1; }
if [[ ! -d "$work/phone-wand-0.10.0" ]]; then
  tar -xzf "$archive" -C "$work"
fi
python3 - <<'PY'
from pathlib import Path
import tarfile
folder=Path(".work/Phone")
with tarfile.open(folder / "wand.tgz") as src:
    for obj in src:
        if obj.isfile() and (obj.name.endswith(".ts") or obj.name.endswith("package.json") or obj.name.endswith("LICENSE")):
            if src.extractfile(obj).read() != (folder / obj.name).read_bytes():
                raise SystemExit("Unexpected upstream change. No files replaced.")
print("Verified Phone Wand v0.10.0 MIT source files against the pinned release archive")
PY
