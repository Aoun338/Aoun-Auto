using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ModelesVehiculeCourants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ModelesVehicule",
                columns: new[] { "Id", "CategorieVehiculeId", "Marque", "Modele", "Photo" },
                values: new object[,]
                {
                    { 4, 1, "Kia", "Picanto", null },
                    { 5, 1, "Hyundai", "i10", null },
                    { 6, 1, "Hyundai", "Grand i10", null },
                    { 7, 1, "Suzuki", "Celerio", null },
                    { 8, 1, "Suzuki", "Swift", null },
                    { 9, 1, "Peugeot", "108", null },
                    { 10, 1, "Peugeot", "208", null },
                    { 11, 1, "Renault", "Clio", null },
                    { 12, 1, "Fiat", "500", null },
                    { 13, 1, "Fiat", "Panda", null },
                    { 14, 1, "Toyota", "Yaris", null },
                    { 15, 1, "Citroën", "C3", null },
                    { 16, 1, "Volkswagen", "Polo", null },
                    { 17, 1, "Dacia", "Sandero", null },
                    { 18, 1, "Seat", "Ibiza", null },
                    { 19, 1, "Opel", "Corsa", null },
                    { 20, 1, "Ford", "Fiesta", null },
                    { 21, 1, "Kia", "Rio", null },
                    { 22, 1, "Hyundai", "i20", null },
                    { 23, 1, "Chery", "QQ", null },
                    { 24, 1, "Mahindra", "KUV100", null },
                    { 25, 2, "Volkswagen", "Golf 7", null },
                    { 26, 2, "Peugeot", "308", null },
                    { 27, 2, "Renault", "Mégane", null },
                    { 28, 2, "Seat", "Leon", null },
                    { 29, 2, "Ford", "Focus", null },
                    { 30, 2, "Opel", "Astra", null },
                    { 31, 2, "Kia", "Ceed", null },
                    { 32, 2, "Hyundai", "i30", null },
                    { 33, 2, "Citroën", "C4", null },
                    { 34, 2, "Audi", "A3", null },
                    { 35, 2, "Mercedes-Benz", "Classe A", null },
                    { 36, 2, "BMW", "Série 1", null },
                    { 37, 2, "Renault", "Symbol", null },
                    { 38, 2, "Dacia", "Logan", null },
                    { 39, 2, "Fiat", "Tipo", null },
                    { 40, 2, "Peugeot", "301", null },
                    { 41, 2, "Citroën", "C-Elysée", null },
                    { 42, 2, "Hyundai", "Accent", null },
                    { 43, 3, "Audi", "A4", null },
                    { 44, 3, "Volkswagen", "Passat", null },
                    { 45, 3, "Volkswagen", "Jetta", null },
                    { 46, 3, "Peugeot", "508", null },
                    { 47, 3, "Toyota", "Corolla", null },
                    { 48, 3, "Hyundai", "Elantra", null },
                    { 49, 3, "Hyundai", "Sonata", null },
                    { 50, 3, "Kia", "Cerato", null },
                    { 51, 3, "Skoda", "Octavia", null },
                    { 52, 3, "Mercedes-Benz", "Classe E", null },
                    { 53, 3, "BMW", "Série 5", null },
                    { 54, 3, "Audi", "A6", null },
                    { 55, 3, "Chery", "Arrizo 5", null },
                    { 56, 4, "Peugeot", "2008", null },
                    { 57, 4, "Peugeot", "3008", null },
                    { 58, 4, "Renault", "Captur", null },
                    { 59, 4, "Renault", "Kadjar", null },
                    { 60, 4, "Dacia", "Duster", null },
                    { 61, 4, "Kia", "Sportage", null },
                    { 62, 4, "Kia", "Seltos", null },
                    { 63, 4, "Hyundai", "Tucson", null },
                    { 64, 4, "Hyundai", "Creta", null },
                    { 65, 4, "Volkswagen", "T-Roc", null },
                    { 66, 4, "Volkswagen", "Tiguan", null },
                    { 67, 4, "Nissan", "Qashqai", null },
                    { 68, 4, "Seat", "Ateca", null },
                    { 69, 4, "Ford", "Kuga", null },
                    { 70, 4, "Toyota", "RAV4", null },
                    { 71, 4, "Haval", "Jolion", null },
                    { 72, 4, "Chery", "Tiggo 4", null },
                    { 73, 4, "Chery", "Tiggo 7", null },
                    { 74, 4, "MG", "ZS", null },
                    { 75, 4, "Suzuki", "Vitara", null },
                    { 76, 4, "Citroën", "C5 Aircross", null },
                    { 77, 4, "BMW", "X1", null },
                    { 78, 4, "Mercedes-Benz", "GLA", null },
                    { 79, 4, "Audi", "Q3", null },
                    { 80, 4, "Geely", "Coolray", null },
                    { 81, 5, "Toyota", "Land Cruiser", null },
                    { 82, 5, "Hyundai", "Santa Fe", null },
                    { 83, 5, "Kia", "Sorento", null },
                    { 84, 5, "Volkswagen", "Touareg", null },
                    { 85, 5, "BMW", "X5", null },
                    { 86, 5, "Mercedes-Benz", "GLE", null },
                    { 87, 5, "Audi", "Q7", null },
                    { 88, 5, "Land Rover", "Range Rover", null },
                    { 89, 5, "Mitsubishi", "Pajero", null },
                    { 90, 5, "Nissan", "Patrol", null },
                    { 91, 5, "Mahindra", "Scorpio", null },
                    { 92, 5, "Toyota", "Hilux", null },
                    { 93, 5, "Isuzu", "D-Max", null },
                    { 94, 5, "Mitsubishi", "L200", null },
                    { 95, 5, "Nissan", "Navara", null },
                    { 96, 5, "Ford", "Ranger", null },
                    { 97, 5, "Volkswagen", "Amarok", null },
                    { 98, 6, "Renault", "Kangoo", null },
                    { 99, 6, "Peugeot", "Partner", null },
                    { 100, 6, "Citroën", "Berlingo", null },
                    { 101, 6, "Dacia", "Dokker", null },
                    { 102, 6, "Volkswagen", "Caddy", null },
                    { 103, 6, "Fiat", "Doblo", null },
                    { 104, 6, "Peugeot", "Expert", null },
                    { 105, 6, "Renault", "Trafic", null },
                    { 106, 6, "Mercedes-Benz", "Vito", null },
                    { 107, 6, "Renault", "Master", null },
                    { 108, 6, "Peugeot", "Boxer", null },
                    { 109, 6, "Citroën", "Jumper", null },
                    { 110, 6, "Fiat", "Ducato", null },
                    { 111, 6, "Ford", "Transit", null },
                    { 112, 6, "Mercedes-Benz", "Sprinter", null },
                    { 113, 6, "Toyota", "Hiace", null },
                    { 114, 6, "Iveco", "Daily", null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 22);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 23);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 24);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 25);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 26);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 27);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 28);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 33);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 34);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 35);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 37);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 38);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 39);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 40);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 41);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 42);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 43);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 44);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 45);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 46);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 48);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 49);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 50);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 51);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 52);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 53);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 54);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 55);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 56);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 57);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 58);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 59);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 60);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 61);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 62);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 63);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 64);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 65);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 66);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 67);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 68);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 69);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 70);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 71);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 72);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 73);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 74);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 75);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 76);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 77);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 78);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 79);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 80);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 81);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 82);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 83);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 84);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 85);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 86);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 87);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 88);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 89);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 90);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 91);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 92);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 93);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 94);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 95);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 96);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 97);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 98);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 99);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 100);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 101);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 102);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 103);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 104);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 105);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 106);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 107);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 108);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 109);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 110);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 111);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 112);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 113);

            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 114);
        }
    }
}
