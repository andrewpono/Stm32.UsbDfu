using System;


namespace Anp.Stm32.UsbDfu.Events
{
    /// <summary>
    /// Provides data for the event raised when a DFU-capable USB device arrives.
    /// </summary>
    public sealed class DfuDeviceArrivedEventArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance with the specified device.
        /// </summary>
        /// <param name="device">The DFU device that arrived. Cannot be null.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="device"/> is null.</exception>
        public DfuDeviceArrivedEventArgs(DfuDevice device)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
        }

        /// <summary>
        /// Gets the device that arrived (unopened).
        /// </summary>
        public DfuDevice Device { get; }
    }
}

