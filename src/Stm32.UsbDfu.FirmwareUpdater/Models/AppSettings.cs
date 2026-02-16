using Anp.Stm32.UsbDfu.Configuration;
using System;


namespace Anp.Stm32.UsbDfu.FirmwareUpdater.Models
{
    [Serializable]
    public class AppSettings
    {
        public string FirmwareFilePath { get; set; }

        public bool IsAdvancedMode { get; set; } = true;

        public bool IsReadEnabled { get; set; } = false;

        public bool IsWatcherEnabled { get; set; } = true;

        public bool IsMassEraseEnabled { get; set; } = true;

        public int MaxLogEntries { get; set; } = 500;

        public bool EraseAllFlash { get; set; } = false;

        public bool VerifyAfterWrite { get; set; } = true;

        public bool ResetAfterWrite { get; set; } = false;

        public bool OverrideStartAddress { get; set; } = false;

        public string WriteStartAddressHex { get; set; } = "08000000";

        public string ReadStartAddressHex { get; set; } = "08000000";

        public int ReadSizeBytes { get; set; } = 1024;

        public int SelectedBackends { get; set; } = (int)UsbBackends.Auto;
    }
}
