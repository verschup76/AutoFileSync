using NINA.Core.Utility;
using NINA.Plugin;
using System;
using System.ComponentModel;
using System.Windows.Forms;
using System.Windows.Input;

namespace AutoFileSync {
    public class AutoFileSyncOptionsViewModel : BaseINPC {
        private readonly AutoFileSyncOptions options;
        private readonly Action saveCallback;
        private string saveStatus = "";

        public AutoFileSyncOptionsViewModel(AutoFileSyncOptions options, Action saveCallback) {
            this.options = options;
            this.saveCallback = saveCallback;

            BrowseSourceCommand = new RelayCommand(BrowseSource);
            BrowseDestinationCommand = new RelayCommand(BrowseDestination);
            SaveSettingsCommand = new RelayCommand(SaveSettings);
        }

        public string SaveStatus { get => saveStatus; set { saveStatus = value; RaisePropertyChanged(); } }

        public string LocalSourcePath { get => options.LocalSourcePath; set { options.LocalSourcePath = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string LocalDestinationPath { get => options.LocalDestinationPath; set { options.LocalDestinationPath = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string GoogleDriveFolderPath { get => options.GoogleDriveFolderPath; set { options.GoogleDriveFolderPath = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string OneDriveFolderPath { get => options.OneDriveFolderPath; set { options.OneDriveFolderPath = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string GoogleClientId { get => options.GoogleClientId; set { options.GoogleClientId = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string GoogleClientSecret { get => options.GoogleClientSecret; set { options.GoogleClientSecret = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public string OneDriveClientId { get => options.OneDriveClientId; set { options.OneDriveClientId = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public bool EnableLocalCopy { get => options.EnableLocalCopy; set { options.EnableLocalCopy = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public bool EnableGoogleDrive { get => options.EnableGoogleDrive; set { options.EnableGoogleDrive = value; RaisePropertyChanged(); SaveStatus = ""; } }
        public bool EnableOneDrive { get => options.EnableOneDrive; set { options.EnableOneDrive = value; RaisePropertyChanged(); SaveStatus = ""; } }

        /// <summary>Canonical source of truth.</summary>
        public BackupMode BackupMode {
            get => options.BackupMode;
            set {
                if (options.BackupMode != value) {
                    options.BackupMode = value;
                    RaisePropertyChanged();                 // BackupMode
                    RaisePropertyChanged(nameof(IsCopyMode));
                    RaisePropertyChanged(nameof(IsMoveMode));
                    RaisePropertyChanged(nameof(MoveInsteadOfCopy)); // legacy sync
                    SaveStatus = "";
                }
            }
        }

        /// <summary>Bind radios directly to these two booleans (no converter required).</summary>
        public bool IsCopyMode {
            get => BackupMode == BackupMode.Copy;
            set {
                if (value) BackupMode = BackupMode.Copy;   // setting true flips the enum
                else if (BackupMode == BackupMode.Copy)     // avoid leaving both unchecked
                    RaisePropertyChanged();                 // no-op refresh
            }
        }

        public bool IsMoveMode {
            get => BackupMode == BackupMode.Move;
            set {
                if (value) BackupMode = BackupMode.Move;
                else if (BackupMode == BackupMode.Move)
                    RaisePropertyChanged();
            }
        }

        // Legacy wrapper (kept for older JSON or bindings elsewhere)
        [Obsolete("Bind to IsCopyMode/IsMoveMode or BackupMode. This mirrors the enum for backward compatibility.")]
        public bool MoveInsteadOfCopy {
            get => options.MoveInsteadOfCopy;
            set {
                if (options.MoveInsteadOfCopy != value) {
                    options.MoveInsteadOfCopy = value;      // updates enum internally
                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(BackupMode));
                    RaisePropertyChanged(nameof(IsCopyMode));
                    RaisePropertyChanged(nameof(IsMoveMode));
                    SaveStatus = "";
                }
            }
        }

        public ICommand BrowseSourceCommand { get; }
        public ICommand BrowseDestinationCommand { get; }
        public ICommand SaveSettingsCommand { get; }

        private void BrowseSource(object _) {
            using var dialog = new FolderBrowserDialog {
                Description = "Select the folder where NINA saves your images",
                ShowNewFolderButton = true
            };
            if (!string.IsNullOrEmpty(LocalSourcePath)) dialog.SelectedPath = LocalSourcePath;
            if (dialog.ShowDialog() == DialogResult.OK) LocalSourcePath = dialog.SelectedPath;
        }

        private void BrowseDestination(object _) {
            using var dialog = new FolderBrowserDialog {
                Description = "Select the backup destination folder",
                ShowNewFolderButton = true
            };
            if (!string.IsNullOrEmpty(LocalDestinationPath)) dialog.SelectedPath = LocalDestinationPath;
            if (dialog.ShowDialog() == DialogResult.OK) LocalDestinationPath = dialog.SelectedPath;
        }

        private void SaveSettings(object _) {
            saveCallback?.Invoke();
            SaveStatus = "Settings saved successfully!";
            System.Threading.Tasks.Task.Delay(3000).ContinueWith(__ => SaveStatus = "");
        }
    }
}
