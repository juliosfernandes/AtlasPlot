import os
import re, glob
# Regenerates the old-style (VS2017) .csproj and packages.config files: every *.cs under each project folder is compiled.
# Also regenerates src/AtlasPlot.sln. Usage: python tools/gen_csproj.py
# Run it after adding or removing .cs files (VS2017 lists every file in an old-style project).

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(ROOT)

GUIDS = {
    'AtlasPlot': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E01}',
    'AtlasPlot.OpenGL': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E03}',
    'AtlasPlot.WinForms': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E04}',
    'AtlasPlot.Demo': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E05}',
    'AtlasPlot.Cookbook': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E06}',
    'AtlasPlot.RenderTests': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E07}',
    'AtlasPlot.Examples.Headless': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E08}',
    'AtlasPlot.Examples.WinForms': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E09}',
    'AtlasPlot.Native': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E0B}',
    'AtlasPlot.Examples.RibbonHost': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E0E}',
    'AtlasPlot.Examples.DrawingExtensions': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E0F}',
    'AtlasPlot.Examples.Mdi': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E10}',
    'AtlasPlot.Examples.Popups': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E11}',
    'AtlasPlot.Examples.ControlHost': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E12}',
    'AtlasPlot.Examples.Dpi': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E13}',
    'AtlasPlot.Designer': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E14}',
    'AtlasPlot.Examples.Designer': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E15}',
    'AtlasPlot.Examples.Controls': '{4A7C1A50-0B1E-4C2D-9E3F-5A6B7C8D9E16}',
}

def ref(name, version, path):
    return (f'    <Reference Include="{name}">\n'
            f'      <HintPath>..\\..\\packages\\{path}</HintPath>\n'
            f'    </Reference>')

OPENTK = ref('OpenTK', '3.3.3', 'OpenTK.3.3.3\\lib\\net20\\OpenTK.dll')
GLCONTROL = ref('OpenTK.GLControl', '3.3.3', 'OpenTK.GLControl.3.3.3\\lib\\net20\\OpenTK.GLControl.dll')
SKIA = '\n'.join([
    # SkiaSharp 2.88 ships lib\net462 at the lowest for .NET Framework, so a net461 project uses its netstandard2.0 build
    ref('SkiaSharp', '2.88.9', 'SkiaSharp.2.88.9\\lib\\netstandard2.0\\SkiaSharp.dll'),
    ref('System.Memory', '4.5.5', 'System.Memory.4.5.5\\lib\\net461\\System.Memory.dll'),
    ref('System.Buffers', '4.5.1', 'System.Buffers.4.5.1\\lib\\net461\\System.Buffers.dll'),
    ref('System.Numerics.Vectors', '4.5.0', 'System.Numerics.Vectors.4.5.0\\lib\\net46\\System.Numerics.Vectors.dll'),
    ref('System.Runtime.CompilerServices.Unsafe', '4.5.3', 'System.Runtime.CompilerServices.Unsafe.4.5.3\\lib\\net461\\System.Runtime.CompilerServices.Unsafe.dll'),
    # A netstandard2.0 assembly needs netstandard.dll: the .NET Framework facade (type forwards to mscorlib) that
    # MSBuild ships since VS2017 15.3, referenced explicitly because the implicit facade expansion is not reliable
    # across VS2017 installs; that expansion is turned off (DependsOnNETStandard=false) so newer MSBuild does not
    # add a second reference. At run time netstandard.dll comes from .NET Framework 4.7.1 and later.
    '    <Reference Include="netstandard">\n'
    '      <HintPath>$(MSBuildExtensionsPath)\\Microsoft\\Microsoft.NET.Build.Extensions\\net461\\lib\\netstandard.dll</HintPath>\n'
    '      <Private>False</Private>\n'
    '    </Reference>',
])

