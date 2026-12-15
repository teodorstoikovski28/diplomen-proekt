using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MaystorHub.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandServiceCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDemo",
                table: "MasterProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "ServiceCategories",
                columns: new[] { "Id", "Description", "IsActive", "Name" },
                values: new object[,]
                {
                    { 6, "Монтаж, профилактика и диагностика на климатици и отоплителни системи", true, "Климатици и отопление" },
                    { 7, "Полагане и подмяна на плочки в бани, кухни и тераси", true, "Плочки и облицовки" },
                    { 8, "Откриване на течове, подмяна на керемиди и ремонт на водостоци", true, "Ремонт на покриви и улуци" },
                    { 9, "Монтаж, регулиране и ремонт на прозорци, врати и щори", true, "Дограма, врати и щори" },
                    { 10, "Полагане на ламинат, винил и первази, ремонт на съществуващи настилки", true, "Подови настилки" },
                    { 11, "Изграждане на преградни стени и окачени тавани, монтаж на изолация", true, "Гипсокартон и изолация" },
                    { 12, "Ремонт и подмяна на брави, патрони и дръжки", true, "Ключарски услуги" },
                    { 13, "Диагностика и ремонт на перални, съдомиялни, печки и други уреди", true, "Ремонт на битова техника" },
                    { 14, "Косене, подрязване на жив плет и сезонна поддръжка на дворове", true, "Градински услуги" },
                    { 15, "Монтаж и регулиране на кухненски шкафове, плотове и мивки", true, "Кухненски монтаж" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.DropColumn(
                name: "IsDemo",
                table: "MasterProfiles");
        }
    }
}
