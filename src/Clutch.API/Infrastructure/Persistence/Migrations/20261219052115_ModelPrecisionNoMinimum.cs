using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ModelPrecisionNoMinimum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorisationModels_CrossCheckedPrecision",
                table: "CategorisationModels");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorisationModels_CrossCheckedPrecision",
                table: "CategorisationModels",
                sql: "[CrossCheckedPrecision] >= 0 AND [CrossCheckedPrecision] <= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A model is derived from the decisions, so the ones the old check refuses are dropped.
            migrationBuilder.Sql("DELETE FROM [CategorisationModels] WHERE [CrossCheckedPrecision] < 0.97;");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorisationModels_CrossCheckedPrecision",
                table: "CategorisationModels");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorisationModels_CrossCheckedPrecision",
                table: "CategorisationModels",
                sql: "[CrossCheckedPrecision] >= 0.97");
        }
    }
}
