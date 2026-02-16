using System;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    [Flags]
    internal enum DfuAttributes : byte
    {
        None = 0,
        CanDnload = 1,
        CanUpload = 2,
        ManifestationTolerant = 4,
        WillDetach = 8
    };
}

