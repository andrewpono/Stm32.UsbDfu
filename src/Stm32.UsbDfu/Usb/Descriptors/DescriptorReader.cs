using Anp.Stm32.UsbDfu.Usb.Descriptors.Parsing;
using Anp.Stm32.UsbDfu.Usb.Transport;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    internal static class DescriptorReader
    {
        // If string descriptor indexes have gaps, tolerate this many before giving up.
        private const int maxSkippedIndexes = 5;

        internal static DescriptorSet ReadDescriptors(IUsbTransport transport)
        {
            DeviceDescriptor deviceDescr = UsbDescriptorParser.MarshalFromBytes<DeviceDescriptor>(
                    transport.GetUsbDescriptorData(UsbDescriptorType.Device));

            // assuming one configuration only
            byte[] configDescrData = transport.GetUsbDescriptorData(UsbDescriptorType.Configuration);

            var dfuDescriptor = ConfigDescriptorDataParser.ParseDfuDescriptor(configDescrData);
            var strings = ReadAllStrings(transport);
            return new DescriptorSet(deviceDescr, dfuDescriptor, strings);
        }

        private static List<string> ReadAllStrings(IUsbTransport transport)
        {
            List<string> res = new List<string>();

            // tolerate some gaps in indexes.
            int consecutiveFailures = 0;
            for (int i = 0; i < byte.MaxValue && consecutiveFailures < maxSkippedIndexes; i++)
            {
                byte[] data = transport.GetUsbDescriptorData(UsbDescriptorType.String, i);
                if (data == null
                    || data.Length < DescriptorConstants.HeaderLength + 1
                    || data[DescriptorConstants.TypeFieldOffset] != (byte)UsbDescriptorType.String)
                {
                    consecutiveFailures++;
                    res.Add(string.Empty);  // Placeholder for missing index
                    continue;
                }
                consecutiveFailures = 0;

                if (data[DescriptorConstants.LengthFieldOffset] != data.Length)
                {
                    Debug.WriteLine($"Corrupt string descriptor data. Expected length: {data[0]}, received {data.Length} bytes");
                }

                var actualLen = Math.Min(data[DescriptorConstants.LengthFieldOffset], data.Length);

                if (actualLen < DescriptorConstants.HeaderLength)
                {
                    throw new InvalidOperationException("Corrupt string descriptor data. Length less than header length.");
                }

                if ((actualLen - DescriptorConstants.HeaderLength) % 2 != 0)
                {
                    Debug.WriteLine($"Corrupt string descriptor data. String length is not even: {actualLen - DescriptorConstants.HeaderLength}");
                }

                res.Add(Encoding.Unicode.GetString(data, DescriptorConstants.HeaderLength, actualLen - DescriptorConstants.HeaderLength));
            }

            // Remove empty entries resulting from gap tolerant reading
            TrimList(res);

            // Blank language ID entry at index 0, but preserve the indexes.
            res[0] = string.Empty;

            return res;
        }

        private static void TrimList(List<string> list)
        {
            int lastNonEmpty = list.FindLastIndex(x => !string.IsNullOrEmpty(x));
            // If all empty, keep index 0
            int firstToRemove = Math.Max(lastNonEmpty + 1, 1);
            // Remove all entries after last non-empty
            if (firstToRemove < list.Count)
                list.RemoveRange(firstToRemove, list.Count - firstToRemove);
        }
    }
}

