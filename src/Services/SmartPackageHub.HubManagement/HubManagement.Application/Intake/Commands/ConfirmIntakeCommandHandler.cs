using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;
using HubManagement.Application.Intake.DTOs;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Storage.Abstractions;
using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.Intake.Services;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;

namespace HubManagement.Application.Intake.Commands
{
    public sealed class ConfirmIntakeCommandHandler : CreateCommandHandler<ConfirmIntakeCommand, IntakeStatusResult<ConfirmIntakeResponse>>
    {
        private static readonly Action<ILogger, Guid, string?, Exception?> LogIntakeConfirmed =
            LoggerMessage.Define<Guid, string?>(
                LogLevel.Information,
                new EventId(1, nameof(ConfirmIntakeCommandHandler)),
                "Confirmed intake {IntakeId} for AWB {Awb}");

        private static readonly Action<ILogger, Guid, string?, Exception?> LogPhotoLinkFailed =
            LoggerMessage.Define<Guid, string?>(
                LogLevel.Warning,
                new EventId(2, nameof(ConfirmIntakeCommandHandler)),
                "Intake {IntakeId} saved but photo link failed for AWB {Awb}");

        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<HubManagement.Core.Hubs.Entities.User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<CourierAgent> _agents;
        private readonly IRepository<VacationHold> _vacationHolds;
        private readonly IRepository<MarketplaceReturnPolicy> _returnPolicies;
        private readonly IRepository<PackageCustodyHop> _custodyHops;
        private readonly IParcelPhotoStore _photos;
        private readonly IntakeNotificationChannel _queue;
        private readonly IFeatureFlags _featureFlags;
        private readonly ILogger<ConfirmIntakeCommandHandler> _logger;
        private readonly SocietyAccessService _societyAccess;
        private readonly SensitiveAuditWriter _audit;

        public ConfirmIntakeCommandHandler(
            IRepository<Package> packages,
            IRepository<PackageIntake> intakes,
            IRepository<PackageImage> images,
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IRepository<HubManagement.Core.Hubs.Entities.User> users,
            IRepository<UserSociety> userSocieties,
            IRepository<Shelf> shelves,
            IRepository<CourierAgent> agents,
            IRepository<VacationHold> vacationHolds,
            IRepository<MarketplaceReturnPolicy> returnPolicies,
            IRepository<PackageCustodyHop> custodyHops,
            IParcelPhotoStore photos,
            IntakeNotificationChannel queue,
            IFeatureFlags featureFlags,
            ILogger<ConfirmIntakeCommandHandler> logger,
            SocietyAccessService societyAccess,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _packages = packages;
            _intakes = intakes;
            _images = images;
            _residents = residents;
            _societies = societies;
            _users = users;
            _userSocieties = userSocieties;
            _shelves = shelves;
            _agents = agents;
            _vacationHolds = vacationHolds;
            _returnPolicies = returnPolicies;
            _custodyHops = custodyHops;
            _photos = photos;
            _queue = queue;
            _featureFlags = featureFlags;
            _logger = logger;
            _societyAccess = societyAccess;
            _audit = audit;
        }

