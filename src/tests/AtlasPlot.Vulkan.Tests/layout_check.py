"""Checks the generated Vulkan bindings against the C headers they come from:
1. tools/gen_vulkan.py run on the headers gives exactly the committed Native/Vk.Generated.cs;
2. every generated struct has the C compiler's size and field offsets (64-bit), as the test program prints them.
Usage: python layout_check.py <Vulkan-Headers>/include <command printing the C# layout, e.g. "dotnet run -- --layout">
Exit code 1 on any difference."""
import os
import subprocess
import sys
import tempfile

include, command = sys.argv[1], sys.argv[2]
root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
committed = os.path.join(root, 'src', 'AtlasPlot.Vulkan', 'Native', 'Vk.Generated.cs')
failed = False
with tempfile.TemporaryDirectory() as tmp:
    fresh, c_file, exe = (os.path.join(tmp, n) for n in ('Vk.Generated.cs', 'layout.c', 'layout'))
    subprocess.check_call([sys.executable, os.path.join(root, 'tools', 'gen_vulkan.py'),
                           os.path.join(include, 'vulkan'), fresh, c_file])
    if open(fresh, encoding='utf-8').read() != open(committed, encoding='utf-8').read():
        print('FAIL  Native/Vk.Generated.cs is not what tools/gen_vulkan.py makes: run it and commit the result')
        failed = True
    subprocess.check_call(['gcc', '-std=c99', '-I', include, c_file, '-o', exe])
    c_lines = set(subprocess.check_output([exe], text=True).split('\n')) - {''}
    cs_lines = set(subprocess.check_output(command, shell=True, text=True).split('\n')) - {''}
    structs = {line.split(' ')[0] for line in c_lines if '.' not in line.split(' ')[0]}
    cs_lines = {line for line in cs_lines if line.split(' ')[0].split('.')[0] in structs}
    for line in sorted(c_lines - cs_lines):
        print('FAIL  C has      ' + line)
        failed = True
    for line in sorted(cs_lines - c_lines):
        print('FAIL  C# has     ' + line)
        failed = True
    print('%d structs, %d sizes and offsets compared with the C compiler: %s'
          % (len(structs), len(c_lines), 'differences above' if failed else 'all equal'))
sys.exit(1 if failed else 0)
