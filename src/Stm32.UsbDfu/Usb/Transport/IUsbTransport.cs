using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using System;

namespace Anp.Stm32.UsbDfu.Usb.Transport
{
    internal interface IUsbTransport : IDisposable
    {
        /// <summary>
        /// Open device with a specified symbolic link (device path).
        /// </summary>
        void Open();

        /// <summary>
        /// Closes the device's DFU interface.
        /// </summary>
        void Close();

        /// <summary>
        /// Checks the status of the interface.
        /// </summary>
        /// <returns>True if the DFU interface is open</returns>
        bool IsOpen { get; }

        /// <summary>
        /// USB class-specific control transfer to the DFU interface, with optional OUT data.
        /// </summary>
        /// <param name="request">Class request code</param>
        /// <param name="value">Value field of the setup request</param>
        /// <param name="outdata">OUT data to send to the device</param>
        void ControlTransfer(DfuRequest request, ushort value = 0, byte[] outdata = null);

        /// <summary>
        /// USB class-specific control transfer to the DFU interface, with IN data.
        /// </summary>
        /// <param name="request">Class request code</param>
        /// <param name="value">Value field of the setup request</param>
        /// <param name="bytesToRead">number of bytes to read from the device</param>
        byte[] ControlTransfer(DfuRequest request, ushort value, int bytesToRead);

        /// <summary>
        /// Get specified USB descriptor data
        /// </summary>
        /// <param name="descriptorType">Descriptor type</param>
        /// <param name="idx">Optional index of the descriptor</param>
        /// <returns>Descriptor data as an array of bytes </returns>
        byte[] GetUsbDescriptorData(UsbDescriptorType descriptorType, int idx = 0);

        /// <summary>
        /// Sets the timeout for subsequent control transfers.
        /// Use this before operations that may take longer than the default 5 seconds.
        /// </summary>
        /// <param name="timeoutMs">Timeout in milliseconds</param>
        void SetControlTransferTimeout(int timeoutMs);

        /// <summary>
        /// Gets the default timeout, in milliseconds, for control transfer operations.
        /// </summary>
        /// <remarks>Use this value to determine the maximum duration allowed for a single transfer
        /// operation when no explicit timeout is specified. The actual behavior when the timeout 
        /// is reached may depend on the implementation.</remarks>
        int DefaultTransferTimeoutMs { get; }
    }
}

