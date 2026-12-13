"""Generates the Vulkan bindings of AtlasPlot.Vulkan (src/AtlasPlot.Vulkan/Native/Vk.Generated.cs) from the Khronos C
headers: the structs, enums, flags and commands listed below, and everything they hold by value. Nothing is written by
hand, so the struct layouts are the headers' own; tools/vulkan_layout_check.py compares them with the C compiler's.

Mapping (64-bit; also right on 32-bit Windows for everything but alignment of 8-byte fields, see Native/README.md):
  uint32_t, VkFlags, VkBool32, VkSampleMask -> uint      int32_t -> int        float -> float
  uint64_t, VkDeviceSize, VkDeviceAddress   -> ulong     size_t -> UIntPtr      uint8_t, char -> byte
  dispatchable handles (VkInstance, VkDevice...) -> IntPtr      non-dispatchable handles (VkBuffer...) -> ulong
  pointers -> unsafe pointers (void*, byte*, VkStruct*...)      PFN_* -> IntPtr      T name[N] -> fixed T name[N]
  arrays of structs -> name_0 ... name_N-1                      unions -> LayoutKind.Explicit
  enums -> enum : int with the C member names; FlagBits -> enum : uint; Flags -> [Flags] enum : uint
Commands become [UnmanagedFunctionPointer(Winapi)] delegates (stdcall on 32-bit Windows, as VKAPI_PTR) taking only
blittable arguments, so calling them allocates nothing, gathered in three tables loaded by VkLoader:
VkGlobalCommands, VkInstanceCommands (first argument an instance or physical device) and VkDeviceCommands.

Usage: python tools/gen_vulkan.py <Vulkan-Headers>/include/vulkan [output.cs]
       (the CI checks the file against Vulkan-Headers v1.3.290)
"""
import os
import re
import sys

HEADERS_VERSION = 'v1.3.290'

STRUCTS = '''
VkApplicationInfo VkInstanceCreateInfo VkExtensionProperties VkLayerProperties
VkPhysicalDeviceProperties VkPhysicalDeviceFeatures VkQueueFamilyProperties VkPhysicalDeviceMemoryProperties
VkFormatProperties VkDeviceQueueCreateInfo VkDeviceCreateInfo
VkWin32SurfaceCreateInfoKHR VkXlibSurfaceCreateInfoKHR VkSurfaceCapabilitiesKHR VkSurfaceFormatKHR
VkSwapchainCreateInfoKHR VkPresentInfoKHR
VkImageCreateInfo VkImageViewCreateInfo VkSamplerCreateInfo VkMemoryRequirements VkMemoryAllocateInfo
VkBufferCreateInfo VkBufferCopy VkBufferImageCopy VkImageMemoryBarrier VkBufferMemoryBarrier VkMemoryBarrier
VkAttachmentDescription VkAttachmentReference VkSubpassDescription VkSubpassDependency VkRenderPassCreateInfo
VkFramebufferCreateInfo VkRenderPassBeginInfo VkClearValue VkClearAttachment VkClearRect VkViewport
VkShaderModuleCreateInfo VkPipelineShaderStageCreateInfo VkSpecializationInfo VkSpecializationMapEntry
VkVertexInputBindingDescription VkVertexInputAttributeDescription VkPipelineVertexInputStateCreateInfo
VkPipelineInputAssemblyStateCreateInfo VkPipelineViewportStateCreateInfo VkPipelineRasterizationStateCreateInfo
VkPipelineMultisampleStateCreateInfo VkPipelineDepthStencilStateCreateInfo VkPipelineColorBlendAttachmentState
VkPipelineColorBlendStateCreateInfo VkPipelineDynamicStateCreateInfo VkGraphicsPipelineCreateInfo
VkPushConstantRange VkPipelineLayoutCreateInfo VkPipelineCacheCreateInfo
VkDescriptorSetLayoutBinding VkDescriptorSetLayoutCreateInfo VkDescriptorPoolSize VkDescriptorPoolCreateInfo
VkDescriptorSetAllocateInfo VkDescriptorImageInfo VkDescriptorBufferInfo VkWriteDescriptorSet
VkCommandPoolCreateInfo VkCommandBufferAllocateInfo VkCommandBufferBeginInfo VkSubmitInfo
VkFenceCreateInfo VkSemaphoreCreateInfo
VkDebugUtilsMessengerCreateInfoEXT VkDebugUtilsMessengerCallbackDataEXT VkDebugUtilsLabelEXT VkDebugUtilsObjectNameInfoEXT
'''.split()

