using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Events;
using Anp.Stm32.UsbDfu.Exceptions;
using Anp.Stm32.UsbDfu.FirmwareUpdater.Models;
using Anp.Stm32.UsbDfu.FirmwareUpdater.Services;
using Anp.Stm32.UsbDfu.FirmwareUpdater.Utilities;
using MvvmHelpers;
using MvvmHelpers.Commands;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;


namespace Anp.Stm32.UsbDfu.FirmwareUpdater.ViewModels
{
    public sealed class MainViewModel : BaseViewModel, IDisposable, IDataErrorInfo
    {
        private readonly string _appVersion;
        private readonly bool _isDesignMode;
        private readonly ISettingsService _settingsService;
        private readonly IUserDialogService _dialogService;
        private readonly IToolWindowService _toolWindowService;
        private readonly IDispatcherService _dispatcher;
        private readonly IProcessService _processService;
        private readonly IClipboardService _clipboardService;

        private DfuDeviceWatcher _watcher;
        private bool _suppressBackendChange;
        private readonly bool _probeDeviceInfo = true;
        private readonly SemaphoreSlim _deviceLock = new SemaphoreSlim(1, 1);

        // Log entries are enqueued from any thread and drained to the UI
        // in batches by a DispatcherTimer, avoiding per-entry dispatches.
        private const int LogFlushIntervalMs = 100;
        private readonly ConcurrentQueue<string> _pendingLogEntries = new ConcurrentQueue<string>();
        private DispatcherTimer _logFlushTimer;
        private volatile int _logTimerRunningOrRequested;

        // Parameterless constructor required for design-time support
        public MainViewModel()
            : this("",
                  true,
                  new SettingsService(),
                  new UserDialogService(),
                  new ToolWindowService(new DispatcherService()),
                  new DispatcherService(),
                  new ProcessService(),
                  new ClipboardService())
        {
        }

        public MainViewModel(
            string appVersion,
            bool isDesignMode,
            ISettingsService settingsService,
            IUserDialogService dialogService,
            IToolWindowService toolWindowService,
            IDispatcherService dispatcher,
            IProcessService processService,
            IClipboardService clipboardService)
        {
            _appVersion = appVersion ?? "0.0.0";
            _isDesignMode = isDesignMode;
            _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
            _toolWindowService = toolWindowService ?? throw new ArgumentNullException(nameof(toolWindowService));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _processService = processService ?? throw new ArgumentNullException(nameof(processService));
            _clipboardService = clipboardService ?? throw new ArgumentNullException(nameof(clipboardService));

            // ObservableRangeCollection is problematic for range operations when bound to UI elements.
            DeviceList = new ObservableRangeCollection<DfuDevice>();
            LogEntries = new BatchObservableCollection<string>();
            BackendOptions = new ObservableRangeCollection<BackendOption>();

            OpenFirmwareCommand = new Command(ExecuteOpenFirmware, CanInteract);
            SaveLogCommand = new Command(ExecuteSaveLog, CanInteract);
            OpenSettingsLocationCommand = new Command(ExecuteOpenSettingsLocation);

            RefreshDevicesCommand = new AsyncCommand(RefreshDevicesAsync, (_) => CanInteract());
            ShowDevicePropertiesCommand = new Command(ExecuteShowDeviceProperties, () => SelectedDevice != null);

            EraseCommand = new AsyncCommand(ExecuteEraseAsync, (_) => CanOperateOnDevice());
            ResetCommand = new AsyncCommand(ExecuteResetAsync, (_) => CanOperateOnDevice());
            ShowMemoryMapCommand = new AsyncCommand(ExecuteShowMemoryMapAsync, (_) => CanOperateOnDevice());
            ReadMemoryCommand = new AsyncCommand(ExecuteReadMemoryAsync, (_) => CanOperateOnDevice());
            UpdateCommand = new AsyncCommand(ExecuteUpdateAsync, (_) => CanOperateOnDevice());
            RemoveReadProtectionCommand = new AsyncCommand(ExecuteRemoveReadProtectionAsync, (_) => CanOperateOnDevice());

            FirmwareFileDroppedCommand = new Command<string>(ExecuteFirmwareFileDropped);

            ClearLogCommand = new Command(ExecuteClearLog);
            CopySelectedLogCommand = new Command<IList>(ExecuteCopyLog, CanCopySelectedLog);

            ResetWriteStartAddressCommand = new Command(() => WriteStartAddressHex = DefaultStartAddressHex);
            ResetReadStartAddressCommand = new Command(() => ReadStartAddressHex = DefaultStartAddressHex);

            if (!_isDesignMode)
                LoadSettings();
        }