# The netstandard2.0 SkiaSharp.dll looks for libSkiaSharp.dll next to the executable, not in the x86\ / x64\
# folders the NativeAssets targets use for .NET Framework. AtlasPlot copies the native libraries into
# x86\, x64\ and arm64\ itself (these items flow to every project that references AtlasPlot) and
# NativeSkia.cs loads the right one before SkiaSharp's first call.
SKIA_NATIVE = '  <ItemGroup>\n' + ''.join(
    f'    <None Include="..\\..\\packages\\SkiaSharp.NativeAssets.Win32.2.88.9\\runtimes\\win-{a}\\native\\libSkiaSharp.dll">\n'
    f'      <Link>{a}\\libSkiaSharp.dll</Link>\n'
    '      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>\n'
    '      <Visible>false</Visible>\n'
    '    </None>\n'
    for a in ['x86', 'x64', 'arm64']) + '  </ItemGroup>'

# ScottPlot 5 compiled for net461 against SkiaSharp 2.88.9 (libs/ScottPlot, built by tools/scottplot and the scottplot
# workflow). SkiaSharp itself comes from the NuGet package above (the same 2.88.9 assembly).
def libref(name):
    return (f'    <Reference Include="{name}">\n'
            f'      <HintPath>..\\..\\libs\\ScottPlot\\{name}.dll</HintPath>\n'
            f'    </Reference>')

SCOTTPLOT = '\n'.join(libref(n) for n in ['ScottPlot', 'SkiaSharp.HarfBuzz', 'HarfBuzzSharp', 'System.ValueTuple'])
SCOTTPLOT_NATIVE = '  <ItemGroup>\n' + ''.join(
    f'    <None Include="..\\..\\libs\\ScottPlot\\{a}\\libHarfBuzzSharp.dll">\n'
    f'      <Link>{a}\\libHarfBuzzSharp.dll</Link>\n'
    '      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>\n'
    '      <Visible>false</Visible>\n'
    '    </None>\n'
    for a in ['x86', 'x64', 'arm64']) + '  </ItemGroup>'

PK_OPENTK = '  <package id="OpenTK" version="3.3.3" targetFramework="net461" />'
PK_GLCONTROL = '  <package id="OpenTK.GLControl" version="3.3.3" targetFramework="net461" />'
PK_SKIA = '\n'.join([
    '  <package id="SkiaSharp" version="2.88.9" targetFramework="net461" />',
    '  <package id="SkiaSharp.NativeAssets.Win32" version="2.88.9" targetFramework="net461" />',
    '  <package id="System.Buffers" version="4.5.1" targetFramework="net461" />',
    '  <package id="System.Memory" version="4.5.5" targetFramework="net461" />',
    '  <package id="System.Numerics.Vectors" version="4.5.0" targetFramework="net461" />',
    '  <package id="System.Runtime.CompilerServices.Unsafe" version="4.5.3" targetFramework="net461" />',
])


# Libraries whose every public member must have an XML comment: a missing or broken comment fails the build.
DOCUMENTED = ('AtlasPlot', 'AtlasPlot.OpenGL', 'AtlasPlot.WinForms', 'AtlasPlot.Native')
DOC_ERRORS = 'CS1591;CS1573;CS1574;CS1734;CS0419'


