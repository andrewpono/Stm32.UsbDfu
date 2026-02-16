using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Dfu;
using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Exceptions;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using Anp.Stm32.UsbDfu.Usb.Transport;
using Anp.Stm32.UsbDfu.Usb.Transport.Common;
using System;


namespace Anp.Stm32.UsbDfu.Usb.Backends.LibUsb
{
    /// <summary>
    /// libusb-1.0 based transport for non-Windows platforms (Linux via Mono).
    /// </summary>
    internal sealed class LibUsbTransport : IUsbTransport
    {
        private readonly string devicePath;

        private IntPtr ctx = IntPtr.Zero;
        private IntPtr handle = IntPtr.Zero;
        private int claimedInterface = -1;

        // Default language id (US English). Updated when string descriptor 0 is read.
        private ushort langId = DescriptorConstants.DefaultLanguageId;

        // DFU requests are class/interface recipient. Most STM32 DFU firmwares use interface 0.
        private const int defaultInterfaceNumber = DfuConstants.DefaultInterfaceNumber;

        // https://libusb.sourceforge.io/api-1.0/group__libusb__asyncio.html
        private const int maxControlTransferSize = 4096;

        // Current timeout - changed only when needed
        private uint currentTimeoutMs;

        internal LibUsbTransport(string devicePath)
        {
            this.devicePath = devicePath ?? throw new ArgumentNullException(nameof(devicePath));
            currentTimeoutMs = (uint)DefaultTransferTimeoutMs;
        }

        public bool IsOpen => handle != IntPtr.Zero;

        // LibUsb default timeout for control transfers is not defined, every call site uses its own.
        // Use 5000 ms as a reasonable default to match WinUSB behaviour.
        public int DefaultTransferTimeoutMs => 5000;

        public void Open()
        {
            if (IsOpen)
                return;

            try
            {
                if (!LibUsbDevicePath.TryParseBusAddress(devicePath, out byte bus, out byte addr))
                    throw Fail("Open(ParsePath)", "Invalid libusb device path format.");

                int rc = LibUsbNativeMethods.libusb_init(out ctx);
                if (rc != LibUsbNativeMethods.LIBUSB_SUCCESS || ctx == IntPtr.Zero)
                    throw Fail("Open(libusb_init)", "libusb_init failed.", null, rc);

                IntPtr list = IntPtr.Zero;
                try
                {
                    long count = LibUsbNativeMethods.libusb_get_device_list(ctx, out list).ToInt64();
                    if (count < 0)
                        throw Fail("Open(libusb_get_device_list)", "libusb_get_device_list failed.", null, (int)count);

                    IntPtr foundDev = IntPtr.Zero;

                    for (long i = 0; i < count; i++)
                    {
                        IntPtr dev = LibUsbNativeMethods.ReadDevicePtr(list, i);
                        if (dev == IntPtr.Zero)
                            continue;

                        byte b = LibUsbNativeMethods.libusb_get_bus_number(dev);
                        byte a = LibUsbNativeMethods.libusb_get_device_address(dev);

                        if (b == bus && a == addr)
                        {
                            foundDev = dev;
                            break;
                        }
                    }

                    if (foundDev == IntPtr.Zero)
                        throw Fail("Open(FindDevice)", $"USB device not found (bus={bus}, addr={addr}).");

                    rc = LibUsbNativeMethods.libusb_open(foundDev, out handle);
                    if (rc != LibUsbNativeMethods.LIBUSB_SUCCESS || handle == IntPtr.Zero)
                        throw Fail("Open(libusb_open)", "libusb_open failed.", null, rc);

                    try { LibUsbNativeMethods.libusb_set_auto_detach_kernel_driver(handle, 1); } catch { /* best-effort */ }

                    rc = LibUsbNativeMethods.libusb_claim_interface(handle, defaultInterfaceNumber);
                    if (rc != LibUsbNativeMethods.LIBUSB_SUCCESS)
                        throw Fail("Open(libusb_claim_interface)", $"Failed to claim interface {defaultInterfaceNumber}.", null, rc);

                    claimedInterface = defaultInterfaceNumber;
                    langId = DescriptorConstants.DefaultLanguageId;
                }
                finally
                {
                    if (list != IntPtr.Zero)
                    {
                        try { LibUsbNativeMethods.libusb_free_device_list(list, 1); } catch { /* best-effort */ }
                    }
                }
            }
            catch (DfuTransportException)
            {
                Close();
                throw;
            }
            catch (DllNotFoundException ex)
            {
                Close();
                throw Fail("Open", "libusb-1.0 is not installed or could not be loaded.", ex);
            }
            catch (EntryPointNotFoundException ex)
            {
                Close();
                throw Fail("Open", "libusb-1.0 was loaded but required symbols are missing.", ex);
            }
            catch (Exception ex)
            {
                Close();
                throw Fail("Open", "Unexpected error opening libusb device.", ex);
            }
        }

