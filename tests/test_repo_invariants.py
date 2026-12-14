import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
EMOJI_RE = re.compile(r"[\u2600-\u27BF\U0001F000-\U0001FAFF]")
TEXT_SUFFIXES = {".cs", ".xaml", ".csproj", ".iss", ".ps1", ".py", ".yml", ".yaml", ".md", ".json"}
EXCLUDED_DIRS = {"bin", "obj", ".git", "dist", ".vs", ".pytest_cache", "__pycache__", "generated"}


def _iter_repo_text_files():
    roots = [ROOT / "src", ROOT / "tests", ROOT / "installer", ROOT / "scripts", ROOT / ".github", ROOT / "docs"]
    for folder in roots:
        if not folder.exists():
            continue
        for path in folder.rglob("*"):
            if not path.is_file():
                continue
            if any(part in EXCLUDED_DIRS for part in path.parts):
                continue
            if path.suffix.lower() in TEXT_SUFFIXES:
                yield path
    readme = ROOT / "README.md"
    if readme.exists():
        yield readme


def test_no_emoji_or_em_dash_in_project_files():
    violations = []
    for path in _iter_repo_text_files():
        text = path.read_text(encoding="utf-8")
        if "\u2014" in text:
            violations.append(f"em-dash found in {path.relative_to(ROOT)}")
        if EMOJI_RE.search(text):
            violations.append(f"emoji found in {path.relative_to(ROOT)}")
    assert not violations, "\n".join(violations)


def test_city_catalogs_are_valid_json():
    data_dir = ROOT / "src" / "WaktuSholat.Core" / "Data"
    for filename in ("indonesian-cities.json", "world-cities.json"):
        catalog = json.loads((data_dir / filename).read_text(encoding="utf-8"))
        assert isinstance(catalog, list) and len(catalog) > 0, f"{filename} must be a non-empty list"
        for entry in catalog:
            assert entry.get("CityId"), f"Missing CityId in {filename}: {entry}"
            assert entry.get("Name"), f"Missing Name in {filename}: {entry}"


def test_versions_are_synchronized():
    app_csproj = (ROOT / "src" / "WaktuSholat.App" / "WaktuSholat.App.csproj").read_text(encoding="utf-8")
    core_csproj = (ROOT / "src" / "WaktuSholat.Core" / "WaktuSholat.Core.csproj").read_text(encoding="utf-8")
    iss = (ROOT / "installer" / "WaktuSholat.iss").read_text(encoding="utf-8")
    build_ps1 = (ROOT / "scripts" / "build-release.ps1").read_text(encoding="utf-8")

    app_ver = re.search(r"<Version>([^<]+)</Version>", app_csproj).group(1)
    core_ver = re.search(r"<Version>([^<]+)</Version>", core_csproj).group(1)
    iss_ver = re.search(r'#define\s+AppVersion\s+"([^"]+)"', iss).group(1)
    ps_ver = re.search(r"\[string\]\$Version\s*=\s*'([^']+)'", build_ps1).group(1)

    assert app_ver == core_ver == iss_ver == ps_ver


def test_toast_and_settings_idle_text_removed():
    toast_xaml = (ROOT / "src" / "WaktuSholat.App" / "Views" / "ToastNotificationWindow.xaml").read_text(encoding="utf-8")
    settings_xaml = (ROOT / "src" / "WaktuSholat.App" / "Views" / "SettingsWindow.xaml").read_text(encoding="utf-8")

    assert "IdleStatusTextBlock" not in toast_xaml
    assert "SimulateIdleCheckBox" not in settings_xaml


def test_dpi_and_crisp_rendering_configured():
    app_dir = ROOT / "src" / "WaktuSholat.App"
    manifest = (app_dir / "app.manifest").read_text(encoding="utf-8")
    app_config = (app_dir / "App.config").read_text(encoding="utf-8")
    csproj = (app_dir / "WaktuSholat.App.csproj").read_text(encoding="utf-8")
    toast_xaml = (app_dir / "Views" / "ToastNotificationWindow.xaml").read_text(encoding="utf-8")
    popup_xaml = (app_dir / "Views" / "PopupWindow.xaml").read_text(encoding="utf-8")

    assert "PerMonitorV2" in manifest
    assert "Switch.System.Windows.DoNotScaleForDpiChanges=false" in app_config
    assert "<ApplicationManifest>app.manifest</ApplicationManifest>" in csproj

    for name, xaml, shadow_name in (
        ("ToastNotificationWindow.xaml", toast_xaml, "ToastShadowBorder"),
        ("PopupWindow.xaml", popup_xaml, "PopupShadowBorder"),
    ):
        assert 'UseLayoutRounding="True"' in xaml, name
        assert 'TextOptions.TextFormattingMode="Display"' in xaml, name
        assert 'RenderOptions.ClearTypeHint="Enabled"' in xaml, name
        assert shadow_name in xaml, name
