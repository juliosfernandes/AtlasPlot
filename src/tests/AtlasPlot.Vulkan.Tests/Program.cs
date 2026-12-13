using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using AtlasPlot.Vulkan;
using AtlasPlot.Vulkan.Native;

namespace AtlasPlot.Vulkan.Tests
{
    /// <summary>
    /// <c>--layout</c>: prints "Struct size" and "Struct.field offset" for every generated struct.
    /// No argument: a headless run on the first Vulkan device, validation layers on when installed; exit code 1 on
    /// any failure or validation error.
    /// </summary>
    internal static unsafe class Program
    {
        private const int Size = 64;
        private static int validationErrors, validationWarnings;
        private static DebugUtilsMessengerCallback callback;   // kept alive while the messenger exists

        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--layout") return Layout();
            try
            {
                return Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL  " + ex);
                return 1;
            }
        }

        private static int Layout()
        {
            Assembly assembly = typeof(VkLoader).Assembly;
            var lines = new List<string>();
            foreach (Type t in assembly.GetTypes())
            {
                if (t.Namespace != "AtlasPlot.Vulkan.Native" || !t.IsValueType || t.IsEnum || !t.Name.StartsWith("Vk")) continue;
                lines.Add(t.Name + " " + Marshal.SizeOf(t));
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    lines.Add(t.Name + "." + f.Name + " " + Marshal.OffsetOf(t, f.Name));
            }
            lines.Sort(StringComparer.Ordinal);
            foreach (string line in lines) Console.WriteLine(line);
            return 0;
        }