def csproj(name, folder, output, refs, sysrefs, projrefs, imports='', items='', netstandard=False, unsafe=False, icon=()):
    files = sorted(os.path.relpath(p, folder).replace('/', '\\')
                   for p in glob.glob(folder + '/**/*.cs', recursive=True)
                   if not re.match(r'(bin|obj)(\.std)?[\\/]', os.path.relpath(p, folder)))
    # a designer file goes under the file of its code, as Visual Studio shows a form
    compile_items = '\n'.join(
        f'    <Compile Include="{f}">\n      <DependentUpon>{f.split(chr(92))[-1][:-len(".Designer.cs")]}.cs</DependentUpon>\n    </Compile>'
        if f.endswith('.Designer.cs') and f[:-len('.Designer.cs')] + '.cs' in files else f'    <Compile Include="{f}" />'
        for f in files)
    sys_items = '\n'.join(f'    <Reference Include="{r}" />' for r in sysrefs)
    proj_items = '\n'.join(
        f'    <ProjectReference Include="{path}">\n      <Project>{GUIDS[n]}</Project>\n      <Name>{n}</Name>\n    </ProjectReference>'
        for n, path in projrefs)
    extra = '    <DependsOnNETStandard>false</DependsOnNETStandard>\n' if netstandard else ''
    if output in ('WinExe', 'Exe'):
        extra += (f'    <StartupObject>{name}.Program</StartupObject>\n'
                 '    <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>\n')
    # the icon of the program (Explorer, the taskbar), embedded too for its windows, with the other drawings asked for
    if icon:
        extra += f'    <ApplicationIcon>..\\..\\assets\\icon\\{icon[0]}</ApplicationIcon>\n'
    if unsafe:
        extra += '    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>\n'
    if name in DOCUMENTED:
        extra += f'    <WarningsAsErrors>{DOC_ERRORS}</WarningsAsErrors>\n'
    doc_debug = f'    <DocumentationFile>bin\\Debug\\{name}.xml</DocumentationFile>\n' if name in DOCUMENTED else ''
    doc_release = f'    <DocumentationFile>bin\\Release\\{name}.xml</DocumentationFile>\n' if name in DOCUMENTED else ''
    text = f'''<?xml version="1.0" encoding="utf-8"?>
<Project ToolsVersion="15.0" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <Import Project="$(MSBuildExtensionsPath)\\$(MSBuildToolsVersion)\\Microsoft.Common.props" Condition="Exists('$(MSBuildExtensionsPath)\\$(MSBuildToolsVersion)\\Microsoft.Common.props')" />
  <PropertyGroup>
    <Configuration Condition=" '$(Configuration)' == '' ">Debug</Configuration>
    <Platform Condition=" '$(Platform)' == '' ">AnyCPU</Platform>
    <ProjectGuid>{GUIDS[name]}</ProjectGuid>
    <OutputType>{output}</OutputType>
    <RootNamespace>{name}</RootNamespace>
    <AssemblyName>{name}</AssemblyName>
    <TargetFrameworkVersion>v4.6.1</TargetFrameworkVersion>
    <FileAlignment>512</FileAlignment>
    <LangVersion>7.3</LangVersion>
    <Deterministic>true</Deterministic>
{extra}  </PropertyGroup>
  <PropertyGroup Condition=" '$(Configuration)|$(Platform)' == 'Debug|AnyCPU' ">
    <DebugSymbols>true</DebugSymbols>
    <DebugType>full</DebugType>
    <Optimize>false</Optimize>
    <OutputPath>bin\\Debug\\</OutputPath>
{doc_debug}    <DefineConstants>DEBUG;TRACE</DefineConstants>
    <ErrorReport>prompt</ErrorReport>
    <WarningLevel>4</WarningLevel>
    <PlatformTarget>AnyCPU</PlatformTarget>
    <Prefer32Bit>false</Prefer32Bit>
  </PropertyGroup>
  <PropertyGroup Condition=" '$(Configuration)|$(Platform)' == 'Release|AnyCPU' ">
    <DebugType>pdbonly</DebugType>
    <Optimize>true</Optimize>
    <OutputPath>bin\\Release\\</OutputPath>
{doc_release}    <DefineConstants>TRACE</DefineConstants>
    <ErrorReport>prompt</ErrorReport>
    <WarningLevel>4</WarningLevel>
    <PlatformTarget>AnyCPU</PlatformTarget>
    <Prefer32Bit>false</Prefer32Bit>
  </PropertyGroup>
  <ItemGroup>
{refs}
{sys_items}
  </ItemGroup>
  <ItemGroup>
{compile_items}
  </ItemGroup>
  <ItemGroup>
    <None Include="packages.config" />
  </ItemGroup>
'''
    # embedded data: files next to the project, and the cookbook's Assets folder (logical name: Project.Folder.file)
    resources = sorted(os.path.relpath(p, folder).replace('/', '\\') for p in glob.glob(folder + '/*.bin') + glob.glob(folder + '/*.ttf')
                       + glob.glob(folder + '/Assets/*.stl') + glob.glob(folder + '/Assets/*.csv') + glob.glob(folder + '/Assets/*.svg'))
    if resources:
        text += '  <ItemGroup>\n' + ''.join(
            f'    <EmbeddedResource Include="{r}">\n      <LogicalName>{name}.{r.replace(chr(92), ".")}</LogicalName>\n    </EmbeddedResource>\n'
            for r in resources) + '  </ItemGroup>\n'
    if icon:
        text += '  <ItemGroup>\n' + ''.join(
            f'    <EmbeddedResource Include="..\\..\\assets\\icon\\{f}">\n      <Link>{f}</Link>\n      <LogicalName>{name}.{f}</LogicalName>\n    </EmbeddedResource>\n'
            for f in icon) + '  </ItemGroup>\n'
    if items:
        text += items + '\n'
    if projrefs:
        text += f'  <ItemGroup>\n{proj_items}\n  </ItemGroup>\n'
    text += '  <Import Project="$(MSBuildToolsPath)\\Microsoft.CSharp.targets" />\n'
    if imports:
        text += imports + '\n'
    text += '</Project>\n'
    # the NuGet packages folder sits next to the solution (src/AtlasPlot.sln)
    pkg = os.path.relpath('src/packages', folder).replace('/', '\\') + '\\'
    text = text.replace('..\\..\\packages\\', pkg)
    libs = os.path.relpath('libs', folder).replace('/', '\\') + '\\'
    text = text.replace('..\\..\\libs\\', libs)
    assets = os.path.relpath('assets', folder).replace('/', '\\') + '\\'
    text = text.replace('..\\..\\assets\\', assets)
    open(f'{folder}/{name}.csproj', 'w').write(text)


