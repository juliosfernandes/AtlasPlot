"""
Generates the cookbook pages of the documentation from the recipe source code.

    python tools/make_docs.py [render-output-dir] [--check]

- Reads every [CookbookCategory]/[CookbookPart]/[Recipe] in src/tests/AtlasPlot.Cookbook/Cookbook*/*.cs and copies each
  recipe body verbatim into docs/cookbook/<page>.md, next to its figure. Pages that are no longer there are deleted.
- Copies the figures rendered by the render tests (render-output/cookbook/*.png|svg, produced by
  src/tests/AtlasPlot.RenderTests), when there are any, to docs/images/cookbook/. The figures are not in this branch: the
  pages show those of the branch docs-images, one commit the CI replaces on every push to main, so they add nothing to the
  history.
- Writes docs/cookbook/README.md (gallery of all recipes, by category) and the gallery in the repository README.
- Replaces every block between <!-- include: path --> and <!-- /include --> in the guide pages with the file at
  `path` (relative to the repository root) as a code block: complete example programs stay compilable and current.
- Rewrites the navigation line (first line) of every page.
- Checks that the links of the guides to pages and recipes of the cookbook lead somewhere.

Run it after changing a recipe or an example shown in a page, and commit the pages: they are made from the sources alone.
--check then fails if that changed a page: the committed ones are not what the sources say (the CI, on every pull request).

Recipe slugs follow Recipe.cs: "<slug of the class>-<method name in kebab-case>", whatever the page.
"""
import glob
import os
import re
import shutil
import subprocess
import sys
import textwrap

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCES = [os.path.join(ROOT, 'src', 'tests', 'AtlasPlot.Cookbook', d) for d in ('Cookbook', 'Cookbook3D')]
DOCS = os.path.join(ROOT, 'docs')
COOKBOOK = os.path.join(DOCS, 'cookbook')
IMAGES = os.path.join(DOCS, 'images', 'cookbook')
IMAGES_URL = 'https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/'

# Navigation bar shared by every page (first line of each page is rewritten by this script).
PAGES = [
    ('README.md', 'Home'),
    ('getting-started.md', 'Getting started'),
    ('cookbook/README.md', 'Cookbook'),
    ('figures.md', 'Figures'),
    ('axes.md', 'Axes'),
    ('layout.md', 'Layout'),
    ('plottables.md', 'Plottables'),
    ('interaction.md', 'Interaction'),
    ('controls.md', 'Controls'),
    ('designer.md', 'Designer'),
    ('writing-designer-code.md', 'Designer code'),
    ('colors-and-themes.md', 'Colors & themes'),
    ('rendering.md', 'Rendering & export'),
    ('architecture.md', 'Architecture'),
]


def nav(current, from_dir=''):
    """Navigation line for a page `current` (path relative to docs/), links relative to `from_dir`."""
    parts = []
    for path, title in PAGES:
        rel = os.path.relpath(path, from_dir or '.').replace('\\', '/')
        if path == current:
            parts.append('**%s**' % title)
        elif current.startswith('cookbook/') and path == 'cookbook/README.md':
            parts.append('**[%s](%s)**' % (title, rel))
        else:
            parts.append('[%s](%s)' % (title, rel))
    return ' · '.join(parts)


NAV = nav('cookbook/page', 'cookbook')


def update_page_navs():
    for path, _ in PAGES:
        if path.startswith('cookbook/'):
            continue
        full = os.path.join(DOCS, path)
        if not os.path.exists(full):
            print('page missing:', path)
            continue
        lines = open(full, encoding='utf-8').read().split('\n')
        lines[0] = nav(path)
        open(full, 'w', encoding='utf-8').write('\n'.join(lines))


CATEGORY = re.compile(r'\[(?:CookbookCategory\(\s*(\d+)\s*,\s*"([^"]*)"\s*,\s*"([^"]*)"\s*,\s*"([^"]*)"\s*,\s*Section = "([^"]*)"\s*\)'
                      r'|CookbookPart\(\s*(\d+)\s*,\s*"([^"]*)"\s*,\s*"([^"]*)"\s*\))\]\s*public static (?:partial )?class (\w+)')
PARTIAL = re.compile(r'public static partial class (\w+)')
RECIPE = re.compile(r'\[Recipe\(\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"([^\]]*)\)\]\s*public static void (\w+)\(Figure figure\)\s*\{')


