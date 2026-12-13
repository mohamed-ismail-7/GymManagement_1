using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using GymManagementDAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace GymManagementDAL.Repositories.Classes
{
    public class SessionRepository : GenericRepository<SessionEntity>, ISessionRepository
    {
        private readonly GymDbContext _dbContext;

        public SessionRepository(GymDbContext dbContext) : base(dbContext)
        {
            _dbContext = dbContext;
        }
        public async Task<IEnumerable<SessionEntity>> GetAllSessionsWithTrainerAndCategoryAsync(Expression<Func<SessionEntity, bool>>? predicate = null, CancellationToken ct = default)
        {
            IQueryable<SessionEntity> query = _dbContext.Sessions
                .AsNoTracking()
                .Include(s => s.Trainer)
                .Include(s => s.Category);

            if (predicate is not null) query = query.Where(predicate);

            return await query.ToListAsync(ct);
        }


        public Task<Dictionary<int, int>> GetBookedSlotCountsAsync(IEnumerable<int> sessionIds, CancellationToken ct = default)
        {
            var ids = sessionIds.Distinct().ToArray();
            return _dbContext.Bookings.AsNoTracking()
                .Where(b => ids.Contains(b.SessionId))
                .GroupBy(b => b.SessionId)
                .Select(g => new { SessionId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.SessionId, g => g.Count, ct);
        }

        public Task<int> GetCountOfBookedSlotsAsync(int sessionId, CancellationToken ct = default)
            => _dbContext.Bookings.AsNoTracking().CountAsync(b => b.SessionId == sessionId, ct);

        public Task<SessionEntity?> GetSessionWithTrainerAndCategoryAsync(int sessionId, CancellationToken ct = default)
            => _dbContext.Sessions.AsNoTracking().Include(s => s.Trainer).Include(s => s.Category).FirstOrDefaultAsync(s => s.Id == sessionId, ct);

    }
}
