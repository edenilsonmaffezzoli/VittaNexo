using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VittaNexo.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Atividades, Profissionais e Matrículas (especificação studio-activities).
    /// <para>
    /// Ordem do Up: cria Professionals, Activities e StudentActivities, adiciona as colunas novas
    /// ainda nulas, cria a Atividade "Pilates" em cada Cliente existente, liga a ela a grade, os
    /// agendamentos e as séries do Cliente, matricula cada Aluno no "Pilates" com a frequência
    /// semanal atual e só então torna ActivityId obrigatório, cria índices e FKs e remove
    /// Students.WeeklyFrequency e Clients.DefaultSlotCapacity (Requisitos 12.1 a 12.5).
    /// Os Bloqueios ficam com ActivityId nulo e continuam valendo para o estúdio inteiro (12.3).
    /// Nenhuma linha existente é apagada.
    /// </para>
    /// </summary>
    public partial class AddActivities : Migration
    {
        /// <summary>Nome da Atividade que recebe a agenda existente de cada Cliente.</summary>
        public const string MigratedActivityName = "Pilates";

        /// <summary>Duração padrão, em minutos, da Atividade criada pela migração.</summary>
        private const int MigratedActivityDurationMinutes = 60;

        /// <summary>Tabelas cuja agenda existente passa para o "Pilates" do mesmo Cliente.</summary>
        private static readonly string[] ActivityTables = { "AvailableSlots", "Schedulings", "SchedulingSeries" };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Tabelas novas
            migrationBuilder.CreateTable(
                name: "Professionals",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Professionals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Professionals_Clients_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "vittanexo",
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Activities",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DefaultDurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    DefaultCapacity = table.Column<int>(type: "integer", nullable: false),
                    DefaultProfessionalId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Activities", x => x.Id);
                    table.CheckConstraint("CK_Activities_DefaultCapacity", "\"DefaultCapacity\" BETWEEN 1 AND 500");
                    table.CheckConstraint("CK_Activities_DefaultDurationMinutes", "\"DefaultDurationMinutes\" BETWEEN 5 AND 480");
                    table.ForeignKey(
                        name: "FK_Activities_Clients_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "vittanexo",
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Activities_Professionals_DefaultProfessionalId",
                        column: x => x.DefaultProfessionalId,
                        principalSchema: "vittanexo",
                        principalTable: "Professionals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentActivities",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: false),
                    WeeklyFrequency = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentActivities", x => x.Id);
                    table.CheckConstraint("CK_StudentActivities_WeeklyFrequency", "\"WeeklyFrequency\" BETWEEN 1 AND 14");
                    table.ForeignKey(
                        name: "FK_StudentActivities_Activities_ActivityId",
                        column: x => x.ActivityId,
                        principalSchema: "vittanexo",
                        principalTable: "Activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentActivities_Clients_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "vittanexo",
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentActivities_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "vittanexo",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // 2. Colunas novas. ActivityId começa nulo para os registros atuais receberem o "Pilates"
            // antes do NOT NULL. Os Responsáveis começam vazios ("A definir").
            foreach (var table in ActivityTables)
            {
                migrationBuilder.AddColumn<Guid>(
                    name: "ActivityId",
                    schema: "vittanexo",
                    table: table,
                    type: "uuid",
                    nullable: true);
            }

            migrationBuilder.AddColumn<Guid>(
                name: "ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings",
                type: "uuid",
                nullable: true);

            // 3. "Pilates" em cada Cliente existente (Requisito 12.1): ativa, 60 minutos, lotação padrão
            // atual do Cliente limitada a 1–500 e sem Responsável padrão. Banco vazio: nada é inserido.
            migrationBuilder.Sql($"""
                INSERT INTO vittanexo."Activities"
                    ("Id", "ClientId", "Name", "Description", "DefaultDurationMinutes", "DefaultCapacity",
                     "DefaultProfessionalId", "IsActive", "CreatedAt")
                SELECT gen_random_uuid(), c."Id", '{MigratedActivityName}', NULL, {MigratedActivityDurationMinutes},
                       LEAST(500, GREATEST(1, c."DefaultSlotCapacity")),
                       NULL, TRUE, now()
                FROM vittanexo."Clients" AS c
                WHERE NOT EXISTS (
                    SELECT 1 FROM vittanexo."Activities" AS a
                    WHERE a."ClientId" = c."Id" AND a."Name" = '{MigratedActivityName}');
                """);

            // 4. Grade, agendamentos e séries do Cliente passam para o "Pilates" dele (Requisito 12.2).
            // Os Bloqueios ficam com ActivityId nulo e valem para todas as Atividades (Requisito 12.3).
            foreach (var table in ActivityTables)
            {
                migrationBuilder.Sql($"""
                    UPDATE vittanexo."{table}" AS t
                    SET "ActivityId" = a."Id"
                    FROM vittanexo."Activities" AS a
                    WHERE t."ActivityId" IS NULL
                      AND a."ClientId" = t."ClientId"
                      AND a."Name" = '{MigratedActivityName}';
                    """);
            }

            // 5. Uma Matrícula por Aluno no "Pilates" do Cliente, com a frequência atual limitada a 1–14
            // (Requisito 12.4). Vale também para Alunos inativos, que mantêm o vínculo se forem reativados.
            migrationBuilder.Sql($"""
                INSERT INTO vittanexo."StudentActivities"
                    ("Id", "ClientId", "StudentId", "ActivityId", "WeeklyFrequency", "CreatedAt")
                SELECT gen_random_uuid(), s."ClientId", s."Id", a."Id",
                       LEAST(14, GREATEST(1, s."WeeklyFrequency")), now()
                FROM vittanexo."Students" AS s
                JOIN vittanexo."Activities" AS a
                  ON a."ClientId" = s."ClientId" AND a."Name" = '{MigratedActivityName}'
                WHERE NOT EXISTS (
                    SELECT 1 FROM vittanexo."StudentActivities" AS e
                    WHERE e."StudentId" = s."Id" AND e."ActivityId" = a."Id");
                """);

            // 6. ActivityId obrigatório, índices, FKs e remoção das colunas antigas.
            // Se sobrar algum ActivityId nulo, o SET NOT NULL falha e a transação inteira é desfeita.
            foreach (var table in ActivityTables)
            {
                migrationBuilder.AlterColumn<Guid>(
                    name: "ActivityId",
                    schema: "vittanexo",
                    table: table,
                    type: "uuid",
                    nullable: false,
                    oldClrType: typeof(Guid),
                    oldType: "uuid",
                    oldNullable: true);
            }

            // O índice composto novo de Schedulings começa por ClientId e substitui o índice simples
            migrationBuilder.DropIndex(
                name: "IX_Schedulings_ClientId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_ClientId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_ClientId_ActivityId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots",
                columns: new[] { "ClientId", "ActivityId", "DayOfWeek", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_ActivityId",
                schema: "vittanexo",
                table: "AvailableSlots",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Schedulings_ClientId_ActivityId_ScheduledDate",
                schema: "vittanexo",
                table: "Schedulings",
                columns: new[] { "ClientId", "ActivityId", "ScheduledDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Schedulings_ActivityId",
                schema: "vittanexo",
                table: "Schedulings",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_Schedulings_ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulingSeries_ActivityId",
                schema: "vittanexo",
                table: "SchedulingSeries",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeBlocks_ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_Activities_ClientId_IsActive",
                schema: "vittanexo",
                table: "Activities",
                columns: new[] { "ClientId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_DefaultProfessionalId",
                schema: "vittanexo",
                table: "Activities",
                column: "DefaultProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Professionals_ClientId_IsActive",
                schema: "vittanexo",
                table: "Professionals",
                columns: new[] { "ClientId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentActivities_ActivityId",
                schema: "vittanexo",
                table: "StudentActivities",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentActivities_ClientId",
                schema: "vittanexo",
                table: "StudentActivities",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentActivities_StudentId_ActivityId",
                schema: "vittanexo",
                table: "StudentActivities",
                columns: new[] { "StudentId", "ActivityId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailableSlots_Activities_ActivityId",
                schema: "vittanexo",
                table: "AvailableSlots",
                column: "ActivityId",
                principalSchema: "vittanexo",
                principalTable: "Activities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailableSlots_Professionals_ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots",
                column: "ProfessionalId",
                principalSchema: "vittanexo",
                principalTable: "Professionals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Schedulings_Activities_ActivityId",
                schema: "vittanexo",
                table: "Schedulings",
                column: "ActivityId",
                principalSchema: "vittanexo",
                principalTable: "Activities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Schedulings_Professionals_ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings",
                column: "ProfessionalId",
                principalSchema: "vittanexo",
                principalTable: "Professionals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulingSeries_Activities_ActivityId",
                schema: "vittanexo",
                table: "SchedulingSeries",
                column: "ActivityId",
                principalSchema: "vittanexo",
                principalTable: "Activities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TimeBlocks_Activities_ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks",
                column: "ActivityId",
                principalSchema: "vittanexo",
                principalTable: "Activities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Os valores já estão no "Pilates" e nas Matrículas; as colunas antigas saem (decisão T-8)
            migrationBuilder.DropCheckConstraint(
                name: "CK_Clients_DefaultSlotCapacity",
                schema: "vittanexo",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "DefaultSlotCapacity",
                schema: "vittanexo",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "WeeklyFrequency",
                schema: "vittanexo",
                table: "Students");
        }

        /// <summary>
        /// Desfaz o esquema e recria as colunas removidas a partir dos dados novos, em vez de valores fixos:
        /// <list type="bullet">
        /// <item><c>Clients.DefaultSlotCapacity</c> recebe a lotação padrão da Atividade "Pilates" do Cliente;
        /// sem ela, a da Atividade ativa mais antiga, depois a de qualquer Atividade e, sem nenhuma, 1.</item>
        /// <item><c>Students.WeeklyFrequency</c> recebe a soma das Matrículas do Aluno em Atividades ativas,
        /// o mesmo total que a API mostra como frequência do Aluno. Sem Matrícula em Atividade ativa, recebe 0,
        /// que mantém o Aluno sem poder agendar, como acontece hoje.</item>
        /// </list>
        /// O que não volta: a separação por Atividade (todas as grades, agendamentos e séries do Cliente
        /// voltam a ser uma agenda só), as lotações padrão das outras Atividades, os Profissionais e os
        /// Responsáveis gravados nos Horários e nos agendamentos. Os Bloqueios de uma Atividade só passam
        /// a valer para o estúdio inteiro. Nenhum Horário, agendamento, série, Bloqueio ou Aluno é apagado.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 1. Colunas antigas, nulas até receberem os valores
            migrationBuilder.AddColumn<int>(
                name: "DefaultSlotCapacity",
                schema: "vittanexo",
                table: "Clients",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WeeklyFrequency",
                schema: "vittanexo",
                table: "Students",
                type: "integer",
                nullable: true);

            // 2. Valores a partir do "Pilates" e das Matrículas
            migrationBuilder.Sql($"""
                UPDATE vittanexo."Clients" AS c
                SET "DefaultSlotCapacity" = COALESCE((
                    SELECT LEAST(500, GREATEST(1, a."DefaultCapacity"))
                    FROM vittanexo."Activities" AS a
                    WHERE a."ClientId" = c."Id"
                    ORDER BY (lower(btrim(a."Name")) = lower('{MigratedActivityName}')) DESC,
                             a."IsActive" DESC, a."CreatedAt", a."Id"
                    LIMIT 1), 1);
                """);

            migrationBuilder.Sql("""
                UPDATE vittanexo."Students" AS s
                SET "WeeklyFrequency" = COALESCE((
                    SELECT sum(e."WeeklyFrequency")::integer
                    FROM vittanexo."StudentActivities" AS e
                    JOIN vittanexo."Activities" AS a ON a."Id" = e."ActivityId"
                    WHERE e."StudentId" = s."Id" AND a."IsActive"), 0);
                """);

            migrationBuilder.AlterColumn<int>(
                name: "DefaultSlotCapacity",
                schema: "vittanexo",
                table: "Clients",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "WeeklyFrequency",
                schema: "vittanexo",
                table: "Students",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Clients_DefaultSlotCapacity",
                schema: "vittanexo",
                table: "Clients",
                sql: "\"DefaultSlotCapacity\" BETWEEN 1 AND 500");

            // 3. FKs, tabelas, índices e colunas novas
            migrationBuilder.DropForeignKey(
                name: "FK_AvailableSlots_Activities_ActivityId",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailableSlots_Professionals_ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropForeignKey(
                name: "FK_Schedulings_Activities_ActivityId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropForeignKey(
                name: "FK_Schedulings_Professionals_ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropForeignKey(
                name: "FK_SchedulingSeries_Activities_ActivityId",
                schema: "vittanexo",
                table: "SchedulingSeries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeBlocks_Activities_ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks");

            migrationBuilder.DropTable(
                name: "StudentActivities",
                schema: "vittanexo");

            migrationBuilder.DropTable(
                name: "Activities",
                schema: "vittanexo");

            migrationBuilder.DropTable(
                name: "Professionals",
                schema: "vittanexo");

            migrationBuilder.DropIndex(
                name: "IX_TimeBlocks_ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks");

            migrationBuilder.DropIndex(
                name: "IX_SchedulingSeries_ActivityId",
                schema: "vittanexo",
                table: "SchedulingSeries");

            migrationBuilder.DropIndex(
                name: "IX_Schedulings_ActivityId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropIndex(
                name: "IX_Schedulings_ClientId_ActivityId_ScheduledDate",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropIndex(
                name: "IX_Schedulings_ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_ActivityId",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_ClientId_ActivityId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropIndex(
                name: "IX_AvailableSlots_ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropColumn(
                name: "ActivityId",
                schema: "vittanexo",
                table: "TimeBlocks");

            migrationBuilder.DropColumn(
                name: "ActivityId",
                schema: "vittanexo",
                table: "SchedulingSeries");

            migrationBuilder.DropColumn(
                name: "ActivityId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropColumn(
                name: "ProfessionalId",
                schema: "vittanexo",
                table: "Schedulings");

            migrationBuilder.DropColumn(
                name: "ActivityId",
                schema: "vittanexo",
                table: "AvailableSlots");

            migrationBuilder.DropColumn(
                name: "ProfessionalId",
                schema: "vittanexo",
                table: "AvailableSlots");

            // 4. Índices anteriores
            migrationBuilder.CreateIndex(
                name: "IX_Schedulings_ClientId",
                schema: "vittanexo",
                table: "Schedulings",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_ClientId_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots",
                columns: new[] { "ClientId", "DayOfWeek", "StartTime" });
        }
    }
}
