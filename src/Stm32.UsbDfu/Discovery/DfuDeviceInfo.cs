using Anp.Stm32.UsbDfu.Configuration;
using System;


namespace Anp.Stm32.UsbDfu.Discovery
{
    /// <summary>
    /// Represents a discovered device before it's opened.
    /// </summary>
    internal readonly struct DfuDeviceInfo : IEquatable<DfuDeviceInfo>
    {
        /// <summary>
        /// Device path (symbolic link on Windows, libusb path on Linux).
        /// </summary>
        public string DevicePath { get; }

        /// <summary>
        /// USB backend that can communicate with this device.
        /// </summary>
        public UsbBackends Backend { get; }

        /// <summary>
        /// Vendor ID if parseable from path, otherwise null.
        /// </summary>
        public ushort? VendorId { get; }

        /// <summary>
        /// Product ID if parseable from path, otherwise null.
        /// </summary>
        public ushort? ProductId { get; }

        internal DfuDeviceInfo(string devicePath, UsbBackends backend, ushort? vid = null, ushort? pid = null)
        {
            if (string.IsNullOrEmpty(devicePath))
                throw new ArgumentNullException(nameof(devicePath));
            DevicePath = devicePath;
            Backend = backend;
            VendorId = vid;
            ProductId = pid;
        }

        public bool Equals(DfuDeviceInfo other)
        {
            return StringComparer.OrdinalIgnoreCase.Equals(DevicePath, other.DevicePath);
        }

        public override bool Equals(object obj)
        {
            return obj is DfuDeviceInfo other && Equals(other);
        }

        public override int GetHashCode()
        {
            return StringComparer.OrdinalIgnoreCase.GetHashCode(DevicePath ?? string.Empty);
        }

        public override string ToString()
        {
            return $"[{Backend}] " +
                $"VID:{VendorId?.ToString("X4") ?? "null"} " +
                $"PID:{ProductId?.ToString("X4") ?? "null"} " +
                $"{DevicePath}";
        }
    }
}

