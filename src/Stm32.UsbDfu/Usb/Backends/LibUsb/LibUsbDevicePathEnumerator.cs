using System;
using System.Collections.Generic;


namespace Anp.Stm32.UsbDfu.Usb.Backends.LibUsb
{
    /// <summary>
    /// Enumerates USB devices using libusb-1.0 and returns device-path tokens 
    /// usable by <see cref="LibUsbTransport"/>.
    /// </summary>
    internal static class LibUsbDevicePathEnumerator
    {
        internal static IReadOnlyList<string> EnumerateDevicePaths(ushort? vendorId, ushort? productId)
        {
            var results = new List<string>();

            IntPtr ctx = IntPtr.Zero;
            IntPtr list = IntPtr.Zero;

            try
            {
                int rc = LibUsbNativeMethods.libusb_init(out ctx);
                if (rc != LibUsbNativeMethods.LIBUSB_SUCCESS || ctx == IntPtr.Zero)
                    return results;

                long count = LibUsbNativeMethods.libusb_get_device_list(ctx, out list).ToInt64();
                if (count < 0 || list == IntPtr.Zero)
                    return results;

                for (long i = 0; i < count; i++)
                {
                    IntPtr dev = LibUsbNativeMethods.ReadDevicePtr(list, i);
                    if (dev == IntPtr.Zero)
                        continue;

                    if (LibUsbNativeMethods.libusb_get_device_descriptor(
                        dev, out LibUsbNativeMethods.libusb_device_descriptor desc) != LibUsbNativeMethods.LIBUSB_SUCCESS)
                        continue;

                    ushort vid = desc.idVendor;
                    ushort pid = desc.idProduct;

                    if (vendorId.HasValue && vid != vendorId.Value)
                        continue;
                    if (productId.HasValue && pid != productId.Value)
                        continue;

                    byte bus = LibUsbNativeMethods.libusb_get_bus_number(dev);
                    byte addr = LibUsbNativeMethods.libusb_get_device_address(dev);

                    results.Add(LibUsbDevicePath.Format(bus, addr, vid, pid));
                }

                return results;
            }
            catch (DllNotFoundException)
            {
                // libusb is not installed or not found in the dynamic linker search path.
                //Debug.WriteLine($"libusb not found: {ex.Message}. Install libusb-1.0 package.");
                return results;
            }
            catch (EntryPointNotFoundException)
            {
                // libusb library found, but expected functions are missing.
                return results;
            }
            finally
            {
                if (list != IntPtr.Zero)
                {
                    try { LibUsbNativeMethods.libusb_free_device_list(list, 1); } catch { /* best-effort */ }
                }

                if (ctx != IntPtr.Zero)
                {
                    try { LibUsbNativeMethods.libusb_exit(ctx); } catch { /* best-effort */ }
                }
            }
        }
    }
}

