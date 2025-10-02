using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;

namespace AutoFileSync {
    public partial class AutoFileSyncOptionsView : System.Windows.Controls.UserControl {
        public AutoFileSyncOptionsView() {
            InitializeComponent();
        }

        private void BrowseSourceFolder_Click(object sender, RoutedEventArgs e) {
            using (var dialog = new FolderBrowserDialog()) {
                dialog.Description = "Select the folder where NINA saves your images";
                dialog.ShowNewFolderButton = false;

                if (dialog.ShowDialog() == DialogResult.OK) {
                    var options = DataContext as AutoFileSyncOptions;
                    if (options != null) {
                        options.LocalSourcePath = dialog.SelectedPath;
                    }
                }
            }
        }

        private void BrowseServerPath_Click(object sender, RoutedEventArgs e) {
            using (var dialog = new FolderBrowserDialog()) {
                dialog.Description = "Select the server/network destination folder";
                dialog.ShowNewFolderButton = true;

                if (dialog.ShowDialog() == DialogResult.OK) {
                    var options = DataContext as AutoFileSyncOptions;
                    if (options != null) {
                        options.LocalDestinationPath = dialog.SelectedPath;
                    }
                }
            }
        }
    }
}