def kebab(name):
    return re.sub(r'(?<=[a-z0-9])([A-Z])', r'-\1', name).lower()


def body_after(text, start):
    """Text between the brace that ends at `start` and its matching closing brace."""
    depth, i = 1, start
    while depth:
        c = text[i]
        if c == '{':
            depth += 1
        elif c == '}':
            depth -= 1
        elif c == '"':                      # skip strings (braces inside them)
            i += 1
            while text[i] != '"':
                i += 2 if text[i] == '\\' else 1
        i += 1
    return text[start:i - 1]


def parse():
    """The pages and their recipes. The class of a page may be partial: recipes in the other parts (files with the same
    partial class and no attribute) join it, after the ones next to the attribute. A recipe goes on the page of its class,
    or the one it names (Page = "..."); each page has its own first, then those of other classes in their order."""
    classes, by_class, parts = [], {}, []
    for path in sorted(p for d in SOURCES for p in glob.glob(os.path.join(d, '*.cs'))):
        text = open(path, encoding='utf-8').read()
        matches = list(CATEGORY.finditer(text))
        for k, m in enumerate(matches):
            end = matches[k + 1].start() if k + 1 < len(matches) else len(text)
            order, slug, title, description, section, part_order, part_slug, part_page, cls = m.groups()
            c = dict(order=int(order or part_order), slug=slug or part_slug, title=title, description=description,
                     section=section, page=slug or part_page, cls=cls, recipes=[])
            c['recipes'] += recipes_in(text, m.end(), end, c, path)
            classes.append(c)
            by_class[cls] = c
        if not matches:
            for k, m in enumerate(list(PARTIAL.finditer(text))):
                parts.append((m.group(1), text, m.end(), path))
    for cls, text, start, path in parts:
        c = by_class.get(cls)
        if c is None:
            continue
        nxt = PARTIAL.search(text, start)
        c['recipes'] += recipes_in(text, start, nxt.start() if nxt else len(text), c, path)
    classes.sort(key=lambda c: c['order'])
    pages = [dict(c, recipes=[]) for c in classes if c['title']]
    for page in pages:
        for c in sorted(classes, key=lambda c: (c['slug'] != page['slug'], c['order'])):
            page['recipes'] += [r for r in c['recipes'] if r['page'] == page['slug']]
    lost = [r['slug'] for c in classes for r in c['recipes'] if r['page'] not in {p['slug'] for p in pages}]
    if lost:
        sys.exit('no such page for: ' + ', '.join(lost))
    return pages


def recipes_in(text, start, end, c, path):
    recipes = []
    for r in RECIPE.finditer(text, start, end):
        rtitle, rdesc, extra, method = r.groups()
        code = textwrap.dedent(body_after(text, r.end()).strip('\n')).rstrip()
        page = re.search(r'Page = "([^"]*)"', extra)
        recipes.append(dict(title=rtitle, description=rdesc, method=method, code=code, cls=c['cls'], page=page.group(1) if page else c['page'],
                            svg='Svg = true' in extra, gif='Gif = true' in extra,
                            slug=c['slug'] + '-' + kebab(method), file=os.path.relpath(path, ROOT).replace('\\', '/')))
    return recipes


def copy_images(render_dir):
    source = os.path.join(render_dir, 'cookbook')
    if not os.path.isdir(source):
        return
    os.makedirs(IMAGES, exist_ok=True)
    for f in glob.glob(os.path.join(source, '*')):
        if f.endswith(('.png', '.svg', '.gif')):
            shutil.copy(f, IMAGES)


def image(recipe):
    """The picture shown for a recipe: its animation (slug.gif, for recipes marked Gif = true) or its figure."""
    return IMAGES_URL + recipe['slug'] + ('.gif' if recipe['gif'] else '.png')


def figure(recipe, width=None):
    attr = ' width="%d"' % width if width else ''
    return '<img src="%s" alt="%s"%s>' % (image(recipe), recipe['title'], attr)


