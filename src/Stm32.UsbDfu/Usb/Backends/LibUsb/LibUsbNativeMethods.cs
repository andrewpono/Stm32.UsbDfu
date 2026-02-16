using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Anp.Stm32.UsbDfu.Usb.Backends.LibUsb
{
    /// <summary>
    /// Minimal libusb-1.0 P/Invoke shim with runtime library-name probing.
    ///
    /// Distros differ in what SONAME is available to dlopen():
    ///  - libusb-1.0.so.0   (most common runtime)
    ///  - libusb-1.0.so     (often only present with -dev package)
    ///  - libusb-1.0        (sometimes works due to runtime mapping/search rules)
    ///
    /// This implementation probes once, then dispatches to the chosen import set.
    /// </summary>
    internal static class LibUsbNativeMethods
    {
        // libusb_error values are negative. Success is 0.
        internal const int LIBUSB_SUCCESS = 0;

        private static readonly object Gate = new object();

        // 0 = not attempted, 1 = bound, -1 = failed
        private static int bindState;
        private static LibImpl impl = LibImpl.None;
        private static string loadedLibraryName;
        private static string bindError;

        /// <summary>
        /// Returns the library name that was successfully bound (if any).
        /// Empty if never used/bound.
        /// </summary>
        internal static string LoadedLibraryName
        {
            get
            {
                EnsureBound();
                return loadedLibraryName ?? string.Empty;
            }
        }

        private enum LibImpl
        {
            None = 0,

            LinuxSo0,
            LinuxSo,
            Generic,

            // Optional: keeps it future-proof if backend ran elsewhere.
            WindowsDll,
            OsxDylib,
            OsxDylibVersioned
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct libusb_device_descriptor
        {
            public byte bLength;
            public byte bDescriptorType;
            public ushort bcdUSB;
            public byte bDeviceClass;
            public byte bDeviceSubClass;
            public byte bDeviceProtocol;
            public byte bMaxPacketSize0;
            public ushort idVendor;
            public ushort idProduct;
            public ushort bcdDevice;
            public byte iManufacturer;
            public byte iProduct;
            public byte iSerialNumber;
            public byte bNumConfigurations;
        }

        private static void EnsureBound()
        {
            if (bindState == 1)
                return;

            if (bindState == -1)
                throw new DllNotFoundException(bindError ?? "Unable to load libusb-1.0.");

            lock (Gate)
            {
                if (bindState == 1)
                    return;

                if (bindState == -1)
                    throw new DllNotFoundException(bindError ?? "Unable to load libusb-1.0.");

                var tried = new List<string>();

                foreach (var candidate in GetProbeOrder())
                {
                    try
                    {
                        IntPtr ctx;
                        int rc;

                        switch (candidate)
                        {
                            case LibImpl.LinuxSo0:
                                tried.Add(ApiLinuxSo0.LibraryName);
                                rc = ApiLinuxSo0.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiLinuxSo0.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiLinuxSo0.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            case LibImpl.LinuxSo:
                                tried.Add(ApiLinuxSo.LibraryName);
                                rc = ApiLinuxSo.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiLinuxSo.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiLinuxSo.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            case LibImpl.Generic:
                                tried.Add(ApiGeneric.LibraryName);
                                rc = ApiGeneric.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiGeneric.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiGeneric.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            case LibImpl.WindowsDll:
                                tried.Add(ApiWindows.LibraryName);
                                rc = ApiWindows.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiWindows.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiWindows.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            case LibImpl.OsxDylibVersioned:
                                tried.Add(ApiOsxVersioned.LibraryName);
                                rc = ApiOsxVersioned.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiOsxVersioned.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiOsxVersioned.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            case LibImpl.OsxDylib:
                                tried.Add(ApiOsx.LibraryName);
                                rc = ApiOsx.libusb_init(out ctx);
                                if (rc == LIBUSB_SUCCESS && ctx != IntPtr.Zero)
                                {
                                    ApiOsx.libusb_exit(ctx);

                                    impl = candidate;
                                    loadedLibraryName = ApiOsx.LibraryName;
                                    bindState = 1;
                                    return;
                                }
                                continue;

                            default:
                                continue;
                        }
                    }
                    catch (DllNotFoundException)
                    {
                        // Not installed / not in loader path under this name.
                    }
                    catch (EntryPointNotFoundException)
                    {
                        // Library loaded, but missing expected symbols (wrong lib or incompatible version).
                    }
                }

                bindState = -1;
                bindError = "Unable to load libusb-1.0. Tried: " + string.Join(", ", tried.ToArray());
                throw new DllNotFoundException(bindError);
            }
        }

        private static IEnumerable<LibImpl> GetProbeOrder()
        {
            // Keep the common Linux runtime SONAME first.
            yield return LibImpl.LinuxSo0;
            yield return LibImpl.LinuxSo;
            yield return LibImpl.Generic;

            // Optional extras (harmless on Linux; will just throw DllNotFound and be ignored).
            yield return LibImpl.OsxDylibVersioned;
            yield return LibImpl.OsxDylib;
            yield return LibImpl.WindowsDll;
        }

        // ---------------------------------------------------------------------
        // Public surface -> dispatch to chosen API
        // ---------------------------------------------------------------------

        [DllImport(ApiLinuxSo0.LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int _dummy_pinvoke_signature(); // prevents some analyzers from complaining about unused imports

        internal static int libusb_init(out IntPtr ctx)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_init(out ctx);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_init(out ctx);
                case LibImpl.Generic: return ApiGeneric.libusb_init(out ctx);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_init(out ctx);
                case LibImpl.OsxDylib: return ApiOsx.libusb_init(out ctx);
                case LibImpl.WindowsDll: return ApiWindows.libusb_init(out ctx);
                default:
                    ctx = IntPtr.Zero;
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static void libusb_exit(IntPtr ctx)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: ApiLinuxSo0.libusb_exit(ctx); return;
                case LibImpl.LinuxSo: ApiLinuxSo.libusb_exit(ctx); return;
                case LibImpl.Generic: ApiGeneric.libusb_exit(ctx); return;
                case LibImpl.OsxDylibVersioned: ApiOsxVersioned.libusb_exit(ctx); return;
                case LibImpl.OsxDylib: ApiOsx.libusb_exit(ctx); return;
                case LibImpl.WindowsDll: ApiWindows.libusb_exit(ctx); return;
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_get_device_list(ctx, out list);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_get_device_list(ctx, out list);
                case LibImpl.Generic: return ApiGeneric.libusb_get_device_list(ctx, out list);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_get_device_list(ctx, out list);
                case LibImpl.OsxDylib: return ApiOsx.libusb_get_device_list(ctx, out list);
                case LibImpl.WindowsDll: return ApiWindows.libusb_get_device_list(ctx, out list);
                default:
                    list = IntPtr.Zero;
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static void libusb_free_device_list(IntPtr list, int unref_devices)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: ApiLinuxSo0.libusb_free_device_list(list, unref_devices); return;
                case LibImpl.LinuxSo: ApiLinuxSo.libusb_free_device_list(list, unref_devices); return;
                case LibImpl.Generic: ApiGeneric.libusb_free_device_list(list, unref_devices); return;
                case LibImpl.OsxDylibVersioned: ApiOsxVersioned.libusb_free_device_list(list, unref_devices); return;
                case LibImpl.OsxDylib: ApiOsx.libusb_free_device_list(list, unref_devices); return;
                case LibImpl.WindowsDll: ApiWindows.libusb_free_device_list(list, unref_devices); return;
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static byte libusb_get_bus_number(IntPtr device)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_get_bus_number(device);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_get_bus_number(device);
                case LibImpl.Generic: return ApiGeneric.libusb_get_bus_number(device);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_get_bus_number(device);
                case LibImpl.OsxDylib: return ApiOsx.libusb_get_bus_number(device);
                case LibImpl.WindowsDll: return ApiWindows.libusb_get_bus_number(device);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static byte libusb_get_device_address(IntPtr device)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_get_device_address(device);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_get_device_address(device);
                case LibImpl.Generic: return ApiGeneric.libusb_get_device_address(device);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_get_device_address(device);
                case LibImpl.OsxDylib: return ApiOsx.libusb_get_device_address(device);
                case LibImpl.WindowsDll: return ApiWindows.libusb_get_device_address(device);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_get_device_descriptor(device, out desc);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_get_device_descriptor(device, out desc);
                case LibImpl.Generic: return ApiGeneric.libusb_get_device_descriptor(device, out desc);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_get_device_descriptor(device, out desc);
                case LibImpl.OsxDylib: return ApiOsx.libusb_get_device_descriptor(device, out desc);
                case LibImpl.WindowsDll: return ApiWindows.libusb_get_device_descriptor(device, out desc);
                default:
                    desc = default;
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_open(IntPtr device, out IntPtr handle)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_open(device, out handle);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_open(device, out handle);
                case LibImpl.Generic: return ApiGeneric.libusb_open(device, out handle);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_open(device, out handle);
                case LibImpl.OsxDylib: return ApiOsx.libusb_open(device, out handle);
                case LibImpl.WindowsDll: return ApiWindows.libusb_open(device, out handle);
                default:
                    handle = IntPtr.Zero;
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static void libusb_close(IntPtr handle)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: ApiLinuxSo0.libusb_close(handle); return;
                case LibImpl.LinuxSo: ApiLinuxSo.libusb_close(handle); return;
                case LibImpl.Generic: ApiGeneric.libusb_close(handle); return;
                case LibImpl.OsxDylibVersioned: ApiOsxVersioned.libusb_close(handle); return;
                case LibImpl.OsxDylib: ApiOsx.libusb_close(handle); return;
                case LibImpl.WindowsDll: ApiWindows.libusb_close(handle); return;
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_claim_interface(IntPtr handle, int interface_number)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_claim_interface(handle, interface_number);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_claim_interface(handle, interface_number);
                case LibImpl.Generic: return ApiGeneric.libusb_claim_interface(handle, interface_number);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_claim_interface(handle, interface_number);
                case LibImpl.OsxDylib: return ApiOsx.libusb_claim_interface(handle, interface_number);
                case LibImpl.WindowsDll: return ApiWindows.libusb_claim_interface(handle, interface_number);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_release_interface(IntPtr handle, int interface_number)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_release_interface(handle, interface_number);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_release_interface(handle, interface_number);
                case LibImpl.Generic: return ApiGeneric.libusb_release_interface(handle, interface_number);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_release_interface(handle, interface_number);
                case LibImpl.OsxDylib: return ApiOsx.libusb_release_interface(handle, interface_number);
                case LibImpl.WindowsDll: return ApiWindows.libusb_release_interface(handle, interface_number);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0: return ApiLinuxSo0.libusb_set_auto_detach_kernel_driver(handle, enable);
                case LibImpl.LinuxSo: return ApiLinuxSo.libusb_set_auto_detach_kernel_driver(handle, enable);
                case LibImpl.Generic: return ApiGeneric.libusb_set_auto_detach_kernel_driver(handle, enable);
                case LibImpl.OsxDylibVersioned: return ApiOsxVersioned.libusb_set_auto_detach_kernel_driver(handle, enable);
                case LibImpl.OsxDylib: return ApiOsx.libusb_set_auto_detach_kernel_driver(handle, enable);
                case LibImpl.WindowsDll: return ApiWindows.libusb_set_auto_detach_kernel_driver(handle, enable);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static int libusb_control_transfer(
            IntPtr dev_handle,
            byte bmRequestType,
            byte bRequest,
            ushort wValue,
            ushort wIndex,
            byte[] data,
            ushort wLength,
            uint timeout)
        {
            EnsureBound();
            switch (impl)
            {
                case LibImpl.LinuxSo0:
                    return ApiLinuxSo0.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                case LibImpl.LinuxSo:
                    return ApiLinuxSo.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                case LibImpl.Generic:
                    return ApiGeneric.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                case LibImpl.OsxDylibVersioned:
                    return ApiOsxVersioned.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                case LibImpl.OsxDylib:
                    return ApiOsx.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                case LibImpl.WindowsDll:
                    return ApiWindows.libusb_control_transfer(dev_handle, bmRequestType, bRequest, wValue, wIndex, data, wLength, timeout);
                default:
                    throw new DllNotFoundException("libusb-1.0 is not bound.");
            }
        }

        internal static IntPtr ReadDevicePtr(IntPtr deviceList, long index)
        {
            // libusb_get_device_list returns an array of IntPtr. Bounds are provided by the count.
            int offset = checked((int)(index * IntPtr.Size));
            return Marshal.ReadIntPtr(deviceList, offset);
        }

        // ---------------------------------------------------------------------
        // Import sets (same signatures, different library names)
        // ---------------------------------------------------------------------

        private static class ApiLinuxSo0
        {
            internal const string LibName = "libusb-1.0.so.0";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }

        private static class ApiLinuxSo
        {
            internal const string LibName = "libusb-1.0.so";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }

        private static class ApiGeneric
        {
            internal const string LibName = "libusb-1.0";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }

        // Optional import sets (don t affect Linux; safe to keep for future portability):

        private static class ApiWindows
        {
            internal const string LibName = "libusb-1.0.dll";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }

        private static class ApiOsx
        {
            internal const string LibName = "libusb-1.0.dylib";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }

        private static class ApiOsxVersioned
        {
            internal const string LibName = "libusb-1.0.0.dylib";
            internal const string LibraryName = LibName;

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_init(out IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_exit(IntPtr ctx);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr libusb_get_device_list(IntPtr ctx, out IntPtr list);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_free_device_list(IntPtr list, int unref_devices);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_bus_number(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern byte libusb_get_device_address(IntPtr device);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_get_device_descriptor(IntPtr device, out libusb_device_descriptor desc);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_open(IntPtr device, out IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void libusb_close(IntPtr handle);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_claim_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_release_interface(IntPtr handle, int interface_number);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);

            [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int libusb_control_transfer(
                IntPtr dev_handle,
                byte bmRequestType,
                byte bRequest,
                ushort wValue,
                ushort wIndex,
                [In, Out] byte[] data,
                ushort wLength,
                uint timeout);
        }
    }
}

