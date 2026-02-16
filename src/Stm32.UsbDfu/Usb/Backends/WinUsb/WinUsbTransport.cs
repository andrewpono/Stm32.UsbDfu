using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Dfu;
using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Interop.Win32;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using Anp.Stm32.UsbDfu.Usb.Transport;
using Anp.Stm32.UsbDfu.Usb.Transport.Common;
using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;


namespace Anp.Stm32.UsbDfu.Usb.Backends.WinUsb
{
    internal sealed class WinUsbTransport : IUsbTransport
    {
        internal WinUsbTransport(string devicePath)
        {
            this.devicePath = devicePath;
            currentTimeoutMs = DefaultTransferTimeoutMs;
        }

        private readonly string devicePath;
        private SafeFileHandle deviceHandle;
        // only control pipe is used, interface index is irrelevant
        private const int interfaceIdx = DfuConstants.DefaultInterfaceNumber;
        // https://learn.microsoft.com/en-us/windows/win32/api/winusb/nf-winusb-winusb_controltransfer
        private const int maxControlTransferSize = 4096;
        private const int maxRetryAttempts = 3;
        private const int initialRetryDelayMs = 10;

        private int currentTimeoutMs;

        // WinUsb_Initialize outputs an opaque handle, can't wrap it into a safe handle.
        // https://stackoverflow.com/questions/54189056/c-sharp-winusb-cant-call-closehandle-on-interface
        private IntPtr interfaceHandle = IntPtr.Zero;

        public bool IsOpen { get { return interfaceHandle != IntPtr.Zero; } }

        // https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-functions-for-pipe-policy-modification
        public int DefaultTransferTimeoutMs => 5000;

        public void Open()
        {
            if (IsOpen)
                return;

            deviceHandle = Win32NativeMethods.CreateFile(
                devicePath,
                Win32NativeMethods.GENERIC_READ | Win32NativeMethods.GENERIC_WRITE,
                Win32NativeMethods.FILE_SHARE_READ | Win32NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                Win32NativeMethods.OPEN_EXISTING,
                Win32NativeMethods.FILE_FLAG_OVERLAPPED);

            TransportGuards.ThrowIfFalse(
                success: deviceHandle != null && !deviceHandle.IsInvalid,
                backend: UsbBackends.WinUsb,
                devicePath: devicePath,
                operation: "Open(CreateFile)",
                message: "Failed to open WinUSB device handle.",
                cleanup: () =>
                {
                    try { deviceHandle?.Dispose(); } catch { }
                    deviceHandle = null;
                });

            // WinUsb_Initialize outputs IntPtr.Zero on fail.
            var res = WinUsbNativeMethods.WinUsb_Initialize(deviceHandle, out interfaceHandle);

            TransportGuards.ThrowIfFalse(
                success: res && interfaceHandle != IntPtr.Zero,
                backend: UsbBackends.WinUsb,
                devicePath: devicePath,
                operation: "Open(WinUsb_Initialize)",
                message: "Failed to initialize WinUSB interface.",
                cleanup: () =>
                {
                    if (interfaceHandle != IntPtr.Zero)
                    {
                        WinUsbNativeMethods.WinUsb_Free(interfaceHandle);
                        interfaceHandle = IntPtr.Zero;
                    }

                    // Avoid handle leak on init failure
                    try { deviceHandle?.Dispose(); } catch { }
                    deviceHandle = null;
                    interfaceHandle = IntPtr.Zero;
                });

            ApplyPipeTimeout();
        }

        public void Close()
        {
            if (interfaceHandle != IntPtr.Zero)
            {
                // WinUsb_Free always return true
                WinUsbNativeMethods.WinUsb_Free(interfaceHandle);
                // WinUsb_Free does not reset the handle value
                interfaceHandle = IntPtr.Zero;
            }

            if (deviceHandle != null)
            {
                deviceHandle.Close();
                deviceHandle.Dispose();
                deviceHandle = null;
            }

            // Reset timeout to default
            currentTimeoutMs = DefaultTransferTimeoutMs;
        }

        public void ControlTransfer(DfuRequest request, ushort value = 0, byte[] outdata = null)
        {
            int length = outdata == null ? 0 : outdata.Length;
            var rtype = new UsbRequestTypes.RequestType(UsbRequestTypes.UsbEndpointDirection.Out);
            var sp = new WinUsbNativeMethods.WINUSB_SETUP_PACKET(rtype, (byte)request, value, interfaceIdx, length);
            ControlTransfer(sp, outdata);
        }

        public byte[] ControlTransfer(DfuRequest request, ushort value, int bytesToRead)
        {
            byte[] inData = new byte[bytesToRead];
            var rtype = new UsbRequestTypes.RequestType(UsbRequestTypes.UsbEndpointDirection.In);
            var sp = new WinUsbNativeMethods.WINUSB_SETUP_PACKET(rtype, (byte)request, value, interfaceIdx, inData.Length);
            ControlTransfer(sp, inData);
            return inData;
        }

