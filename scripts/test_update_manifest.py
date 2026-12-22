import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).with_name("update_manifest.py")


class UpdateManifestTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.folder = Path(folder.name)
        self.manifest = self.folder / "manifest.json"
        self.package = self.folder / "plugin.zip"
        self.package.write_bytes(b"hello")

    def publish(self, version, **changes):
        build = {
            "name": "Subtitle Filter", "guid": "g", "version": version, "targetAbi": "12.4.0.0", "overview": "short",
            "description": "long\n", "category": "General", "owner": "room-elephant", "changelog": "what changed\n", **changes,
        }
        (self.folder / "build.json").write_text(json.dumps(build))
        return subprocess.run(
            [sys.executable, SCRIPT, self.manifest, self.folder / "build.json", self.package, f"https://example.com/{version}.zip"],
            capture_output=True, text=True)

    def read(self):
        plugins = json.loads(self.manifest.read_text())
        self.assertEqual(1, len(plugins))
        return plugins[0]

    def test_first_release_creates_the_manifest(self):
        self.assertEqual(0, self.publish("1.0.0.0").returncode)
        plugin = self.read()
        self.assertEqual(
            {"guid": "g", "name": "Subtitle Filter", "overview": "short", "description": "long", "owner": "room-elephant", "category": "General"},
            {key: value for key, value in plugin.items() if key != "versions"})
        version = plugin["versions"][0]
        self.assertRegex(version.pop("timestamp"), r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        self.assertEqual(
            {"version": "1.0.0.0", "changelog": "what changed", "targetAbi": "12.4.0.0", "sourceUrl": "https://example.com/1.0.0.0.zip",
             "checksum": "5d41402abc4b2a76b9719d911017c592"},
            version)

    def test_older_versions_are_kept_after_the_new_one(self):
        self.publish("1.0.0.0")
        first = self.read()["versions"][0]
        self.publish("1.1.0.0", overview="new words")
        plugin = self.read()
        self.assertEqual(["1.1.0.0", "1.0.0.0"], [version["version"] for version in plugin["versions"]])
        self.assertEqual(first, plugin["versions"][1])
        self.assertEqual("new words", plugin["overview"])

    def test_a_version_cannot_be_published_twice(self):
        self.publish("1.0.0.0")
        before = self.manifest.read_text()
        result = self.publish("1.0.0.0")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("1.0.0.0 is already published", result.stderr)
        self.assertEqual(before, self.manifest.read_text())


if __name__ == "__main__":
    unittest.main()