def packages(folder, *entries):
    body = '\n'.join(entries)
    open(f'{folder}/packages.config', 'w').write(
        f'<?xml version="1.0" encoding="utf-8"?>\n<packages>\n{body}\n</packages>\n')



core_sys = ['System', 'System.Core', 'System.Drawing', 'System.Numerics', 'System.Xml', 'System.Xml.Linq']
neutral_sys = ['System', 'System.Core', 'System.Numerics', 'System.Xml', 'System.Xml.Linq']

# the core: figures, axes, 2D (ScottPlot) and 3D plotting, the Skia renderer; no System.Drawing, no OpenGL
csproj('AtlasPlot', 'src/AtlasPlot', 'Library', SKIA + '\n' + SCOTTPLOT, neutral_sys + ['System.ComponentModel.DataAnnotations'], [],
       items=SKIA_NATIVE + '\n' + SCOTTPLOT_NATIVE, netstandard=True)
packages('src/AtlasPlot', PK_SKIA)

csproj('AtlasPlot.OpenGL', 'src/AtlasPlot.OpenGL', 'Library', SKIA + '\n' + SCOTTPLOT, neutral_sys,
       [('AtlasPlot', '..\\AtlasPlot\\AtlasPlot.csproj')], netstandard=True)
packages('src/AtlasPlot.OpenGL', PK_SKIA)