        public void Close()
        {
            if (handle != IntPtr.Zero)
            {
                if (claimedInterface >= 0)
                {
                    try { LibUsbNativeMethods.libusb_release_interface(handle, claimedInterface); } catch { /* best-effort */ }
                    claimedInterface = -1;
                }

                try { LibUsbNativeMethods.libusb_close(handle); } catch { /* best-effort */ }
                handle = IntPtr.Zero;
            }

            if (ctx != IntPtr.Zero)
            {
                try { LibUsbNativeMethods.libusb_exit(ctx); } catch { /* best-effort */ }
                ctx = IntPtr.Zero;
            }

            currentTimeoutMs = (uint)DefaultTransferTimeoutMs;
        }

        public void ControlTransfer(DfuRequest request, ushort value = 0, byte[] outdata = null)
        {
            if (outdata?.Length > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(outdata),
                    $"Data length exceeds maximum of {ushort.MaxValue} bytes.");

            if (outdata?.Length > maxControlTransferSize)
                throw new ArgumentOutOfRangeException(nameof(outdata),
                    $"Data length exceeds maximum control transfer size of {maxControlTransferSize} bytes.");

            ValidateOpen();

            byte bm = new UsbRequestTypes.RequestType(UsbRequestTypes.UsbEndpointDirection.Out);
            byte req = unchecked((byte)request);
            ushort wValue = value;
            ushort wIndex = checked(defaultInterfaceNumber);

            byte[] buffer = outdata ?? Array.Empty<byte>();
            int len = buffer.Length;

            int ret = LibUsbNativeMethods.libusb_control_transfer(handle, bm, req, wValue, wIndex, buffer,
                (ushort)len, currentTimeoutMs);

            if (ret < 0)
                throw Fail(
                    "ControlTransfer(OUT)",
                    $"libusb_control_transfer OUT failed (rc={ret}). Expected {len} bytes. " +
                    $"Request={request}, wValue=0x{wValue:X4}.",
                    null,
                    ret);

            if (ret != len)
                throw Fail(
                    "ControlTransfer(OUT)",
                    $"Short OUT transfer. Expected {len} bytes, transferred {ret} bytes. " +
                    $"Request={request}, wValue=0x{wValue:X4}.",
                    null,
                    null);
        }

