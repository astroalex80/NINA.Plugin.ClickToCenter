using Newtonsoft.Json;
using NINA.Astrometry;
using NINA.Core.Locale;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Validations;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NINA.Plugin.ClickToCenter.Properties;
using Accord.IO;

namespace NINA.Plugin.ClickToCenter.ClickToCenterSequenceItems {
    [ExportMetadata("Name", "Slew and Center with Offset")]
    [ExportMetadata("Description", "Slew to target, solve position angle and pixelscale, then center on target coordinates altered by the given offset")]
    [ExportMetadata("Icon", "PlatesolveSVG")]
    [ExportMetadata("Category", "Lbl_SequenceCategory_Telescope")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class SlewAndCenterWithOffsetInstruction : SequenceItem, IValidatable {
        private readonly IProfileService profileService;
        private readonly ITelescopeMediator telescopeMediator;
        private readonly IImagingMediator imagingMediator;
        private readonly IFilterWheelMediator filterWheelMediator;
        private readonly IGuiderMediator guiderMediator;
        private readonly IDomeMediator domeMediator;
        private readonly IDomeFollower domeFollower;
        private readonly IPlateSolverFactory plateSolverFactory;
        private readonly IWindowServiceFactory windowServiceFactory;

        public PlateSolvingStatusVM PlateSolveStatusVM { get; } = new PlateSolvingStatusVM();

        [ImportingConstructor]
        public SlewAndCenterWithOffsetInstruction(
            IProfileService profileService,
            ITelescopeMediator telescopeMediator,
            IImagingMediator imagingMediator,
            IFilterWheelMediator filterWheelMediator,
            IGuiderMediator guiderMediator,
            IDomeMediator domeMediator,
            IDomeFollower domeFollower,
            IPlateSolverFactory plateSolverFactory,
            IWindowServiceFactory windowServiceFactory) {
            this.profileService = profileService;
            this.telescopeMediator = telescopeMediator;
            this.imagingMediator = imagingMediator;
            this.filterWheelMediator = filterWheelMediator;
            this.guiderMediator = guiderMediator;
            this.domeMediator = domeMediator;
            this.domeFollower = domeFollower;
            this.plateSolverFactory = plateSolverFactory;
            this.windowServiceFactory = windowServiceFactory;
            Coordinates = new InputCoordinates();
        }

        private SlewAndCenterWithOffsetInstruction(SlewAndCenterWithOffsetInstruction cloneMe)
            : this(cloneMe.profileService, cloneMe.telescopeMediator, cloneMe.imagingMediator,
                   cloneMe.filterWheelMediator, cloneMe.guiderMediator, cloneMe.domeMediator,
                   cloneMe.domeFollower, cloneMe.plateSolverFactory, cloneMe.windowServiceFactory) {
            CopyMetaData(cloneMe);
            Coordinates = cloneMe.Coordinates?.Clone();
            XOffsetPx = cloneMe.XOffsetPx;
            YOffsetPx = cloneMe.YOffsetPx;
        }

        public override object Clone() {
            return new SlewAndCenterWithOffsetInstruction(this) {
                Coordinates = Coordinates?.Clone(),
                XOffsetPx = XOffsetPx,
                YOffsetPx = YOffsetPx
            };
        }

        private bool inherited;
        [JsonProperty]
        public bool Inherited {
            get => inherited;
            set { inherited = value; RaisePropertyChanged(); }
        }

        [JsonProperty]
        public InputCoordinates Coordinates { get; set; }

        private int xOffsetPx;

        [JsonProperty]
        public int XOffsetPx {
            get => xOffsetPx;
            set { xOffsetPx = value; RaisePropertyChanged(); }
        }

        private int yOffsetPx;

        [JsonProperty]
        public int YOffsetPx {
            get => yOffsetPx;
            set { yOffsetPx = value; RaisePropertyChanged(); }
        }

        private int thresholdPx;

        [JsonProperty]
        public int ThresholdPx {
            get => thresholdPx;
            set { thresholdPx = value; RaisePropertyChanged(); }
        }


        private IList<string> issues = new List<string>();
        public IList<string> Issues {
            get => issues;
            set { issues = value; RaisePropertyChanged(); }
        }

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
            if (telescopeMediator.GetInfo().AtPark) {
                Notification.ShowError(Loc.Instance["LblTelescopeParkedWarning"]);
                throw new SequenceEntityFailedException(Loc.Instance["LblTelescopeParkedWarning"]);
            }

            if (Inherited) {
                var context = ItemUtility.RetrieveContextCoordinates(Parent);
                if (context != null) Coordinates.Coordinates = context.Coordinates;
            }

            if (Coordinates?.Coordinates == null)
                throw new SequenceEntityFailedException("No target coordinates available.");

            var targetCoordinates = Coordinates.Coordinates;
            var service = windowServiceFactory.Create();
            progress = PlateSolveStatusVM.CreateLinkedProgress(progress);
            service.Show(PlateSolveStatusVM, "Slew and Center with Offset",
                System.Windows.ResizeMode.CanResize, System.Windows.WindowStyle.ToolWindow);

            bool stoppedGuiding = false;
            try {
                stoppedGuiding = await guiderMediator.StopGuiding(token);

                // Phase 1: Slew to ORIGINAL target coordinates.
                progress?.Report(new ApplicationStatus { Status = Loc.Instance["LblSlew"] });
                await telescopeMediator.SlewToCoordinatesAsync(targetCoordinates, token);
                await SynchronizeDome(progress);
                token.ThrowIfCancellationRequested();

                // Phase 2: One capture solve only; NO centering and NO sync.
                progress?.Report(new ApplicationStatus { Status = "Plate solving initial position" });
                var initialSolve = await SolveInitialPosition(progress, token);
                if (initialSolve.Success == false)
                    throw new SequenceEntityFailedException(Loc.Instance["LblPlatesolveFailed"]);
                //if (!double.IsFinite(initialSolve.Pixscale) || initialSolve.Pixscale <= 0 ||
                //    !double.IsFinite(initialSolve.PositionAngle))
                //    throw new SequenceEntityFailedException("Plate solve returned invalid pixel scale or orientation.");

                // Phase 3: Offset is relative to ORIGINAL target, not solved image center.

                //var shiftedCoordinates = targetCoordinates.Shift(
                //    XOffsetPx, // arcsec to degrees
                //    YOffsetPx, // arcsec to degrees
                //    initialSolve.PositionAngle,
                //    initialSolve.Pixscale,
                //    initialSolve.Pixscale,
                //    NINA.Astrometry.Coordinates.ProjectionType.Stereographic);

                var shiftedCoordinates = CalculateOffsetCoordinates(
                    targetCoordinates,
                    initialSolve,
                    XOffsetPx,
                    YOffsetPx
                );

                //double deltaXDeg = AstroUtil.ArcsecToDegree(XOffsetPx * initialSolve.Pixscale);
                //double deltaYDeg = AstroUtil.ArcsecToDegree(YOffsetPx * initialSolve.Pixscale);
                //var shiftedCoordinates = targetCoordinates.Shift(
                //    deltaXDeg, deltaYDeg, initialSolve.PositionAngle,
                //    NINA.Astrometry.Coordinates.ProjectionType.Stereographic);

                Logger.Info($"SlewAndCenterWithOffset: Target={targetCoordinates}, " +
                            $"Offset=({XOffsetPx}, {YOffsetPx}) px, " +
                            $"Scale={initialSolve.Pixscale} arcsec/px, " +
                            $"PositionAngle={initialSolve.PositionAngle} deg, " +
                            $"Shifted target={shiftedCoordinates}");

                // Phase 4: Standard N.I.N.A. iterative centering, now on SHIFTED target.
                progress?.Report(new ApplicationStatus { Status = "Centering on shifted coordinates" });
                var centerResult = await CenterOn(shiftedCoordinates, initialSolve.Pixscale, progress, token);
                if (!centerResult.Success)
                    throw new SequenceEntityFailedException(Loc.Instance["LblPlatesolveFailed"]);
            } finally {
                if (stoppedGuiding) {
                    try {
                        var restarted = await guiderMediator.StartGuiding(false, progress, token);
                        if (!restarted) Logger.Error("Failed to resume guiding after SlewAndCenterWithOffset");
                    } catch (Exception ex) {
                        Logger.Error("Failed to resume guiding after SlewAndCenterWithOffset", ex);
                    }
                }
                service.DelayedClose(TimeSpan.FromSeconds(10));
            }
        }

        private async Task SynchronizeDome(IProgress<ApplicationStatus> progress) {
            var domeInfo = domeMediator.GetInfo();
            if (domeInfo.Connected && domeInfo.CanSetAzimuth && !domeFollower.IsFollowing) {
                progress?.Report(new ApplicationStatus { Status = Loc.Instance["LblSynchronizingDome"] });
                if (!await domeFollower.TriggerTelescopeSync()) {
                    Notification.ShowWarning(Loc.Instance["LblDomeSyncFailureDuringCentering"]);
                    Logger.Warning("Dome synchronization failed; continuing");
                }
            }
        }

        private CaptureSequence CreateSolveCapture() {
            var s = profileService.ActiveProfile.PlateSolveSettings;
            var seq = new CaptureSequence(s.ExposureTime, CaptureSequence.ImageTypes.SNAPSHOT,
                s.Filter, new BinningMode(s.Binning, s.Binning), 1);
            seq.Gain = s.Gain;
            return seq;
        }

        private async Task<PlateSolveResult> SolveInitialPosition(
            IProgress<ApplicationStatus> progress, CancellationToken token) {
            var s = profileService.ActiveProfile.PlateSolveSettings;
            var solver = plateSolverFactory.GetCaptureSolver(
                plateSolverFactory.GetPlateSolver(s),
                plateSolverFactory.GetBlindSolver(s), imagingMediator, filterWheelMediator);
            var parameter = new CaptureSolverParameter {
                Attempts = s.NumberOfAttempts,
                Binning = s.Binning,
                Coordinates = telescopeMediator.GetCurrentPosition(),
                DownSampleFactor = s.DownSampleFactor,
                FocalLength = profileService.ActiveProfile.TelescopeSettings.FocalLength,
                MaxObjects = s.MaxObjects,
                PixelSize = profileService.ActiveProfile.CameraSettings.PixelSize,
                ReattemptDelay = TimeSpan.FromMinutes(s.ReattemptDelay),
                Regions = s.Regions,
                SearchRadius = s.SearchRadius,
                BlindFailoverEnabled = s.BlindFailoverEnabled
            };
            return await solver.Solve(CreateSolveCapture(), parameter,
                PlateSolveStatusVM.Progress, progress, token);
        }

        private async Task<PlateSolveResult> CenterOn(
            NINA.Astrometry.Coordinates shiftedCoordinates, double pixscale, IProgress<ApplicationStatus> progress, CancellationToken token) {

            // Same order and parameters as N.I.N.A. Center.cs.
            progress?.Report(new ApplicationStatus { Status = Loc.Instance["LblSlew"] });
            await telescopeMediator.SlewToCoordinatesAsync(shiftedCoordinates, token);
            await SynchronizeDome(progress);
            token.ThrowIfCancellationRequested();

            var s = profileService.ActiveProfile.PlateSolveSettings;

            var thresholdArcmin= 1.0;

            if(ThresholdPx > 0) {
                thresholdArcmin = ThresholdPx * pixscale / 60; //arcmin
            } else {
                thresholdArcmin = s.Threshold;
            }

            var solver = plateSolverFactory.GetCenteringSolver(
                plateSolverFactory.GetPlateSolver(s),
                plateSolverFactory.GetBlindSolver(s), imagingMediator,
                telescopeMediator, filterWheelMediator, domeMediator, domeFollower);
            var parameter = new CenterSolveParameter {
                Attempts = s.NumberOfAttempts,
                Binning = s.Binning,
                Coordinates = shiftedCoordinates,
                DownSampleFactor = s.DownSampleFactor,
                FocalLength = profileService.ActiveProfile.TelescopeSettings.FocalLength,
                MaxObjects = s.MaxObjects,
                PixelSize = profileService.ActiveProfile.CameraSettings.PixelSize,
                ReattemptDelay = TimeSpan.FromMinutes(s.ReattemptDelay),
                Regions = s.Regions,
                SearchRadius = s.SearchRadius,
                Threshold = thresholdArcmin,
                NoSync = profileService.ActiveProfile.TelescopeSettings.NoSync,
                BlindFailoverEnabled = s.BlindFailoverEnabled
            };
            return await solver.Center(CreateSolveCapture(), parameter,
                PlateSolveStatusVM.Progress, progress, token);
        }




        private static Coordinates CalculateOffsetCoordinates(
            Coordinates target,
            PlateSolveResult solveResult,
            double xOffsetPx,
            double yOffsetPx) {

            const double DegToRad = Math.PI / 180.0;
            const double RadToDeg = 180.0 / Math.PI;

            // Pixel scale in degrees per pixel
            double scale = solveResult.Pixscale / 3600.0;

            // Position angle in radians
            double pa = solveResult.PositionAngle * DegToRad;

            double cosPA = Math.Cos(pa);
            double sinPA = Math.Sin(pa);

            double flip = solveResult.Flipped ? -1.0 : 1.0;

            // Screen coordinates:
            // Origin top-left
            // X positive right
            // Y positive down
            //
            // Convert screen Y to FITS Y (positive up).
            //double dx = xOffsetPx;
            //double dy = -yOffsetPx;

            // Transform desired image-center displacement
            // into celestial tangent-plane coordinates.
            //
            // The offset is defined along the image pixel axes,
            // independent of camera rotation.
            double xiDeg = scale * (
                -flip * xOffsetPx * cosPA
                - yOffsetPx * sinPA
            );

            double etaDeg = scale * (
                flip * xOffsetPx * sinPA
                - yOffsetPx * cosPA);

            // Original target is the projection center.
            double ra0 = target.RADegrees * DegToRad;
            double dec0 = target.Dec * DegToRad;

            double xi = xiDeg * DegToRad;
            double eta = etaDeg * DegToRad;

            // Inverse gnomonic (TAN) projection
            double denominator =
                Math.Cos(dec0) - eta * Math.Sin(dec0);

            double ra = ra0 + Math.Atan2(
                xi,
                denominator
            );

            double dec = Math.Atan2(
                Math.Sin(dec0) + eta * Math.Cos(dec0),
                Math.Sqrt(
                    denominator * denominator + xi * xi
                )
            );

            // Normalize RA to 0..360 degrees
            double raDeg = AstroUtil.EuclidianModulus(
                ra * RadToDeg, 360.0
            );

            double decDeg = dec * RadToDeg;

            return new Coordinates(
                raDeg,
                decDeg,
                target.Epoch,
                Astrometry.Coordinates.RAType.Degrees
            );
        }


        public override void AfterParentChanged() {
            var context = ItemUtility.RetrieveContextCoordinates(Parent);
            if (context != null) {
                Coordinates.Coordinates = context.Coordinates;
                Inherited = true;
            } else {
                Inherited = false;
            }
            Validate();
        }

        public bool Validate() {
            var errors = new List<string>();
            if (!telescopeMediator.GetInfo().Connected)
                errors.Add(Loc.Instance["LblTelescopeNotConnected"]);
            if (Coordinates?.Coordinates == null)
                errors.Add("Target coordinates are missing");
            Issues = errors;
            return errors.Count == 0;
        }

        public override string ToString() =>
            $"Category: {Category}, Item: {nameof(SlewAndCenterWithOffsetInstruction)}, " +
            $"Coordinates: {Coordinates?.Coordinates}, Offset: ({XOffsetPx}, {YOffsetPx}) px";
    }

}
