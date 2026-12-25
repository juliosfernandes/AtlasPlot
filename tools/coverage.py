"""How much of the code the unit tests run, by part of the library: python tools/coverage.py <folder of dotnet test's results>.
The figures of the cookbook, drawn and compared by other steps of the CI, are not counted."""
import collections
import glob
import sys
import xml.etree.ElementTree as ET

lines = collections.defaultdict(lambda: [0, 0])
for path in glob.glob(sys.argv[1] + '/**/coverage.cobertura.xml', recursive=True):
    for package in ET.parse(path).getroot().iter('package'):
        if package.get('name') != 'AtlasPlot':
            continue
        for c in package.iter('class'):
            parts = c.get('name').split('/')[0].split('.')
            part = '.'.join(parts[:-1]) if len(parts) > 1 else parts[0]
            for line in c.find('lines'):
                lines[part][1] += 1
                lines[part][0] += int(line.get('hits')) > 0
if not lines:
    sys.exit('no coverage was measured')
total = [sum(v[i] for v in lines.values()) for i in (0, 1)]
print('| Namespace | Lines run | Lines | |\n|---|---:|---:|---:|')
for name, (run, count) in sorted(lines.items()):
    print(f'| {name} | {run} | {count} | {100 * run / count:.0f}% |')
print(f'| **AtlasPlot** | {total[0]} | {total[1]} | **{100 * total[0] / total[1]:.1f}%** |')
