using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Dfu;
using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Interop.Win32;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using Anp.Stm32.UsbDfu.Usb.Transport;
using Anp.Stm32.UsbDfu.Usb.Transport.Common;
using Microsoft.Win32.SafeHandles;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Backends.StTub30
{
    internal sealed class StTub30Transport : IUsbTransport
    {
        internal StTub30Transport(string devicePath)
        {
            this.devicePath = devicePath;
        }

        private readonly string devicePath;
        private SafeFileHandle deviceHandle;

        // STTub30 driver uses this function code for vendor/class requests.
        // Value from ST's STDFU library headers.
        private const ushort vendorRequestFunctionCode = 0x001b;

        // STTub30 driver maximum control transfer size is unknown.
        // Assume 4KB for now, should be enough for all descriptors and DFU requests.
        private const int maxControlTransferSize = 4096;

        // StTub30 default timeout for control transfers is unknown.
        // Most likely it is irrelevant.
        public int DefaultTransferTimeoutMs => -1;

        public void Open()
        {
            if (IsOpen)
                return;

            deviceHandle = Win32NativeMethods.CreateFile(
                devicePath,
                Win32NativeMethods.GENERIC_READ | Win32NativeMethods.GENERIC_WRITE,
                Win32NativeMethods.FILE_SHARE_NONE,
                IntPtr.Zero,
                Win32NativeMethods.OPEN_EXISTING,
                Win32NativeMethods.FILE_ATTRIBUTE_NORMAL);

            TransportGuards.ThrowIfFalse(
                success: deviceHandle != null && !deviceHandle.IsInvalid,
                backend: UsbBackends.StTub30,
                devicePath: devicePath,
                operation: "Open(CreateFile)",
                message: "Failed to open STTub30 device handle.",
                cleanup: () =>
                {
                    try { deviceHandle?.Dispose(); } catch { }
                    deviceHandle = null;
                });
        }

        public bool IsOpen => deviceHandle != null && !deviceHandle.IsInvalid && !deviceHandle.IsClosed;

        public void Close()
        {
            if (deviceHandle != null)
            {
                deviceHandle.Close();
                deviceHandle.Dispose();
                deviceHandle = null;
            }
        }

        public void ControlTransfer(DfuRequest request, ushort value = 0, byte[] outdata = null)
        {
            int length = outdata == null ? 0 : outdata.Length;
            StTub30NativeMethods.ControlPipeRequest driverRequest = new StTub30NativeMethods.ControlPipeRequest
            {
                Function = vendorRequestFunctionCode,
                Direction = (uint)StTub30NativeMethods.Direction.Out,
                Request = (byte)request,
                Value = value,
                Index = DfuConstants.DefaultInterfaceNumber,
                Length = (uint)length
            };

            _ = SendControlPipeRequest(driverRequest, StTub30NativeMethods.FunctionCode.VendorRequest, outdata);
        }

        public byte[] ControlTransfer(DfuRequest request, ushort value, int bytesToRead)
        {
            StTub30NativeMethods.ControlPipeRequest driverRequest = new StTub30NativeMethods.ControlPipeRequest
            {
                Function = vendorRequestFunctionCode,
                Direction = (uint)StTub30NativeMethods.Direction.In,
                Request = (byte)request,
                Value = value,
                Index = DfuConstants.DefaultInterfaceNumber,
                Length = (uint)bytesToRead
            };

            return SendControlPipeRequest(driverRequest, StTub30NativeMethods.FunctionCode.VendorRequest);
        }

        public byte[] GetUsbDescriptorData(UsbDescriptorType descriptorType, int idx = 0)
        {
            switch (descriptorType)
            {
                case UsbDescriptorType.Device:
                    return GetDeviceDescriptor();
                case UsbDescriptorType.Configuration:
                    return GetConfigurationDescriptor();
                case UsbDescriptorType.String:
                    return GetStringDescriptor(idx);
                // endpoints are not applicable, rest is handled by the caller
                case UsbDescriptorType.Interface:
                case UsbDescriptorType.Endpoint:
                case UsbDescriptorType.ClassSpecific21h:
                default:
                    break;
            }
            return Array.Empty<byte>();
        }

        private byte[] GetDeviceDescriptor()
        {
            return SendControlPipeRequest(
                null, StTub30NativeMethods.FunctionCode.GetDeviceDescriptor, DescriptorConstants.MaxLength);
        }

        private byte[] GetConfigurationDescriptor()
        {
            return SendControlPipeRequest(
                new byte[] { 0 }, StTub30NativeMethods.FunctionCode.GetConfigDescriptor, DescriptorConstants.MaxBufferSize);
        }

        private byte[] GetStringDescriptor(int idx = 4)
        {
            return SendControlPipeRequest(
                new byte[] {
                            (byte)idx,
                            (DescriptorConstants.DefaultLanguageId & 0xFF),
                            (DescriptorConstants.DefaultLanguageId >> 8)
                },
                StTub30NativeMethods.FunctionCode.GetStringDescriptor,
                DescriptorConstants.MaxLength);
        }

        // only one config, not used.
        private void SelectConfiguration()
        {
            SendControlPipeRequest(new byte[3], StTub30NativeMethods.FunctionCode.Config, DescriptorConstants.MaxBufferSize);
        }

        private byte[] SendControlPipeRequest(StTub30NativeMethods.ControlPipeRequest request,
            StTub30NativeMethods.FunctionCode function, byte[] data = null)
        {
            byte[] requestBytes = request.ToArray();

            // append data (if any) to the request
            if (data?.Length > 0)
            {
                // if there is data to send, it should immediately follow the request bytes
                int requestSize = Marshal.SizeOf(request) + (data == null ? 0 : data.Length);
                Array.Resize(ref requestBytes, requestSize);
                Array.Copy(data, 0, requestBytes, Marshal.SizeOf(request), data.Length);
            }

            if (request.Direction == (uint)StTub30NativeMethods.Direction.In)
            {
                return SendControlPipeRequest(requestBytes, function, (int)request.Length);
            }
            else
            {
                // OUT transfer, no data to read, don't allocate response buffer.
                _ = SendControlPipeRequest(requestBytes, function, 0);
                return Array.Empty<byte>();
            }
        }

        // while DeviceIoControl array overload works, it fails randomly likely due to GC activity. Pin both buffers.
        private byte[] SendControlPipeRequest(byte[] request, StTub30NativeMethods.FunctionCode function, int bytesToRead)
        {
            if (request == null)
            {
                request = Array.Empty<byte>();
            }

            if (bytesToRead < 0)
            {
                bytesToRead = 0;
            }

            if (bytesToRead > maxControlTransferSize)
            {
                throw new ArgumentOutOfRangeException(nameof(bytesToRead), 
                    $"STTub30 transport maximum read size is {maxControlTransferSize} bytes.");
            }

            ValidateOpen();

            //System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
            //sw.Restart();

            byte[] response = new byte[bytesToRead];
            var controlCode = StTub30NativeMethods.GetControlCode(function);

            // GCHandle.Alloc can pin null object, pointer will be IntPtr.Zero, just what we need.
            using (var hRequest = new PinnedBuffer(request))
            using (var hResponse = new PinnedBuffer(response))
            {
                // Use an IOCTL call to send the request
                if (Win32NativeMethods.DeviceIoControl(
                    deviceHandle,
                    controlCode,
                    hRequest.Address,
                    request == null ? 0 : hRequest.Length, // this includes potential data to send
                    hResponse.Address,
                    hResponse.Length,
                    out int nBytesReturned))
                {
                    Array.Resize(ref response, nBytesReturned);
                    //Debug.WriteLine($"Control Transfer data received: { BitConverter.ToString(response)}"); // DEBUGGING
                }
                else
                {
                    TransportGuards.ThrowIfFalse(
                        success: false,
                        backend: UsbBackends.StTub30,
                        devicePath: devicePath,
                        operation: $"DeviceIoControl({function})",
                        message: "STTub30 control transfer failed.");
                }
            }

            //sw.Stop();
            //System.Diagnostics.Debug.WriteLine($"request took: {sw.ElapsedMilliseconds}ms"); // DEBUGGING

            return response;
        }

        public void SetControlTransferTimeout(int timeoutMs)
        {
            // When the STM32 device NAKs the DFU_GETSTATUS USB request during an extended erase operation,
            // WinUSB's (or LibUSB's) default 5-second timeout expires, causing the transfer to fail with ERROR_SEM_TIMEOUT.
            // The STTub30 driver does not impose an equivalent timeout constraint on control transfers,
            // allowing the transfer to remain pending until the device completes the operation and responds.
            // No timeout adjustment is necessary or possible here.
        }

        private void ValidateOpen()
        {
            TransportGuards.ThrowIfFalse(
                success: IsOpen,
                backend: UsbBackends.StTub30,
                devicePath: devicePath,
                operation: "ValidateOpen",
                message: $"{nameof(UsbBackends.StTub30)} transport is not open.");
        }

        #region IDisposable Members
        /// <summary>
        /// Dispose method
        /// </summary>
        public void Dispose()
        {
            //System.Diagnostics.Debug.WriteLine(this, $"class: {this}, disposal method called"); // DEBUGGING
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
                if (disposing)	// if we are disposing, need to close the managed resources
                {
                    Close();
                }
                // free unmanaged resources: none here
            }
            catch (Exception ex)
            {
                Debug.WriteLine(this, $"class: {this}, disposal exception: {ex.Message}"); // DEBUGGING
            }
        }
        #endregion
    }
}

