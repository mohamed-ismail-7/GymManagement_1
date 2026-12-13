using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Migrations
{
    public partial class AddPlanType : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "PlanType", table: "Plans", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.Sql(@"UPDATE [Plans] SET [PlanType] = CASE [Name]
                WHEN N'Standard Plan' THEN 1 WHEN N'Premium Plan' THEN 2 WHEN N'Annual Plan' THEN 3 ELSE 0 END;");
            migrationBuilder.AddCheckConstraint(name: "PlanTypeCheck", table: "Plans", sql: "PlanType Between 0 and 3");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "PlanTypeCheck", table: "Plans");
            migrationBuilder.DropColumn(name: "PlanType", table: "Plans");
        }
    }
}
