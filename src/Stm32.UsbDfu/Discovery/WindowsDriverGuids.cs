using System;


namespace Anp.Stm32.UsbDfu.Discovery
{
    /// <summary>
    /// Windows driver interface GUIDs for STM32 DFU devices.
    /// </summary>
    /// <remarks>
    /// Use these GUIDs for external discovery.
    /// </remarks>
    internal static class WindowsDriverGuids
    {
        /// <summary>
        /// GUID for WinUSB driver interface.
        /// </summary>
        internal static readonly Guid WinUsb = new Guid("dee824ef-729b-4a0e-9c14-b7117d33a817");

        /// <summary>
        /// GUID for STTub30 driver interface (legacy).
        /// </summary>
        internal static readonly Guid StTub30 = new Guid("3fe809ab-fb91-4cb5-a643-69670d52366e");
    }
}
