using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace AtlasPlot.Vulkan.Native
{
    using AtlasPlot.Vulkan;

    /// <summary>Helpers around the generated bindings: versions, results, names.</summary>
    internal static unsafe partial class Vk
    {
        /// <summary>VK_MAKE_API_VERSION(0, major, minor, patch).</summary>
        public static uint MakeVersion(uint major, uint minor, uint patch)
        {
            return (major << 22) | (minor << 12) | patch;
        }

        /// <summary>"1.3.290" from a packed version.</summary>
        public static string VersionString(uint version)
        {
            return (version >> 22 & 0x7F) + "." + (version >> 12 & 0x3FF) + "." + (version & 0xFFF);
        }

        /// <summary>VK_NULL_HANDLE of the non-dispatchable handles.</summary>
        public const ulong NullHandle = 0;

        /// <summary>VK_WHOLE_SIZE.</summary>
        public const ulong WholeSize = ulong.MaxValue;

        /// <summary>VK_SUBPASS_EXTERNAL.</summary>
        public const uint SubpassExternal = uint.MaxValue;

        /// <summary>VK_QUEUE_FAMILY_IGNORED.</summary>
        public const uint QueueFamilyIgnored = uint.MaxValue;

        /// <summary>Throws a <see cref="VulkanException"/> when <paramref name="result"/> is an error (negative).</summary>
        public static VkResult Check(VkResult result, string call)
        {
            if (result < 0) throw new VulkanException(call, result);
            return result;
        }

        /// <summary>A zero-terminated string inside a struct (a fixed byte array).</summary>
        public static string FromFixed(byte* text, int capacity)
        {
            int n = 0;
            while (n < capacity && text[n] != 0) n++;
            return Encoding.UTF8.GetString(text, n);
        }

        /// <summary>A zero-terminated string a command handed back (message, name).</summary>
        public static string FromPointer(byte* text)
        {
            if (text == null) return null;
            int n = 0;
            while (text[n] != 0) n++;
            return Encoding.UTF8.GetString(text, n);
        }
    }

    /// <summary>
    /// Zero-terminated UTF-8 strings and arrays of them in unmanaged memory, for create infos (application name,
    /// layer and extension names), freed together when disposed. Used at setup only, never in a frame.
    /// </summary>
    internal sealed unsafe class NativeStrings : IDisposable
    {
        private readonly List<IntPtr> blocks = new List<IntPtr>();

        /// <summary>One string; null stays null.</summary>
        public byte* Add(string text)
        {
            if (text == null) return null;
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            IntPtr block = Marshal.AllocHGlobal(utf8.Length + 1);
            blocks.Add(block);
            Marshal.Copy(utf8, 0, block, utf8.Length);
            ((byte*)block)[utf8.Length] = 0;
            return (byte*)block;
        }

        /// <summary>An array of strings (ppEnabledExtensionNames and the like); null for an empty list.</summary>
        public byte** Add(IList<string> texts)
        {
            if (texts == null || texts.Count == 0) return null;
            IntPtr block = Marshal.AllocHGlobal(IntPtr.Size * texts.Count);
            blocks.Add(block);
            var array = (byte**)block;
            for (int i = 0; i < texts.Count; i++) array[i] = Add(texts[i]);
            return array;
        }

        public void Dispose()
        {
            foreach (IntPtr block in blocks) Marshal.FreeHGlobal(block);
            blocks.Clear();
        }
    }
}

namespace AtlasPlot.Vulkan.Native
{
    /// <summary>PFN_vkDebugUtilsMessengerCallbackEXT: the validation layers' messages. Return 0 (VK_FALSE).</summary>
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.Winapi)]
    internal unsafe delegate uint DebugUtilsMessengerCallback(VkDebugUtilsMessageSeverityFlagBitsEXT severity,
        VkDebugUtilsMessageTypeFlagsEXT types, VkDebugUtilsMessengerCallbackDataEXT* data, void* userData);
}

namespace AtlasPlot.Vulkan
{
    using AtlasPlot.Vulkan.Native;

    /// <summary>A Vulkan command failed.</summary>
    [Serializable]
    public sealed class VulkanException : Exception
    {
        internal VulkanException(string call, VkResult result)
            : base(call + " failed: " + result)
        {
            Code = (int)result;
        }

        internal VulkanException(string message)
            : base(message)
        {
        }

        /// <summary>The VkResult value (0 when the failure is not a command's result).</summary>
        public int Code { get; private set; }
    }
}
