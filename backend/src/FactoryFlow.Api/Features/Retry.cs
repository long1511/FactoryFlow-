using FactoryFlow.Api.Common;
using FactoryFlow.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Features;

public static class Retry
{
    /// <summary>Re-runs a unit of work when another request changed the same stock rows first.</summary>
    public static async Task<T> OnConcurrencyConflict<T>(AppDbContext db, Func<Task<T>> work, int attempts = 3)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await work();
            }
            catch (DbUpdateConcurrencyException) when (attempt < attempts)
            {
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new DomainException("Tồn kho vừa được cập nhật bởi người khác, vui lòng thử lại", StatusCodes.Status409Conflict);
            }
        }
    }
}
