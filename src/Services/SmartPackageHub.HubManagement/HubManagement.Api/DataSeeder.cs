using HubManagement.Application.Auth.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Domains.Abstractions.Entities;
using SmartPackageHub.HubManagement.Infrastructure;
using HubManagement.Api.SeedDataModel;

namespace SmartPackageHub.HubManagement.Api;

/// <summary>
/// Applies JSON seed data. Only Users.json is shipped; societies and other entities
/// are created via the admin portal after platform.admin login.
/// </summary>
internal static class DataSeeder
{
    public static WebApplication Seed(this WebApplication webApp, IDictionary<string, List<object>> allData)
    {
        ArgumentNullException.ThrowIfNull(webApp);
        ArgumentNullException.ThrowIfNull(allData);
        using var serviceScope = webApp.Services.CreateScope();
        var context = serviceScope.ServiceProvider.GetRequiredService<HubDbContext>();
        context.Database.Migrate();

        var newData = (Dictionary<string, List<object>>)allData;
        var added = AddMissing(context, BuildUsers(Items<UserSeed>(newData, "Users")), context.Users, u => u.Id);

        if (added)
        {
            var count = context.SaveChanges();
            Console.WriteLine($"Seed data applied. {count} rows inserted.");
        }
        else
        {
            Console.WriteLine("Seed data already present. 0 rows inserted.");
        }

        EnsureStaffPasswords(context);
        EnsurePlatformAdminRole(context);
        EnsurePlatformAdminEmail(context);
        EnsureDefaultMarketplaceReturnPolicies(context);
        return webApp;
    }

    /// <summary>
    /// Seeds a known local password for staff/admin users that have no PasswordHash yet.
    /// Default: Staff@123 (change in production).
    /// </summary>
    private static void EnsureStaffPasswords(HubDbContext context)
    {
        const string defaultPassword = "Staff@123";
        var updated = false;
        foreach (var user in context.Users.ToList())
        {
            if (!string.IsNullOrWhiteSpace(user.PasswordHash))
                continue;
            if (user.Role.Type is not (RoleType.Staff or RoleType.Admin or RoleType.PlatformAdmin or RoleType.Courier))
                continue;
            user.SetPasswordHash(PasswordHasher.Hash(defaultPassword));
            updated = true;
        }

        if (updated)
        {
            context.SaveChanges();
            Console.WriteLine("Staff/admin seed passwords applied (default Staff@123).");
        }
    }

    /// <summary>
    /// Ensures seeded platform.admin uses Role = PlatformAdmin (not society Admin).
    /// </summary>
    private static void EnsurePlatformAdminRole(HubDbContext context)
    {
        var updated = false;
        foreach (var user in context.Users.ToList())
        {
            if (!string.Equals(user.Username, "platform.admin", StringComparison.OrdinalIgnoreCase))
                continue;
            if (user.Role.Type == RoleType.PlatformAdmin)
                continue;
            user.ChangeRole(Role.Create(RoleType.PlatformAdmin));
            updated = true;
        }

        if (updated)
        {
            context.SaveChanges();
            Console.WriteLine("platform.admin role set to PlatformAdmin.");
        }
    }

