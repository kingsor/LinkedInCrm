using Crm.Domain;
using Crm.Infrastructure.Import;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Persistence;

public static class CrmDbContextExtensions
{
    public static async Task<Company> GetOrCreateCompanyAsync(this CrmDbContext db, string name, CancellationToken ct = default)
    {
        var key = CompanyName.Normalize(name);
        var existing = await db.Companies.FirstOrDefaultAsync(c => c.NormalizedName == key, ct);
        if (existing is not null) return existing;

        var company = new Company { Name = name.Trim(), NormalizedName = key };
        db.Companies.Add(company);
        return company;
    }
}
