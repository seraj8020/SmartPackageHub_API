using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Domains.Abstractions.Entities;
using SmartPackageHub.HubManagement.Infrastructure.Configurations;

namespace SmartPackageHub.HubManagement.Infrastructure
{
    public sealed class HubDbContext : DbContext
    {
        // Pooling forbids mutating options in OnConfiguring — configure logging in AddDbContextPool instead.
        public HubDbContext(DbContextOptions<HubDbContext> options) : base(options)
        {
        }

        public DbSet<Society> Societies { get; set; }
        public DbSet<SocietyCarrierReturnPolicy> SocietyCarrierReturnPolicies { get; set; }
        public DbSet<MarketplaceReturnPolicy> MarketplaceReturnPolicies { get; set; }
        public DbSet<SocietyDeliverySlotWindow> SocietyDeliverySlotWindows { get; set; }
        public DbSet<Resident> Residents { get; set; }
        public DbSet<Package> Packages { get; set; }
        public DbSet<PackageIntake> PackageIntakes { get; set; }
        public DbSet<PackageImage> PackageImages { get; set; }
        public DbSet<PackageReturn> PackageReturns { get; set; }
        public DbSet<PackageReturnImage> PackageReturnImages { get; set; }
        public DbSet<PackageDeliveryEvidence> PackageDeliveryEvidence { get; set; }
        public DbSet<PackageCustodyHop> PackageCustodyHops { get; set; }
        public DbSet<Route> Routes { get; set; }
        public DbSet<RouteStop> RouteStops { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserSociety> UsersSocieties { get; set; }
        public DbSet<Shelf> Shelves { get; set; }
        public DbSet<ShelfAssignIdempotency> ShelfAssignIdempotency { get; set; }
        public DbSet<Delivery> Deliveries { get; set; }
        public DbSet<DeliverySlot> DeliverySlots { get; set; }
        public DbSet<Membership> Memberships { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<OtpLog> OTPLogs { get; set; }
        public DbSet<AnalyticsDaily> AnalyticsDailies { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<ConsentLog> ConsentLogs { get; set; }
        public DbSet<DataSubjectErasureRequest> DataSubjectErasureRequests { get; set; }
        public DbSet<DataSubjectRightsRequest> DataSubjectRightsRequests { get; set; }
        public DbSet<DispatchBatch> DispatchBatches { get; set; }
        public DbSet<GuestAccess> GuestAccesses { get; set; }
        public DbSet<AuthorizedCollector> AuthorizedCollectors { get; set; }
        public DbSet<VacationHold> VacationHolds { get; set; }
        public DbSet<SupportRequest> SupportRequests { get; set; }
        public DbSet<FaqArticle> FaqArticles { get; set; }
        public DbSet<CourierBlacklist> CourierBlacklists { get; set; }
        public DbSet<CourierAgent> CourierAgents { get; set; }
        public DbSet<SecureBag> SecureBags { get; set; }
        public DbSet<DigitalSignOffReceipt> DigitalSignOffReceipts { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnalyticsDailyEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuditLogsEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConsentLogEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(DataSubjectErasureRequestEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CourierBlacklistEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(DeliveryEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(DeliverySlotEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(DispatchBatchEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(GuestAccessEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthorizedCollectorEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MembershipEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(OtpLogEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageIntakeConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageImageConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageReturnEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageReturnImageEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageDeliveryEvidenceEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PackageCustodyHopEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ResidentEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(RouteEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(RouteStopEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ShelfEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SocietyEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SocietyCarrierReturnPolicyEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketplaceReturnPolicyEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SocietyDeliverySlotWindowEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserSocietyEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(VacationHoldEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SupportRequestEntityConfiguration).Assembly);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(FaqArticleEntityConfiguration).Assembly);

            var aggregateTypes = modelBuilder.Model
                                             .GetEntityTypes()
                                             .Select(e => e.ClrType)
                                             .Where(e => !e.IsAbstract && e.IsAssignableTo(typeof(EntityBase)));

            foreach (var type in aggregateTypes)
            {
                var aggregateBuild = modelBuilder.Entity(type);
                aggregateBuild.Ignore(nameof(EntityBase.DomainEvents));
                aggregateBuild.Property(nameof(EntityBase.Id)).ValueGeneratedNever();
            }
        }
    }
}