        public override async Task<IntakeStatusResult<ConfirmIntakeResponse>> Handle(ConfirmIntakeCommand request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var payload = request.Request;
            var clientRequestId = IntakeText.Clean(payload.ClientRequestId, 80);
            var duplicateResult = await CheckDuplicateAsync(payload, clientRequestId, cancellationToken).ConfigureAwait(false);
            if (duplicateResult != null)
            {
                return duplicateResult;
            }

            var (awb, courier, name, tower, flat, trackingError) = await ValidateAndCleanTrackingAsync(payload).ConfigureAwait(false);
            if (trackingError != null)
            {
                return trackingError;
            }

            var (resident, matchedSocietyId, ambiguous, residentError) = await ResolveResidentAndSocietyAsync(payload, tower, flat).ConfigureAwait(false);
            if (residentError != null)
            {
                return residentError;
            }

            var (placed, resolvedResident, placementError) = await ResolvePlacementAsync(payload, resident, matchedSocietyId).ConfigureAwait(false);
            if (placementError != null)
            {
                return placementError;
            }

            if (placed is not null && _societyAccess.IsAccessBlocked(placed.SocietyId))
            {
                return new IntakeStatusResult<ConfirmIntakeResponse>(
                    403,
                    SocietyAccessService.BlockedMessage,
                    null);
            }

            // Shelf allocation is a separate staff step after courier intake.
            var matchStatus = DetermineMatchStatus(payload.MatchStatus, resolvedResident, ambiguous);

            return await PersistAndConfirmAsync(
                payload,
                placed!,
                resolvedResident,
                awb!,
                courier,
                name,
                tower,
                flat,
                matchStatus,
                clientRequestId,
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<(string? Awb, string? Courier, string? Name, string? Tower, string? Flat, IntakeStatusResult<ConfirmIntakeResponse>? Error)> ValidateAndCleanTrackingAsync(ConfirmIntakeRequest request)
        {
            var (awb, courier, name, tower, flat, trackingError) = ParseAndValidateTracking(request);
            if (trackingError != null)
            {
                var errorMessage = string.Equals(trackingError, "Tracking number is required", StringComparison.Ordinal)
                    ? "Tracking number is required"
                    : trackingError;
                return (null, null, null, null, null, new IntakeStatusResult<ConfirmIntakeResponse>(400, errorMessage, null));
            }

            awb = awb!.Trim();
            IntakeText.SplitUnit(ref tower, ref flat);
            tower = LabelTextParser.CleanTower(tower);
            flat = LabelTextParser.CleanFlat(flat);

            var conflictResult = await CheckAwbConflictAsync(awb).ConfigureAwait(false);
            if (conflictResult != null)
            {
                return (null, null, null, null, null, conflictResult);
            }

            return (awb, courier, name, tower, flat, null);
        }

        private async Task<(Placement? Placed, Resident? Resident, IntakeStatusResult<ConfirmIntakeResponse>? Error)> ResolvePlacementAsync(
            ConfirmIntakeRequest request,
            Resident? resident,
            Guid? matchedSocietyId)
        {
            var placed = await PackagePlacement.ResolveAsync(
                _residents,
                _societies,
                _users,
                _userSocieties,
                resident?.Id,
                matchedSocietyId ?? resident?.SocietyId,
                request.StaffUserId,
                requireResidentWhenSocietyMissing: false,
                knownResident: resident).ConfigureAwait(false);

            if (!placed.Succeeded)
            {
                return (null, null, new IntakeStatusResult<ConfirmIntakeResponse>(placed.Found ? 400 : 404, placed.Message, null));
            }

            return (placed, placed.Resident ?? resident, null);
        }

        private async Task<IntakeStatusResult<ConfirmIntakeResponse>?> CheckDuplicateAsync(
            ConfirmIntakeRequest request,
            string? clientRequestId,
            CancellationToken cancellationToken)
        {
            if (clientRequestId == null)
            {
                return null;
            }

            var prior = _intakes.FetchMulti(intake => intake.ClientRequestId == clientRequestId).FirstOrDefault();
            if (prior == null)
            {
                return null;
            }

            var priorPackage = await _packages.GetByIdAsync(prior.PackageId).ConfigureAwait(false);
            if (priorPackage == null)
            {
                return null;
            }

            var photoStored = false;
            try
            {
                photoStored = await LinkPhotoAsync(
                        IntakeText.Clean(request.ClientPhotoId, 80),
                        prior.Id,
                        priorPackage,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Idempotent replay must still return 200 if photo link cannot write.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogPhotoLinkFailed(_logger, prior.Id, priorPackage.CourierAwb, ex);
            }

            return new IntakeStatusResult<ConfirmIntakeResponse>(
                200,
                null,
                await MapAsync(prior, priorPackage, photoStored, null).ConfigureAwait(false));
        }

        private static (string? awb, string? courier, string? name, string? tower, string? flat, string? trackingError) ParseAndValidateTracking(ConfirmIntakeRequest request)
        {
            var tower = request.Tower;
            var flat = request.FlatNumber;
            var name = request.RecipientName;
            var courier = request.Courier;
            var awb = IntakeText.First(request.Awb, request.Barcode);

            if (string.IsNullOrWhiteSpace(awb) && !string.IsNullOrWhiteSpace(request.RawOcrText))
            {
                var parsed = LabelTextParser.Parse(request.RawOcrText);
                awb = IntakeText.First(awb, parsed.Awb);
                courier ??= parsed.Courier;
                name ??= parsed.RecipientName;
                tower ??= parsed.Tower;
                flat ??= parsed.FlatNumber;
            }

            var trackingError = HubPackageFactory.ValidateTracking(awb, 40);
            if (trackingError is null && string.IsNullOrWhiteSpace(courier))
                trackingError = "Courier is required.";
            return (awb, courier, name, tower, flat, trackingError);
        }

        private async Task<IntakeStatusResult<ConfirmIntakeResponse>?> CheckAwbConflictAsync(string awb)
        {
            var open = HubPackageFactory.FindOpen(_packages, awb);
            if (open == null)
            {
                return null;
            }

            var existingShelf = open.ShelfId is Guid existingShelfId
                ? (await _shelves.GetByIdAsync(existingShelfId).ConfigureAwait(false))?.Code
                : null;

            return new IntakeStatusResult<ConfirmIntakeResponse>(
                409,
                $"This AWB is already at the hub on shelf {existingShelf ?? "unassigned"} ({open.PkgNumber}).",
                null);
        }

        private async Task<(Resident? resident, Guid? matchedSocietyId, bool ambiguous, IntakeStatusResult<ConfirmIntakeResponse>? error)> ResolveResidentAndSocietyAsync(
            ConfirmIntakeRequest request,
            string? tower,
            string? flat)
        {
            Resident? resident = null;
            if (request.ResidentId is Guid residentId && residentId != Guid.Empty)
            {
                resident = await _residents.GetByIdAsync(residentId).ConfigureAwait(false);
                if (resident == null)
                {
                    return (null, null, false, new IntakeStatusResult<ConfirmIntakeResponse>(404, "Resident was not found.", null));
                }
            }

            var matchedSocietyId = request.SocietyId;
            var ambiguous = false;
            if (resident == null && tower != null && flat != null)
            {
                IEnumerable<Resident> directory = _residents.GetAll();
                if (matchedSocietyId is Guid societyFilter && societyFilter != Guid.Empty)
                    directory = directory.Where(row => row.SocietyId == societyFilter);

                var hits = ResidentMatcher.ByTowerAndFlat(directory.ToList(), tower, flat);
                if (hits.Count == 1)
                {
                    resident = hits[0];
                }
                else if (hits.Count > 1)
                {
                    ambiguous = true;
                    var societies = hits.Select(hit => hit.SocietyId).Distinct().ToList();
                    if (matchedSocietyId == null && societies.Count == 1)
                    {
                        matchedSocietyId = societies[0];
                    }
                }
            }

            return (resident, matchedSocietyId, ambiguous, null);
        }

        private static string DetermineMatchStatus(string? requestedStatus, Resident? resident, bool ambiguous)
        {
            var matchStatus = requestedStatus?.Trim().ToUpperInvariant();
            return matchStatus switch
            {
                "MATCHED" => "matched",
                "AMBIGUOUS" => "ambiguous",
                "MANUAL" => "manual",
                "MISSING" => "missing",
                _ when resident == null => ambiguous ? "ambiguous" : "missing",
                _ => "matched",
            };
        }

        private async Task<IntakeStatusResult<ConfirmIntakeResponse>> PersistAndConfirmAsync(
            ConfirmIntakeRequest request,
            Placement placed,
            Resident? resident,
            string awb,
            string? courier,
            string? name,
            string? tower,
            string? flat,
            string matchStatus,
            string? clientRequestId,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var pkgNumber = $"PKG-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
            if (request.IsCod && !_featureFlags.CashOnDelivery)
            {
                return new IntakeStatusResult<ConfirmIntakeResponse>(
                    400,
                    "Cash on delivery is disabled for this hub.",
                    null);
            }

            if (request.IsCod && (request.CodAmount is null or <= 0))
            {
                return new IntakeStatusResult<ConfirmIntakeResponse>(
                    400,
                    "COD amount is required when cash on delivery is enabled.",
                    null);
            }

            if (request.IsCod && resident == null)
            {
                return new IntakeStatusResult<ConfirmIntakeResponse>(
                    400,
                    "COD packages require a matched resident so they can approve the amount.",
                    null);
            }

            // Default category when staff leaves it blank — never "Intake for {name}".
            var category = string.IsNullOrWhiteSpace(request.Category) ? "Miscellaneous" : request.Category.Trim();
            var sellerName = IntakeText.Clean(request.SellerName, 100);

            // Check active vacation hold before accepting the parcel: reject when remaining
            // hold days >= seller/category return window (default 7d; non-returnable accepted).
            VacationHold? coveringHold = null;
            if (resident is not null)
            {
                coveringHold = await VacationHoldLookup.FindCoveringAsync(
                    _vacationHolds,
                    resident.Id,
                    now).ConfigureAwait(false);
                if (coveringHold is not null)
                {
                    var activePolicies = await _returnPolicies.ListAsync(
                        policy => policy.IsActive,
                        noTracking: true,
                        cancellationToken: cancellationToken).ConfigureAwait(false);
                    var holdCheck = VacationHoldReturnWindowGuard.Evaluate(
                        coveringHold,
                        now,
                        sellerName,
                        category,
                        activePolicies);
                    if (holdCheck.Blocked)
                    {
                        return new IntakeStatusResult<ConfirmIntakeResponse>(
                            409,
                            holdCheck.Reason,
                            null);
                    }
                }
            }

            // Always Received — shelf + OTP happen later via AssignShelf.
            var package = HubPackageFactory.Create(
                placed.SocietyId,
                resident,
                shelfId: null,
                placed.StaffUserId,
                awb,
                pkgNumber,
                courier,
                description: category,
                name,
                tower ?? resident?.TowerWing,
                flat ?? resident?.Unit?.Value,
                request.IsColdStorage,
                category: category,
                weight: request.Weight,
                length: request.Length,
                width: request.Width,
                height: request.Height,
                isCod: request.IsCod,
                codAmount: request.CodAmount,
                sellerName: sellerName);

            var agent = FindAgent(placed.SocietyId, courier);
            package.PackageIntake.RecordLabelScan(
                agent?.Id,
                now,
                matchStatus,
                IntakeText.Clean(request.RawOcrText, 4000),
                request.OcrElapsedMs,
                clientRequestId ?? string.Empty,
                IntakeText.Clean(request.Barcode, 40),
                request.IsDamaged,
                IntakeText.Clean(request.DamageNote, 240));

            // Packages arriving during an active vacation hold stay at the hub (no door delivery).
            if (coveringHold is not null)
                package.ApplyVacationHold(coveringHold.Id);

            _packages.Insert(package);
            var staffName = placed.StaffUsername;
            if (string.IsNullOrWhiteSpace(staffName))
            {
                staffName = await PackageCustodyRecorder
                    .ResolveUsernameAsync(_users, package.StaffUserId, cancellationToken)
                    .ConfigureAwait(false);
            }
            PackageCustodyRecorder.RecordReceivedAtHub(_custodyHops, package, staffName);

            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            var photoStored = false;
            try
            {
                photoStored = await LinkPhotoAsync(
                        IntakeText.Clean(request.ClientPhotoId, 80),
                        package.PackageIntake.Id,
                        package,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Photo link must not fail an already-committed intake.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogPhotoLinkFailed(_logger, package.PackageIntake.Id, awb, ex);
            }
            // Only COD needs an immediate resident notice (approve/reject). Pickup OTP waits for shelving.
            if (request.IsCod)
                _queue.Enqueue(package.PackageIntake.Id);
            LogIntakeConfirmed(_logger, package.PackageIntake.Id, awb, null);
            return new IntakeStatusResult<ConfirmIntakeResponse>(
                200,
                null,
                await MapAsync(package.PackageIntake, package, photoStored, resident).ConfigureAwait(false));
        }

        private CourierAgent? FindAgent(Guid societyId, string? courier)
        {
            if (string.IsNullOrWhiteSpace(courier))
                return null;

            // Society-scoped only — never scan every courier agent row.
            return _agents
                .FetchMulti(agent => agent.SocietyId == societyId && agent.IsActive, noTracking: true)
                .AsEnumerable()
                .FirstOrDefault(agent =>
                    !string.IsNullOrWhiteSpace(agent.CarrierName) &&
                    (courier.Contains(agent.CarrierName, StringComparison.OrdinalIgnoreCase) ||
                     agent.CarrierName.Contains(courier, StringComparison.OrdinalIgnoreCase)));
        }

        private async Task<bool> LinkPhotoAsync(
            string? clientPhotoId,
            Guid intakeId,
            Package package,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(clientPhotoId) || !Guid.TryParse(clientPhotoId, out _))
                return false;

            // LinkAsync writes the storage link once when intake/package ids are known.
            var linked = await IntakePhotoLinker
                .LinkAsync(_photos, _images, clientPhotoId, intakeId, package.Id, cancellationToken)
                .ConfigureAwait(false);
            if (linked.Inserted)
            {
                _audit.Stage(
                    package.SocietyId,
                    package.StaffUserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoCaptured,
                    new { kind = "arrival", intakeId });
                await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            return linked.Linked;
        }

        private async Task<ConfirmIntakeResponse> MapAsync(PackageIntake intake, Package package, bool photoStored, Resident? knownResident)
        {
            // Intake confirm never issues pickup OTP (shelving does). Skip OTP/notification table scans.
            ResidentMatchDto? resident = null;
            if (knownResident != null && package.ResidentId == knownResident.Id)
            {
                resident = ResidentMatcher.ToDto(knownResident);
            }
            else if (package.ResidentId is Guid residentId)
            {
                var row = await _residents.GetByIdAsync(residentId).ConfigureAwait(false);
                if (row != null)
                    resident = ResidentMatcher.ToDto(row);
            }

            var shelfCode = package.ShelfId is Guid shelfId
                ? (await _shelves.GetByIdAsync(shelfId).ConfigureAwait(false))?.Code ?? string.Empty
                : string.Empty;

            return new ConfirmIntakeResponse
            {
                IntakeId = intake.Id,
                PackageId = package.Id,
                PkgNumber = package.PkgNumber,
                Awb = package.CourierAwb,
                Courier = package.CourierPartner,
                SellerName = package.SellerName,
                ShelfCode = shelfCode,
                Status = package.Status.ToString(),
                IsCod = package.IsCod,
                CodAmount = package.CodAmount,
                CodApprovalStatus = package.CodApprovalStatus.ToString(),
                PickupOtp = string.Empty,
                PickupQrPayload = string.Empty,
                NotificationStatus = "Queued",
                MatchStatus = intake.MatchStatus,
                PhotoStored = photoStored,
                Resident = resident
            };
        }
    }
}
