"""The packaged desktop child must stop on owner EOF, without touching Windows."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

class DesktopOwnerTests(unittest.TestCase):
    def test_owner_pipe_eof_releases_isolated_instance_for_relaunch(self):
        with tempfile.TemporaryDirectory() as temp:
            args = [sys.executable, "-m", "envmanager_v3", "--desktop-owner",
                    "--no-browser", "--backend", "file", "--data-dir", temp]
            for _ in range(2):
                with subprocess.Popen(args, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                      stderr=subprocess.PIPE, text=True,
                                      cwd=Path(__file__).resolve().parents[1]) as child:
                    # communicate closes the pipe even when the owner disappeared
                    # before the listening message arrived.
                    try:
                        out, err = child.communicate(timeout=20)
                    except subprocess.TimeoutExpired:
                        child.kill()
                        child.communicate()
                        self.fail("Desktop service remained running after its owner disconnected")
                self.assertEqual(child.returncode, 0, err)
                response = json.loads(out)
                self.assertEqual((response["status"], response["backend"]), ("listening", "file"))
            self.assertFalse((Path(temp) / "environment.json").exists())
