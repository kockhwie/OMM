using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace OMM.Admin.Services.Admin;

public sealed class PublicMemberDbContext(DbContextOptions<PublicMemberDbContext> options)
    : IdentityDbContext<PublicMemberUser>(options)
{
    public DbSet<PublicMemberProfileRecord> MemberProfiles => Set<PublicMemberProfileRecord>();
    public DbSet<PublicMemberCountryRecord> MemberCountries => Set<PublicMemberCountryRecord>();
    public DbSet<PublicMemberCurrencyRecord> MemberCurrencies => Set<PublicMemberCurrencyRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("public");
        builder.Entity<PublicMemberProfileRecord>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("MinerProfile");
            entity.HasQueryFilter(profile => !profile.IsDeleted);
        });
        builder.Entity<PublicMemberCountryRecord>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("Country");
        });
        builder.Entity<PublicMemberCurrencyRecord>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("Currency");
        });
    }
}

public sealed class PublicMemberUser : IdentityUser
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool MustChangePassword { get; set; }
}

public sealed class PublicMemberProfileRecord
{
    public string UserId { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public int? CountryId { get; set; }
    public int? CurrencyId { get; set; }
    public string? Language { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsDeleted { get; set; }
}

public sealed class PublicMemberCountryRecord
{
    public int Id { get; set; }
    public string CountryName_EN { get; set; } = string.Empty;
}

public sealed class PublicMemberCurrencyRecord
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name_EN { get; set; } = string.Empty;
}

public sealed record PublicMemberListDto(
    string Id,
    string UserName,
    string Email,
    string? FirstName,
    string? LastName,
    bool EmailConfirmed,
    bool MustChangePassword,
    string? LockoutEnd,
    DateTimeOffset? LastLoginAt,
    string? DisplayName,
    string? CountryName,
    DateTimeOffset? MemberSince,
    string? BaseCurrencyCode,
    string? BaseCurrencyName,
    string? Language);

public sealed record PublicMemberUpdateDto(string UserId, string? FirstName, string? LastName);

public interface IPublicMemberManagementService
{
    Task<int> CountAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PublicMemberListDto>> ListAsync(string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<IdentityResult> UpdateAsync(PublicMemberUpdateDto dto, CancellationToken cancellationToken = default);
    Task<IdentityResult> SetLockoutAsync(string userId, bool locked, CancellationToken cancellationToken = default);
    Task<IdentityResult> ForcePasswordResetAsync(string userId, CancellationToken cancellationToken = default);
    Task<IdentityResult> DeleteAsync(string userId, CancellationToken cancellationToken = default);
}

public sealed class PublicMemberManagementService(
    IDbContextFactory<PublicMemberDbContext> dbContextFactory) : IPublicMemberManagementService
{
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PublicMemberListDto>> ListAsync(
        string? searchTerm = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query =
            from user in db.Users.AsNoTracking()
            join profile in db.MemberProfiles.AsNoTracking()
                on user.Id equals profile.UserId into profiles
            from profile in profiles.DefaultIfEmpty()
            join country in db.MemberCountries.AsNoTracking()
                on profile.CountryId equals (int?)country.Id into countries
            from country in countries.DefaultIfEmpty()
            join currency in db.MemberCurrencies.AsNoTracking()
                on profile.CurrencyId equals (int?)currency.Id into currencies
            from currency in currencies.DefaultIfEmpty()
            select new { User = user, Profile = profile, Country = country, Currency = currency };

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(member =>
                (member.User.UserName != null && member.User.UserName.Contains(term)) ||
                (member.User.Email != null && member.User.Email.Contains(term)) ||
                (member.User.FirstName != null && member.User.FirstName.Contains(term)) ||
                (member.User.LastName != null && member.User.LastName.Contains(term)) ||
                (member.Profile != null && member.Profile.DisplayName != null && member.Profile.DisplayName.Contains(term)) ||
                (member.Country != null && member.Country.CountryName_EN.Contains(term)));
        }

        return await query
            .OrderBy(member => member.User.UserName)
            .Select(member => new PublicMemberListDto(
                member.User.Id,
                member.User.UserName ?? string.Empty,
                member.User.Email ?? string.Empty,
                member.User.FirstName,
                member.User.LastName,
                member.User.EmailConfirmed,
                member.User.MustChangePassword,
                member.User.LockoutEnd == null ? null : member.User.LockoutEnd.Value.ToString("u"),
                null,
                member.Profile == null ? null : member.Profile.DisplayName,
                member.Country == null ? null : member.Country.CountryName_EN,
                member.Profile == null ? null : member.Profile.CreatedAt,
                member.Currency == null ? null : member.Currency.Code,
                member.Currency == null ? null : member.Currency.Name_EN,
                member.Profile == null ? null : member.Profile.Language))
            .ToListAsync(cancellationToken);
    }

    public async Task<IdentityResult> UpdateAsync(PublicMemberUpdateDto dto, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == dto.UserId, cancellationToken);
        if (user is null)
        {
            return IdentityResult.Failed(new IdentityError { Code = "NotFound", Description = "Public member was not found." });
        }

        user.FirstName = dto.FirstName?.Trim();
        user.LastName = dto.LastName?.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> SetLockoutAsync(string userId, bool locked, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityResult.Failed(new IdentityError { Code = "NotFound", Description = "Public member was not found." });
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = locked ? DateTimeOffset.MaxValue : null;
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> ForcePasswordResetAsync(string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityResult.Failed(new IdentityError { Code = "NotFound", Description = "Public member was not found." });
        }

        user.MustChangePassword = true;
        user.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityResult.Failed(new IdentityError { Code = "NotFound", Description = "Public member was not found." });
        }

        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }
}
