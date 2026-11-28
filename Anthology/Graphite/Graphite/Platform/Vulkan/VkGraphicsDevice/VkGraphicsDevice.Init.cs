using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using Silk.NET.Core;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace Infinity.Graphite.Vk;

internal unsafe partial class VkGraphicsDevice
{
    private const uint VK_INSTANCE_CREATE_ENUMERATE_PORTABILITY_BIT_KHR = 0x00000001;

    private bool _khronosValidationSupported;
    private bool _surfaceExtensionEnabled;

    private void CreateInstance(bool debug, VulkanDeviceOptions options, SwapchainSource? surface)
    {
        HashSet<string> availableInstanceLayers = [.. Vk.EnumerateInstanceLayers((LayerProperties*)0)];
        HashSet<string> availableInstanceExtensions = [.. Vk.EnumerateInstanceExtensionProperties((byte*)0)];

        InstanceCreateInfo instanceCI = new(sType: StructureType.InstanceCreateInfo);
        ApplicationInfo applicationInfo = new(sType: StructureType.ApplicationInfo)
        {
            ApiVersion = new Version32(1, 2, 0),
            ApplicationVersion = new Version32(1, 0, 0),
            EngineVersion = new Version32(1, 0, 0),
            PApplicationName = Name,
            PEngineName = Name
        };

        instanceCI.PApplicationInfo = &applicationInfo;

        // Capacity = the caller's requested extensions plus the fixed ones added below. The
        // fixed set is at most 8 (portability_enumeration + up to 5 platform surface extensions
        // + properties2); 16 leaves headroom so adding one can't overflow silently.
        int maxInstanceExtensions = (options.InstanceExtensions?.Length ?? 0) + 16;
        IntPtr* instanceExtensions = stackalloc IntPtr[maxInstanceExtensions];
        uint instanceExtensionCount = 0;
        IntPtr* instanceLayers = stackalloc IntPtr[1];
        uint instanceLayerCount = 0;

        if (availableInstanceExtensions.Contains(CommonStrings.VK_KHR_portability_subset))
            instanceExtensions[instanceExtensionCount++] = (nint)CommonStrings.VK_KHR_portability_subsetUtf8;

        if (availableInstanceExtensions.Contains(CommonStrings.VK_KHR_portability_enumeration))
        {
            instanceExtensions[instanceExtensionCount++] = (nint)CommonStrings.VK_KHR_portability_enumerationUtf8;
            instanceCI.Flags |= (InstanceCreateFlags)VK_INSTANCE_CREATE_ENUMERATE_PORTABILITY_BIT_KHR;
        }

        if (surface != null)
        {
            _surfaceExtensionEnabled = true;
            byte** surfaceExtensions = surface.VkSurface.GetRequiredExtensions(out uint extensionCount);
            HashSet<string> addedExtensions = [];

            for (int i = 0; i < extensionCount; i++)
            {
                instanceExtensions[instanceExtensionCount++] = (nint)surfaceExtensions[i];
                addedExtensions.Add(Util.GetString(surfaceExtensions[i]));
            }

            if (!addedExtensions.Contains(CommonStrings.VK_KHR_SURFACE_EXTENSION_NAME))
                instanceExtensions[instanceExtensionCount++] = (nint)CommonStrings.VK_KHR_SURFACE_EXTENSION_NAMEUtf8;
        }

        string[] requestedInstanceExtensions = options.InstanceExtensions ?? Array.Empty<string>();
        List<IntPtr> tempStrings = [];
        try
        {
            HashSet<string> enabled = [];
            for (int i = 0; i < instanceExtensionCount; i++)
                enabled.Add(Util.GetString((byte*)instanceExtensions[i]));

            foreach (string requiredExt in requestedInstanceExtensions)
            {
                if (!availableInstanceExtensions.Contains(requiredExt))
                    throw new RenderException($"The required instance extension was not available: {requiredExt}");
                if (!enabled.Add(requiredExt))
                    continue;

                IntPtr utf8Str = Marshal.StringToCoTaskMemUTF8(requiredExt);
                instanceExtensions[instanceExtensionCount++] = utf8Str;
                tempStrings.Add(utf8Str);
            }

            if (availableInstanceExtensions.Contains(CommonStrings.VK_EXT_DEBUG_UTILS_EXTENSION_NAME))
            {
                if (enabled.Add(CommonStrings.VK_EXT_DEBUG_UTILS_EXTENSION_NAME))
                    instanceExtensions[instanceExtensionCount++] = (nint)CommonStrings.VK_EXT_DEBUG_UTILS_EXTENSION_NAMEUtf8;
                _debugUtilsEnabled = true;
            }

            if (debug && availableInstanceLayers.Contains(CommonStrings.KhronosValidationLayerName))
            {
                _khronosValidationSupported = true;
                instanceLayers[instanceLayerCount++] = (nint)CommonStrings.KhronosValidationLayerNameUtf8;
            }

            instanceCI.EnabledExtensionCount = instanceExtensionCount;
            instanceCI.PpEnabledExtensionNames = (byte**)instanceExtensions;

            instanceCI.EnabledLayerCount = instanceLayerCount;
            if (instanceLayerCount > 0)
            {
                instanceCI.PpEnabledLayerNames = (byte**)instanceLayers;
            }

            Vk.CreateInstance(in instanceCI, null, out Instance).CheckResult();

            if (_debugUtilsEnabled)
            {
                Vk.TryGetInstanceExtension(Instance, out DebugUtils);
                if (debug)
                    EnableDebugCallback();
            }
        }
        finally
        {
            foreach (IntPtr tempStr in tempStrings)
            {
                Marshal.FreeCoTaskMem(tempStr);
            }
        }
    }

