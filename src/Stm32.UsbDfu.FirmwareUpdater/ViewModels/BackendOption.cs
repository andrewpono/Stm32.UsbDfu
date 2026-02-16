using Anp.Stm32.UsbDfu.Configuration;
using System.ComponentModel;
using System.Runtime.CompilerServices;


namespace Anp.Stm32.UsbDfu.FirmwareUpdater.ViewModels
{
    // This is in ViewModels since it exists solely to bind to UI, and has no persistence role.
    public sealed class BackendOption : INotifyPropertyChanged
    {
        private bool _isSelected;

        public UsbBackends Value { get; }
        public string Name { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value)
                    return;

                _isSelected = value;
                OnPropertyChanged();
            }
        }

        public BackendOption(UsbBackends value, string name, bool isSelected)
        {
            Value = value;
            Name = name;
            _isSelected = isSelected;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
