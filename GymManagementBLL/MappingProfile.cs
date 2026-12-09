using AutoMapper;
using GymManagementBLL.ViewModels.PlanViewModels;
using GymManagementDAL.Entities;

namespace GymManagementBLL
{
    public class MappingProfile : Profile
    {

        public MappingProfile()
        {
            MapPlan();
        }

        private void MapPlan()
        {
            CreateMap<PlanEntity, PlanViewModel>();
        }
    }
}
