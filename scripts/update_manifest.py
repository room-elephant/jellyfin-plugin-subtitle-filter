"""Adds a release to the manifest that Jellyfin reads as a plugin repository.

Usage: update_manifest.py MANIFEST BUILD_JSON PACKAGE SOURCE_URL
"""
import datetime
import hashlib
import json
import sys
from pathlib import Path


def main(manifest_path, build_path, package_path, source_url):
    manifest = Path(manifest_path)
    build = json.loads(Path(build_path).read_text())
    versions = json.loads(manifest.read_text())[0]["versions"] if manifest.exists() else []
    if any(version["version"] == build["version"] for version in versions):
        sys.exit(f"{build['version']} is already published")

    release = {
        "version": build["version"],
        "changelog": build["changelog"].strip(),
        "targetAbi": build["targetAbi"],
        "sourceUrl": source_url,
        # Jellyfin checks downloads against an MD5 checksum.
        "checksum": hashlib.md5(Path(package_path).read_bytes(), usedforsecurity=False).hexdigest(),
        "timestamp": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }
    plugin = {key: build[key].strip() for key in ("guid", "name", "overview", "description", "owner", "category")}
    manifest.write_text(json.dumps([{**plugin, "versions": [release, *versions]}], indent=2) + "\n")


if __name__ == "__main__":
    main(*sys.argv[1:])