COMMANDS = '''
vkGetInstanceProcAddr vkCreateInstance vkEnumerateInstanceExtensionProperties vkEnumerateInstanceLayerProperties
vkEnumerateInstanceVersion
vkDestroyInstance vkEnumeratePhysicalDevices vkGetPhysicalDeviceProperties vkGetPhysicalDeviceFeatures
vkGetPhysicalDeviceQueueFamilyProperties vkGetPhysicalDeviceMemoryProperties vkGetPhysicalDeviceFormatProperties
vkEnumerateDeviceExtensionProperties vkCreateDevice vkGetDeviceProcAddr
vkDestroySurfaceKHR vkGetPhysicalDeviceSurfaceSupportKHR vkGetPhysicalDeviceSurfaceCapabilitiesKHR
vkGetPhysicalDeviceSurfaceFormatsKHR vkGetPhysicalDeviceSurfacePresentModesKHR
vkCreateWin32SurfaceKHR vkCreateXlibSurfaceKHR vkCreateDebugUtilsMessengerEXT vkDestroyDebugUtilsMessengerEXT
vkDestroyDevice vkGetDeviceQueue vkDeviceWaitIdle vkQueueSubmit vkQueueWaitIdle
vkCreateSwapchainKHR vkDestroySwapchainKHR vkGetSwapchainImagesKHR vkAcquireNextImageKHR vkQueuePresentKHR
vkCreateImage vkDestroyImage vkGetImageMemoryRequirements vkBindImageMemory vkCreateImageView vkDestroyImageView
vkCreateSampler vkDestroySampler vkCreateBuffer vkDestroyBuffer vkGetBufferMemoryRequirements vkBindBufferMemory
vkAllocateMemory vkFreeMemory vkMapMemory vkUnmapMemory
vkCreateRenderPass vkDestroyRenderPass vkCreateFramebuffer vkDestroyFramebuffer
vkCreateShaderModule vkDestroyShaderModule vkCreatePipelineLayout vkDestroyPipelineLayout
vkCreatePipelineCache vkDestroyPipelineCache vkCreateGraphicsPipelines vkDestroyPipeline
vkCreateDescriptorSetLayout vkDestroyDescriptorSetLayout vkCreateDescriptorPool vkDestroyDescriptorPool
vkResetDescriptorPool vkAllocateDescriptorSets vkUpdateDescriptorSets
vkCreateCommandPool vkDestroyCommandPool vkResetCommandPool vkAllocateCommandBuffers vkFreeCommandBuffers
vkBeginCommandBuffer vkEndCommandBuffer vkResetCommandBuffer
vkCreateFence vkDestroyFence vkWaitForFences vkResetFences vkGetFenceStatus vkCreateSemaphore vkDestroySemaphore
vkCmdBeginRenderPass vkCmdEndRenderPass vkCmdBindPipeline vkCmdBindVertexBuffers vkCmdBindIndexBuffer
vkCmdBindDescriptorSets vkCmdPushConstants vkCmdSetViewport vkCmdSetScissor vkCmdSetDepthBias
vkCmdDraw vkCmdDrawIndexed vkCmdClearAttachments vkCmdPipelineBarrier vkCmdCopyBuffer vkCmdCopyBufferToImage
vkCmdCopyImageToBuffer vkSetDebugUtilsObjectNameEXT vkCmdBeginDebugUtilsLabelEXT vkCmdEndDebugUtilsLabelEXT
'''.split()

# enums wanted even if no selected struct or command uses them
EXTRA_ENUMS = ['VkResult', 'VkObjectType', 'VkPhysicalDeviceType', 'VkVendorId']

