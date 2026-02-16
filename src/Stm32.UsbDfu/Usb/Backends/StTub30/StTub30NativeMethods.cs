using Anp.Stm32.UsbDfu.Utilities;
using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Backends.StTub30
{
    internal static class StTub30NativeMethods
    {
        /* Native C struct:
		Function offset:    0
		Direction offset:   4
		Request offset:     8
		Value offset:       10
		Index offset:       12
		Length offset:      16
		Struct size:        20
		*/
        // do not specify pack here, default matches the C struct.
        [StructLayout(LayoutKind.Sequential)]
        internal struct ControlPipeRequest
        {
            internal ushort Function;
            internal uint Direction;
            internal byte Request;
            internal ushort Value;
            internal ushort Index;
            // direction out: number of bytes appended to this struct to send to the device.
            // direction in: number of bytes to read from the device.
            internal uint Length;

            internal byte[] ToArray()
            {
                return ByteArrayExtensions.ToBytes(this);
            }
        }

        internal enum Direction : uint
        {
            Out = 0,
            In = 1
        }

        /*
		#define CTL_CODE( DeviceType, Function, Method, Access ) ( ((DeviceType) << 16) | ((Access) << 14) | ((Function) << 2) | (Method)
		#define PU_GET_NUMBEROFCONFIG		CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0800, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_GET_CONFIG_DESCRIPTOR	CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0801, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_GET_DEVICE_DESCRIPTOR	CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0802, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_GET_STRING_DESCRIPTOR	CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0803, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_CONFIG					CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0804, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_VENDOR_REQUEST			CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0805, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_PIPE_CONTROL				CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0806, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_SET_TIMEOUT				CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0807, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_SET_EVENT_DISCONNECT		CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0808, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_SET_EXCLUSIVE_OPEN		CTL_CODE(FILE_DEVICE_UNKNOWN, 0x0809, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_SET_EVENT_POWER_RESUME	CTL_CODE(FILE_DEVICE_UNKNOWN, 0x080a, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_GET_ERROR				CTL_CODE(FILE_DEVICE_UNKNOWN, 0x080b, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_NB_FRAMES_BUFFER			CTL_CODE(FILE_DEVICE_UNKNOWN, 0x080c, METHOD_BUFFERED, FILE_ANY_ACCESS)
		#define PU_SUSPEND_CONTROL			CTL_CODE(FILE_DEVICE_UNKNOWN, 0x080d, METHOD_BUFFERED, FILE_ANY_ACCESS)
		*/

        //#define FILE_DEVICE_UNKNOWN 0x00000022
        const int FileDeviceUnknown = 0x00000022;

        //#define METHOD_BUFFERED 0
        const int MethodBuffered = 0;

        //#define FILE_ANY_ACCESS 0
        const int FileAnyAccess = 0;

        // this never changes, precalculate
        const int ControlCodeBase = FileDeviceUnknown << 16 | FileAnyAccess << 14 | MethodBuffered << 0;

        internal enum FunctionCode : ushort
        {
            GetNumberOfConfigs = 0,
            GetConfigDescriptor = 1,
            GetDeviceDescriptor = 2,
            GetStringDescriptor = 3,
            Config = 4,
            VendorRequest = 5,
            PipeControl = 6,
            SetTimeout = 7,
            SetEventDisconnect = 8,
            SetExclusiveOpen = 9,
            SetEventPowerResume = 10,
            GetError = 11,
            NbFramesBuffer = 12,
            SuspendControl = 13
        }

        internal static int GetControlCode(FunctionCode code)
        {
            return ((int)code | 0x0800) << 2 | ControlCodeBase;
        }
    }
}