        private static int Run()
        {
            if (!VkLoader.IsAvailable) throw new VulkanException("no Vulkan loader: " + VkLoader.MissingReason);
            VkGlobalCommands g = VkLoader.LoadGlobal();
            uint apiVersion = Vk.MakeVersion(1, 0, 0);
            if (g.vkEnumerateInstanceVersion != null) g.vkEnumerateInstanceVersion(&apiVersion);
            Console.WriteLine("loader: Vulkan " + Vk.VersionString(apiVersion));

            // layers and extensions the instance can have
            uint count = 0;
            Vk.Check(g.vkEnumerateInstanceLayerProperties(&count, null), "vkEnumerateInstanceLayerProperties");
            var layers = new VkLayerProperties[count];
            fixed (VkLayerProperties* p = layers) Vk.Check(g.vkEnumerateInstanceLayerProperties(&count, p), "vkEnumerateInstanceLayerProperties");
            var layerNames = new List<string>();
            foreach (VkLayerProperties layer in layers)
            {
                VkLayerProperties l = layer;
                layerNames.Add(Vk.FromFixed(l.layerName, 256));
            }
            bool validation = layerNames.Contains("VK_LAYER_KHRONOS_validation");
            count = 0;
            Vk.Check(g.vkEnumerateInstanceExtensionProperties(null, &count, null), "vkEnumerateInstanceExtensionProperties");
            var extensions = new VkExtensionProperties[count];
            fixed (VkExtensionProperties* p = extensions) Vk.Check(g.vkEnumerateInstanceExtensionProperties(null, &count, p), "vkEnumerateInstanceExtensionProperties");
            var extensionNames = extensions.Select(e => Vk.FromFixed(e.extensionName, 256)).ToList();
            bool debugUtils = extensionNames.Contains("VK_EXT_debug_utils");
            Console.WriteLine("validation layer: " + (validation ? "on" : "not installed") + ", debug utils: " + (debugUtils ? "yes" : "no"));

            IntPtr instance;
            using (var strings = new NativeStrings())
            {
                VkApplicationInfo app = VkApplicationInfo.New();
                app.pApplicationName = strings.Add("AtlasPlot.Vulkan.Tests");
                app.pEngineName = strings.Add("AtlasPlot");
                app.apiVersion = Vk.MakeVersion(1, 1, 0);
                VkInstanceCreateInfo info = VkInstanceCreateInfo.New();
                info.pApplicationInfo = &app;
                var enabledLayers = validation ? new[] { "VK_LAYER_KHRONOS_validation" } : new string[0];
                var enabledExtensions = debugUtils ? new[] { "VK_EXT_debug_utils" } : new string[0];
                info.enabledLayerCount = (uint)enabledLayers.Length;
                info.ppEnabledLayerNames = strings.Add(enabledLayers);
                info.enabledExtensionCount = (uint)enabledExtensions.Length;
                info.ppEnabledExtensionNames = strings.Add(enabledExtensions);
                Vk.Check(g.vkCreateInstance(&info, null, &instance), "vkCreateInstance");
            }
            VkInstanceCommands vi = VkLoader.LoadInstance(instance);

            ulong messenger = 0;
            if (debugUtils)
            {
                callback = OnMessage;
                VkDebugUtilsMessengerCreateInfoEXT info = VkDebugUtilsMessengerCreateInfoEXT.New();
                info.messageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.VK_DEBUG_UTILS_MESSAGE_SEVERITY_WARNING_BIT_EXT
                                       | VkDebugUtilsMessageSeverityFlagsEXT.VK_DEBUG_UTILS_MESSAGE_SEVERITY_ERROR_BIT_EXT;
                info.messageType = VkDebugUtilsMessageTypeFlagsEXT.VK_DEBUG_UTILS_MESSAGE_TYPE_GENERAL_BIT_EXT
                                   | VkDebugUtilsMessageTypeFlagsEXT.VK_DEBUG_UTILS_MESSAGE_TYPE_VALIDATION_BIT_EXT
                                   | VkDebugUtilsMessageTypeFlagsEXT.VK_DEBUG_UTILS_MESSAGE_TYPE_PERFORMANCE_BIT_EXT;
                info.pfnUserCallback = Marshal.GetFunctionPointerForDelegate(callback);
                Vk.Check(vi.vkCreateDebugUtilsMessengerEXT(instance, &info, null, &messenger), "vkCreateDebugUtilsMessengerEXT");
            }

            // the first device with a graphics queue
            count = 0;
            Vk.Check(vi.vkEnumeratePhysicalDevices(instance, &count, null), "vkEnumeratePhysicalDevices");
            if (count == 0) throw new VulkanException("no Vulkan device");
            IntPtr* physicalDevices = stackalloc IntPtr[(int)count];
            Vk.Check(vi.vkEnumeratePhysicalDevices(instance, &count, physicalDevices), "vkEnumeratePhysicalDevices");
            IntPtr gpu = IntPtr.Zero;
            uint family = 0;
            for (int d = 0; d < count && gpu == IntPtr.Zero; d++)
            {
                VkPhysicalDeviceProperties props;
                vi.vkGetPhysicalDeviceProperties(physicalDevices[d], &props);
                uint families = 0;
                vi.vkGetPhysicalDeviceQueueFamilyProperties(physicalDevices[d], &families, null);
                VkQueueFamilyProperties* queues = stackalloc VkQueueFamilyProperties[(int)families];
                vi.vkGetPhysicalDeviceQueueFamilyProperties(physicalDevices[d], &families, queues);
                Console.WriteLine("device: " + Vk.FromFixed(props.deviceName, 256) + " (" + props.deviceType + ", Vulkan "
                                  + Vk.VersionString(props.apiVersion) + ", " + families + " queue families, "
                                  + "maxPushConstantsSize " + props.limits.maxPushConstantsSize + ")");
                for (uint q = 0; q < families; q++)
                    if ((queues[q].queueFlags & VkQueueFlags.VK_QUEUE_GRAPHICS_BIT) != 0) { gpu = physicalDevices[d]; family = q; break; }
            }
            if (gpu == IntPtr.Zero) throw new VulkanException("no device with a graphics queue");

            VkPhysicalDeviceMemoryProperties memory;
            vi.vkGetPhysicalDeviceMemoryProperties(gpu, &memory);

            IntPtr device;
            float priority = 1;
            VkDeviceQueueCreateInfo queueInfo = VkDeviceQueueCreateInfo.New();
            queueInfo.queueFamilyIndex = family;
            queueInfo.queueCount = 1;
            queueInfo.pQueuePriorities = &priority;
            VkDeviceCreateInfo deviceInfo = VkDeviceCreateInfo.New();
            deviceInfo.queueCreateInfoCount = 1;
            deviceInfo.pQueueCreateInfos = &queueInfo;
            Vk.Check(vi.vkCreateDevice(gpu, &deviceInfo, null, &device), "vkCreateDevice");
            VkDeviceCommands vd = VkLoader.LoadDevice(vi, device);
            IntPtr queue;
            vd.vkGetDeviceQueue(device, family, 0, &queue);

            // color and depth images, a buffer to read the color back
            ulong colorMemory, depthMemory, readMemory;
            ulong color = CreateImage(vd, &memory, device, VkFormat.VK_FORMAT_R8G8B8A8_UNORM,
                VkImageUsageFlags.VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VkImageUsageFlags.VK_IMAGE_USAGE_TRANSFER_SRC_BIT, out colorMemory);
            ulong depth = CreateImage(vd, &memory, device, VkFormat.VK_FORMAT_D32_SFLOAT,
                VkImageUsageFlags.VK_IMAGE_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT, out depthMemory);
            ulong colorView = CreateView(vd, device, color, VkFormat.VK_FORMAT_R8G8B8A8_UNORM, VkImageAspectFlags.VK_IMAGE_ASPECT_COLOR_BIT);
            ulong depthView = CreateView(vd, device, depth, VkFormat.VK_FORMAT_D32_SFLOAT, VkImageAspectFlags.VK_IMAGE_ASPECT_DEPTH_BIT);

            VkBufferCreateInfo bufferInfo = VkBufferCreateInfo.New();
            bufferInfo.size = Size * Size * 4;
            bufferInfo.usage = VkBufferUsageFlags.VK_BUFFER_USAGE_TRANSFER_DST_BIT;
            ulong readBuffer;
            Vk.Check(vd.vkCreateBuffer(device, &bufferInfo, null, &readBuffer), "vkCreateBuffer");
            VkMemoryRequirements req;
            vd.vkGetBufferMemoryRequirements(device, readBuffer, &req);
            readMemory = Allocate(vd, &memory, device, req, VkMemoryPropertyFlags.VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT
                                                             | VkMemoryPropertyFlags.VK_MEMORY_PROPERTY_HOST_COHERENT_BIT);
            Vk.Check(vd.vkBindBufferMemory(device, readBuffer, readMemory, 0), "vkBindBufferMemory");
            void* mapped;
            Vk.Check(vd.vkMapMemory(device, readMemory, 0, Vk.WholeSize, 0, &mapped), "vkMapMemory");   // stays mapped

            // render pass: clear both, keep the color for the copy
            VkAttachmentDescription* attachments = stackalloc VkAttachmentDescription[2];
            attachments[0] = new VkAttachmentDescription
            {
                format = VkFormat.VK_FORMAT_R8G8B8A8_UNORM, samples = VkSampleCountFlagBits.VK_SAMPLE_COUNT_1_BIT,
                loadOp = VkAttachmentLoadOp.VK_ATTACHMENT_LOAD_OP_CLEAR, storeOp = VkAttachmentStoreOp.VK_ATTACHMENT_STORE_OP_STORE,
                stencilLoadOp = VkAttachmentLoadOp.VK_ATTACHMENT_LOAD_OP_DONT_CARE, stencilStoreOp = VkAttachmentStoreOp.VK_ATTACHMENT_STORE_OP_DONT_CARE,
                initialLayout = VkImageLayout.VK_IMAGE_LAYOUT_UNDEFINED, finalLayout = VkImageLayout.VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
            };
            attachments[1] = new VkAttachmentDescription
            {
                format = VkFormat.VK_FORMAT_D32_SFLOAT, samples = VkSampleCountFlagBits.VK_SAMPLE_COUNT_1_BIT,
                loadOp = VkAttachmentLoadOp.VK_ATTACHMENT_LOAD_OP_CLEAR, storeOp = VkAttachmentStoreOp.VK_ATTACHMENT_STORE_OP_DONT_CARE,
                stencilLoadOp = VkAttachmentLoadOp.VK_ATTACHMENT_LOAD_OP_DONT_CARE, stencilStoreOp = VkAttachmentStoreOp.VK_ATTACHMENT_STORE_OP_DONT_CARE,
                initialLayout = VkImageLayout.VK_IMAGE_LAYOUT_UNDEFINED, finalLayout = VkImageLayout.VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL,
            };
            var colorRef = new VkAttachmentReference { attachment = 0, layout = VkImageLayout.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL };
            var depthRef = new VkAttachmentReference { attachment = 1, layout = VkImageLayout.VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL };
            var subpass = new VkSubpassDescription
            {
                pipelineBindPoint = VkPipelineBindPoint.VK_PIPELINE_BIND_POINT_GRAPHICS,
                colorAttachmentCount = 1, pColorAttachments = &colorRef, pDepthStencilAttachment = &depthRef,
            };
            var dependency = new VkSubpassDependency
            {
                srcSubpass = 0, dstSubpass = Vk.SubpassExternal,
                srcStageMask = VkPipelineStageFlags.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
                dstStageMask = VkPipelineStageFlags.VK_PIPELINE_STAGE_TRANSFER_BIT,
                srcAccessMask = VkAccessFlags.VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
                dstAccessMask = VkAccessFlags.VK_ACCESS_TRANSFER_READ_BIT,
            };
            VkRenderPassCreateInfo passInfo = VkRenderPassCreateInfo.New();
            passInfo.attachmentCount = 2;
            passInfo.pAttachments = attachments;
            passInfo.subpassCount = 1;
            passInfo.pSubpasses = &subpass;
            passInfo.dependencyCount = 1;
            passInfo.pDependencies = &dependency;
            ulong renderPass;
            Vk.Check(vd.vkCreateRenderPass(device, &passInfo, null, &renderPass), "vkCreateRenderPass");

            ulong* views = stackalloc ulong[2];
            views[0] = colorView;
            views[1] = depthView;
            VkFramebufferCreateInfo fbInfo = VkFramebufferCreateInfo.New();
            fbInfo.renderPass = renderPass;
            fbInfo.attachmentCount = 2;
            fbInfo.pAttachments = views;
            fbInfo.width = Size;
            fbInfo.height = Size;
            fbInfo.layers = 1;
            ulong framebuffer;
            Vk.Check(vd.vkCreateFramebuffer(device, &fbInfo, null, &framebuffer), "vkCreateFramebuffer");

            // commands: clear, clear a corner mid-pass (as a ZOrder step clears depth), copy back
            VkCommandPoolCreateInfo poolInfo = VkCommandPoolCreateInfo.New();
            poolInfo.queueFamilyIndex = family;
            poolInfo.flags = VkCommandPoolCreateFlags.VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT;
            ulong pool;
            Vk.Check(vd.vkCreateCommandPool(device, &poolInfo, null, &pool), "vkCreateCommandPool");
            VkCommandBufferAllocateInfo allocInfo = VkCommandBufferAllocateInfo.New();
            allocInfo.commandPool = pool;
            allocInfo.level = VkCommandBufferLevel.VK_COMMAND_BUFFER_LEVEL_PRIMARY;
            allocInfo.commandBufferCount = 1;
            IntPtr cmd;
            Vk.Check(vd.vkAllocateCommandBuffers(device, &allocInfo, &cmd), "vkAllocateCommandBuffers");

            VkCommandBufferBeginInfo begin = VkCommandBufferBeginInfo.New();
            begin.flags = VkCommandBufferUsageFlags.VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT;
            Vk.Check(vd.vkBeginCommandBuffer(cmd, &begin), "vkBeginCommandBuffer");
            VkClearValue* clears = stackalloc VkClearValue[2];
            clears[0].color.float32[0] = 0.25f;
            clears[0].color.float32[1] = 0.5f;
            clears[0].color.float32[2] = 0.75f;
            clears[0].color.float32[3] = 1f;
            clears[1].depthStencil.depth = 1f;
            VkRenderPassBeginInfo rp = VkRenderPassBeginInfo.New();
            rp.renderPass = renderPass;
            rp.framebuffer = framebuffer;
            rp.renderArea.extent.width = Size;
            rp.renderArea.extent.height = Size;
            rp.clearValueCount = 2;
            rp.pClearValues = clears;
            vd.vkCmdBeginRenderPass(cmd, &rp, VkSubpassContents.VK_SUBPASS_CONTENTS_INLINE);
            VkClearAttachment* mid = stackalloc VkClearAttachment[2];
            mid[0].aspectMask = VkImageAspectFlags.VK_IMAGE_ASPECT_COLOR_BIT;
            mid[0].colorAttachment = 0;
            mid[0].clearValue.color.float32[0] = 1f;
            mid[0].clearValue.color.float32[3] = 1f;
            mid[1].aspectMask = VkImageAspectFlags.VK_IMAGE_ASPECT_DEPTH_BIT;
            mid[1].clearValue.depthStencil.depth = 1f;
            var corner = new VkClearRect { layerCount = 1 };
            corner.rect.extent.width = 16;
            corner.rect.extent.height = 16;
            vd.vkCmdClearAttachments(cmd, 2, mid, 1, &corner);
            vd.vkCmdEndRenderPass(cmd);
            var copy = new VkBufferImageCopy();
            copy.imageSubresource.aspectMask = VkImageAspectFlags.VK_IMAGE_ASPECT_COLOR_BIT;
            copy.imageSubresource.layerCount = 1;
            copy.imageExtent.width = Size;
            copy.imageExtent.height = Size;
            copy.imageExtent.depth = 1;
            vd.vkCmdCopyImageToBuffer(cmd, color, VkImageLayout.VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, readBuffer, 1, &copy);
            var toHost = new VkBufferMemoryBarrier
            {
                sType = VkStructureType.VK_STRUCTURE_TYPE_BUFFER_MEMORY_BARRIER,
                srcAccessMask = VkAccessFlags.VK_ACCESS_TRANSFER_WRITE_BIT, dstAccessMask = VkAccessFlags.VK_ACCESS_HOST_READ_BIT,
                srcQueueFamilyIndex = Vk.QueueFamilyIgnored, dstQueueFamilyIndex = Vk.QueueFamilyIgnored,
                buffer = readBuffer, size = Vk.WholeSize,
            };
            vd.vkCmdPipelineBarrier(cmd, VkPipelineStageFlags.VK_PIPELINE_STAGE_TRANSFER_BIT, VkPipelineStageFlags.VK_PIPELINE_STAGE_HOST_BIT,
                                    0, 0, null, 1, &toHost, 0, null);
            Vk.Check(vd.vkEndCommandBuffer(cmd), "vkEndCommandBuffer");

            VkFenceCreateInfo fenceInfo = VkFenceCreateInfo.New();
            ulong fence;
            Vk.Check(vd.vkCreateFence(device, &fenceInfo, null, &fence), "vkCreateFence");
            VkSubmitInfo submit = VkSubmitInfo.New();
            submit.commandBufferCount = 1;
            submit.pCommandBuffers = &cmd;
            Vk.Check(vd.vkQueueSubmit(queue, 1, &submit, fence), "vkQueueSubmit");
            Vk.Check(vd.vkWaitForFences(device, 1, &fence, 1, 10000000000UL), "vkWaitForFences");

            int failed = 0;
            failed += Expect((byte*)mapped, 40, 40, 64, 128, 191, "the cleared color");
            failed += Expect((byte*)mapped, 5, 5, 255, 0, 0, "the corner cleared mid-pass");

            vd.vkDestroyFence(device, fence, null);
            vd.vkDestroyCommandPool(device, pool, null);
            vd.vkDestroyFramebuffer(device, framebuffer, null);
            vd.vkDestroyRenderPass(device, renderPass, null);
            vd.vkUnmapMemory(device, readMemory);
            vd.vkDestroyBuffer(device, readBuffer, null);
            vd.vkFreeMemory(device, readMemory, null);
            vd.vkDestroyImageView(device, colorView, null);
            vd.vkDestroyImageView(device, depthView, null);
            vd.vkDestroyImage(device, color, null);
            vd.vkDestroyImage(device, depth, null);
            vd.vkFreeMemory(device, colorMemory, null);
            vd.vkFreeMemory(device, depthMemory, null);
            vd.vkDestroyDevice(device, null);
            if (messenger != 0) vi.vkDestroyDebugUtilsMessengerEXT(instance, messenger, null);
            vi.vkDestroyInstance(instance, null);

            Console.WriteLine("validation: " + validationErrors + " errors, " + validationWarnings + " warnings");
            if (validationErrors > 0) failed++;
            Console.WriteLine(failed == 0 ? "ok" : failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        private static uint OnMessage(VkDebugUtilsMessageSeverityFlagBitsEXT severity, VkDebugUtilsMessageTypeFlagsEXT types,
                                      VkDebugUtilsMessengerCallbackDataEXT* data, void* user)
        {
            bool error = severity == VkDebugUtilsMessageSeverityFlagBitsEXT.VK_DEBUG_UTILS_MESSAGE_SEVERITY_ERROR_BIT_EXT;
            if (error) validationErrors++;
            else validationWarnings++;
            Console.WriteLine((error ? "VALIDATION ERROR  " : "validation warning  ") + Vk.FromPointer(data->pMessage));
            return 0;
        }

        private static int Expect(byte* rgba, int x, int y, int r, int g, int b, string what)
        {
            byte* p = rgba + (y * Size + x) * 4;
            bool ok = Math.Abs(p[0] - r) <= 1 && Math.Abs(p[1] - g) <= 1 && Math.Abs(p[2] - b) <= 1 && p[3] == 255;
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + ": (" + p[0] + ", " + p[1] + ", " + p[2] + ", " + p[3]
                              + "), expected (" + r + ", " + g + ", " + b + ", 255)");
            return ok ? 0 : 1;
        }

        private static ulong CreateImage(VkDeviceCommands vd, VkPhysicalDeviceMemoryProperties* memory, IntPtr device,
                                         VkFormat format, VkImageUsageFlags usage, out ulong imageMemory)
        {
            VkImageCreateInfo info = VkImageCreateInfo.New();
            info.imageType = VkImageType.VK_IMAGE_TYPE_2D;
            info.format = format;
            info.extent.width = Size;
            info.extent.height = Size;
            info.extent.depth = 1;
            info.mipLevels = 1;
            info.arrayLayers = 1;
            info.samples = VkSampleCountFlagBits.VK_SAMPLE_COUNT_1_BIT;
            info.tiling = VkImageTiling.VK_IMAGE_TILING_OPTIMAL;
            info.usage = usage;
            info.initialLayout = VkImageLayout.VK_IMAGE_LAYOUT_UNDEFINED;
            ulong image;
            Vk.Check(vd.vkCreateImage(device, &info, null, &image), "vkCreateImage");
            VkMemoryRequirements req;
            vd.vkGetImageMemoryRequirements(device, image, &req);
            imageMemory = Allocate(vd, memory, device, req, VkMemoryPropertyFlags.VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT);
            Vk.Check(vd.vkBindImageMemory(device, image, imageMemory, 0), "vkBindImageMemory");
            return image;
        }

        private static ulong CreateView(VkDeviceCommands vd, IntPtr device, ulong image, VkFormat format, VkImageAspectFlags aspect)
        {
            VkImageViewCreateInfo info = VkImageViewCreateInfo.New();
            info.image = image;
            info.viewType = VkImageViewType.VK_IMAGE_VIEW_TYPE_2D;
            info.format = format;
            info.subresourceRange.aspectMask = aspect;
            info.subresourceRange.levelCount = 1;
            info.subresourceRange.layerCount = 1;
            ulong view;
            Vk.Check(vd.vkCreateImageView(device, &info, null, &view), "vkCreateImageView");
            return view;
        }

        private static ulong Allocate(VkDeviceCommands vd, VkPhysicalDeviceMemoryProperties* memory, IntPtr device,
                                      VkMemoryRequirements req, VkMemoryPropertyFlags wanted)
        {
            VkMemoryType* types = &memory->memoryTypes_0;
            for (uint i = 0; i < memory->memoryTypeCount; i++)
            {
                if ((req.memoryTypeBits & (1u << (int)i)) == 0 || (types[i].propertyFlags & wanted) != wanted) continue;
                VkMemoryAllocateInfo info = VkMemoryAllocateInfo.New();
                info.allocationSize = req.size;
                info.memoryTypeIndex = i;
                ulong handle;
                Vk.Check(vd.vkAllocateMemory(device, &info, null, &handle), "vkAllocateMemory");
                return handle;
            }
            throw new VulkanException("no memory type with " + wanted);
        }
    }
}
