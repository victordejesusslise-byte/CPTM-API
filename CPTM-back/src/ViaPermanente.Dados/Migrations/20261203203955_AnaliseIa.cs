using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViaPermanente.Dados.Migrations
{
    /// <inheritdoc />
    public partial class AnaliseIa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ANALISE_IA",
                columns: table => new
                {
                    id_analise = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    id_usuario = table.Column<int>(type: "int", nullable: false),
                    id_dormente = table.Column<int>(type: "int", nullable: true),
                    foto_arquivo = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    origem = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    situacao = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    motivo = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    tentativas = table.Column<int>(type: "int", nullable: false),
                    erros_ia = table.Column<int>(type: "int", nullable: false),
                    foto_legivel = table.Column<bool>(type: "bit", nullable: true),
                    versao_detector = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    versao_qualidade = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    data_pedido = table.Column<DateTime>(type: "datetime2", nullable: false),
                    data_resposta = table.Column<DateTime>(type: "datetime2", nullable: true),
                    tempo_ms = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ANALISE_IA", x => x.id_analise);
                    table.ForeignKey(
                        name: "FK_ANALISE_IA_DORMENTE_id_dormente",
                        column: x => x.id_dormente,
                        principalTable: "DORMENTE",
                        principalColumn: "id_dormente",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ANALISE_IA_USUARIO_id_usuario",
                        column: x => x.id_usuario,
                        principalTable: "USUARIO",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ANALISE_IA_DORMENTE",
                columns: table => new
                {
                    id_analise_dormente = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    id_analise = table.Column<int>(type: "int", nullable: false),
                    numero = table.Column<int>(type: "int", nullable: false),
                    caixa_x = table.Column<int>(type: "int", nullable: false),
                    caixa_y = table.Column<int>(type: "int", nullable: false),
                    caixa_largura = table.Column<int>(type: "int", nullable: false),
                    caixa_altura = table.Column<int>(type: "int", nullable: false),
                    confianca_deteccao = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    qualidade = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    confianca_qualidade = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    cortado = table.Column<bool>(type: "bit", nullable: false),
                    revisar = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ANALISE_IA_DORMENTE", x => x.id_analise_dormente);
                    table.CheckConstraint("CK_ANALISE_IA_DORMENTE_confianca_deteccao", "[confianca_deteccao] BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_ANALISE_IA_DORMENTE_confianca_qualidade", "[confianca_qualidade] BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_ANALISE_IA_DORMENTE_ANALISE_IA_id_analise",
                        column: x => x.id_analise,
                        principalTable: "ANALISE_IA",
                        principalColumn: "id_analise",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ANALISE_IA_id_dormente",
                table: "ANALISE_IA",
                column: "id_dormente");

            migrationBuilder.CreateIndex(
                name: "IX_ANALISE_IA_id_usuario",
                table: "ANALISE_IA",
                column: "id_usuario");

            migrationBuilder.CreateIndex(
                name: "IX_ANALISE_IA_situacao_data_pedido",
                table: "ANALISE_IA",
                columns: new[] { "situacao", "data_pedido" });

            migrationBuilder.CreateIndex(
                name: "IX_ANALISE_IA_DORMENTE_id_analise_numero",
                table: "ANALISE_IA_DORMENTE",
                columns: new[] { "id_analise", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ANALISE_IA_DORMENTE");

            migrationBuilder.DropTable(
                name: "ANALISE_IA");
        }
    }
}
