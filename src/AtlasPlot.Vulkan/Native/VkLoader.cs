using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace AtlasPlot.Vulkan.Native
{
    /// <summary>
    /// Loads Vulkan without any wrapper library: the one exported entry point, vkGetInstanceProcAddr, comes from the
    /// system's Vulkan loader (vulkan-1.dll on Windows, libvulkan.so.1 on Linux, libvulkan.1.dylib or MoltenVK on
    /// macOS) through [DllImport]; every other command is looked up through it (instance commands) or through
    /// vkGetDeviceProcAddr (device commands, which skips the loader's dispatch) and turned into a delegate once.
    /// Calling those delegates afterwards allocates nothing: their arguments are all blittable.
    /// </summary>
    internal static unsafe class VkLoader
    {
        private const string WindowsLibrary = "vulkan-1.dll";
        private const string LinuxLibrary = "libvulkan.so.1";
        private const string MacLibrary = "libvulkan.1.dylib";

        [DllImport(WindowsLibrary, EntryPoint = "vkGetInstanceProcAddr", CallingConvention = CallingConvention.Winapi, ExactSpelling = true)]
        private static extern IntPtr GetInstanceProcAddrWindows(IntPtr instance, byte* name);

        [DllImport(LinuxLibrary, EntryPoint = "vkGetInstanceProcAddr", CallingConvention = CallingConvention.Winapi, ExactSpelling = true)]
        private static extern IntPtr GetInstanceProcAddrLinux(IntPtr instance, byte* name);

        [DllImport(MacLibrary, EntryPoint = "vkGetInstanceProcAddr", CallingConvention = CallingConvention.Winapi, ExactSpelling = true)]
        private static extern IntPtr GetInstanceProcAddrMac(IntPtr instance, byte* name);

        private enum Library { Unknown, Windows, Linux, Mac, Missing }

        private static Library library;
        private static string missingReason;

        /// <summary>True if the system has a Vulkan loader (it says nothing about drivers: see the instance's devices).</summary>
        public static bool IsAvailable
        {
            get
            {
                if (library == Library.Unknown) Probe();
                return library != Library.Missing;
            }
        }

        /// <summary>Why <see cref="IsAvailable"/> is false.</summary>
        public static string MissingReason
        {
            get { return IsAvailable ? null : missingReason; }
        }

        // the library is chosen by trying it: .NET Framework 4.6.1 has no RuntimeInformation, and Mono reports Unix for macOS
        private static void Probe()
        {
            Library[] order = Environment.OSVersion.Platform == PlatformID.Win32NT
                ? new[] { Library.Windows }
                : new[] { Library.Linux, Library.Mac };
            byte* name = stackalloc byte[32];
            Ascii("vkEnumerateInstanceVersion", name);
            foreach (Library candidate in order)
            {
                try
                {
                    library = candidate;
                    Call(IntPtr.Zero, name);
                    return;
                }
                catch (DllNotFoundException ex) { missingReason = ex.Message; }
                catch (EntryPointNotFoundException ex) { missingReason = ex.Message; }
            }
            library = Library.Missing;
            if (missingReason == null) missingReason = "no Vulkan loader on this system";
        }

        private static IntPtr Call(IntPtr instance, byte* name)
        {
            switch (library)
            {
                case Library.Windows: return GetInstanceProcAddrWindows(instance, name);
                case Library.Linux: return GetInstanceProcAddrLinux(instance, name);
                case Library.Mac: return GetInstanceProcAddrMac(instance, name);
                default: throw new DllNotFoundException("Vulkan is not available: " + MissingReason);
            }
        }

        /// <summary>vkGetInstanceProcAddr: a command of <paramref name="instance"/> (IntPtr.Zero: the global commands).</summary>
        public static IntPtr GetInstanceProcAddr(IntPtr instance, string name)
        {
            if (!IsAvailable) throw new DllNotFoundException("Vulkan is not available: " + MissingReason);
            byte* ascii = stackalloc byte[name.Length + 1];
            Ascii(name, ascii);
            return Call(instance, ascii);
        }

        /// <summary>The commands that need no instance: vkCreateInstance and the enumerations.</summary>
        public static VkGlobalCommands LoadGlobal()
        {
            var commands = new VkGlobalCommands();
            Fill(commands, n => GetInstanceProcAddr(IntPtr.Zero, n));
            return commands;
        }

        /// <summary>The commands of <paramref name="instance"/>, including its extensions' (surface, debug utils).</summary>
        public static VkInstanceCommands LoadInstance(IntPtr instance)
        {
            var commands = new VkInstanceCommands();
            Fill(commands, n => GetInstanceProcAddr(instance, n));
            return commands;
        }

        /// <summary>The commands of <paramref name="device"/>, straight from the driver.</summary>
        public static VkDeviceCommands LoadDevice(VkInstanceCommands instance, IntPtr device)
        {
            if (instance.vkGetDeviceProcAddr == null) throw new InvalidOperationException("vkGetDeviceProcAddr is missing");
            var commands = new VkDeviceCommands();
            Fill(commands, n =>
            {
                byte* ascii = stackalloc byte[n.Length + 1];
                Ascii(n, ascii);
                return instance.vkGetDeviceProcAddr(device, ascii);
            });
            return commands;
        }

        // every field of a command table is named after its command; missing commands stay null
        private static void Fill(object table, Func<string, IntPtr> lookup)
        {
            foreach (FieldInfo field in table.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                IntPtr p = lookup(field.Name);
                if (p != IntPtr.Zero) field.SetValue(table, Marshal.GetDelegateForFunctionPointer(p, field.FieldType));
            }
        }

        private static void Ascii(string s, byte* buffer)
        {
            for (int i = 0; i < s.Length; i++) buffer[i] = (byte)s[i];
            buffer[s.Length] = 0;
        }
    }
}
