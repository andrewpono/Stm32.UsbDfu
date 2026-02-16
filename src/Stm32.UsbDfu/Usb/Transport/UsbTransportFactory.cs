using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Usb.Backends.LibUsb;
using Anp.Stm32.UsbDfu.Usb.Backends.StTub30;
using Anp.Stm32.UsbDfu.Usb.Backends.WinUsb;
using System;


namespace Anp.Stm32.UsbDfu.Usb.Transport
{
    internal static class UsbTransportFactory
    {
        internal static IUsbTransport Create(string devicePath, UsbBackends backend)
        {
            if (devicePath == null)
                throw new ArgumentNullException(nameof(devicePath));

            // Normalize Auto/composites to a SINGLE backend choice.
            backend = UsbBackendResolver.ChooseSingleForDeviceOpen(devicePath, backend);

            // Defensive: ChooseSingleForDeviceOpen should always return a single flag.
            if (!UsbBackendResolver.IsSingleFlag(backend))
                throw new ArgumentOutOfRangeException(nameof(backend), backend, "Backend must be a single UsbBackends flag.");

            switch (backend)
            {
                case UsbBackends.WinUsb:
                    return new WinUsbTransport(devicePath);

                case UsbBackends.StTub30:
                    return new StTub30Transport(devicePath);

                case UsbBackends.LibUsb:
                    return new LibUsbTransport(devicePath);

                default:
                    throw new ArgumentOutOfRangeException(nameof(backend), backend, "Unsupported USB backend.");
            }
        }
    }
}