    /// <summary>
    /// Points platform.admin at a deliverable mailbox so forgot-password/username emails work with Zoho.
    /// </summary>
    private static void EnsurePlatformAdminEmail(HubDbContext context)
    {
        const string deliverableEmail = "majid.akhter@pharmarena-x.com";
        var updated = false;
        foreach (var user in context.Users.ToList())
        {
            if (!string.Equals(user.Username, "platform.admin", StringComparison.OrdinalIgnoreCase))
                continue;
            var current = user.ContactInfo?.Email;
            if (string.Equals(current, deliverableEmail, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(current) &&
                !current.EndsWith(".local", StringComparison.OrdinalIgnoreCase) &&
                !current.Contains("smartpackagehub.local", StringComparison.OrdinalIgnoreCase))
                continue;

            user.ChangeContact(ContactInfo.Create(deliverableEmail));
            updated = true;
        }

        if (updated)
        {
            context.SaveChanges();
            Console.WriteLine($"Platform admin email updated to {deliverableEmail}.");
        }
    }

    private static void EnsureDefaultMarketplaceReturnPolicies(HubDbContext context)
    {
        if (context.MarketplaceReturnPolicies.Any())
            return;

        var now = DateTime.UtcNow;
        var defaults = new[]
        {
            MarketplaceReturnPolicy.Create("Amazon.in", null, 10, false, "Eligible returnable/exchangeable items", true, now),
            MarketplaceReturnPolicy.Create("Amazon.in", "Apparel & Accessories", 10, false, "Return or exchange on eligible items", true, now),
            MarketplaceReturnPolicy.Create("Amazon.in", "Smartphones & Electronics", 7, false, "Replacement / service-center swap", true, now),
            MarketplaceReturnPolicy.Create("Amazon.in", "Large Appliances", 7, false, "Brand installation / replacement", true, now),
            MarketplaceReturnPolicy.Create("Amazon.in", "Beauty, Personal Care & Grocery", 0, true, "Non-returnable unless damaged, defective, or wrong", true, now),
            MarketplaceReturnPolicy.Create("Amazon.in", "Books & Home/Furniture", 7, false, "Eligible items; custom pieces excluded", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", null, 7, false, "Default marketplace return window", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Apparel & Accessories", 10, false, "Refund, replacement, or exchange", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Smartphones & Electronics", 7, false, "Eligible mobiles and small appliances", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Large Appliances", 7, false, "Brand installation / replacement", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Beauty, Personal Care & Grocery", 3, false, "Select groceries and personal care", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Medicines", 2, false, "Eligible medicines", true, now),
            MarketplaceReturnPolicy.Create("Flipkart", "Books & Home/Furniture", 7, false, "Books, home, and sports gear", true, now),
            MarketplaceReturnPolicy.Create("Meesho", null, 7, false, "Eligible returns (RVP) or exchanges", true, now),
            MarketplaceReturnPolicy.Create("Meesho", "Apparel & Accessories", 7, false, "Return or exchange; hygiene items restricted", true, now),
            MarketplaceReturnPolicy.Create("Meesho", "Beauty, Personal Care & Grocery", 0, true, "Hygiene/safety restricted", true, now),
        };

        context.MarketplaceReturnPolicies.AddRange(defaults);
        context.SaveChanges();
        Console.WriteLine($"Seeded {defaults.Length} default marketplace return policies.");
    }

    private static List<User> BuildUsers(List<UserSeed> seeds) =>
        seeds.Select(seed =>
        {
            var user = User.Create(
                seed.Username,
                ContactInfo.Create(seed.Email),
                Role.Create(Enum.Parse<RoleType>(seed.Role, ignoreCase: true)),
                seed.Status,
                phoneNumber: seed.PhoneNumber);
            AssignId(user, seed.Id);
            return user;
        }).ToList();

    private static List<TEntity> Items<TEntity>(Dictionary<string, List<object>> allData, string key)
        where TEntity : class
    {
        if (!allData.TryGetValue(key, out var data) || data.Count == 0)
            return new List<TEntity>();

        return data.Cast<TEntity>().ToList();
    }

    private static bool AddMissing<TEntity>(
        HubDbContext context,
        List<TEntity> entities,
        DbSet<TEntity> set,
        Func<TEntity, Guid> idSelector) where TEntity : class
    {
        if (entities.Count == 0)
            return false;

        var ids = entities.Select(idSelector).ToList();
        var existingIds = set
            .Where(e => ids.Contains(EF.Property<Guid>(e, "Id")))
            .Select(e => EF.Property<Guid>(e, "Id"))
            .ToHashSet();

        var missing = entities.Where(e => !existingIds.Contains(idSelector(e))).ToList();
        if (missing.Count == 0)
            return false;

        foreach (var entity in missing)
        {
            set.Add(entity);
            PinId(context, entity, idSelector(entity));
        }

        return true;
    }

    private static void AssignId(EntityBase entity, Guid id)
    {
        entity.GetType().GetProperty(nameof(EntityBase.Id))!.SetValue(entity, id);
    }

    private static void PinId(HubDbContext context, object entity, Guid id)
    {
        var idProperty = context.Entry(entity).Property("Id");
        idProperty.CurrentValue = id;
        idProperty.IsTemporary = false;
    }
}
