using Microsoft.EntityFrameworkCore;
using RideShare.Application.Abstractions;
using RideShare.Domain.Exceptions;

namespace RideShare.Application.Common;

public static class DbConcurrency
{
    public static async Task SaveChangesAsync(IAppDbContext db, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException("The trip was modified by another request. Please retry.");
        }
    }
}
