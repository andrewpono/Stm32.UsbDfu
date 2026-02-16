using System;

namespace Anp.Stm32.UsbDfu.Events
{
    /// <summary>
    /// Provides data for the event that is raised when a DFU-capable USB device is removed from the system.
    /// </summary>
    public sealed class DfuDeviceRemovedEventArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance with the specified device path.
        /// </summary>
        /// <param name="devicePath">Device path (symbolic link) of the removed device.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="devicePath"/> is null.</exception>
        public DfuDeviceRemovedEventArgs(string devicePath)
        {
            DevicePath = devicePath ?? throw new ArgumentNullException(nameof(devicePath));
        }

        /// <summary>
        /// Device path (symbolic link) of the removed device.
        /// </summary>
        public string DevicePath { get; }
    }
}