DISPATCHABLE = {'VkInstance', 'VkPhysicalDevice', 'VkDevice', 'VkQueue', 'VkCommandBuffer'}

PRIMITIVES = {
    'uint32_t': 'uint', 'int32_t': 'int', 'uint64_t': 'ulong', 'int64_t': 'long', 'uint16_t': 'ushort',
    'int16_t': 'short', 'uint8_t': 'byte', 'int8_t': 'sbyte', 'char': 'byte', 'float': 'float', 'double': 'double',
    'size_t': 'UIntPtr', 'void': 'void', 'VkFlags': 'uint', 'VkBool32': 'uint', 'VkSampleMask': 'uint',
    'VkDeviceSize': 'ulong', 'VkDeviceAddress': 'ulong', 'VkFlags64': 'ulong',
    # platform types
    'HINSTANCE': 'IntPtr', 'HWND': 'IntPtr', 'HANDLE': 'IntPtr', 'Display': 'byte', 'Window': 'UIntPtr',
    'VisualID': 'UIntPtr', 'LPCWSTR': 'IntPtr', 'DWORD': 'uint', 'HMONITOR': 'IntPtr',
}

CSHARP_KEYWORDS = {'object', 'event', 'string', 'base', 'params', 'out', 'ref', 'in', 'fixed', 'operator', 'checked',
                   'lock', 'internal', 'namespace', 'class', 'struct', 'default', 'delegate'}


def read_headers(folder):
    text = ''
    for name in ('vulkan_core.h', 'vulkan_win32.h', 'vulkan_xlib.h'):
        with open(os.path.join(folder, name), encoding='utf-8') as f:
            text += f.read() + '\n'
    return text


class Spec:
    def __init__(self, text):
        self.handles = {}
        for m in re.finditer(r'VK_DEFINE_(NON_DISPATCHABLE_)?HANDLE\((\w+)\)', text):
            self.handles[m.group(2)] = m.group(1) is None
        self.constants = {}
        for m in re.finditer(r'#define\s+(VK_[A-Z0-9_]+)\s+(\d+)U?L?\s*$', text, re.M):
            self.constants[m.group(1)] = int(m.group(2))
        self.structs = {}
        for m in re.finditer(r'typedef (struct|union) (\w+) \{(.*?)\} \2;', text, re.S):
            self.structs[m.group(2)] = (m.group(1), self.parse_members(m.group(3)))
        self.enums = {}
        for m in re.finditer(r'typedef enum (\w+) \{(.*?)\} \1;', text, re.S):
            self.enums[m.group(1)] = self.parse_enum(m.group(2))
        self.flags = {}   # VkXFlags -> VkXFlagBits or None
        for m in re.finditer(r'typedef VkFlags (\w+);', text):
            name = m.group(1)
            bits = name.replace('Flags', 'FlagBits', 1) if 'Flags' in name else None
            self.flags[name] = bits if bits in self.enums else None
        self.commands = {}
        for m in re.finditer(r'typedef (\w+(?:\s*\*)?) \(VKAPI_PTR \*PFN_(\w+)\)\((.*?)\);', text, re.S):
            self.commands[m.group(2)] = (m.group(1).strip(), self.parse_params(m.group(3)))
        self.typedef_alias = {}
        for m in re.finditer(r'typedef (Vk\w+) (Vk\w+);', text):
            self.typedef_alias[m.group(2)] = m.group(1)

    @staticmethod
    def parse_members(body):
        members = []
        for line in body.split(';'):
            line = re.sub(r'//.*', '', line).strip()
            if not line:
                continue
            m = re.match(r'(.*?)(\w+)\s*((?:\[\w+\])*)\s*(?::\s*\d+)?$', line, re.S)
            if not m:
                raise ValueError('cannot parse member: ' + line)
            dims = re.findall(r'\[(\w+)\]', m.group(3))
            count = dims[0] if len(dims) == 1 else ('*'.join(dims) if dims else None)
            members.append((' '.join(m.group(1).split()), m.group(2), count))
        return members

    @staticmethod
    def parse_params(text):
        params = []
        text = ' '.join(text.split())
        if text == 'void':
            return params
        for p in text.split(','):
            p = p.strip()
            m = re.match(r'(.*?)(\w+)\s*(?:\[(\w+)\])?$', p)
            params.append((m.group(1).strip(), m.group(2), m.group(3)))
        return params

    @staticmethod
    def parse_enum(body):
        members, skip = [], 0
        for line in body.split('\n'):
            line = line.strip()
            if line.startswith('#if'):
                skip += 1
                continue
            if line.startswith('#endif'):
                skip -= 1
                continue
            if skip or not line or line.startswith('//'):
                continue
            m = re.match(r'(\w+)\s*=\s*([^,]+),?', line)
            if m and not m.group(1).endswith('_MAX_ENUM'):
                members.append((m.group(1), m.group(2).strip()))
        return members


