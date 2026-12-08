"""The installer gate applies to installers only; it must not silently weaken."""
from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path
import tempfile
import unittest

def load_installer_policy():
    source = Path(__file__).resolve().parents[1] / "packaging_v3" / "verify-bundle.py"
    spec = spec_from_file_location("bundle_verify", source)
    module = module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.installer_smoke_errors


class PortablePackagingTests(unittest.TestCase):
    def test_installer_requires_real_success_report_and_inventory(self):
        check = load_installer_policy()
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            portable = {"installerBuilt": False, "artifacts": {"portable.zip": "fake"}}
            self.assertEqual(check(portable, root), [])
            installer = {"installerBuilt": True, "artifacts": {"env-setup-machine.exe": "fake"}}
            self.assertTrue(check(installer, root))
            report = root / "upgrade-smoke" / "upgrade-smoke-result.json"
            report.parent.mkdir()
            report.write_text('{"status":"not-applicable"}', encoding="utf-8")
            self.assertTrue(check(installer, root))
            report.write_text('{"status":"passed"}', encoding="utf-8")
            self.assertEqual(check(installer, root), [])
            self.assertTrue(check({**installer, "installerBuilt": False}, root))
