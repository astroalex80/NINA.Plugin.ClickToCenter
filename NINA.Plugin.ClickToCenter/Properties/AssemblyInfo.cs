using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// [MANDATORY] The following GUID is used as a unique identifier of the plugin. Generate a fresh one for your plugin!
[assembly: Guid("63b06a01-bc90-4ca2-a0a4-db280b2f3b72")]

// [MANDATORY] The assembly versioning
//Should be incremented for each new release build of a plugin
[assembly: AssemblyVersion("1.2.0.1")]
[assembly: AssemblyFileVersion("1.2.0.1")]

// [MANDATORY] The name of your plugin
[assembly: AssemblyTitle("Click To Center")]
// [MANDATORY] A short description of your plugin
[assembly: AssemblyDescription("A new dockable window for slewing and centering the mount on a selected point in the image. Additionally the target coordinates can be send to the Framing Assistant tab.")]

// The following attributes are not required for the plugin per se, but are required by the official manifest meta data

// Your name
[assembly: AssemblyCompany("Alexander Wrede @astro_alex80")]
// The product name that this plugin is part of
[assembly: AssemblyProduct("Click To Center")]
[assembly: AssemblyCopyright("Copyright © 2026 Alexander Wrede @astro_alex80")]

// The minimum Version of N.I.N.A. that this plugin is compatible with
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.0.0.2017")]

// The license your plugin code is using
[assembly: AssemblyMetadata("License", "MPL-2.0")]
// The url to the license
[assembly: AssemblyMetadata("LicenseURL", "https://www.mozilla.org/en-US/MPL/2.0/")]
// The repository where your pluggin is hosted
[assembly: AssemblyMetadata("Repository", "https://github.com/astroalex80/NINA.Plugin.ClickToCenter/")]

// The following attributes are optional for the official manifest meta data

//[Optional] Your plugin homepage URL - omit if not applicaple
[assembly: AssemblyMetadata("Homepage", "https://github.com/astroalex80/NINA.Plugin.ClickToCenter/blob/master/README.md")]

//[Optional] Common tags that quickly describe your plugin
[assembly: AssemblyMetadata("Tags", "Centering, Plate-solving")]

//[Optional] A link that will show a log of all changes in between your plugin's versions
[assembly: AssemblyMetadata("ChangelogURL", "")]

//[Optional] The url to a featured logo that will be displayed in the plugin list next to the name
[assembly: AssemblyMetadata("FeaturedImageURL", "")]
//[Optional] A url to an example screenshot of your plugin in action
[assembly: AssemblyMetadata("ScreenshotURL", "https://raw.githubusercontent.com/astroalex80/NINA.Plugin.ClickToCenter/refs/heads/master/NINA.Plugin.ClickToCenter/screenshot.PNG")]
//[Optional] An additional url to an example example screenshot of your plugin in action
[assembly: AssemblyMetadata("AltScreenshotURL", "")]
//[Optional] An in-depth description of your plugin
[assembly: AssemblyMetadata("LongDescription", @"Select a target by right-clicking on the current image in the Click to Center dockable and hit slew and center.

The plugin plate-solves the current image, converts the selected pixel position to RA/Dec coordinates, and runs a centering routine to slew/center the telescope to these coordinates. 

Additionally you can send the coordinates of the image center or the crosshair position to the framing wizard.

The new 'Slew and Center with offset' sequencer instruction has been designed primarily for spectroscopy setups where the spectrograph slit is mechanically offset from the acquisition camera's center. 

The instruction slews to the target, performs a plate solve, and calculates adjusted coordinates based on the specified X/Y pixel offsets, accounting for image rotation and meridian flips.

It then performs Slew and Center, using the Pointing Tolerance (px) to define the maximum acceptable positioning error.
The offset is defined relative to the camera's pixel axes (X positive to the right, Y positive downward), independent of the camera's position angle.

This allows a fixed mechanical offset between the acquisition camera and spectrograph slit to be compensated.")]

// Setting ComVisible to false makes the types in this assembly not visible
// to COM components.  If you need to access a type in this assembly from
// COM, set the ComVisible attribute to true on that type.
[assembly: ComVisible(false)]
// [Unused]
[assembly: AssemblyConfiguration("")]
// [Unused]
[assembly: AssemblyTrademark("")]
// [Unused]
[assembly: AssemblyCulture("")]