        #region Observable collections
        public ObservableRangeCollection<DfuDevice> DeviceList { get; }

        // MvvmHelpers' ObservableRangeCollection AddRange doesn't work when bound to a UI.
        // Use a custom BatchObservableCollection that raises a single Reset notification for batches.
        public BatchObservableCollection<string> LogEntries { get; }

        public ObservableRangeCollection<BackendOption> BackendOptions { get; }
        #endregion Observable collections

        #region Bindable properties
        public string WindowTitle => $"STM32 DFUse Firmware Updater v{_appVersion}";

        private DfuDevice _selectedDevice;
        public DfuDevice SelectedDevice
        {
            get => _selectedDevice;
            set
            {
                if (SetProperty(ref _selectedDevice, value))
                {
                    if (_selectedDevice != null)
                        _selectedDevice.PreferMassEraseForFullErase = IsMassEraseEnabled;

                    ShowDevicePropertiesCommand.RaiseCanExecuteChanged();
                    RaiseDeviceCanExecuteChanged();
                }
            }
        }

        private string _firmwareFilePath;
        public string FirmwareFilePath
        {
            get => _firmwareFilePath;
            set => SetProperty(ref _firmwareFilePath, value);
        }

        private bool _isAdvancedMode;
        public bool IsAdvancedMode
        {
            get => _isAdvancedMode;
            set => SetProperty(ref _isAdvancedMode, value);
        }

        private bool _isReadEnabled;
        public bool IsReadEnabled
        {
            get => _isReadEnabled;
            set => SetProperty(ref _isReadEnabled, value);
        }

        private bool _isWatcherEnabled;
        public bool IsWatcherEnabled
        {
            get => _isWatcherEnabled;
            set => SetProperty(ref _isWatcherEnabled, value, onChanged: () => ToggleWatcher(value));
        }

        private bool _isMassEraseEnabled;
        public bool IsMassEraseEnabled
        {
            get => _isMassEraseEnabled;
            set => SetProperty(ref _isMassEraseEnabled, value,
                onChanged: () => { if (SelectedDevice != null) SelectedDevice.PreferMassEraseForFullErase = value; });
        }

        private int _maxLogEntries = 500;
        public int MaxLogEntries
        {
            get => _maxLogEntries;
            set => SetProperty(ref _maxLogEntries, value,
                validateValue: (_, v) => v >= 10 && v <= 20000,
                onChanged: () => TrimLog());
        }

        private bool _eraseAllFlash;
        public bool EraseAllFlash
        {
            get => _eraseAllFlash;
            set => SetProperty(ref _eraseAllFlash, value);
        }

        private bool _verifyAfterWrite = true;
        public bool VerifyAfterWrite
        {
            get => _verifyAfterWrite;
            set => SetProperty(ref _verifyAfterWrite, value);
        }

        private bool _resetAfterWrite;
        public bool ResetAfterWrite
        {
            get => _resetAfterWrite;
            set => SetProperty(ref _resetAfterWrite, value);
        }

        private bool _overrideStartAddress;
        public bool OverrideStartAddress
        {
            get => _overrideStartAddress;
            set
            {
                if (!SetProperty(ref _overrideStartAddress, value))
                    return;

                if (value)
                {
                    // Restore last custom value when enabling override.
                    WriteStartAddressHex = string.IsNullOrWhiteSpace(_customWriteStartAddressHex)
                        ? DefaultStartAddressHex
                        : _customWriteStartAddressHex;
                }
                else
                {
                    // Show default when override is disabled, but keep the last custom value persisted.
                    WriteStartAddressHex = DefaultStartAddressHex;
                }
            }
        }

        public const string DefaultStartAddressHex = "08000000";

        private string _customWriteStartAddressHex = DefaultStartAddressHex;

