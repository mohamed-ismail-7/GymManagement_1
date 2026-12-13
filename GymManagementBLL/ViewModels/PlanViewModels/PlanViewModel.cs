using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.ViewModels.PlanViewModels
{
	public class PlanViewModel
	{
		public int Id { get; set; }
		public string Name { get; set; } = default!;
		public string Description { get; set; } = default!;
		public int DurationDays { get; set; }
		public decimal Price { get; set; }
		public bool IsActive { get; set; }
        public PlanType PlanType { get; set; }
	}
}
