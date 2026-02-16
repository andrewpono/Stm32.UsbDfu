namespace Anp.Stm32.UsbDfu.Usb.Transport.Common
{
    internal static class UsbRequestTypes
    {
        #region Enums
        internal enum UsbEndpointDirection : byte
        {
            In = 1,
            Out = 0
        }

        internal enum UsbRequestType : byte
        {
            Standard = 0,
            Class = 1,
            Vendor = 2,
            Reserved = 3
        }

        internal enum UsbRequestRecipient : byte
        {
            Device = 0,
            Interface = 1,
            Endpoint = 2,
            Other = 3
        }
        #endregion

        #region Structs
        internal readonly struct RequestType
        {
            private readonly byte value;

            internal RequestType(UsbEndpointDirection dir,
                UsbRequestType type = UsbRequestType.Class,
                UsbRequestRecipient rec = UsbRequestRecipient.Interface)
            {
                value = (byte)((byte)dir << 7 | (byte)type << 5 | (byte)rec);
            }

            internal RequestType(byte val)
            {
                value = val;
            }

            public static implicit operator byte(RequestType r)
            {
                return r.value;
            }

            public static explicit operator RequestType(byte val)
            {
                return new RequestType(val);
            }

            public override string ToString()
            {
                return $"0x{value:X2}";
            }
        }
        #endregion
    }
}