        public byte[] ControlTransfer(DfuRequest request, ushort value, int bytesToRead)
        {
            if (bytesToRead < 0)
                throw new ArgumentOutOfRangeException(nameof(bytesToRead));

            if (bytesToRead == 0)
                return Array.Empty<byte>();

            if (bytesToRead > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(bytesToRead),
                $"Requested IN transfer length {bytesToRead} exceeds {ushort.MaxValue}.");

            if (bytesToRead > maxControlTransferSize)
                throw new ArgumentOutOfRangeException(nameof(bytesToRead),
                $"Requested IN transfer length {bytesToRead} exceeds max control transfer size {maxControlTransferSize}.");

            ValidateOpen();

            byte bm = new UsbRequestTypes.RequestType(UsbRequestTypes.UsbEndpointDirection.In);
            byte req = unchecked((byte)request);
            ushort wValue = value;
            ushort wIndex = checked(defaultInterfaceNumber);

            byte[] buffer = new byte[bytesToRead];

            int ret = LibUsbNativeMethods.libusb_control_transfer(handle, bm, req, wValue, wIndex, buffer,
                (ushort)buffer.Length, currentTimeoutMs);

            if (ret < 0)
                throw Fail(
                    "ControlTransfer(IN)",
                    $"libusb_control_transfer IN failed (rc={ret}). Requested {bytesToRead} bytes. " +
                    $"Request={request}, wValue=0x{wValue:X4}.",
                    null,
                    ret);

            if (ret != bytesToRead)
                throw Fail(
                    "ControlTransfer(IN)",
                    $"Short IN transfer. Requested {bytesToRead} bytes, received {ret} bytes. " +
                    $"Request={request}, wValue=0x{wValue:X4}.",
                    null,
                    null);

            return buffer;
        }

        public void SetControlTransferTimeout(int timeoutMs)
        {
            if (timeoutMs < 0)
                throw new ArgumentOutOfRangeException(nameof(timeoutMs), "Timeout must be non-negative");

            currentTimeoutMs = (uint)timeoutMs;
        }

        public byte[] GetUsbDescriptorData(UsbDescriptorType descriptorType, int idx = 0)
        {
            ValidateOpen();

            if (idx < 0 || idx > byte.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(idx));

            byte descriptorIndex = checked((byte)idx);

            switch (descriptorType)
            {
                case UsbDescriptorType.Device:
                    {
                        byte[] device = GetStandardDescriptor(
                            (byte)descriptorType,
                            descriptorIndex,
                            0,
                            DescriptorConstants.DeviceDescriptorSize,
                            required: true,
                            operation: "GetUsbDescriptorData(Device)");

                        if (device.Length != DescriptorConstants.DeviceDescriptorSize)
                            throw Fail(
                                "GetUsbDescriptorData(Device)",
                                $"Short device descriptor. Expected {DescriptorConstants.DeviceDescriptorSize} bytes, got {device.Length} bytes.");

                        return device;
                    }

                case UsbDescriptorType.Configuration:
                    return GetConfigurationDescriptor(descriptorIndex);

                case UsbDescriptorType.String:
                    return GetStringDescriptor(descriptorIndex);

                default:
                    // For other descriptor types, do a generic request with a conservative buffer.
                    return GetStandardDescriptor(
                        (byte)descriptorType,
                        descriptorIndex,
                        0,
                        DescriptorConstants.MaxBufferSize,
                        required: false,
                        operation: $"GetUsbDescriptorData({descriptorType})");
            }
        }

        private byte[] GetConfigurationDescriptor(byte configIndex)
        {
            // First read the header to get total length (wTotalLength at offset 2).
            byte[] header = GetStandardDescriptor(
                (byte)UsbDescriptorType.Configuration,
                configIndex,
                0,
                DescriptorConstants.ConfigDescriptorHeaderSize,
                required: true,
                operation: "GetUsbDescriptorData(ConfigurationHeader)");

            if (header.Length < DescriptorConstants.ConfigDescriptorHeaderSize)
                throw Fail(
                    "GetUsbDescriptorData(ConfigurationHeader)",
                    $"Short configuration descriptor header. " +
                    $"Expected {DescriptorConstants.ConfigDescriptorHeaderSize} bytes, got {header.Length} bytes.");

            int totalLen = header[2] | (header[3] << 8);

            bool lengthTrusted = true;
            if (totalLen < DescriptorConstants.ConfigDescriptorHeaderSize || totalLen > maxControlTransferSize)
            {
                // Fall back to a reasonable max (WinUSB hard-limits control transfers to 4KB).
                lengthTrusted = false;
                totalLen = DescriptorConstants.MaxBufferSize;
            }

            byte[] config = GetStandardDescriptor(
                (byte)UsbDescriptorType.Configuration,
                configIndex,
                0,
                totalLen,
                required: true,
                operation: "GetUsbDescriptorData(Configuration)");

            if (config.Length < DescriptorConstants.ConfigDescriptorHeaderSize)
                throw Fail(
                    "GetUsbDescriptorData(Configuration)",
                    $"Short configuration descriptor. Expected at least " +
                    $"{DescriptorConstants.ConfigDescriptorHeaderSize} bytes, got {config.Length} bytes.");

            if (lengthTrusted && config.Length != totalLen)
                throw Fail(
                    "GetUsbDescriptorData(Configuration)",
                    $"Short configuration descriptor. Expected {totalLen} bytes, got {config.Length} bytes.");

            return config;
        }