        public byte[] GetUsbDescriptorData(UsbDescriptorType descriptorType, int idx = 0)
        {
            ValidateOpen();

            byte[] buffer = new byte[DescriptorConstants.MaxBufferSize];
            using (var pinnedBuffer = new PinnedBuffer(buffer))
            {
                bool res = WinUsbNativeMethods.WinUsb_GetDescriptor(
                    interfaceHandle,
                    (byte)descriptorType,
                    (byte)idx,
                    DescriptorConstants.DefaultLanguageId,
                    pinnedBuffer.Address,
                    (uint)pinnedBuffer.Length,
                    out uint bytesTransfered);

                if (!res || bytesTransfered == 0)
                {
                    // Device + Configuration descriptors are required for this library to function.
                    if (descriptorType == UsbDescriptorType.Device || descriptorType == UsbDescriptorType.Configuration)
                    {
                        TransportGuards.ThrowIfFalse(
                            success: false,
                            backend: UsbBackends.WinUsb,
                            devicePath: devicePath,
                            operation: $"GetUsbDescriptorData({descriptorType})",
                            message: $"WinUsb_GetDescriptor failed (idx={idx}).");
                    }

                    // Strings and other descriptor types can be best-effort.
                    return Array.Empty<byte>();
                }

                Array.Resize(ref buffer, (int)bytesTransfered);
                return buffer;
            }
        }

        private void ControlTransfer(WinUsbNativeMethods.WINUSB_SETUP_PACKET setupPacket, byte[] buffer)
        {
            // per WinUSB docs: https://learn.microsoft.com/en-us/windows/win32/api/winusb/nf-winusb-winusb_controltransfer
            if (buffer?.Length > maxControlTransferSize)
                throw new ArgumentOutOfRangeException(nameof(buffer), buffer.Length,
                    $"Max WinUSB control transfer buffer length is {maxControlTransferSize} bytes");

            ValidateOpen();

            int retries = 0;
            int lastError;
            uint lastTransferred;
            int bufferLength = buffer == null ? 0 : buffer.Length;

            using (var pinnedBuffer = new PinnedBuffer(buffer))
            {
                int delay = initialRetryDelayMs;
                do
                {
                    uint lengthTransferred = 0;
                    var res = WinUsbNativeMethods.WinUsb_ControlTransfer(
                        interfaceHandle,
                        setupPacket,
                        pinnedBuffer.Address,
                        buffer == null ? 0u : (uint)pinnedBuffer.Length,
                        ref lengthTransferred);

                    if (res && (lengthTransferred == bufferLength))
                        return;

                    lastTransferred = lengthTransferred;
                    lastError = Marshal.GetLastWin32Error();

                    Thread.Sleep(delay);

                    delay *= 2; // 10ms, 20ms, 40ms
                } while (retries++ < maxRetryAttempts);

                // elevate persistent error
                TransportGuards.ThrowIfFalse(
                    success: false,
                    backend: UsbBackends.WinUsb,
                    devicePath: devicePath,
                    operation: "ControlTransfer",
                    message:
                        $"WinUSB control transfer failed after retries. " +
                        $"Setup: ReqType=0x{setupPacket.RequestType:X2}, Req=0x{setupPacket.Request:X2}, " +
                        $"Value=0x{setupPacket.Value:X4}, Index=0x{setupPacket.Index:X4}, Length={setupPacket.Length}. " +
                        $"Transferred={lastTransferred}/{bufferLength}.",
                    innerException: new Win32Exception(lastError),
                    errorCode: lastError);
            }
        }

        public void SetControlTransferTimeout(int timeoutMs)
        {
            if (timeoutMs < 0)
                throw new ArgumentOutOfRangeException(nameof(timeoutMs), "Timeout must be non-negative");

            ValidateOpen();

            currentTimeoutMs = timeoutMs;

            // Apply immediately to WinUSB pipe policy
            if (interfaceHandle != IntPtr.Zero)
            {
                ApplyPipeTimeout();
            }
        }

        private void ApplyPipeTimeout()
        {
            uint timeout = (uint)currentTimeoutMs;

            bool result = WinUsbNativeMethods.WinUsb_SetPipePolicy(
                interfaceHandle,
                WinUsbNativeMethods.CONTROL_PIPE_ID,
                WinUsbNativeMethods.POLICY_TYPE_TIMEOUT,
                sizeof(uint),
                ref timeout);

            if (!result)
            {
                // Log but don't fail, fallback to driver default
                Debug.WriteLine(
                    $"Warning: Could not set WinUSB timeout to {currentTimeoutMs}ms (Error: {Marshal.GetLastWin32Error()})");
            }
        }

        private void ValidateOpen()
        {
            TransportGuards.ThrowIfFalse(
                success: IsOpen,
                backend: UsbBackends.WinUsb,
                devicePath: devicePath,
                operation: "ValidateOpen",
                message: $"{nameof(UsbBackends.WinUsb)} transport is not open.");
        }

        #region IDisposable Members
        /// <summary>
        /// Dispose method
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
        /// <summary>
        /// Disposer called by both dispose and finalise
        /// </summary>
        /// <param name="disposing">True if disposing</param>
        private void Dispose(bool disposing)
        {
            try
            {
                if (disposing) // if we are disposing, need to close the managed resources
                {
                    Close();
                }

                // free unmanaged resources:
                // interfaceHandle is an opaque handle, cannot close it by OS means.
                if (interfaceHandle != IntPtr.Zero)
                {
                    WinUsbNativeMethods.WinUsb_Free(interfaceHandle);
                    interfaceHandle = IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(this, $"class: {this}, disposal exception: {ex.Message}");
            }
        }
        #endregion
    }
}

