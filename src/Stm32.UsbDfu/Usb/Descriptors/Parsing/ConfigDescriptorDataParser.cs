using System;
using System.Diagnostics;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors.Parsing
{
    internal static class ConfigDescriptorDataParser
    {
        // Parses the DFU functional descriptor from the given configuration descriptor data blob.
        // Returns the default functional descriptor if parsing fails.
        internal static FunctionalDescriptor ParseDfuDescriptor(byte[] configDescrData)
        {
            if (configDescrData == null || configDescrData.Length < DescriptorConstants.HeaderLength)
                throw new FormatException("Configuration descriptor data too short.");

            try
            {
                // Walk config descripror blob blocks.
                var blocks = UsbDescriptorParser.SplitDescriptorBlocks(configDescrData);

                // start at the very end of the blob where dfu descr is usually found.
                for (int i = blocks.Count - 1; i >= 0; i--)
                {
                    var block = blocks[i];

                    if (block == null || block.Length != DescriptorConstants.FunctionalDescriptorSize)
                        continue;

                    // try to create a descriptor
                    var dfuDescr = UsbDescriptorParser.MarshalFromBytes<FunctionalDescriptor>(block);

                    // Check type. 21h 9-byte descriptor is present in other device types (HID etc.),
                    // but we assume that these are filtered out earlier in the enumeration process.
                    // Composite devices may have both DFU and other class-specific descriptors,
                    // filter out by interface descriptor if encountered.
                    if (dfuDescr.DescriptorType == UsbDescriptorType.ClassSpecific21h)
                        return dfuDescr;
                }
            }
            catch (Exception) { }

            // can't create the descriptor, fall back on default value
            Debug.WriteLine($"Failed to get the DFU descriptor from the device, using the default one");

            return DescriptorConstants.DefaultFunctionalDescriptor;
        }
    }
}

