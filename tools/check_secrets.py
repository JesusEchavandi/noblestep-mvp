"""Check publishable working-tree files. Report locations, never secret values."""
from pathlib import Path
import json
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
PATTERNS = {
    'private-key': re.compile(r'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----'),
    'literal-jwt': re.compile(r'\beyJ[A-Za-z0-9_-]{15,}\.[A-Za-z0-9_-]{15,}\.[A-Za-z0-9_-]{20,}\b'),
    'github-token': re.compile(r'\b(?:ghp|gho|ghu|ghs)_[A-Za-z0-9]{30,}\b'),
    'resend-key': re.compile(r'\bre_[A-Za-z0-9]{24,}\b'),
}
SECRET_KEYS = re.compile(r'(?:secretkey|smtpPassword|apikey|(?:^|_)password$|(?:^|_)token$|jwt_secret_key)', re.I)

def configured(value):
    return isinstance(value, str) and bool(value.strip()) and not value.lstrip().startswith('${') and not re.fullmatch(r'(?:CHANGE_ME|REPLACE_ME|YOUR_[A-Z_]+|<[^>]+>)', value.strip(), re.I)

def findings(name, content):
    result = []
    for kind, pattern in PATTERNS.items():
        for match in pattern.finditer(content):
            result.append((name, content.count('\n', 0, match.start()) + 1, kind))
    if Path(name).name.startswith('appsettings') and name.endswith('.json'):
        def walk(data):
            if not isinstance(data, dict): return
            for key, value in data.items():
                if isinstance(value, dict): walk(value)
                elif SECRET_KEYS.search(key) and configured(value): result.append((name, 1, 'configured-credential:' + key))
                elif key == 'DefaultConnection' and configured(value) and re.search(r'Password\s*=\s*[^;]+', value, re.I): result.append((name, 1, 'database-password'))
        walk(json.loads(content))
    if Path(name).name in ('.env', '.env.example'):
        for number, line in enumerate(content.splitlines(), 1):
            if line.lstrip().startswith('#') or '=' not in line: continue
            key, value = line.split('=', 1)
            if SECRET_KEYS.search(key.strip()) and configured(value.strip().strip('\"\'')):
                result.append((name, number, 'configured-credential:' + key.strip()))
    return result

def main():
    files = subprocess.check_output(['git', '-c', f'safe.directory={ROOT.as_posix()}', 'ls-files', '-z', '-co', '--exclude-standard'], cwd=ROOT).decode().split('\0')
    found = []
    for name in sorted(set(files)):
        path = ROOT / name
        if not name or not path.is_file() or path.stat().st_size > 3_000_000: continue
        try: content = path.read_text(encoding='utf-8-sig')
        except UnicodeError: continue
        found.extend(findings(name, content))
    for name, line, kind in found:
        print(f'{name}:{line}: {kind} (value redacted)')
    print(f'Secret scan: {len(found)} findings in publishable files.')
    return bool(found)

if __name__ == '__main__': sys.exit(main())
