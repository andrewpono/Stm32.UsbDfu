

namespace Anp.Stm32.UsbDfu.Configuration
{
    /// <summary>
    /// Options controlling device enumeration performed by <see cref="DfuDeviceDiscovery"/>.
    /// </summary>
    public sealed class DfuDiscoveryOptions
    {
        /// <summary>
        /// Filters results by vendor ID (VID). Defaults to ST DFU VID; set to null to disable filtering.
        /// </summary>
        public ushort? VendorId { get; set; } = DfuDevice.DefaultVendorId;

        /// <summary>
        /// Filters results by product ID (PID). Defaults to ST DFU PID; set to null to disable filtering.
        /// </summary>
        public ushort? ProductId { get; set; } = DfuDevice.DefaultProductId;

        /// <summary>
        /// Backends to enumerate. <see cref="UsbBackends.Auto"/> means platform defaults.
        /// Combine flags to enumerate multiple backends, i.e: WinUsb | StTub30
        /// </summary>
        public UsbBackends AllowedBackends { get; set; } = UsbBackends.Auto;

        /// <summary>
        /// If true, opens each device briefly to read product/serial string descriptors.
        /// This can be slow and may fail if the device is busy or permissions are insufficient.
        /// </summary>
        public bool ProbeDeviceInfo { get; set; } = true;

        /// <summary>
        /// Creates options with platform-appropriate default backends.
        /// </summary>
        public DfuDiscoveryOptions()
        {
            AllowedBackends = GetPlatformDefaultBackends();
        }

        /// <summary>
        /// Gets the resolved default backend mask for the current platform.
        /// </summary>
        public static UsbBackends GetPlatformDefaultBackends()
            => UsbBackendResolver.NormalizeForDiscovery(UsbBackends.Auto);

        /// <inheritdoc/>
        public override string ToString() =>
            $"{nameof(DfuDiscoveryOptions)} {{ {nameof(VendorId)}={VendorId?.ToString("X4") ?? "null"}, " +
            $"{nameof(ProductId)}={ProductId?.ToString("X4") ?? "null"}, " +
            $"{nameof(AllowedBackends)}={AllowedBackends}, {nameof(ProbeDeviceInfo)}={ProbeDeviceInfo} }}";

        /// <summary>
        /// Creates a new instance of the <see cref="DfuDiscoveryOptions"/> 
        /// class that is a copy of the current instance.
        /// </summary>
        /// <returns>A new <see cref="DfuDiscoveryOptions"/> object 
        /// with the same property values as the current instance.</returns>
        public DfuDiscoveryOptions Clone()
        {
            return (DfuDiscoveryOptions)MemberwiseClone();
        }
    }
}

