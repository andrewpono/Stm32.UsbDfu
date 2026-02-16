using Anp.Stm32.UsbDfu.FirmwareUpdater.Models;


namespace Anp.Stm32.UsbDfu.FirmwareUpdater.Services
{
    public interface ISettingsService
    {
        string SettingsFilePath { get; }
        string SettingsDirectoryPath { get; }
        AppSettings LoadOrDefault();
        void Save(AppSettings settings);
    }
}
