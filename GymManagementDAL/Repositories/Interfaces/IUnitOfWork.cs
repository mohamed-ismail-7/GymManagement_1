using GymManagementDAL.Entities;

namespace GymManagementDAL.Repositories.Interfaces
{
    // Assignment 4
    public interface IUnitOfWork
    {
        public IMembershipRepository MembershipRepository { get; }
        public ISessionRepository SessionRepository { get; }
        public IBookingRepository BookingRepository { get; }
        IGenericRepository<TEntity> GetRepository<TEntity>() where TEntity : BaseEntity;
        Task<int> SaveChangesAsync(CancellationToken ct = default);
    }
    // End of Assignment 4

}