        private byte[] GetStringDescriptor(byte stringIndex)
        {
            // String descriptor 0 uses wIndex=0 and returns supported LANGIDs (pairs).
            ushort wIndex = stringIndex == 0 ? (ushort)0 : langId;

            // Request max descriptor length (255). Returned size may be shorter.
            byte[] buffer = GetStandardDescriptor(
                (byte)UsbDescriptorType.String,
                stringIndex,
                wIndex,
                DescriptorConstants.MaxLength,
                required: false,
                operation: "GetUsbDescriptorData(String)");

            if (buffer == null || buffer.Length < 2)
                return Array.Empty<byte>();

            int actualLen = buffer[0];
            if (actualLen < 2)
                return Array.Empty<byte>();

            if (actualLen > buffer.Length)
                actualLen = buffer.Length;

            // Update default language from descriptor 0 (best effort).
            if (stringIndex == 0 && actualLen >= 4)
            {
                ushort firstLang = (ushort)(buffer[2] | (buffer[3] << 8));
                // Only update if valid (avoid 0x0000 or 0xFFFF)
                if (firstLang != 0 && firstLang != 0xFFFF)
                    langId = firstLang;
            }

            if (actualLen != buffer.Length)
                Array.Resize(ref buffer, actualLen);

            return buffer;
        }

        private byte[] GetStandardDescriptor(
            byte descriptorType,
            byte index,
            ushort wIndex,
            int length,
            bool required,
            string operation)
        {
            if (length <= 0)
                return Array.Empty<byte>();

            // Standard GET_DESCRIPTOR: bmRequestType=0x80, bRequest=0x06.
            const byte GetDescriptor = 0x06;
            const byte RequestType = 0x80;

            byte[] buffer = new byte[length];
            ushort wValue = (ushort)((descriptorType << 8) | index);

            int ret = LibUsbNativeMethods.libusb_control_transfer(
                handle,
                RequestType,
                GetDescriptor,
                wValue,
                wIndex,
                buffer,
                (ushort)buffer.Length,
                currentTimeoutMs);

            if (ret < 0)
            {
                if (required)
                    throw Fail(
                        operation,
                        $"libusb_control_transfer GET_DESCRIPTOR failed (rc={ret}). " +
                        $"DescriptorType=0x{descriptorType:X2}, Index={index}, wIndex=0x{wIndex:X4}.",
                        null,
                        ret);

                return Array.Empty<byte>();
            }

            if (ret == 0)
            {
                if (required)
                    throw Fail(
                        operation,
                        $"libusb_control_transfer GET_DESCRIPTOR returned 0 bytes. " +
                        $"DescriptorType=0x{descriptorType:X2}, Index={index}, wIndex=0x{wIndex:X4}.");

                return Array.Empty<byte>();
            }

            if (ret != buffer.Length)
                Array.Resize(ref buffer, ret);

            return buffer;
        }

        private void ValidateOpen()
        {
            if (!IsOpen)
                throw Fail("ValidateOpen", $"{nameof(UsbBackends.LibUsb)} transport is not open.");
        }

        private DfuTransportException Fail(string operation, string message, Exception inner = null, int? code = null)
        {
            return new DfuTransportException(UsbBackends.LibUsb, devicePath, operation, message, inner, code);
        }

        #region IDisposable Support
        public void Dispose()
        {
            Close();
            GC.SuppressFinalize(this);
        }

        ~LibUsbTransport()
        {
            Dispose();
        }
        #endregion
    }
}