csproj('AtlasPlot.WinForms', 'src/AtlasPlot.WinForms', 'Library', OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT,
       core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj')], netstandard=True)
packages('src/AtlasPlot.WinForms', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# native Win32 windows (no Windows Forms, no OpenTK): FigureForm, NativeForm, NativeApplication
csproj('AtlasPlot.Native', 'src/AtlasPlot.Native', 'Library', SKIA + '\n' + SCOTTPLOT, neutral_sys,
       [('AtlasPlot', '..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj')], netstandard=True)
packages('src/AtlasPlot.Native', PK_SKIA)

csproj('AtlasPlot.Demo', 'src/tests/AtlasPlot.Demo', 'WinExe', OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT,
       core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj'),
        ('AtlasPlot.Native', '..\\..\\AtlasPlot.Native\\AtlasPlot.Native.csproj'),
        ('AtlasPlot.Cookbook', '..\\AtlasPlot.Cookbook\\AtlasPlot.Cookbook.csproj')],
       netstandard=True, icon=('atlasplot.ico',))
packages('src/tests/AtlasPlot.Demo', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# the cookbook recipes (the code of the documentation) and the program that renders their figures
csproj('AtlasPlot.Cookbook', 'src/tests/AtlasPlot.Cookbook', 'Library', SKIA + '\n' + SCOTTPLOT, core_sys + ['System.ComponentModel.DataAnnotations'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj')], netstandard=True)
packages('src/tests/AtlasPlot.Cookbook', PK_SKIA)

csproj('AtlasPlot.RenderTests', 'src/tests/AtlasPlot.RenderTests', 'Exe', SKIA + '\n' + SCOTTPLOT, core_sys,
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.Cookbook', '..\\AtlasPlot.Cookbook\\AtlasPlot.Cookbook.csproj')], netstandard=True)
packages('src/tests/AtlasPlot.RenderTests', PK_SKIA)

# complete example programs, shown in the documentation
csproj('AtlasPlot.Examples.Headless', 'src/examples/AtlasPlot.Examples.Headless', 'Exe', SKIA + '\n' + SCOTTPLOT, core_sys,
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.Headless', PK_SKIA)

csproj('AtlasPlot.Examples.WinForms', 'src/examples/AtlasPlot.Examples.WinForms', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.WinForms', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# a Windows Forms window with a ribbon above its controls (RibbonHost)
csproj('AtlasPlot.Examples.RibbonHost', 'src/examples/AtlasPlot.Examples.RibbonHost', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.RibbonHost', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# colors, images and fonts between System.Drawing and a figure (DrawingExtensions)
csproj('AtlasPlot.Examples.DrawingExtensions', 'src/examples/AtlasPlot.Examples.DrawingExtensions', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.DrawingExtensions', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# an MDI application with AtlasPlot's title bars (TitleBarHost)
csproj('AtlasPlot.Examples.Mdi', 'src/examples/AtlasPlot.Examples.Mdi', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.Mdi', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# lists and menus past the edges of the window (FigureControl.AllowPopupsOutside)
csproj('AtlasPlot.Examples.Popups', 'src/examples/AtlasPlot.Examples.Popups', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.Popups', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# controls of AtlasPlot among those of Windows Forms (ControlHost)
csproj('AtlasPlot.Examples.ControlHost', 'src/examples/AtlasPlot.Examples.ControlHost', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.ControlHost', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# a window at any DPI scale (FigureControl.DpiScale)
csproj('AtlasPlot.Examples.Dpi', 'src/examples/AtlasPlot.Examples.Dpi', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True)
packages('src/examples/AtlasPlot.Examples.Dpi', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# the designer of views: reads and writes MainView.Designer.cs, shows the view live (AtlasPlot.Designer.exe)
csproj('AtlasPlot.Designer', 'src/AtlasPlot.Designer', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms', 'System.IO.Compression'],
       [('AtlasPlot', '..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj')], netstandard=True,
       icon=('atlasplot.ico', 'atlasplot-icon-16.svg'))
packages('src/AtlasPlot.Designer', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# a library of controls the designer offers through the reference of the project that uses it
csproj('AtlasPlot.Examples.Controls', 'src/examples/AtlasPlot.Examples.Controls', 'Library',
       SKIA + '\n' + SCOTTPLOT, core_sys,
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj')], netstandard=True,
       items='  <ItemGroup>\n    <EmbeddedResource Include="Icons\\badge.svg" />\n  </ItemGroup>')
packages('src/examples/AtlasPlot.Examples.Controls', PK_SKIA)

# a view made with the designer: SettingsView.cs and SettingsView.Designer.cs, shown in a window
csproj('AtlasPlot.Examples.Designer', 'src/examples/AtlasPlot.Examples.Designer', 'WinExe',
       OPENTK + '\n' + GLCONTROL + '\n' + SKIA + '\n' + SCOTTPLOT, core_sys + ['System.Windows.Forms'],
       [('AtlasPlot', '..\\..\\AtlasPlot\\AtlasPlot.csproj'),
        ('AtlasPlot.OpenGL', '..\\..\\AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
        ('AtlasPlot.WinForms', '..\\..\\AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj'),
        ('AtlasPlot.Examples.Controls', '..\\AtlasPlot.Examples.Controls\\AtlasPlot.Examples.Controls.csproj')], netstandard=True,
       items='  <ItemGroup>\n    <EmbeddedResource Include="Icons\\save.svg" />\n  </ItemGroup>')
packages('src/examples/AtlasPlot.Examples.Designer', PK_OPENTK, PK_GLCONTROL, PK_SKIA)

# the solution (VS2017 format)
SLN_PROJECTS = [('AtlasPlot', 'AtlasPlot\\AtlasPlot.csproj'),
                ('AtlasPlot.OpenGL', 'AtlasPlot.OpenGL\\AtlasPlot.OpenGL.csproj'),
                ('AtlasPlot.WinForms', 'AtlasPlot.WinForms\\AtlasPlot.WinForms.csproj'),
                ('AtlasPlot.Native', 'AtlasPlot.Native\\AtlasPlot.Native.csproj'),
                ('AtlasPlot.Designer', 'AtlasPlot.Designer\\AtlasPlot.Designer.csproj'),
                ('AtlasPlot.Demo', 'tests\\AtlasPlot.Demo\\AtlasPlot.Demo.csproj'),
                ('AtlasPlot.Cookbook', 'tests\\AtlasPlot.Cookbook\\AtlasPlot.Cookbook.csproj'),
                ('AtlasPlot.RenderTests', 'tests\\AtlasPlot.RenderTests\\AtlasPlot.RenderTests.csproj'),
                ('AtlasPlot.Examples.Headless', 'examples\\AtlasPlot.Examples.Headless\\AtlasPlot.Examples.Headless.csproj'),
                ('AtlasPlot.Examples.WinForms', 'examples\\AtlasPlot.Examples.WinForms\\AtlasPlot.Examples.WinForms.csproj'),
                ('AtlasPlot.Examples.RibbonHost', 'examples\\AtlasPlot.Examples.RibbonHost\\AtlasPlot.Examples.RibbonHost.csproj'),
                ('AtlasPlot.Examples.DrawingExtensions', 'examples\\AtlasPlot.Examples.DrawingExtensions\\AtlasPlot.Examples.DrawingExtensions.csproj'),
                ('AtlasPlot.Examples.Mdi', 'examples\\AtlasPlot.Examples.Mdi\\AtlasPlot.Examples.Mdi.csproj'),
                ('AtlasPlot.Examples.Popups', 'examples\\AtlasPlot.Examples.Popups\\AtlasPlot.Examples.Popups.csproj'),
                ('AtlasPlot.Examples.ControlHost', 'examples\\AtlasPlot.Examples.ControlHost\\AtlasPlot.Examples.ControlHost.csproj'),
                ('AtlasPlot.Examples.Dpi', 'examples\\AtlasPlot.Examples.Dpi\\AtlasPlot.Examples.Dpi.csproj'),
                ('AtlasPlot.Examples.Controls', 'examples\\AtlasPlot.Examples.Controls\\AtlasPlot.Examples.Controls.csproj'),
                ('AtlasPlot.Examples.Designer', 'examples\\AtlasPlot.Examples.Designer\\AtlasPlot.Examples.Designer.csproj')]
CS = '{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}'
sln = ['', 'Microsoft Visual Studio Solution File, Format Version 12.00', '# Visual Studio 15',
       'VisualStudioVersion = 15.0.28307.1321', 'MinimumVisualStudioVersion = 10.0.40219.1']
for n, p in SLN_PROJECTS:
    sln += [f'Project("{CS}") = "{n}", "{p}", "{GUIDS[n]}"', 'EndProject']
sln += ['Global', '\tGlobalSection(SolutionConfigurationPlatforms) = preSolution',
        '\t\tDebug|Any CPU = Debug|Any CPU', '\t\tRelease|Any CPU = Release|Any CPU', '\tEndGlobalSection',
        '\tGlobalSection(ProjectConfigurationPlatforms) = postSolution']
for n, _ in SLN_PROJECTS:
    for c in ('Debug', 'Release'):
        sln += [f'\t\t{GUIDS[n]}.{c}|Any CPU.ActiveCfg = {c}|Any CPU', f'\t\t{GUIDS[n]}.{c}|Any CPU.Build.0 = {c}|Any CPU']
sln += ['\tEndGlobalSection', '\tGlobalSection(SolutionProperties) = preSolution', '\t\tHideSolutionNode = FALSE',
        '\tEndGlobalSection', 'EndGlobal', '']
open('src/AtlasPlot.sln', 'w', newline='\r\n').write('\n'.join(sln))
print('ok')