        private string _writeStartAddressHex = DefaultStartAddressHex;
        public string WriteStartAddressHex
        {
            get => _writeStartAddressHex;
            set
            {
                var norm = HexUtility.Normalize(value);
                if (SetProperty(ref _writeStartAddressHex, norm) && OverrideStartAddress)
                    _customWriteStartAddressHex = _writeStartAddressHex;
            }
        }

        private string _readStartAddressHex = DefaultStartAddressHex;
        public string ReadStartAddressHex
        {
            get => _readStartAddressHex;
            set => SetProperty(ref _readStartAddressHex, HexUtility.Normalize(value));
        }

        private string _readSizeText = "1024";
        public string ReadSizeText
        {
            get => _readSizeText;
            set => SetProperty(ref _readSizeText, value);
        }

        private string _progressStage;
        public string ProgressStage
        {
            get => _progressStage;
            private set => SetProperty(ref _progressStage, value);
        }

        private double _progressValue;
        public double ProgressValue
        {
            get => _progressValue;
            private set => SetProperty(ref _progressValue, value);
        }

        private double _progressMaximum = 100;
        public double ProgressMaximum
        {
            get => _progressMaximum;
            private set => SetProperty(ref _progressMaximum, value <= 0 ? 100 : value);
        }

        private bool _isProgressIndeterminate;
        public bool IsProgressIndeterminate
        {
            get => _isProgressIndeterminate;
            private set => SetProperty(ref _isProgressIndeterminate, value);
        }

        private string _progressMessage = "Idle";
        public string ProgressMessage
        {
            get => _progressMessage;
            private set => SetProperty(ref _progressMessage, value);
        }

        public UsbBackends SelectedBackends
        {
            get
            {
                var result = UsbBackends.Auto;
                foreach (var opt in BackendOptions)
                    if (opt.IsSelected)
                        result |= opt.Value;
                return result;
            }
        }

        #endregion Bindable properties

        #region Commands
        public Command OpenFirmwareCommand { get; }
        public Command SaveLogCommand { get; }
        public Command OpenSettingsLocationCommand { get; }

        public AsyncCommand RefreshDevicesCommand { get; }
        public Command ShowDevicePropertiesCommand { get; }

        public AsyncCommand EraseCommand { get; }
        public AsyncCommand ResetCommand { get; }
        public AsyncCommand ShowMemoryMapCommand { get; }
        public AsyncCommand ReadMemoryCommand { get; }
        public AsyncCommand UpdateCommand { get; }
        public AsyncCommand RemoveReadProtectionCommand { get; }

        public Command<string> FirmwareFileDroppedCommand { get; }

        public Command ClearLogCommand { get; }
        public Command<IList> CopySelectedLogCommand { get; }

        public Command ResetWriteStartAddressCommand { get; }
        public Command ResetReadStartAddressCommand { get; }
        #endregion Commands

        public void OnAppStarted()
        {
            if (_isDesignMode)
                return;

            _logFlushTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(LogFlushIntervalMs)
            };
            _logFlushTimer.Tick += OnLogFlushTimerTick;

            if (!_pendingLogEntries.IsEmpty)
                _logFlushTimer.Start();

            // Configure default discovery options based on saved settings.
            DfuDeviceDiscovery.ConfigureDefaults(o =>
            {
                o.AllowedBackends = SelectedBackends;
                o.ProbeDeviceInfo = _probeDeviceInfo;
            });
            _ = RefreshDevicesAsync();
            SetupWatcher();
        }

        public void OnAppClosing()
        {
            SaveSettings();
        }

        #region Watcher
        private void SetupWatcher()
        {
            try
            {
                // use default interval
                _watcher = new DfuDeviceWatcher();
                _watcher.DeviceArrived += OnDeviceArrived;
                _watcher.DeviceRemoved += OnDeviceRemoved;
                if (IsWatcherEnabled)
                {
                    _watcher.Start();
                    AddLog("Device watcher started");
                }
            }
            catch (Exception ex)
            {
                AddLog($"Watcher error: {ex.Message}");
            }
        }

        private void ToggleWatcher(bool enable)
        {
            if (enable)
                _watcher?.Start();
            else
                _watcher?.Stop();
        }