    /// <summary>
    /// Writes a diagnostic where it will be seen: the console for a terminal run, and the debugger's output for a
    /// start from an IDE, where a windowed process has no console attached and its stdout goes nowhere.
    /// </summary>
    private static void Log(string message) => Infinity.Graphite.GraphiteLog.Write(message);

    /// <summary>
    /// The Vulkan ICD manifests the loader is told about, and any variable that overrides them. A machine whose only
    /// device is a translation layer is one whose real driver is not registered, and this says which manifests are
    /// there instead of leaving the reason to a registry search.
    /// </summary>
    private static void LogInstalledDrivers()
    {
        foreach (string variable in new[] { "VK_DRIVER_FILES", "VK_ICD_FILENAMES", "VK_ADD_DRIVER_FILES" })
        {
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value)
                Log($"[Graphite] {variable}='{value}' overrides the Vulkan ICD registration.");
        }

        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            List<string> found = [];
            foreach (Microsoft.Win32.RegistryView view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
            {
                using Microsoft.Win32.RegistryKey baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, view);
                using Microsoft.Win32.RegistryKey? key = baseKey.OpenSubKey(@"SOFTWARE\Khronos\Vulkan\Drivers");
                if (key is null)
                    continue;

                string bits = view == Microsoft.Win32.RegistryView.Registry64 ? "64 bit" : "32 bit";
                foreach (string name in key.GetValueNames())
                    found.Add($"{name} ({bits})");
            }