def write_category(c, categories):
    index = categories.index(c)
    prev_c = categories[index - 1] if index > 0 else None
    next_c = categories[index + 1] if index + 1 < len(categories) else None
    lines = [NAV, '', '# %s' % c['title'], '', c['description'], '']
    lines.append('Recipes on this page:')
    lines.append('')
    for r in c['recipes']:
        lines.append('- [%s](#%s)' % (r['title'], r['slug']))
    lines.append('')
    lines.append('Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this '
                 'page are rendered from exactly this code.')
    lines.append('')
    for r in c['recipes']:
        lines.append('<a id="%s"></a>' % r['slug'])
        lines.append('')
        lines.append('## %s' % r['title'])
        lines.append('')
        lines.append(r['description'])
        lines.append('')
        lines.append(figure(r))
        formats = '[PNG](%s%s.png)' % (IMAGES_URL, r['slug'])
        if r['svg']:
            formats += ' · [SVG](%s%s.svg)' % (IMAGES_URL, r['slug'])
        if r['gif']:
            formats += ' · [GIF](%s%s.gif)' % (IMAGES_URL, r['slug'])
        lines.append('')
        lines.append('<sub>%s · source: [`%s`](../../%s) → `%s.%s`</sub>' % (formats, os.path.basename(r['file']), r['file'], r['cls'], r['method']))
        lines.append('')
        lines.append('```cs')
        lines.append(r['code'])
        lines.append('```')
        lines.append('')
    pager = []
    if prev_c:
        pager.append('← [%s](%s.md)' % (prev_c['title'], prev_c['slug']))
    pager.append('[Cookbook index](README.md)')
    if next_c:
        pager.append('[%s](%s.md) →' % (next_c['title'], next_c['slug']))
    lines.append('---')
    lines.append('')
    lines.append(' · '.join(pager))
    lines.append('')
    open(os.path.join(COOKBOOK, c['slug'] + '.md'), 'w', encoding='utf-8').write('\n'.join(lines))


def sections(categories):
    """The pages under the heading of their section, in order: [(section, pages)]."""
    found = []
    for c in categories:
        if not found or found[-1][0] != c['section']:
            found.append((c['section'], []))
        found[-1][1].append(c)
    return found


def write_index(categories):
    total = sum(len(c['recipes']) for c in categories)
    lines = [nav('cookbook/README.md', 'cookbook'), '', '# Cookbook', '',
             '%d recipes in %d categories. Every figure is rendered by the exact code shown on its page: the render '
             'tests run every recipe on each commit and `tools/make_docs.py` builds these pages, so code and pictures '
             'never drift apart.' % (total, len(categories)), '']
    for section, pages in sections(categories):
        lines.append('**%s**' % section)
        lines.append('')
        for c in pages:
            lines.append('- [%s](%s.md) — %s' % (c['title'], c['slug'], c['description']))
        lines.append('')
    for section, c in [(s, c) for s, pages in sections(categories) for c in pages]:
        if c is dict(sections(categories))[section][0]:
            lines += ['## %s' % section, '']
        lines.append('### [%s](%s.md)' % (c['title'], c['slug']))
        lines.append('')
        cells = []
        for r in c['recipes']:
            cells.append('<a href="%s.md#%s"><img src="%s" width="250" alt="%s"><br><sub>%s</sub></a>'
                         % (c['slug'], r['slug'], image(r), r['title'], r['title']))
        rows = [cells[i:i + 3] for i in range(0, len(cells), 3)]
        lines.append('<table>')
        for row in rows:
            lines.append('<tr>' + ''.join('<td align="center" valign="top">%s</td>' % cell for cell in row) + '</tr>')
        lines.append('</table>')
        lines.append('')
    open(os.path.join(COOKBOOK, 'README.md'), 'w', encoding='utf-8').write('\n'.join(lines))


def write_readme_gallery(categories):
    """Every recipe, by category, in the repository README (between the cookbook markers), and the counts."""
    path = os.path.join(ROOT, 'README.md')
    text = open(path, encoding='utf-8').read()
    total = sum(len(c['recipes']) for c in categories)
    lines = ['<!-- cookbook:begin -->',
             '%d recipes in %d categories. Click a figure to see its code.' % (total, len(categories)), '']
    for c in categories:
        if c is dict(sections(categories))[c['section']][0]:
            lines += ['### %s' % c['section'], '']
        lines.append('**[%s](docs/cookbook/%s.md)**' % (c['title'], c['slug']))
        lines.append('')
        cells = ['<a href="docs/cookbook/%s.md#%s"><img src="%s" width="200" alt="%s"><br><sub>%s</sub></a>'
                 % (c['slug'], r['slug'], image(r), r['title'], r['title']) for r in c['recipes']]
        lines.append('<table>')
        for i in range(0, len(cells), 4):
            lines.append('<tr>' + ''.join('<td align="center" valign="top">%s</td>' % cell for cell in cells[i:i + 4]) + '</tr>')
        lines.append('</table>')
        lines.append('')
    lines.append('<!-- cookbook:end -->')
    text = re.sub(r'<!-- cookbook:begin -->.*?<!-- cookbook:end -->', lambda m: '\n'.join(lines), text, flags=re.S)
    open(path, 'w', encoding='utf-8').write(text)


