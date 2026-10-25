using System.ComponentModel.Composition;
using System.Windows;

namespace NINA.Plugin.ClickToCenter.SlewAndCenterWithOffset {
    [Export(typeof(ResourceDictionary))]
    public partial class Datatemplate : ResourceDictionary {
        public Datatemplate() {
            InitializeComponent();
        }
    }
}