            Log(found.Count == 0
                ? "[Graphite] No Vulkan ICD is registered under HKLM\\SOFTWARE\\Khronos\\Vulkan\\Drivers, so no GPU driver can be used."
                : $"[Graphite] Registered Vulkan ICDs: {string.Join("; ", found)}.");
        }
        catch (Exception e)
        {
            Log($"[Graphite] Could not read the Vulkan ICD registration: {e.Message}");
        }
    }

    private static unsafe string NameOf(in PhysicalDeviceProperties properties)
    {
        PhysicalDeviceProperties copy = properties;
        return Util.GetString(copy.DeviceName);
    }

    /// <summary>
    /// How good a device is for this engine, higher is better. A Vulkan-on-D3D12 translation layer ranks below
    /// everything: it reports the GPU it wraps, so it looks like the real thing, but it cannot create a swapchain
    /// for a window and fails with <c>VK_ERROR_INITIALIZATION_FAILED</c>. It is still used when it is all there is.
    /// </summary>
    private static int ScoreDevice(in PhysicalDeviceProperties properties, string name)
    {
        bool translated = properties.DeviceType == PhysicalDeviceType.VirtualGpu
            || name.Contains("Direct3D12", StringComparison.OrdinalIgnoreCase)
            || name.Contains("D3D12", StringComparison.OrdinalIgnoreCase);

        if (translated)
            return -1;

        return properties.DeviceType switch
        {
            PhysicalDeviceType.DiscreteGpu => 4,
            PhysicalDeviceType.IntegratedGpu => 3,
            PhysicalDeviceType.VirtualGpu => 2,
            PhysicalDeviceType.Cpu => 1,
            _ => 0
        };
    }

    private void CreatePhysicalDevice(Func<IntPtr, IntPtr>? pick)
    {
        uint deviceCount = 0;
        Vk.EnumeratePhysicalDevices(Instance, ref deviceCount, null);
        if (deviceCount == 0)
        {
            throw new InvalidOperationException("No physical devices exist.");
        }

        PhysicalDevice[] physicalDevices = new PhysicalDevice[deviceCount];
        fixed (PhysicalDevice* devicesPtr = physicalDevices)
        {
            Vk.EnumeratePhysicalDevices(Instance, ref deviceCount, devicesPtr);
        }
        PhysicalDevice = physicalDevices[0];
        int bestScore = int.MinValue;
        for (int i = 0; i < physicalDevices.Length; i++)
        {
            PhysicalDevice candidate = physicalDevices[i];
            Vk.GetPhysicalDeviceProperties(candidate, out PhysicalDeviceProperties candidateProps);
            string candidateName = NameOf(candidateProps);

            if (candidateProps.ApiVersion < new Version32(1, 2, 0))
            {
                Log($"[Graphite] Vulkan device {i}: '{candidateName}' skipped, Vulkan 1.2 is required.");
                continue;
            }

            int score = ScoreDevice(candidateProps, candidateName);
            Log($"[Graphite] Vulkan device {i}: '{candidateName}' ({candidateProps.DeviceType}), rank {score}.");
            if (score > bestScore)
            {
                bestScore = score;
                PhysicalDevice = candidate;
            }
        }

        if (pick != null)
        {
            IntPtr picked = pick(Instance.Handle);
            if (Array.FindIndex(physicalDevices, d => d.Handle == picked) < 0)
                throw new RenderException("VulkanDeviceOptions.PickPhysicalDevice returned a handle that is not a physical device of this instance.");
            PhysicalDevice = new PhysicalDevice(picked);
        }

        // PROWL_VK_DEVICE picks a device by index or by part of its name. The ranking above prefers a discrete GPU,
        // but a machine can still have two devices where only one can hold a swapchain, and a remote or virtual
        // session can leave the visible one without memory to spare.
        string? requested = Environment.GetEnvironmentVariable("PROWL_VK_DEVICE");
        if (!string.IsNullOrWhiteSpace(requested))
        {
            if (int.TryParse(requested, out int requestedIndex))
            {
                if (requestedIndex < 0 || requestedIndex >= physicalDevices.Length)
                    throw new RenderException($"PROWL_VK_DEVICE={requestedIndex} is out of range; {physicalDevices.Length} devices exist.");

                PhysicalDevice = physicalDevices[requestedIndex];
            }
            else
            {
                int match = -1;
                int shortest = int.MaxValue;
                for (int i = 0; i < physicalDevices.Length; i++)
                {
                    Vk.GetPhysicalDeviceProperties(physicalDevices[i], out PhysicalDeviceProperties candidate);
                    string candidateName = NameOf(candidate);

                    if (candidateName.Equals(requested, StringComparison.OrdinalIgnoreCase))
                    {
                        match = i;
                        break;
                    }

                    // A translation layer carries the wrapped GPU's name inside its own, so the plainest match is the
                    // real device: 'NVIDIA' picks 'NVIDIA GeForce RTX 2060' over 'Microsoft Direct3D12 (NVIDIA ...)'.
                    if (candidateName.Contains(requested, StringComparison.OrdinalIgnoreCase) && candidateName.Length < shortest)
                    {
                        shortest = candidateName.Length;
                        match = i;
                    }
                }

                if (match < 0)
                    throw new RenderException($"PROWL_VK_DEVICE='{requested}' matched none of the {physicalDevices.Length} devices.");

                PhysicalDevice = physicalDevices[match];
            }
        }

        Vk.GetPhysicalDeviceProperties(PhysicalDevice, out _physicalDeviceProperties);
        fixed (byte* utf8NamePtr = _physicalDeviceProperties.DeviceName)
        {
            _deviceName = Util.GetString(utf8NamePtr);
        }

        // Named on every start: the device that was picked and what it has to spare is the first thing to know when a
        // swapchain or a texture fails to allocate.
        Vk.GetPhysicalDeviceMemoryProperties(PhysicalDevice, out PhysicalDeviceMemoryProperties memoryProperties);
        ulong deviceLocal = 0;
        for (int i = 0; i < memoryProperties.MemoryHeapCount; i++)
            if ((memoryProperties.MemoryHeaps[i].Flags & MemoryHeapFlags.DeviceLocalBit) != 0)
                deviceLocal += memoryProperties.MemoryHeaps[i].Size;

        Log($"[Graphite] Vulkan device: '{_deviceName}' ({_physicalDeviceProperties.DeviceType}), "
            + $"{deviceLocal / (1024 * 1024)} MB device local memory, {physicalDevices.Length} device(s) present.");

        LogInstalledDrivers();

        if (ScoreDevice(_physicalDeviceProperties, _deviceName) < 0)
        {
            Log("[Graphite] WARNING: that device is a Vulkan-on-D3D12 translation layer, not a Vulkan driver. "
                + "It cannot create a swapchain for a window, so the engine will fail to open one. Install or repair the GPU "
                + "vendor's Vulkan driver, remove the 'OpenCL, OpenGL, and Vulkan Compatibility Pack' if it is installed, and "
                + "check that HKLM\\SOFTWARE\\Khronos\\Vulkan\\Drivers lists the vendor's .json. "
                + "PROWL_VK_DEVICE=<index> selects another device from the list above.");
        }

        uint deviceApiVersion = _physicalDeviceProperties.ApiVersion;
        if (deviceApiVersion < new Version32(1, 2, 0))
        {
            throw new RenderException(
                $"Vulkan 1.2 is required, but '{_deviceName}' only supports {deviceApiVersion >> 22}.{(deviceApiVersion >> 12) & 0x3FF}.");
        }

        _vendorName = "id:" + _physicalDeviceProperties.VendorID.ToString("x8");
        _apiVersion = GraphicsApiVersion.Unknown;
        DriverInfo = "version:" + _physicalDeviceProperties.DriverVersion.ToString("x8");

        Vk.GetPhysicalDeviceFeatures(PhysicalDevice, out PhysicalDeviceFeatures supported);
        _physicalDeviceFeatures = new PhysicalDeviceFeatures
        {
            GeometryShader = supported.GeometryShader,
            TessellationShader = supported.TessellationShader,
            DrawIndirectFirstInstance = supported.DrawIndirectFirstInstance,
            MultiDrawIndirect = supported.MultiDrawIndirect,
            ShaderSampledImageArrayDynamicIndexing = supported.ShaderSampledImageArrayDynamicIndexing,
            ShaderStorageBufferArrayDynamicIndexing = supported.ShaderStorageBufferArrayDynamicIndexing,
            SamplerAnisotropy = supported.SamplerAnisotropy,
            DepthClamp = supported.DepthClamp,
            DepthBiasClamp = supported.DepthBiasClamp,
            IndependentBlend = supported.IndependentBlend,
            ShaderFloat64 = supported.ShaderFloat64,
            PipelineStatisticsQuery = supported.PipelineStatisticsQuery,
            TextureCompressionBC = supported.TextureCompressionBC,
            TextureCompressionEtc2 = supported.TextureCompressionEtc2,
            TextureCompressionAstcLdr = supported.TextureCompressionAstcLdr,
            ImageCubeArray = supported.ImageCubeArray,
            ShaderStorageImageWriteWithoutFormat = supported.ShaderStorageImageWriteWithoutFormat,
            ShaderStorageImageReadWithoutFormat = supported.ShaderStorageImageReadWithoutFormat,
            FragmentStoresAndAtomics = supported.FragmentStoresAndAtomics
        };

        Vk.GetPhysicalDeviceMemoryProperties(PhysicalDevice, out PhysicalDeviceMemProperties);
    }

    private void CreateLogicalDevice(SurfaceKHR surface, VulkanDeviceOptions options)
    {
        GetQueueFamilyIndices(surface);

        HashSet<uint> familyIndices = [GraphicsQueueIndex, PresentQueueIndex];
        DeviceQueueCreateInfo* queueCreateInfos = stackalloc DeviceQueueCreateInfo[familyIndices.Count];
        uint queueCreateInfosCount = (uint)familyIndices.Count;

        int i = 0;
        foreach (uint index in familyIndices)
        {
            DeviceQueueCreateInfo queueCreateInfo = new(sType: StructureType.DeviceQueueCreateInfo);
            queueCreateInfo.QueueFamilyIndex = index;
            queueCreateInfo.QueueCount = 1;
            float priority = 1f;
            queueCreateInfo.PQueuePriorities = &priority;
            queueCreateInfos[i] = queueCreateInfo;
            i += 1;
        }

        PhysicalDeviceFeatures deviceFeatures = _physicalDeviceFeatures;

        ExtensionProperties[] props = GetDeviceExtensionProperties();

        HashSet<string> requiredInstanceExtensions = new(options.DeviceExtensions ?? Array.Empty<string>());

        bool pipelineStatistics = false;
        IntPtr[] activeExtensions = new IntPtr[props.Length];
        uint activeExtensionCount = 0;

        fixed (ExtensionProperties* properties = props)
        {
            for (int property = 0; property < props.Length; property++)
            {
                string extensionName = Util.GetString(properties[property].ExtensionName);
                if (extensionName == "VK_KHR_swapchain")
                {
                    if (!_surfaceExtensionEnabled)
                        continue;

                    activeExtensions[activeExtensionCount++] = (IntPtr)properties[property].ExtensionName;
                    requiredInstanceExtensions.Remove(extensionName);
                }
                else if (extensionName == "VK_KHR_pipeline_executable_properties" && Environment.GetEnvironmentVariable("GRAPHITE_SHADER_STATS") == "1")
                {
                    activeExtensions[activeExtensionCount++] = (IntPtr)properties[property].ExtensionName;
                    pipelineStatistics = true;
                }
                else if (extensionName == "VK_EXT_memory_budget")
                {
                    activeExtensions[activeExtensionCount++] = (IntPtr)properties[property].ExtensionName;
                    requiredInstanceExtensions.Remove(extensionName);
                    _memoryBudgetSupported = true;
                }
                else if (extensionName == CommonStrings.VK_KHR_portability_subset)
                {
                    activeExtensions[activeExtensionCount++] = (IntPtr)properties[property].ExtensionName;
                    requiredInstanceExtensions.Remove(extensionName);
                }
                else if (requiredInstanceExtensions.Remove(extensionName))
                {
                    activeExtensions[activeExtensionCount++] = (IntPtr)properties[property].ExtensionName;
                }
            }
        }

        if (requiredInstanceExtensions.Count != 0)
        {
            string missingList = string.Join(", ", requiredInstanceExtensions);
            throw new RenderException(
                $"The following Vulkan device extensions were not available: {missingList}");
        }

        PhysicalDeviceVulkan11Features supported11 = new(sType: StructureType.PhysicalDeviceVulkan11Features);
        PhysicalDeviceVulkan12Features supported12 = new(sType: StructureType.PhysicalDeviceVulkan12Features, pNext: &supported11);
        PhysicalDeviceFeatures2 supportedFeatures = new(sType: StructureType.PhysicalDeviceFeatures2, pNext: &supported12);
        Vk.GetPhysicalDeviceFeatures2(PhysicalDevice, &supportedFeatures);
        if (!supported12.TimelineSemaphore)
            throw new RenderException($"The Vulkan device '{_deviceName}' does not support timeline semaphores.");
        if (!supported11.ShaderDrawParameters)
            throw new RenderException($"The Vulkan device '{_deviceName}' does not support shaderDrawParameters, which shaders need for gl_BaseInstance.");

        // Descriptor tables need every one of these. Storage images in a table update after bind only where supported.
        bool descriptorIndexing = _physicalDeviceFeatures.ShaderSampledImageArrayDynamicIndexing
            && _physicalDeviceFeatures.ShaderStorageBufferArrayDynamicIndexing
            && supported12.DescriptorBindingPartiallyBound
            && supported12.DescriptorBindingUpdateUnusedWhilePending
            && supported12.DescriptorBindingSampledImageUpdateAfterBind
            && supported12.DescriptorBindingStorageBufferUpdateAfterBind
            && supported12.ShaderSampledImageArrayNonUniformIndexing
            && supported12.ShaderStorageBufferArrayNonUniformIndexing;

        PhysicalDeviceVulkan12Features vulkan12Features = new(sType: StructureType.PhysicalDeviceVulkan12Features)
        {
            TimelineSemaphore = true,
            DrawIndirectCount = supported12.DrawIndirectCount,
            SamplerFilterMinmax = supported12.SamplerFilterMinmax,
            ShaderOutputViewportIndex = supported12.ShaderOutputViewportIndex,
            ShaderOutputLayer = supported12.ShaderOutputLayer,
            RuntimeDescriptorArray = descriptorIndexing && supported12.RuntimeDescriptorArray,
            DescriptorBindingPartiallyBound = descriptorIndexing,
            DescriptorBindingSampledImageUpdateAfterBind = descriptorIndexing,
            DescriptorBindingStorageImageUpdateAfterBind = descriptorIndexing && supported12.DescriptorBindingStorageImageUpdateAfterBind,
            DescriptorBindingStorageBufferUpdateAfterBind = descriptorIndexing,
            DescriptorBindingUpdateUnusedWhilePending = descriptorIndexing,
            ShaderSampledImageArrayNonUniformIndexing = descriptorIndexing,
            ShaderStorageBufferArrayNonUniformIndexing = descriptorIndexing,
        };
        PhysicalDeviceVulkan11Features vulkan11Features = new(sType: StructureType.PhysicalDeviceVulkan11Features, pNext: &vulkan12Features, shaderDrawParameters: true)
        {
            Multiview = supported11.Multiview,
        };

        PhysicalDevicePipelineExecutablePropertiesFeaturesKHR statisticsFeatures = new(sType: StructureType.PhysicalDevicePipelineExecutablePropertiesFeaturesKhr) { PipelineExecutableInfo = true };
        if (pipelineStatistics)
            vulkan12Features.PNext = &statisticsFeatures;

        DeviceCreateInfo deviceCreateInfo = new(sType: StructureType.DeviceCreateInfo, pNext: &vulkan11Features);
        deviceCreateInfo.QueueCreateInfoCount = queueCreateInfosCount;
        deviceCreateInfo.PQueueCreateInfos = queueCreateInfos;

        deviceCreateInfo.PEnabledFeatures = &deviceFeatures;

        _enabledVulkan11Features = vulkan11Features with { PNext = null };
        _enabledVulkan12Features = vulkan12Features with { PNext = null };

        IntPtr* layerNames = stackalloc IntPtr[1];
        uint layerNameCount = 0;
        if (_khronosValidationSupported)
        {
            layerNames[layerNameCount++] = (nint)CommonStrings.KhronosValidationLayerNameUtf8;
        }
        deviceCreateInfo.EnabledLayerCount = layerNameCount;
        deviceCreateInfo.PpEnabledLayerNames = (byte**)layerNames;

        fixed (IntPtr* activeExtensionsPtr = activeExtensions)
        {
            deviceCreateInfo.EnabledExtensionCount = activeExtensionCount;
            deviceCreateInfo.PpEnabledExtensionNames = (byte**)activeExtensionsPtr;

            Vk.CreateDevice(PhysicalDevice, in deviceCreateInfo, null, out Device).CheckResult();
        }

        Vk.GetDeviceQueue(Device, GraphicsQueueIndex, 0, out GraphicsQueue);

        CreateTimelineSemaphore();

        Vk.TryGetInstanceExtension(Instance, out KhrSurface);
        Vk.TryGetDeviceExtension(Instance, Device, out KhrSwapchain);
        if (pipelineStatistics && Vk.TryGetDeviceExtension(Instance, Device, out KhrPipelineExecutableProperties statistics))
            PipelineStatistics = statistics;

        PhysicalDeviceVulkan12Properties driverProps = new(sType: StructureType.PhysicalDeviceVulkan12Properties);
        PhysicalDeviceProperties2 deviceProps = new(sType: StructureType.PhysicalDeviceProperties2, pNext: &driverProps);
        Vk.GetPhysicalDeviceProperties2(PhysicalDevice, &deviceProps);
        _vulkan12Properties = driverProps with { PNext = null };

        ConformanceVersion conforming = driverProps.ConformanceVersion;
        _apiVersion = new GraphicsApiVersion(conforming.Major, conforming.Minor, conforming.Subminor, conforming.Patch);
        DriverName = Marshal.PtrToStringUTF8((nint)driverProps.DriverName) ?? string.Empty;
        DriverInfo = Marshal.PtrToStringUTF8((nint)driverProps.DriverInfo) ?? string.Empty;
    }

    private void GetQueueFamilyIndices(SurfaceKHR surface)
    {
        uint queueFamilyCount = 0;
        Vk.GetPhysicalDeviceQueueFamilyProperties(PhysicalDevice, ref queueFamilyCount, null);
        QueueFamilyProperties[] qfp = new QueueFamilyProperties[queueFamilyCount];
        fixed (QueueFamilyProperties* qfpPtr = qfp)
        {
            Vk.GetPhysicalDeviceQueueFamilyProperties(PhysicalDevice, ref queueFamilyCount, qfpPtr);
        }

        bool[] presents = new bool[qfp.Length];
        if (surface.Handle != 0 && Vk.TryGetInstanceExtension(Instance, out KhrSurface khrSurface))
        {
            for (uint idx = 0; idx < qfp.Length; idx++)
            {
                khrSurface.GetPhysicalDeviceSurfaceSupport(PhysicalDevice, idx, surface, out Bool32 presentSupported);
                presents[idx] = presentSupported;
            }
        }

        QueueFlags[] flags = Array.ConvertAll(qfp, family => family.QueueFlags);
        (int graphics, int present) = ChooseQueueFamilies(flags, presents, surface.Handle != 0);
        if (graphics < 0)
            throw new RenderException($"The Vulkan device '{_deviceName}' has no queue family that does both graphics and compute.");
        if (present < 0)
            throw new RenderException($"The Vulkan device '{_deviceName}' has no queue family that can present to the surface.");

        GraphicsQueueIndex = (uint)graphics;
        PresentQueueIndex = (uint)present;
        _timestampValidBits = qfp[graphics].TimestampValidBits;
    }

    /// <summary>
    /// The graphics and compute family, preferring one that also presents so no image moves between queues, and the
    /// family presenting. Without a surface the graphics family stands in for present. -1 when none fits.
    /// </summary>
    internal static (int Graphics, int Present) ChooseQueueFamilies(ReadOnlySpan<QueueFlags> families, ReadOnlySpan<bool> presents, bool needsPresent)
    {
        const QueueFlags GraphicsAndCompute = QueueFlags.GraphicsBit | QueueFlags.ComputeBit;
        int graphics = -1, present = -1;
        for (int i = 0; i < families.Length; i++)
        {
            if ((families[i] & GraphicsAndCompute) != GraphicsAndCompute)
                continue;
            if (!needsPresent || presents[i])
                return (i, i);
            if (graphics < 0)
                graphics = i;
        }
        for (int i = 0; i < presents.Length && present < 0; i++)
        {
            if (presents[i])
                present = i;
        }
        return (graphics, present);
    }
}
