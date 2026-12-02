"""Inventory locked versions and declared licenses; not a legal license clearance."""
import argparse
import json
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--output', required=True)
args = parser.parse_args()
lock = json.loads((ROOT / 'frontend/package-lock.json').read_text(encoding='utf-8-sig'))
frontend = [{'path': path, 'version': item.get('version'), 'license': item.get('license', 'UNDECLARED'), 'dev': item.get('dev', False)}
            for path, item in lock['packages'].items() if path]
backend = []
for project in sorted((ROOT / 'backend').rglob('*.csproj')):
    if 'obj' in project.parts or 'bin' in project.parts:
        continue
    for item in ET.parse(project).getroot().iter('PackageReference'):
        backend.append({'project': str(project.relative_to(ROOT)), 'name': item.attrib.get('Include'), 'version': item.attrib.get('Version')})
result = {'scope': 'npm lock versions and declared licenses; direct NuGet versions only. Review undeclared licenses and NuGet transitive license metadata separately.',
          'frontend': frontend, 'backendDirect': backend}
output = Path(args.output)
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(f'Inventory: {len(frontend)} npm entries, {len(backend)} direct NuGet references; {sum(x["license"] == "UNDECLARED" for x in frontend)} npm licenses undeclared.')
