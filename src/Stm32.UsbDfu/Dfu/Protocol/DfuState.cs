namespace Anp.Stm32.UsbDfu.Dfu.Protocol
{
    /// <summary>
    /// DFU device state values as defined by the USB DFU specification (DFU 1.1 Table 6.2).
    /// </summary>
    /// <remarks>
    /// These values are defined by the USB DFU specification and must not be changed.
    /// The numeric values are non-contiguous by design.
    /// </remarks>
    internal enum DfuState : byte
    {
        /// <summary>
        /// Device is running its normal application.
        /// </summary>
        AppIdle = 0,

        /// <summary>
        /// Device is running its normal application, has received the DFU_DETACH request, and is waiting for a USB reset.
        /// </summary>
        AppDetach = 1,

        /// <summary>
        /// Device is waiting for requests in DFU mode.
        /// </summary>
        Idle = 2,

        /// <summary>
        /// Device has received a download block and is waiting for the host to solicit status via DFU_GETSTATUS.
        /// </summary>
        DnloadSync = 3,

        /// <summary>
        /// Device is programming a control-write block into non-volatile memory.
        /// </summary>
        DnloadBusy = 4,

        /// <summary>
        /// Device has completed the download operation and is waiting for the next request.
        /// </summary>
        DnloadIdle = 5,

        /// <summary>
        /// Device is waiting for DFU_GETSTATUS to begin the manifestation phase (or has completed manifestation and is waiting for DFU_GETSTATUS).
        /// </summary>
        ManifestSync = 6,

        /// <summary>
        /// Device is in the manifestation phase.
        /// </summary>
        Manifest = 7,

        /// <summary>
        /// Device has programmed its memories and is waiting for a USB reset or power-on reset.
        /// </summary>
        ManifestWaitReset = 8,

        /// <summary>
        /// Device is processing an upload operation.
        /// </summary>
        UploadIdle = 9,

        /// <summary>
        /// An error has occurred.
        /// </summary>
        Error = 10,
    }
}