class Generator:
    def __init__(self, spec):
        self.spec = spec
        self.structs = []           # emitted, in dependency order
        self.enums = set()
        self.flags = set()

    def resolve(self, name):
        while (name in self.spec.typedef_alias and name not in self.spec.structs and name not in self.spec.enums
               and name not in self.spec.flags):
            name = self.spec.typedef_alias[name]
        return name

    def want_struct(self, name, stack=()):
        name = self.resolve(name)
        if name in self.structs or name in stack:
            return
        if name not in self.spec.structs:
            raise KeyError('unknown struct ' + name)
        for ctype, _, _ in self.spec.structs[name][1]:
            base = self.base_type(ctype)
            if '*' not in ctype:
                self.want_type(base, stack + (name,))
            else:
                self.want_type(base, stack + (name,), by_pointer=True)
        self.structs.append(name)

    def want_type(self, base, stack=(), by_pointer=False):
        base = self.resolve(base)
        if base in self.spec.structs:
            if not by_pointer:
                self.want_struct(base, stack)
        elif base in self.spec.enums:
            self.enums.add(base)
        elif base in self.spec.flags:
            self.flags.add(base)
            if self.spec.flags[base]:
                self.enums.add(self.spec.flags[base])

    @staticmethod
    def base_type(ctype):
        return ctype.replace('const', '').replace('*', '').split()[-1]

    def cs_type(self, ctype, in_struct):
        base = self.resolve(self.base_type(ctype))
        stars = ctype.count('*')
        if base in self.spec.handles:
            t = 'IntPtr' if self.spec.handles[base] else 'ulong'
        elif base.startswith('PFN_'):
            return 'IntPtr' if stars == 0 else 'IntPtr' + '*' * stars
        elif base in PRIMITIVES:
            t = PRIMITIVES[base]
        elif base in self.spec.enums:
            t = base
        elif base in self.spec.flags:
            t = base
        elif base in self.spec.structs:
            t = base if (base in self.structs or stars == 0) else 'void'
        else:
            raise KeyError('unknown type %s (%s)' % (base, ctype))
        if t == 'void' and stars == 0:
            return 'void'
        if base == 'Display' and stars:
            return 'IntPtr'
        return t + '*' * stars

    def struct_code(self, name):
        kind, members = self.spec.structs[name]
        lines = []
        layout = 'Explicit' if kind == 'union' else 'Sequential'
        lines.append('    [StructLayout(LayoutKind.%s)]' % layout)
        lines.append('    internal unsafe struct %s' % name)
        lines.append('    {')
        offset = '[FieldOffset(0)] ' if kind == 'union' else ''
        stype = None
        for ctype, field, count in members:
            t = self.cs_type(ctype, True)
            fname = '@' + field if field in CSHARP_KEYWORDS else field
            if count:
                n = self.spec.constants.get(count, None) if not count.isdigit() else int(count)
                if n is None:
                    raise KeyError('unknown array size ' + count)
                if t in ('byte', 'sbyte', 'short', 'ushort', 'int', 'uint', 'long', 'ulong', 'float', 'double'):
                    lines.append('        %spublic fixed %s %s[%d];' % (offset, t, fname, n))
                else:
                    for i in range(n):
                        lines.append('        %spublic %s %s_%d;' % (offset, t, field, i))
            else:
                lines.append('        %spublic %s %s;' % (offset, t, fname))
            if field == 'sType':
                stype = self.stype_value(name)
        if stype:
            lines.append('')
            lines.append('        /// <summary>A zeroed %s with its sType set.</summary>' % name)
            lines.append('        public static %s New() { return new %s { sType = VkStructureType.%s }; }' % (name, name, stype))
        lines.append('    }')
        return '\n'.join(lines)

    def stype_value(self, name):
        words = re.sub(r'([a-z0-9])([A-Z])', r'\1_\2', name[2:])
        words = re.sub(r'([A-Z]+)([A-Z][a-z])', r'\1_\2', words).upper()
        candidate = 'VK_STRUCTURE_TYPE_' + words
        names = [m for m, _ in self.spec.enums['VkStructureType']]
        for c in (candidate, candidate.replace('WIN_32', 'WIN32')):
            if c in names:
                return c
        raise KeyError('no sType for %s (tried %s)' % (name, candidate))

    def enum_code(self, name):
        members = self.spec.enums[name]
        is_bits = 'FlagBits' in name
        known = {m for m, _ in members}
        lines = []
        if is_bits:
            lines.append('    internal enum %s : uint' % name)
        else:
            lines.append('    internal enum %s' % name)
        lines.append('    {')
        for m, v in members:
            if re.match(r'^[A-Z_][A-Z0-9_]*$', v) and v not in known:
                continue
            lines.append('        %s = %s,' % (m, self.enum_value(v, is_bits)))
        lines.append('    }')
        return '\n'.join(lines)

    @staticmethod
    def enum_value(v, unsigned):
        v = v.rstrip('ULul') if re.match(r'^-?(0x)?[0-9A-Fa-f]+[ULul]*$', v) else v
        if unsigned and re.match(r'^0x[0-9A-Fa-f]+$', v) and int(v, 16) > 0x7FFFFFFF:
            return v + 'u'
        return v

    def flags_code(self, name):
        bits = self.spec.flags[name]
        lines = ['    [Flags]', '    internal enum %s : uint' % name, '    {']
        if bits:
            known = {m for m, _ in self.spec.enums[bits]}
            for m, v in self.spec.enums[bits]:
                if re.match(r'^[A-Z_][A-Z0-9_]*$', v) and v not in known:
                    continue
                lines.append('        %s = %s,' % (m, self.enum_value(v, True)))
        else:
            lines.append('        None = 0,')
        lines.append('    }')
        return '\n'.join(lines)

    def command_code(self, name):
        ret, params = self.spec.commands[name]
        rt = 'IntPtr' if ret.startswith('PFN_') else self.cs_type(ret, False)
        args = []
        for ctype, pname, count in params:
            t = self.cs_type(ctype + ('*' if count else ''), False)
            args.append('%s %s' % (t, '@' + pname if pname in CSHARP_KEYWORDS else pname))
        return ('    [UnmanagedFunctionPointer(CallingConvention.Winapi)]\n'
                '    internal unsafe delegate %s PFN_%s(%s);' % (rt, name, ', '.join(args)))

    def table_of(self, name):
        if name in ('vkGetInstanceProcAddr', 'vkCreateInstance', 'vkEnumerateInstanceExtensionProperties',
                    'vkEnumerateInstanceLayerProperties', 'vkEnumerateInstanceVersion'):
            return 'Global'
        if name == 'vkGetDeviceProcAddr':
            return 'Instance'
        first = self.resolve(self.base_type(self.spec.commands[name][1][0][0]))
        return 'Instance' if first in ('VkInstance', 'VkPhysicalDevice') else 'Device'

    def generate(self):
        for s in STRUCTS:
            self.want_struct(s)
        for c in COMMANDS:
            if c not in self.spec.commands:
                raise KeyError('unknown command ' + c)
            ret, params = self.spec.commands[c]
            for ctype, _, _ in params + [(ret, '', None)]:
                self.want_type(self.base_type(ctype), by_pointer=True)
        for e in EXTRA_ENUMS:
            self.enums.add(e)
        self.enums.add('VkStructureType')

        out = ['// <auto-generated>',
               '// Generated by tools/gen_vulkan.py from Vulkan-Headers %s. Do not edit: change the lists in the' % HEADERS_VERSION,
               '// script and run it again.',
               '// </auto-generated>',
               '#pragma warning disable 1591, 0649   // the command tables are filled by reflection',
               'using System;',
               'using System.Runtime.InteropServices;',
               '',
               'namespace AtlasPlot.Vulkan.Native',
               '{']
        consts = sorted({c for s in self.structs for _, _, c in self.spec.structs[s][1] if c and not c.isdigit()})
        out.append('    internal static partial class Vk')
        out.append('    {')
        for c in consts:
            out.append('        public const int %s = %d;' % (c, self.spec.constants[c]))
        out.append('    }')
        out.append('')
        for e in sorted(self.enums):
            out.append(self.enum_code(e))
            out.append('')
        for f in sorted(self.flags):
            out.append(self.flags_code(f))
            out.append('')
        for s in self.structs:
            out.append(self.struct_code(s))
            out.append('')
        for c in COMMANDS:
            out.append(self.command_code(c))
            out.append('')
        for table in ('Global', 'Instance', 'Device'):
            out.append('    /// <summary>The %s commands, loaded by VkLoader (null where the driver lacks one).</summary>' % table.lower())
            out.append('    internal sealed class Vk%sCommands' % table)
            out.append('    {')
            for c in COMMANDS:
                if self.table_of(c) == table:
                    out.append('        public PFN_%s %s;' % (c, c))
            out.append('    }')
            out.append('')
        out[-1] = '}'
        return '\n'.join(out) + '\n'

    def layout_check_c(self):
        """A C program printing 'Struct size' and 'Struct.field offset' lines, as the C# layout dump does."""
        lines = ['#include <stdio.h>', '#include <stddef.h>',
                 'typedef void* HINSTANCE; typedef void* HWND; typedef void* HANDLE; typedef unsigned long DWORD;',
                 'typedef const unsigned short* LPCWSTR; typedef void* HMONITOR; typedef struct SECURITY_ATTRIBUTES SECURITY_ATTRIBUTES;',
                 'typedef struct _XDisplay Display; typedef unsigned long Window; typedef unsigned long VisualID;',
                 '#include <vulkan/vulkan_core.h>', '#include <vulkan/vulkan_win32.h>', '#include <vulkan/vulkan_xlib.h>',
                 'int main(void) {']
        for s in self.structs:
            lines.append('    printf("%s %%zu\\n", sizeof(%s));' % (s, s))
            for ctype, field, count in self.spec.structs[s][1]:
                if count and self.cs_type(ctype, True) not in ('byte', 'sbyte', 'short', 'ushort', 'int', 'uint', 'long', 'ulong', 'float', 'double'):
                    n = self.spec.constants.get(count) if not count.isdigit() else int(count)
                    for i in range(n):
                        lines.append('    printf("%s.%s_%d %%zu\\n", offsetof(%s, %s[%d]));' % (s, field, i, s, field, i))
                else:
                    lines.append('    printf("%s.%s %%zu\\n", offsetof(%s, %s));' % (s, field, s, field))
        lines.append('    return 0;')
        lines.append('}')
        return '\n'.join(lines) + '\n'


def main():
    folder = sys.argv[1]
    here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    output = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, 'src', 'AtlasPlot.Vulkan', 'Native', 'Vk.Generated.cs')
    generator = Generator(Spec(read_headers(folder)))
    code = generator.generate()
    with open(output, 'w', encoding='utf-8', newline='\n') as f:
        f.write(code)
    if len(sys.argv) > 3:
        with open(sys.argv[3], 'w', encoding='utf-8', newline='\n') as f:
            f.write(generator.layout_check_c())
    print('%d structs, %d enums, %d flags, %d commands -> %s' % (len(generator.structs), len(generator.enums),
                                                                 len(generator.flags), len(COMMANDS), output))


if __name__ == '__main__':
    main()
