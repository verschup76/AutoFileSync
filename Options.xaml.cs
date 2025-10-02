using System.ComponentModel.Composition;
using System.Windows;

namespace Verschup.NINA.Autofilesync {
    [Export(typeof(ResourceDictionary))]
    public partial class Options : ResourceDictionary {
        public Options() {
            InitializeComponent();
        }
    }
}