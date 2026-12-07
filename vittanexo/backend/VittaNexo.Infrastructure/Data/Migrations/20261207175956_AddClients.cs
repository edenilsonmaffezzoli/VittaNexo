using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VittaNexo.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Separação dos dados por Cliente (especificação client-management).
    /// <para>
    /// Ordem do Up: cria Clients e ClientInvoices, adiciona as colunas novas de Users e o ClientId
    /// ainda nulo nas seis tabelas do estúdio, cria o "Studio Demo" quando já há dados, transfere os
    /// registros existentes para ele, torna o ClientId obrigatório e só então cria índices e FKs.
    /// A lotação padrão sai de SettingParameters e vira coluna de Clients.
    /// </para>
    /// </summary>
    public partial class AddClients : Migration
    {
        /// <summary>Id fixo do Cliente de demonstração que recebe os dados anteriores à migração.</summary>
        public const string StudioDemoId = "5d5d0000-0000-4000-8000-000000000001";

        /// <summary>Chave antiga da lotação padrão em SettingParameters.</summary>
        private const string DefaultSlotCapacityKey = "Agenda.DefaultSlotCapacity";

        /// <summary>Tabelas do estúdio que passam a pertencer a um Cliente.</summary>
        private static readonly string[] TenantTables =
        {
            "Students", "AvailableSlots", "TimeBlocks", "Schedulings", "SchedulingSeries", "MonthlyPayments"
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Tabelas novas
            migrationBuilder.CreateTable(
                name: "Clients",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TradeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Document = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ContactName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    MaxStudents = table.Column<int>(type: "integer", nullable: false),
                    PlanAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    DueDay = table.Column<int>(type: "integer", nullable: false),
                    DefaultSlotCapacity = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clients", x => x.Id);
                    table.CheckConstraint("CK_Clients_DefaultSlotCapacity", "\"DefaultSlotCapacity\" BETWEEN 1 AND 500");
                    table.CheckConstraint("CK_Clients_DueDay", "\"DueDay\" BETWEEN 1 AND 28");
                    table.CheckConstraint("CK_Clients_MaxStudents", "\"MaxStudents\" BETWEEN 1 AND 10000");
                    table.CheckConstraint("CK_Clients_PlanAmount", "\"PlanAmount\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ClientInvoices",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaidAt = table.Column<DateOnly>(type: "date", nullable: true),
                    PaidAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    PaymentMethod = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Observation = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientInvoices", x => x.Id);
                    table.CheckConstraint("CK_ClientInvoices_Amount", "\"Amount\" >= 0");
                    table.CheckConstraint("CK_ClientInvoices_Month", "\"Month\" BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_ClientInvoices_Clients_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "vittanexo",
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // 2. Colunas novas. Os Usuários existentes ficam sem troca obrigatória (Requisito 15.5)
            migrationBuilder.AddColumn<Guid>(
                name: "ClientId",
                schema: "vittanexo",
                table: "Users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                schema: "vittanexo",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TokenVersion",
                schema: "vittanexo",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // ClientId começa nulo para os registros atuais receberem o Studio Demo antes do NOT NULL
            foreach (var table in TenantTables)
            {
                migrationBuilder.AddColumn<Guid>(
                    name: "ClientId",
                    schema: "vittanexo",
                    table: table,
                    type: "uuid",
                    nullable: true);
            }

            // 3. Studio Demo, só quando alguma tabela do estúdio já tem registros (Requisitos 15.1 e 15.2).
            // MaxStudents = maior entre 50 e os alunos ativos (dentro do limite de 10000 da CHECK).
            // A lotação padrão vem do texto de SettingParameters; valor ausente ou inválido vira 1,
            // e o valor fica entre 1 e 500.
            var anyTenantData = string.Join(" OR ",
                Array.ConvertAll(TenantTables, t => $"EXISTS (SELECT 1 FROM vittanexo.\"{t}\")"));

            migrationBuilder.Sql($"""
                INSERT INTO vittanexo."Clients"
                    ("Id", "TradeName", "ContactName", "Email", "MaxStudents", "PlanAmount", "DueDay",
                     "DefaultSlotCapacity", "IsActive", "CreatedAt")
                SELECT '{StudioDemoId}'::uuid, 'Studio Demo', 'Demonstração', 'demo@vittanexo.local',
                       LEAST(GREATEST(50, (SELECT count(*) FROM vittanexo."Students" WHERE "IsActive")), 10000)::integer,
                       0, 10,
                       COALESCE((
                           SELECT LEAST(GREATEST(
                                      CASE WHEN btrim("Value") ~ '^[0-9]+$' AND length(btrim("Value")) <= 9
                                           THEN btrim("Value")::integer END,
                                      1), 500)
                           FROM vittanexo."SettingParameters"
                           WHERE "Key" = '{DefaultSlotCapacityKey}'), 1),
                       TRUE, now()
                WHERE ({anyTenantData})
                  AND NOT EXISTS (SELECT 1 FROM vittanexo."Clients" WHERE "Id" = '{StudioDemoId}'::uuid);
                """);

            // 4. Transferência dos registros atuais para o Studio Demo (Requisito 1.1).
            // Se não havia registros, o Studio Demo não existe e as atualizações não alteram nada.
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"""
                    UPDATE vittanexo."{table}" SET "ClientId" = '{StudioDemoId}'::uuid WHERE "ClientId" IS NULL;
                    """);
            }

            // Usuários dos alunos herdam o Cliente do Aluno. O ADM (usuarioadm) fica sem Cliente
            // e mantém o perfil Admin (Requisito 15.3)
            migrationBuilder.Sql("""
                UPDATE vittanexo."Users" AS u
                SET "ClientId" = s."ClientId"
                FROM vittanexo."Students" AS s
                WHERE u."ClientId" IS NULL
                  AND (s."UserId" = u."Id" OR u."StudentId" = s."Id");
                """);

            // 5. ClientId obrigatório, chave antiga removida, índices e FKs
            foreach (var table in TenantTables)
            {
                migrationBuilder.AlterColumn<Guid>(
                    name: "ClientId",
                    schema: "vittanexo",
                    table: table,
                    type: "uuid",
                    nullable: false,
                    oldClrType: typeof(Guid),
                    oldType: "uuid",
                    oldNullable: true);
            }

            migrationBuilder.Sql($"""
                DELETE FROM vittanexo."SettingParameters" WHERE "Key" = '{DefaultSlotCapacityKey}';
                """);

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_ClientId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots",
                columns: new[] { "ClientId", "DayOfWeek", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_ClientId",
                schema: "vittanexo",
                table: "Users",
                column: "ClientId");

            foreach (var table in TenantTables)
            {
                // AvailableSlots usa o índice composto acima, que começa por ClientId
                if (table != "AvailableSlots")
                {
                    migrationBuilder.CreateIndex(
                        name: $"IX_{table}_ClientId",
                        schema: "vittanexo",
                        table: table,
                        column: "ClientId");
                }
            }

            migrationBuilder.CreateIndex(
                name: "IX_ClientInvoices_ClientId_Year_Month",
                schema: "vittanexo",
                table: "ClientInvoices",
                columns: new[] { "ClientId", "Year", "Month" },
                unique: true);

            foreach (var table in TenantTables)
            {
                migrationBuilder.AddForeignKey(
                    name: $"FK_{table}_Clients_ClientId",
                    schema: "vittanexo",
                    table: table,
                    column: "ClientId",
                    principalSchema: "vittanexo",
                    principalTable: "Clients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            }

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Clients_ClientId",
                schema: "vittanexo",
                table: "Users",
                column: "ClientId",
                principalSchema: "vittanexo",
                principalTable: "Clients",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Desfaz o esquema. Os registros do estúdio continuam, mas sem dono: com mais de um Cliente,
        /// os dados de todos voltam a ficar misturados. A lotação padrão do Studio Demo volta para
        /// SettingParameters quando ele existe. Os Usuários com perfil Client (valor 3) continuam na
        /// tabela e precisam ser tratados à parte antes de voltar a uma versão anterior da API.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                INSERT INTO vittanexo."SettingParameters" ("Key", "Value", "UpdatedAt")
                SELECT '{DefaultSlotCapacityKey}', "DefaultSlotCapacity"::text, now()
                FROM vittanexo."Clients"
                WHERE "Id" = '{StudioDemoId}'::uuid
                ON CONFLICT ("Key") DO NOTHING;
                """);

            foreach (var table in TenantTables)
            {
                migrationBuilder.DropForeignKey(
                    name: $"FK_{table}_Clients_ClientId",
                    schema: "vittanexo",
                    table: table);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Clients_ClientId",
                schema: "vittanexo",
                table: "Users");

            migrationBuilder.DropTable(
                name: "ClientInvoices",
                schema: "vittanexo");

            migrationBuilder.DropTable(
                name: "Clients",
                schema: "vittanexo");

            migrationBuilder.DropIndex(
                name: "IX_Users_ClientId",
                schema: "vittanexo",
                table: "Users");

            foreach (var table in TenantTables)
            {
                if (table != "AvailableSlots")
                {
                    migrationBuilder.DropIndex(
                        name: $"IX_{table}_ClientId",
                        schema: "vittanexo",
                        table: table);
                }
            }

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_ClientId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropColumn(
                name: "ClientId",
                schema: "vittanexo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                schema: "vittanexo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TokenVersion",
                schema: "vittanexo",
                table: "Users");

            foreach (var table in TenantTables)
            {
                migrationBuilder.DropColumn(
                    name: "ClientId",
                    schema: "vittanexo",
                    table: table);
            }

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots",
                columns: new[] { "DayOfWeek", "StartTime" });
        }
    }
}