INCLUDE = re.compile(r'<!-- include: *([^ ]+) *-->.*?<!-- /include -->', re.S)


def update_includes():
    """Each <!-- include: path --> ... <!-- /include --> block becomes the file at path as a code block."""
    for path, _ in PAGES:
        full = os.path.join(DOCS, path)
        if not os.path.exists(full):
            continue
        text = open(full, encoding='utf-8').read()

        def replace(m):
            source = m.group(1)
            code = open(os.path.join(ROOT, source), encoding='utf-8-sig').read().replace('\r\n', '\n').rstrip()   # a file of Visual Studio may start with a BOM
            lang = 'cs' if source.endswith('.cs') else ''
            return '<!-- include: %s -->\n```%s\n%s\n```\n<sub>source: [`%s`](%s)</sub>\n<!-- /include -->' % (
                source, lang, code, source, os.path.relpath(os.path.join(ROOT, source), os.path.dirname(full)).replace('\\', '/'))

        new = INCLUDE.sub(replace, text)
        if new != text:
            open(full, 'w', encoding='utf-8').write(new)


LINK = re.compile(r'cookbook/([a-z0-9-]+)\.md(?:#([A-Za-z0-9-]+))?')


def broken_links(categories):
    """The links of the guides and the READMEs to a page of the cookbook, or a recipe on it, that is not there."""
    anchors = {c['slug']: {r['slug'] for r in c['recipes']} for c in categories}
    broken = []
    for path in [os.path.join(DOCS, p) for p, _ in PAGES if not p.startswith('cookbook/')] + [os.path.join(ROOT, 'README.md'), os.path.join(ROOT, 'nuget', 'README.md')]:
        if not os.path.exists(path):
            continue
        for m in LINK.finditer(open(path, encoding='utf-8').read()):
            page, anchor = m.groups()
            if page not in anchors or anchor and anchor not in anchors[page]:
                broken.append('%s: %s' % (os.path.relpath(path, ROOT), m.group(0)))
    return broken


def main():
    args = [a for a in sys.argv[1:] if a != '--check']
    render_dir = args[0] if args else os.path.join(ROOT, 'render-output')
    os.makedirs(COOKBOOK, exist_ok=True)
    copy_images(render_dir)
    categories = parse()
    for old in glob.glob(os.path.join(COOKBOOK, '*.md')):
        if os.path.basename(old)[:-3] not in [c['slug'] for c in categories] + ['README']:
            os.remove(old)
    for c in categories:
        write_category(c, categories)
    write_index(categories)
    write_readme_gallery(categories)
    update_page_navs()
    update_includes()
    print('%d categories, %d recipes' % (len(categories), sum(len(c['recipes']) for c in categories)))
    broken = broken_links(categories)
    if broken:
        print('Links to recipes that are not there:\n' + '\n'.join(broken))
        sys.exit(1)
    if os.path.isdir(IMAGES):
        missing = [r['slug'] + ext for c in categories for r in c['recipes'] for ext in ['.png'] + ['.svg'] * r['svg'] + ['.gif'] * r['gif']
                   if not os.path.exists(os.path.join(IMAGES, r['slug'] + ext))]
        print('missing figures: %s' % (', '.join(missing) or 'none'))
    if '--check' in sys.argv:
        changed = subprocess.run(['git', 'status', '--porcelain', '--', 'docs', 'README.md'], cwd=ROOT, capture_output=True, text=True).stdout
        if changed:
            print('The pages are not what the sources say. Run "python tools/make_docs.py" and commit:\n' + changed)
            sys.exit(1)


if __name__ == '__main__':
    main()
