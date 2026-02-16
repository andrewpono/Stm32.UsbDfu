using Anp.Stm32.UsbDfu.Usb.Transport.Common;
using Microsoft.Win32.SafeHandles;
using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Backends.WinUsb
{
    internal static class WinUsbNativeMethods
    {
        internal const uint POLICY_TYPE_TIMEOUT = 3;
        internal const byte CONTROL_PIPE_ID = 0; // Control pipe

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct WINUSB_SETUP_PACKET
        {
            public byte RequestType;
            public byte Request;
            public ushort Value;
            public ushort Index;
            public ushort Length;

            public WINUSB_SETUP_PACKET(
                UsbRequestTypes.RequestType bRequestType,
                byte bRequest,
                int wValue,
                int wIndex,
                int wlength)
            {
                RequestType = (byte)(bRequestType & 0xFFu);
                Request = (byte)(bRequest & 0xFFu);
                Value = (ushort)(wValue & 0xFFFFu);
                Index = (ushort)(wIndex & 0xFFFFu);
                Length = (ushort)(wlength & 0xFFFFu);
            }
        }

        [DllImport("winusb.dll", SetLastError = true)]
        internal static extern bool WinUsb_Initialize(
            SafeFileHandle DeviceHandle,
            out IntPtr InterfaceHandle);

        [DllImport("winusb.dll", SetLastError = true)]
        internal static extern bool WinUsb_GetDescriptor(
            IntPtr InterfaceHandle,
            byte DescriptorType,
            byte Index, ushort
            LanguageID,
            IntPtr Buffer,
            uint BufferLength,
            out uint LengthTransferred);

        [DllImport("winusb.dll", SetLastError = true)]
        internal static extern bool WinUsb_ControlTransfer(
            IntPtr InterfaceHandle,
            WINUSB_SETUP_PACKET SetupPacket,
            IntPtr Buffer,
            uint BufferLength,
            ref uint LengthTransferred,
            IntPtr Overlapped = default);

        [DllImport("winusb.dll", SetLastError = true)]
        internal static extern bool WinUsb_Free(IntPtr InterfaceHandle);


        // STM32 devices don't respond to GetStatus during erase. The USB request
        // times out or hangs until the erase completes. This violates the DFU spec.
        // WinUSB uses a default 5-second timeout for control transfers when none is specified.
        // This is not enough for mass erase. Use extended timeouts where required.
        [DllImport("winusb.dll", SetLastError = true)]
        internal static extern bool WinUsb_SetPipePolicy(
            IntPtr InterfaceHandle,
            byte PipeID,
            uint PolicyType,
            uint ValueLength,
            ref uint Value);
    }
}

