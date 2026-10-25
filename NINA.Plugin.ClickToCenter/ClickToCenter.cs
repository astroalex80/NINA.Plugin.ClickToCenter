using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Image.ImageData;
using NINA.Plugin;
using NINA.Plugin.ClickToCenter.Properties;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Settings = NINA.Plugin.ClickToCenter.Properties.Settings;

namespace NINA.Plugin.ClickToCenter {
   
    [Export(typeof(IPluginManifest))]
    public class ClickToCenter : PluginBase, INotifyPropertyChanged {
        private readonly IPluginOptionsAccessor pluginSettings;
        private readonly IProfileService profileService;

        [ImportingConstructor]
        public ClickToCenter(IProfileService profileService, IOptionsVM options) {

            this.pluginSettings = new PluginOptionsAccessor(profileService, Guid.Parse(this.Identifier));
            this.profileService = profileService;
            
            //// React on a changed profile
            profileService.ProfileChanged += ProfileService_ProfileChanged;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public override Task Teardown() {
            // Make sure to unregister an event when the object is no longer in use. Otherwise garbage collection will be prevented.
            profileService.ProfileChanged -= ProfileService_ProfileChanged;
            return base.Teardown();
        }

        private void ProfileService_ProfileChanged(object sender, EventArgs e) {
            // Rase the event that this profile specific value has been changed due to the profile switch
            RaisePropertyChanged(nameof(OffsetX));
            RaisePropertyChanged(nameof(OffsetY));
        }

        public string OffsetX {
            get {
                return pluginSettings.GetValueString(nameof(OffsetX), string.Empty);
            }
            set {
                pluginSettings.SetValueString(nameof(OffsetX), value);
                RaisePropertyChanged();
            }
        }

        public string OffsetY {
            get {
                return pluginSettings.GetValueString(nameof(OffsetY), string.Empty);
            }
            set {
                pluginSettings.SetValueString(nameof(OffsetY), value);
                RaisePropertyChanged();
            }
        }

        protected void RaisePropertyChanged([CallerMemberName] string propertyName = null) {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

    }
}