        private void OnDeviceArrived(object sender, DfuDeviceArrivedEventArgs e)
        {
            var dev = e?.Device;
            if (dev == null)
                return;

            _dispatcher.BeginInvoke(() =>
            {
                if (!DeviceList.Any(d => string.Equals(d.DevicePath, dev.DevicePath, StringComparison.OrdinalIgnoreCase)))
                {
                    DeviceList.Add(dev);
                    // if it's a single device, auto select it.
                    if (DeviceList.Count == 1)
                        SelectedDevice = dev;
                    AddLog($"Device arrived: {dev.DisplayName}");
                }
            });
        }

        private void OnDeviceRemoved(object sender, DfuDeviceRemovedEventArgs e)
        {
            var path = e?.DevicePath;
            if (string.IsNullOrWhiteSpace(path))
                return;

            _dispatcher.BeginInvoke(() =>
            {
                var existing = DeviceList.FirstOrDefault(
                    d => string.Equals(d.DevicePath, path, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    var wasSelected = SelectedDevice != null
                    && string.Equals(SelectedDevice.DevicePath, path, StringComparison.OrdinalIgnoreCase);
                    DeviceList.Remove(existing);
                    AddLog($"Device removed: {existing.DisplayName}");

                    if (wasSelected)
                        SelectedDevice = null;
                }
            });
        }
        #endregion Watcher

        #region Device refresh
        private async Task RefreshDevicesAsync()
        {
            try
            {
                // Enumerate devices off the UI thread using preconfigured defaults.
                var devices = await Task.Run(() => DfuDeviceDiscovery.Enumerate().ToList());

                _dispatcher.Invoke(() =>
                {
                    var selectedPath = SelectedDevice?.DevicePath;
                    DeviceList.ReplaceRange(devices);

                    if (!string.IsNullOrWhiteSpace(selectedPath))
                        SelectedDevice = DeviceList.FirstOrDefault(
                            d => string.Equals(d.DevicePath, selectedPath, StringComparison.OrdinalIgnoreCase));

                    // if it's a single device, auto select it.
                    if (DeviceList.Count == 1)
                        SelectedDevice = DeviceList.FirstOrDefault();

                    AddLog($"Devices refreshed, found: {DeviceList.Count}");
                });
            }
            catch (Exception ex)
            {
                AddLog($"Device refresh error: {ex.Message}");
            }
        }
        #endregion Device refresh

        #region UI Command implementations
        private void ExecuteOpenFirmware()
        {
            var path = _dialogService.BrowseFirmwareFile();
            if (string.IsNullOrWhiteSpace(path))
                return;

            FirmwareFilePath = path;
        }

        private void ExecuteFirmwareFileDropped(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            FirmwareFilePath = filePath;
        }

        private void ExecuteSaveLog()
        {
            var suggestedFileName = $"DfuEventLog_{DateTime.Now:yyyyMMdd_HHmmss}.txt";

            var path = _dialogService.BrowseSaveLogFile(suggestedFileName);
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                DrainLogQueue();
                File.WriteAllLines(path, LogEntries.ToArray(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                _dialogService.ShowError("Save Log", ex.Message);
            }
        }

        private void ExecuteOpenSettingsLocation()
        {
            _processService.OpenFolder(_settingsService.SettingsDirectoryPath);
        }

        private void ExecuteShowDeviceProperties()
        {
            if (SelectedDevice == null)
                return;

            _toolWindowService.ShowText("Device Properties", SelectedDevice.ToString());
        }

        private void ExecuteClearLog()
        {
            // Discard any buffered entries so they don't reappear on the next timer tick.
            while (_pendingLogEntries.TryDequeue(out _)) { }
            LogEntries.Clear();
            ProgressStage = string.Empty;
        }
        #endregion UI Command implementations

        #region Device operations
        private async Task ExecuteEraseAsync()
        {
            if (SelectedDevice == null)
                return;

            if (!_dialogService.Confirm("Erase", "This will erase the entire flash memory (mass erase). Continue?"))
                return;

            await RunDeviceOperationAsync("Erasing", device =>
            {
                device.EraseAllFlash();
                AddLog("Erase completed");
            });
        }

        private async Task ExecuteResetAsync()
        {
            if (SelectedDevice == null)
                return;

            await RunDeviceOperationAsync("Resetting", device =>
            {
                device.ExitDfuMode();
                AddLog("Reset command sent");
            });
        }

        private async Task ExecuteReadMemoryAsync()
        {
            if (SelectedDevice == null)
                return;

            if (!HexUtility.TryParse(ReadStartAddressHex, out var startAddress))
            {
                _dialogService.ShowError("Read Memory", "Invalid start address.");
                return;
            }

            if (!int.TryParse(ReadSizeText, out var size) || size <= 0)
            {
                _dialogService.ShowError("Read Memory", "Invalid size.");
                return;
            }

            byte[] data = null;

            await RunDeviceOperationAsync("Reading", device =>
            {
                data = device.ReadMemory(startAddress, size).ToArray();
                AddLog($"Read {data.Length} bytes from 0x{startAddress:X8}");
            });

            if (data == null || data.Length == 0)
                return;

            var suggested = $"Memory_0x{startAddress:X8}_{data.Length}_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
            var outPath = _dialogService.BrowseSaveBinaryFile(suggested);
            if (string.IsNullOrWhiteSpace(outPath))
                return;

            try
            {
                File.WriteAllBytes(outPath, data);
                AddLog($"Saved: {Path.GetFileName(outPath)}");
            }
            catch (Exception ex)
            {
                _dialogService.ShowError("Save Binary", ex.Message);
            }
        }

        private async Task ExecuteUpdateAsync()
        {
            if (SelectedDevice == null)
                return;

            var fwPath = FirmwareFilePath;
            if (string.IsNullOrWhiteSpace(fwPath) || !File.Exists(fwPath))
            {
                fwPath = _dialogService.BrowseFirmwareFile();
                if (string.IsNullOrWhiteSpace(fwPath))
                    return;

                FirmwareFilePath = fwPath;
            }

            byte[] image;
            try
            {
                image = File.ReadAllBytes(fwPath);
            }
            catch (Exception ex)
            {
                _dialogService.ShowError("Open Firmware", ex.Message);
                return;
            }

            // If no override requested, pass null to use device's device memory map value.
            uint? startAddress = null;

            // If override is enabled, validate the custom start address input.
            if (IsAdvancedMode && OverrideStartAddress)
            {
                if (!HexUtility.TryParse(WriteStartAddressHex, out uint parsedAddress))
                {
                    _dialogService.ShowError("Update", "Invalid start address.");
                    return;
                }
                else
                {
                    startAddress = parsedAddress;
                }
            }

            AddLog($"Starting update: {Path.GetFileName(fwPath)}");

            await RunDeviceOperationAsync("Updating", device =>
            {
                device.UpdateFirmware(
                    data: image,
                    eraseAllFlash: EraseAllFlash,
                    verify: VerifyAfterWrite,
                    startAddress: startAddress);

                AddLog("Update completed");

                if (ResetAfterWrite)
                {
                    device.ExitDfuMode();
                    AddLog("Reset after update");
                }
            });
        }

        private async Task ExecuteShowMemoryMapAsync()
        {
            if (SelectedDevice == null)
                return;

            await RunDeviceOperationAsync("Getting Memory Layouts", device =>
            {
                var layouts = device.GetMemoryRegions();
                var text = string.Join(Environment.NewLine, layouts);
                _toolWindowService.ShowText("Memory Map", text);
            });
        }

        private async Task ExecuteRemoveReadProtectionAsync()
        {
            if (SelectedDevice == null)
                return;

            if (!_dialogService.Confirm("Remove Read Protection",
                "This will erase all memory and reset the device.\r\nError state report is normal after device resets.\r\nContinue?"))
                return;

            // After device resets, last control transfer errors out, suppress it.
            await RunDeviceOperationAsync("Removing Read Protection", device =>
            {
                device.RemoveReadProtection();
                AddLog("Read protection removed");
            }, suppressedExceptionType: typeof(DfuTransportException));
        }

        private async Task RunDeviceOperationAsync(
            string initialStage,
            Action<DfuDevice> action,
            Type suppressedExceptionType = null)
        {
            var deviceSnapshot = SelectedDevice;
            if (deviceSnapshot == null)
                return;

            await _deviceLock.WaitAsync();

            Stopwatch timer = Stopwatch.StartNew();
            string resultStatus = "Complete";

            try
            {
                IsBusy = true;
                RaiseDeviceCanExecuteChanged();
                OpenFirmwareCommand.RaiseCanExecuteChanged();
                SaveLogCommand.RaiseCanExecuteChanged();
                RefreshDevicesCommand.RaiseCanExecuteChanged();

                UpdateProgress(initialStage, "", indeterminate: true);

                await Task.Run(() =>
                {
                    try
                    {
                        deviceSnapshot.ProgressChanged += OnDeviceProgressChanged;
                        deviceSnapshot.Open();

                        action(deviceSnapshot);
                    }
                    finally
                    {
                        try { deviceSnapshot.Close(); } catch { /* ignore */ }
                        try { deviceSnapshot.ProgressChanged -= OnDeviceProgressChanged; } catch { /* ignore */ }
                    }
                });
            }
            catch (Exception ex)
            {
                if (suppressedExceptionType != null && suppressedExceptionType.IsInstanceOfType(ex))
                {
                    AddLog($"Expected error: {ex.Message}");
                }
                else
                {
                    AddLog($"Error: {ex.Message}");
                    resultStatus = "Error";
                    _dialogService.ShowError("Operation failed", ex.Message);
                }
            }
            finally
            {
                IsBusy = false;
                _deviceLock.Release();

                timer.Stop();
                AddLog($"Operation {resultStatus} in {timer.Elapsed.TotalSeconds:F1} s");
                UpdateProgress("Idle", $"{resultStatus}", indeterminate: false);

                // Drain any remaining buffered log entries before final status update.
                DrainLogQueue();

                RaiseDeviceCanExecuteChanged();
                OpenFirmwareCommand.RaiseCanExecuteChanged();
                SaveLogCommand.RaiseCanExecuteChanged();
                RefreshDevicesCommand.RaiseCanExecuteChanged();
            }
        }
        #endregion Device operations

        #region Helpers
        private bool CanInteract() => !IsBusy;

        private bool CanOperateOnDevice() => !IsBusy && SelectedDevice != null;

        private void RaiseDeviceCanExecuteChanged()
        {
            EraseCommand.RaiseCanExecuteChanged();
            ResetCommand.RaiseCanExecuteChanged();
            ReadMemoryCommand.RaiseCanExecuteChanged();
            UpdateCommand.RaiseCanExecuteChanged();
            ShowMemoryMapCommand.RaiseCanExecuteChanged();
            RemoveReadProtectionCommand.RaiseCanExecuteChanged();
        }

        private void OnDeviceProgressChanged(object sender, DfuProgressEventArgs e)
        {
            if (e == null)
                return;

            var msg = string.IsNullOrWhiteSpace(e.Message) ? string.Empty : e.Message;
            var stage = string.IsNullOrWhiteSpace(e.Stage) ? "Working" : e.Stage;

            UpdateProgress(msg, stage, e.IsIndeterminate, e.Value, e.Maximum ?? 0);

            AddLog(msg);
        }

        // Must be called on the UI thread (modifies a bound collection).
        // Drains the entire queue in one pass. A per-tick cap could smooth out bursts from
        // a misbehaving device, but TrimLog already bounds the collection size, so the UI
        // cost is limited regardless of how many entries are dequeued.
        private void DrainLogQueue()
        {
            if (_pendingLogEntries.IsEmpty)
                return;

            // Marshal to the UI thread if called from a background thread.
            _dispatcher.Invoke(() =>
            {
                var batch = new List<string>();
                while (_pendingLogEntries.TryDequeue(out var entry))
                    batch.Add(entry);

                if (batch.Count > 0)
                {
                    LogEntries.AddBatch(batch);
                    TrimLog();
                }
            });
        }

        private void OnLogFlushTimerTick(object sender, EventArgs e)
        {
            DrainLogQueue();

            // Stop ticking when idle; AddLog will restart when new entries arrive.
            if (_pendingLogEntries.IsEmpty)
            {
                _logFlushTimer.Stop();
                Interlocked.Exchange(ref _logTimerRunningOrRequested, 0);
            }
        }

        private void UpdateProgress(string message, string stage, bool indeterminate, long value = 0, long max = 100)
        {
            _dispatcher.BeginInvoke(() =>
            {
                ProgressMessage = message ?? "";
                ProgressStage = stage ?? "";
                IsProgressIndeterminate = indeterminate;
                ProgressValue = value;
                ProgressMaximum = max;
            });
        }

        private void AddLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            _pendingLogEntries.Enqueue($"{DateTime.Now:HH:mm:ss.fff}  {message}");

            // Only request Start() once until the timer decides to stop
            if (Interlocked.Exchange(ref _logTimerRunningOrRequested, 1) == 0)
                _dispatcher.BeginInvoke(() => _logFlushTimer?.Start());
        }

        private void TrimLog()
        {
            var excess = LogEntries.Count - MaxLogEntries;

            if (excess <= 0)
                return;

            // Batch remove avoids per-item O(n) shifts and repeated CollectionChanged events.
            LogEntries.RemoveLeading(excess);
        }

        private static IEnumerable<BackendOption> CreateBackendOptions(UsbBackends selected)
        {
            var seen = new HashSet<int>();

            foreach (UsbBackends value in Enum.GetValues(typeof(UsbBackends)))
            {
                var bits = (int)value;

                // Skip compound flags (multiple bits set)
                if ((bits & (bits - 1)) != 0)
                    continue;

                // Skip duplicates (same underlying value, different name)
                if (!seen.Add(bits))
                    continue;

                var name = Enum.GetName(typeof(UsbBackends), value);
                var isSelected = value == UsbBackends.Auto
                    ? selected == UsbBackends.Auto
                    : (selected & value) != 0;
                yield return new BackendOption(value, name, isSelected);
            }
        }

        private void OnBackendOptionChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(BackendOption.IsSelected) || IsBusy || _suppressBackendChange)
                return;

