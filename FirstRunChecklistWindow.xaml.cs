#nullable enable
using System.Windows;

namespace AutoFileSync {
    public partial class FirstRunChecklistWindow : Window {
        public FirstRunChecklistWindow(FirstRunChecklistViewModel vm) {
            InitializeComponent();
            DataContext = vm;
            vm.RequestClose += (_, __) => this.DialogResult = true;
        }
    }
}
