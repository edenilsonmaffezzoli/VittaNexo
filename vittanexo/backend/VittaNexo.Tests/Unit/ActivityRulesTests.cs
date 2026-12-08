using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class ActivityRulesTests
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bia = Guid.NewGuid();

    private static TimeSpan H(int hora, int minuto = 0) => new(hora, minuto, 0);

    private static Activity Atividade(string nome, Guid? padrao = null, int lotacao = 4) => new()
    {
        Name = nome,
        DefaultCapacity = lotacao,
        DefaultProfessionalId = padrao
    };

    private static AvailableSlot Horario(
        Activity atividade, DayOfWeek dia, TimeSpan inicio, TimeSpan fim,
        Guid? profissional = null, int? lotacao = null) => new()
    {
        ActivityId = atividade.Id,
        DayOfWeek = dia,
        StartTime = inicio,
        EndTime = fim,
        ProfessionalId = profissional,
        Capacity = lotacao
    };

    private static Dictionary<Guid, Activity> Mapa(params Activity[] atividades) =>
        atividades.ToDictionary(a => a.Id);

    private static Scheduling Aula(
        Guid atividadeId, DateTime data, TimeSpan inicio, TimeSpan fim,
        SchedulingStatus situacao = SchedulingStatus.Scheduled, Guid? alunoId = null) => new()
    {
        ActivityId = atividadeId,
        StudentId = alunoId ?? Guid.Empty,
        ScheduledDate = data,
        StartTime = inicio,
        EndTime = fim,
        Status = situacao
    };

    // ---------- Lotação e Responsável efetivos ----------

    [Fact]
    public void EffectiveCapacity_SemLotacaoPropria_UsaAPadraoDaAtividade()
    {
        var pilates = Atividade("Pilates", lotacao: 6);
        Assert.Equal(6, ActivityRules.EffectiveCapacity(Horario(pilates, DayOfWeek.Monday, H(8), H(9)), pilates));
    }

    [Fact]
    public void EffectiveCapacity_ComLotacaoPropria_TemPrioridade()
    {
        var pilates = Atividade("Pilates", lotacao: 6);
        Assert.Equal(2, ActivityRules.EffectiveCapacity(Horario(pilates, DayOfWeek.Monday, H(8), H(9), lotacao: 2), pilates));
    }

    [Fact]
    public void EffectiveProfessional_UsaOProprioOuOPadraoOuNulo()
    {
        var comPadrao = Atividade("Pilates", padrao: Ana);
        var semPadrao = Atividade("Massagem");

        Assert.Equal(Bia, ActivityRules.EffectiveProfessional(Horario(comPadrao, DayOfWeek.Monday, H(8), H(9), Bia), comPadrao));
        Assert.Equal(Ana, ActivityRules.EffectiveProfessional(Horario(comPadrao, DayOfWeek.Monday, H(8), H(9)), comPadrao));
        Assert.Null(ActivityRules.EffectiveProfessional(Horario(semPadrao, DayOfWeek.Monday, H(8), H(9)), semPadrao));
    }

    [Theory]
    [InlineData(8, 9, 9, 10, false)]  // encostados
    [InlineData(8, 10, 9, 11, true)]
    [InlineData(9, 10, 8, 11, true)]  // contido
    [InlineData(10, 11, 8, 9, false)]
    public void Overlaps_UsaIntervalosSemiabertos(int aIni, int aFim, int bIni, int bFim, bool esperado) =>
        Assert.Equal(esperado, ActivityRules.Overlaps(H(aIni), H(aFim), H(bIni), H(bFim)));

    // ---------- Conflitos da grade ----------

    [Fact]
    public void FindGridConflict_MesmaAtividadeSobreposta_Conflita()
    {
        var pilates = Atividade("Pilates");
        var existente = Horario(pilates, DayOfWeek.Monday, H(18), H(19));
        var candidato = new SlotCandidate(null, pilates.Id, DayOfWeek.Monday, H(18, 30), H(19, 30), null);

        var conflito = ActivityRules.FindGridConflict(candidato, [existente], Mapa(pilates));

        Assert.NotNull(conflito);
        Assert.Equal(GridConflictKind.SameActivity, conflito.Kind);
        Assert.Same(existente, conflito.Slot);
        Assert.Equal("Pilates", conflito.ActivityName);
    }

    [Fact]
    public void FindGridConflict_OutraAtividadeSemResponsavelEmComum_Aceita()
    {
        var pilates = Atividade("Pilates", padrao: Ana);
        var massagem = Atividade("Massagem", padrao: Bia);
        var existente = Horario(pilates, DayOfWeek.Monday, H(18), H(19));
        var candidato = new SlotCandidate(null, massagem.Id, DayOfWeek.Monday, H(18), H(19), Bia);

        Assert.Null(ActivityRules.FindGridConflict(candidato, [existente], Mapa(pilates, massagem)));
    }

    [Fact]
    public void FindGridConflict_OutraAtividadeAmbosSemResponsavel_Aceita()
    {
        var pilates = Atividade("Pilates");
        var massagem = Atividade("Massagem");
        var existente = Horario(pilates, DayOfWeek.Monday, H(18), H(19));
        var candidato = new SlotCandidate(null, massagem.Id, DayOfWeek.Monday, H(18), H(19), null);

        Assert.Null(ActivityRules.FindGridConflict(candidato, [existente], Mapa(pilates, massagem)));
    }

    [Fact]
    public void FindGridConflict_MesmoResponsavelPeloPadraoDoOutroHorario_Conflita()
    {
        var pilates = Atividade("Pilates");
        var massagem = Atividade("Massagem", padrao: Ana);
        var existente = Horario(massagem, DayOfWeek.Monday, H(18, 30), H(19, 20));
        var candidato = new SlotCandidate(null, pilates.Id, DayOfWeek.Monday, H(18), H(19), Ana);

        var conflito = ActivityRules.FindGridConflict(candidato, [existente], Mapa(pilates, massagem));

        Assert.NotNull(conflito);
        Assert.Equal(GridConflictKind.SameProfessional, conflito.Kind);
        Assert.Equal("Massagem", conflito.ActivityName);
        Assert.Equal(Ana, conflito.ProfessionalId);
    }

    [Fact]
    public void FindGridConflict_OutroDiaOuEncostado_NaoConflita()
    {
        var pilates = Atividade("Pilates", padrao: Ana);
        var slots = new[]
        {
            Horario(pilates, DayOfWeek.Tuesday, H(18), H(19)),
            Horario(pilates, DayOfWeek.Monday, H(17), H(18))
        };
        var candidato = new SlotCandidate(null, pilates.Id, DayOfWeek.Monday, H(18), H(19), Ana);

        Assert.Null(ActivityRules.FindGridConflict(candidato, slots, Mapa(pilates)));
    }

    [Fact]
    public void FindGridConflict_NaEdicao_IgnoraOProprioHorario()
    {
        var pilates = Atividade("Pilates", padrao: Ana);
        var existente = Horario(pilates, DayOfWeek.Monday, H(18), H(19));
        var edicao = new SlotCandidate(existente.Id, pilates.Id, DayOfWeek.Monday, H(18), H(19, 30), Ana);

        Assert.Null(ActivityRules.FindGridConflict(edicao, [existente], Mapa(pilates)));
    }

    [Fact]
    public void FindDefaultProfessionalConflict_NovoPadraoColideComOutraAtividade_Conflita()
    {
        var pilates = Atividade("Pilates");
        var massagem = Atividade("Massagem");
        var semProprio = Horario(pilates, DayOfWeek.Monday, H(18), H(19));
        var daAna = Horario(massagem, DayOfWeek.Monday, H(18, 30), H(19, 20), Ana);

        var conflito = ActivityRules.FindDefaultProfessionalConflict(
            pilates.Id, Ana, [semProprio, daAna], Mapa(pilates, massagem));

        Assert.NotNull(conflito);
        Assert.Equal(GridConflictKind.SameProfessional, conflito.Kind);
        Assert.Same(daAna, conflito.Slot);
        Assert.Same(semProprio, conflito.AffectedSlot);
        Assert.Equal("Massagem", conflito.ActivityName);
    }

    [Fact]
    public void FindDefaultProfessionalConflict_HorarioComResponsavelProprio_NaoMuda()
    {
        var pilates = Atividade("Pilates");
        var massagem = Atividade("Massagem");
        var comProprio = Horario(pilates, DayOfWeek.Monday, H(18), H(19), Bia);
        var daAna = Horario(massagem, DayOfWeek.Monday, H(18), H(19), Ana);

        Assert.Null(ActivityRules.FindDefaultProfessionalConflict(
            pilates.Id, Ana, [comProprio, daAna], Mapa(pilates, massagem)));
    }

    [Fact]
    public void FindDefaultProfessionalConflict_DuasAtividadesPassandoAoMesmoPadrao_UsaOPadraoAtualDaOutra()
    {
        // A Massagem já tem a Ana como padrão; o Pilates passar a ter a Ana colide com o horário sem Responsável próprio da Massagem.
        var pilates = Atividade("Pilates");
        var massagem = Atividade("Massagem", padrao: Ana);
        var slots = new[]
        {
            Horario(pilates, DayOfWeek.Friday, H(7), H(8)),
            Horario(massagem, DayOfWeek.Friday, H(7, 30), H(8, 30))
        };

        Assert.NotNull(ActivityRules.FindDefaultProfessionalConflict(pilates.Id, Ana, slots, Mapa(pilates, massagem)));
        Assert.Null(ActivityRules.FindDefaultProfessionalConflict(pilates.Id, Bia, slots, Mapa(pilates, massagem)));
        Assert.Null(ActivityRules.FindDefaultProfessionalConflict(pilates.Id, null, slots, Mapa(pilates, massagem)));
    }

    // ---------- Bloqueios ----------

    [Fact]
    public void IsBlocked_RespeitaEscopoSituacaoDiaEIntervalo()
    {
        var pilates = Guid.NewGuid();
        var massagem = Guid.NewGuid();
        TimeBlock Bloqueio(Guid? atividade, bool ativo = true, DayOfWeek dia = DayOfWeek.Monday) => new()
        {
            ActivityId = atividade,
            IsActive = ativo,
            DayOfWeek = dia,
            StartTime = H(12),
            EndTime = H(14)
        };

        Assert.True(ActivityRules.IsBlocked(DayOfWeek.Monday, H(13), H(15), pilates, [Bloqueio(null)]));
        Assert.True(ActivityRules.IsBlocked(DayOfWeek.Monday, H(13), H(15), pilates, [Bloqueio(pilates)]));
        Assert.False(ActivityRules.IsBlocked(DayOfWeek.Monday, H(13), H(15), pilates, [Bloqueio(massagem)]));
        Assert.False(ActivityRules.IsBlocked(DayOfWeek.Monday, H(13), H(15), pilates, [Bloqueio(null, ativo: false)]));
        Assert.False(ActivityRules.IsBlocked(DayOfWeek.Monday, H(13), H(15), pilates, [Bloqueio(null, dia: DayOfWeek.Tuesday)]));
        Assert.False(ActivityRules.IsBlocked(DayOfWeek.Monday, H(14), H(15), pilates, [Bloqueio(null)]));
    }

    [Fact]
    public void IsBlocked_DoHorario_UsaAAtividadeDele()
    {
        var pilates = Atividade("Pilates");
        var slot = Horario(pilates, DayOfWeek.Monday, H(12), H(13));
        var bloqueio = new TimeBlock { ActivityId = pilates.Id, DayOfWeek = DayOfWeek.Monday, StartTime = H(12), EndTime = H(13) };

        Assert.True(ActivityRules.IsBlocked(slot, [bloqueio]));
    }

    // ---------- Aulas_Futuras afetadas ----------

    [Fact]
    public void AffectedFutureBookings_SoAsNaoCanceladasFuturasDaAtividadeDiaEJanela()
    {
        var pilates = Guid.NewGuid();
        var massagem = Guid.NewGuid();
        var hoje = new DateTime(2026, 6, 10); // quarta-feira
        var quartaQueVem = new DateTime(2026, 6, 17);

        var hojeNaJanela = Aula(pilates, hoje, H(18), H(19));
        var futura = Aula(pilates, quartaQueVem, H(18), H(19));
        var aulas = new[]
        {
            hojeNaJanela,
            futura,
            Aula(pilates, new DateTime(2026, 6, 3), H(18), H(19)),                                  // passada
            Aula(pilates, quartaQueVem, H(18), H(19), SchedulingStatus.Cancelled),                  // cancelada
            Aula(massagem, quartaQueVem, H(18), H(19)),                                             // outra Atividade
            Aula(pilates, new DateTime(2026, 6, 18), H(18), H(19)),                                 // outro dia da semana
            Aula(pilates, quartaQueVem, H(18, 30), H(19, 30))                                       // outra janela
        };

        var afetadas = ActivityRules.AffectedFutureBookings(aulas, pilates, DayOfWeek.Wednesday, H(18), H(19), hoje.AddHours(15));

        Assert.Equal(2, afetadas.Count);
        Assert.Contains(hojeNaJanela, afetadas);
        Assert.Contains(futura, afetadas);
    }

    [Fact]
    public void AffectedFutureBookings_TransferidaContaComoAula()
    {
        var pilates = Guid.NewGuid();
        var hoje = new DateTime(2026, 6, 10);
        var transferida = Aula(pilates, hoje.AddDays(7), H(18), H(19), SchedulingStatus.Transferred);

        Assert.Single(ActivityRules.AffectedFutureBookings([transferida], pilates, DayOfWeek.Wednesday, H(18), H(19), hoje));
    }

    // ---------- Uso semanal ----------

    [Fact]
    public void WeeklyUsage_ContaSoOAlunoNaAtividadeDentroDaSemanaSemCanceladas()
    {
        var aluno = Guid.NewGuid();
        var outroAluno = Guid.NewGuid();
        var pilates = Guid.NewGuid();
        var massagem = Guid.NewGuid();
        var segunda = new DateTime(2026, 6, 8);

        var aulas = new[]
        {
            Aula(pilates, segunda, H(8), H(9), alunoId: aluno),
            Aula(pilates, segunda.AddDays(6).AddHours(20), H(8), H(9), alunoId: aluno), // domingo, ainda na Semana
            Aula(pilates, segunda.AddDays(7), H(8), H(9), alunoId: aluno),              // segunda seguinte
            Aula(pilates, segunda.AddDays(-1), H(8), H(9), alunoId: aluno),             // domingo anterior
            Aula(pilates, segunda.AddDays(2), H(8), H(9), SchedulingStatus.Cancelled, aluno),
            Aula(massagem, segunda.AddDays(2), H(8), H(9), alunoId: aluno),
            Aula(pilates, segunda.AddDays(2), H(8), H(9), alunoId: outroAluno)
        };

        Assert.Equal(2, ActivityRules.WeeklyUsage(aulas, aluno, pilates, segunda));
        Assert.Equal(1, ActivityRules.WeeklyUsage(aulas, aluno, massagem, segunda));
    }
}
