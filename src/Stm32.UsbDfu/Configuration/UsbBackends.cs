using System;


namespace Anp.Stm32.UsbDfu.Configuration
{
    /// <summary>
    /// Identifies USB backend/driver stacks used to communicate with the DFU device. Can represent either:
    ///  - A single backend (for device communication, e.g., <see cref="DfuDevice.BackendUsed"/>)
    ///  - A filter mask combining multiple backends (for discovery, e.g., <see cref="DfuDiscoveryOptions.AllowedBackends"/>)
    /// </summary>
    /// <remarks>
    /// When used as a single backend, combinations or <see cref="Auto"/> are not valid.
    /// </remarks>
    [Flags]
    public enum UsbBackends
    {
        /// <summary>
        /// Let the library choose (platform defaults for discovery; best match for device open).
        /// This is the default value (0).
        /// </summary>
        Auto = 0,

        /// <summary>
        /// WinUSB-based backend (Windows).
        /// </summary>
        WinUsb = 1 << 0,

        /// <summary>
        /// STTub30 driver-based backend (Windows, legacy).
        /// </summary>
        StTub30 = 1 << 1,

        /// <summary>
        /// libusb-1.0 backend (Linux / macOS, Windows with libusb dll installed).
        /// </summary>
        LibUsb = 1 << 2,

        /// <summary>
        /// All Windows specific backends.
        /// </summary>
        WindowsNative = WinUsb | StTub30,

        /// <summary>
        /// All available backends.
        /// </summary>
        All = WindowsNative | LibUsb,
    }
}