            _suppressBackendChange = true;
            try
            {
                if (!BackendOptions.Any(opt => opt.IsSelected))
                {
                    // Prevent having no backends selected.
                    BackendOptions.FirstOrDefault(v => v.Value == UsbBackends.Auto).IsSelected = true;
                }

                // if anything other than Auto is selected, uncheck Auto
                if (SelectedBackends != UsbBackends.Auto)
                {
                    var autoOption = BackendOptions.FirstOrDefault(opt => opt.Value == UsbBackends.Auto);
                    if (autoOption != null && autoOption.IsSelected)
                        autoOption.IsSelected = false;
                }
            }
            finally
            {
                _suppressBackendChange = false;
            }

            // Atomic update under discovery gate
            DfuDeviceDiscovery.ConfigureDefaults(o =>
            {
                o.AllowedBackends = SelectedBackends;
                o.ProbeDeviceInfo = _probeDeviceInfo;
            });

            _ = RefreshDevicesAsync();
        }

        // Predicate doesn't work because the CommandParameter is always null.
        // This is a known WPF issue with SelectedItems � the binding in XAML uses
        // PlacementTarget.SelectedItems which resolves only at execution time, not at CanExecute.
        // Enable for now (harmless).
        private bool CanCopySelectedLog(IList selectedItems) => true;

        private void ExecuteCopyLog(IList selectedItems)
        {
            if (selectedItems == null || selectedItems.Count == 0)
                return;

            // Handles either string items or objects (uses ToString()).
            var lines = selectedItems
                .Cast<object>()
                .Select(x => x?.ToString())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToArray();

            if (lines.Length == 0)
                return;

            _clipboardService.SetText(string.Join(Environment.NewLine, lines));
        }
        #endregion Helpers

        #region Settings
        private void LoadSettings()
        {
            var s = _settingsService.LoadOrDefault();
            FirmwareFilePath = s.FirmwareFilePath;
            IsAdvancedMode = s.IsAdvancedMode;
            IsReadEnabled = s.IsReadEnabled;
            IsWatcherEnabled = s.IsWatcherEnabled;
            IsMassEraseEnabled = s.IsMassEraseEnabled;
            MaxLogEntries = s.MaxLogEntries;

            EraseAllFlash = s.EraseAllFlash;
            VerifyAfterWrite = s.VerifyAfterWrite;
            ResetAfterWrite = s.ResetAfterWrite;

            _customWriteStartAddressHex = HexUtility.Normalize(string.IsNullOrWhiteSpace(s.WriteStartAddressHex)
                ? DefaultStartAddressHex
                : s.WriteStartAddressHex);

            if (string.IsNullOrWhiteSpace(_customWriteStartAddressHex))
                _customWriteStartAddressHex = DefaultStartAddressHex;

            OverrideStartAddress = s.OverrideStartAddress;

            ReadStartAddressHex = HexUtility.Normalize(s.ReadStartAddressHex);
            if (string.IsNullOrWhiteSpace(ReadStartAddressHex))
                ReadStartAddressHex = DefaultStartAddressHex;
            ReadSizeText = (s.ReadSizeBytes <= 0 ? 1024 : s.ReadSizeBytes).ToString();

            var savedBackends = s.SelectedBackends < 0
                ? DfuDiscoveryOptions.GetPlatformDefaultBackends()
                : (UsbBackends)s.SelectedBackends;
            var backendOptions = CreateBackendOptions(savedBackends).ToList();

            // Unsubscribe just in case this is called from something other than constructor.
            foreach (var existing in BackendOptions)
                existing.PropertyChanged -= OnBackendOptionChanged;

            BackendOptions.ReplaceRange(backendOptions);

            foreach (var opt in backendOptions)
                opt.PropertyChanged += OnBackendOptionChanged;
        }

        private void SaveSettings()
        {
            try
            {
                var s = new AppSettings
                {
                    FirmwareFilePath = FirmwareFilePath,
                    IsAdvancedMode = IsAdvancedMode,
                    IsReadEnabled = IsReadEnabled,
                    IsWatcherEnabled = IsWatcherEnabled,
                    IsMassEraseEnabled = IsMassEraseEnabled,
                    MaxLogEntries = MaxLogEntries,

                    EraseAllFlash = EraseAllFlash,
                    VerifyAfterWrite = VerifyAfterWrite,
                    ResetAfterWrite = ResetAfterWrite,

                    OverrideStartAddress = OverrideStartAddress,
                    WriteStartAddressHex = _customWriteStartAddressHex,

                    ReadStartAddressHex = ReadStartAddressHex,
                    ReadSizeBytes = int.TryParse(ReadSizeText, out var n) ? n : 1024,
                    SelectedBackends = (int)SelectedBackends
                };

                _settingsService.Save(s);
            }
            catch
            {
                // ignore
            }
        }
        #endregion Settings

        #region IDataErrorInfo
        public string Error => null;

        // Validate individual properties
        public string this[string columnName]
        {
            get
            {
                if (columnName == nameof(WriteStartAddressHex))
                {
                    return HexUtility.TryParse(WriteStartAddressHex, out _) ? null : "Invalid hex address";
                }

                if (columnName == nameof(ReadStartAddressHex))
                {
                    return HexUtility.TryParse(ReadStartAddressHex, out _) ? null : "Invalid hex address";
                }

                if (columnName == nameof(ReadSizeText))
                {
                    if (!int.TryParse(ReadSizeText, out var n) || n <= 0)
                        return "Invalid size";

                    return null;
                }

                return null;
            }
        }
        #endregion IDataErrorInfo

        #region IDisposable support       
        private bool _disposed = false;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                try
                {
                    if (_logFlushTimer != null)
                    {
                        _logFlushTimer.Stop();
                        _logFlushTimer.Tick -= OnLogFlushTimerTick;
                        _logFlushTimer = null;
                    }
                    if (_watcher != null)
                    {
                        _watcher.DeviceArrived -= OnDeviceArrived;
                        _watcher.DeviceRemoved -= OnDeviceRemoved;
                        _watcher.Stop();
                        _watcher.Dispose();
                        _watcher = null;
                    }
                    foreach (var opt in BackendOptions)
                        opt.PropertyChanged -= OnBackendOptionChanged;
                }
                catch
                {
                    // ignore
                }
                try { _deviceLock.Dispose(); } catch { /* ignore */ }
            }
            _disposed = true;
        }
        #endregion IDisposable support
    }
}
