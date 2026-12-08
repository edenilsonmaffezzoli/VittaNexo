using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade da grade de Horários por Atividade. Uma grade em memória aplica as
/// operações do Cliente (criar, editar, trocar o Responsável próprio e trocar o Responsável_Padrão)
/// só quando <see cref="ActivityRules"/> não aponta conflito. Depois de cada operação, um modelo de
/// referência independente, escrito com índices inteiros e sem chamar <see cref="ActivityRules"/>,
/// confere o invariante da grade e se cada aceite ou recusa era o esperado.
/// </summary>
public class ActivityGridPropertyTests
{
    // Três Profissionais fixos; nas especificações, -1 representa "sem Responsável"
    private const int ProfessionalCount = 3;

    // Meias horas a partir das 06:00; o fim nunca passa das 12:00 (índice 12)
    private const int LastHalfHour = 12;

    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Tuesday];

    public enum OpKind
    {
        Criar,
        Editar,
        TrocarResponsavelProprio,
        TrocarResponsavelPadrao
    }

    /// <summary>
    /// Operação abstrata. Em Editar e TrocarResponsavelProprio, <see cref="Target"/> escolhe o
    /// Horário pelo resto da divisão pela quantidade atual; em Criar e TrocarResponsavelPadrao,
    /// escolhe a Atividade. Em Editar, <see cref="NewActivity"/> = -1 mantém a Atividade do Horário.
    /// </summary>
    public sealed record Op(
        OpKind Kind, int Target, int NewActivity, int Day, int Start, int Duration, int Professional)
    {
        public override string ToString() => Kind switch
        {
            OpKind.Criar => $"Criar(A{Target}, {Days[Day]}, {Time(Start)}-{Time(End(Start, Duration))}, R={Prof(Professional)})",
            OpKind.Editar => $"Editar(#{Target}, A={(NewActivity < 0 ? "mesma" : "A" + NewActivity)}, {Days[Day]}, {Time(Start)}-{Time(End(Start, Duration))}, R={Prof(Professional)})",
            OpKind.TrocarResponsavelProprio => $"TrocarProprio(#{Target}, R={Prof(Professional)})",
            _ => $"TrocarPadrao(A{Target}, R={Prof(Professional)})"
        };
    }

    public sealed record Scenario(int[] ActivityDefaults, Op[] Ops)
    {
        public override string ToString() =>
            $"padrões=[{string.Join(", ", ActivityDefaults.Select((p, i) => $"A{i}:{Prof(p)}"))}]; " +
            $"operações=[{string.Join("; ", Ops.Select(o => o.ToString()))}]";
    }

    private static string Prof(int p) => p < 0 ? "nenhum" : "P" + p;

    private static string Time(int half) => (TimeSpan.FromHours(6) + TimeSpan.FromMinutes(30 * half)).ToString(@"hh\:mm");

    private static int End(int start, int duration) => Math.Min(start + duration, LastHalfHour);

    private static TimeSpan ToTime(int half) => TimeSpan.FromHours(6) + TimeSpan.FromMinutes(30 * half);

    // ---------- Geradores ----------

    // Responsável: nenhum com mais peso, para exercitar Horários sem Responsável efetivo
    private static readonly Gen<int> ProfessionalGen = Gen.Elements(-1, -1, 0, 1, 2);

    private static Gen<Op> OpGen(int activityCount) =>
        from kind in Gen.Elements(
            OpKind.Criar, OpKind.Criar, OpKind.Criar,
            OpKind.Editar, OpKind.Editar,
            OpKind.TrocarResponsavelProprio,
            OpKind.TrocarResponsavelPadrao)
        from target in kind is OpKind.Criar or OpKind.TrocarResponsavelPadrao
            ? Gen.Choose(0, activityCount - 1)
            : Gen.Choose(0, 24)
        from newActivity in Gen.Choose(-1, activityCount - 1)
        from day in Gen.Choose(0, Days.Length - 1)
        from start in Gen.Choose(0, LastHalfHour - 1)
        from duration in Gen.Choose(1, 4)
        from professional in ProfessionalGen
        select new Op(kind, target, newActivity, day, start, duration, professional);

    private static readonly Gen<Scenario> ScenarioGen =
        from activityCount in Gen.Choose(1, 4)
        from defaults in ProfessionalGen.ArrayOf(activityCount)
        from opCount in Gen.Choose(1, 25)
        from ops in OpGen(activityCount).ArrayOf(opCount)
        select new Scenario(defaults, ops);

    // ---------- Modelo de referência (independente de ActivityRules) ----------

    /// <summary>Horário do modelo: Atividade, dia, início e fim em meias horas e Responsável próprio (-1 = nenhum).</summary>
    private sealed record RefSlot(Guid Id, int Activity, int Day, int Start, int End, int Own);

    private static int RefEffective(RefSlot s, int[] defaults) => s.Own >= 0 ? s.Own : defaults[s.Activity];

    /// <summary>Primeiro par de Horários que quebra o invariante da grade, ou nulo.</summary>
    private static string? RefViolation(IReadOnlyList<RefSlot> grid, int[] defaults)
    {
        for (var i = 0; i < grid.Count; i++)
        {
            for (var j = i + 1; j < grid.Count; j++)
            {
                var a = grid[i];
                var b = grid[j];
                if (a.Day != b.Day || a.Start >= b.End || b.Start >= a.End)
                    continue;

                if (a.Activity == b.Activity)
                    return $"mesma Atividade A{a.Activity}: {Days[a.Day]} {Time(a.Start)}-{Time(a.End)} e {Time(b.Start)}-{Time(b.End)}";

                var ea = RefEffective(a, defaults);
                if (ea >= 0 && ea == RefEffective(b, defaults))
                    return $"mesmo Responsável P{ea}: A{a.Activity} {Time(a.Start)}-{Time(a.End)} e A{b.Activity} {Time(b.Start)}-{Time(b.End)} ({Days[a.Day]})";
            }
        }

        return null;
    }

    // ---------- Verificação ----------

    private static void Check(Scenario scenario)
    {
        var professionals = Enumerable.Range(0, ProfessionalCount).Select(_ => Guid.NewGuid()).ToArray();
        var profIndex = professionals.Select((g, i) => (g, i)).ToDictionary(x => x.g, x => x.i);
        Guid? ToProf(int p) => p < 0 ? null : professionals[p];

        var activities = scenario.ActivityDefaults
            .Select((p, i) => new Activity { Name = "A" + i, DefaultCapacity = 4, DefaultProfessionalId = ToProf(p) })
            .ToArray();
        var activityIndex = activities.Select((a, i) => (a.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var activitiesById = activities.ToDictionary(a => a.Id);

        // Estado real (entidades) e estado do modelo, mantidos lado a lado
        var slots = new List<AvailableSlot>();
        var refGrid = new List<RefSlot>();
        var refDefaults = (int[])scenario.ActivityDefaults.Clone();

        for (var step = 0; step < scenario.Ops.Length; step++)
        {
            var op = scenario.Ops[step];
            var where = $"passo {step + 1} ({op})";

            // Grade e padrões que existiriam se a operação fosse aplicada sem checagem
            List<RefSlot> wouldBe;
            int[] wouldBeDefaults = refDefaults;
            bool accepted;
            RefSlot? candidateRef = null;

            switch (op.Kind)
            {
                case OpKind.Criar:
                {
                    var end = End(op.Start, op.Duration);
                    var activity = activities[op.Target];
                    var slot = new AvailableSlot
                    {
                        ActivityId = activity.Id,
                        DayOfWeek = Days[op.Day],
                        StartTime = ToTime(op.Start),
                        EndTime = ToTime(end),
                        ProfessionalId = ToProf(op.Professional)
                    };
                    candidateRef = new RefSlot(slot.Id, op.Target, op.Day, op.Start, end, op.Professional);
                    wouldBe = [.. refGrid, candidateRef];

                    var candidate = new SlotCandidate(null, slot.ActivityId, slot.DayOfWeek, slot.StartTime,
                        slot.EndTime, slot.ProfessionalId ?? activity.DefaultProfessionalId);
                    accepted = ActivityRules.FindGridConflict(candidate, slots, activitiesById) is null;
                    if (accepted)
                        slots.Add(slot);
                    break;
                }

                case OpKind.Editar:
                case OpKind.TrocarResponsavelProprio:
                {
                    if (slots.Count == 0)
                        continue; // sem Horário para editar

                    var index = op.Target % slots.Count;
                    var current = refGrid[index];
                    candidateRef = op.Kind == OpKind.Editar
                        ? new RefSlot(current.Id, op.NewActivity < 0 ? current.Activity : op.NewActivity,
                            op.Day, op.Start, End(op.Start, op.Duration), op.Professional)
                        : current with { Own = op.Professional };
                    wouldBe = [.. refGrid];
                    wouldBe[index] = candidateRef;

                    var activity = activities[candidateRef.Activity];
                    var candidate = new SlotCandidate(current.Id, activity.Id, Days[candidateRef.Day],
                        ToTime(candidateRef.Start), ToTime(candidateRef.End),
                        ToProf(candidateRef.Own) ?? activity.DefaultProfessionalId);
                    accepted = ActivityRules.FindGridConflict(candidate, slots, activitiesById) is null;
                    if (accepted)
                    {
                        var slot = slots[index];
                        slot.ActivityId = activity.Id;
                        slot.DayOfWeek = candidate.DayOfWeek;
                        slot.StartTime = candidate.Start;
                        slot.EndTime = candidate.End;
                        slot.ProfessionalId = ToProf(candidateRef.Own);
                    }
                    break;
                }

                default:
                {
                    var activity = activities[op.Target];
                    wouldBe = refGrid;
                    wouldBeDefaults = (int[])refDefaults.Clone();
                    wouldBeDefaults[op.Target] = op.Professional;

                    accepted = ActivityRules.FindDefaultProfessionalConflict(
                        activity.Id, ToProf(op.Professional), slots, activitiesById) is null;
                    if (accepted)
                        activity.DefaultProfessionalId = ToProf(op.Professional);
                    break;
                }
            }

            // (2) Recusa exatamente quando a grade resultante quebraria o invariante
            var violation = RefViolation(wouldBe, wouldBeDefaults);
            Assert.True(accepted == (violation is null),
                accepted
                    ? $"{where}: aceita, mas criaria conflito ({violation})"
                    : $"{where}: recusada, mas a grade resultante não teria conflito");

            // (3) Sobreposição só com outras Atividades sem Responsável em comum é sempre aceita
            if (candidateRef is not null)
            {
                var overlapping = wouldBe
                    .Where(s => s.Id != candidateRef.Id && s.Day == candidateRef.Day
                        && s.Start < candidateRef.End && candidateRef.Start < s.End)
                    .ToList();
                var candidateEffective = RefEffective(candidateRef, wouldBeDefaults);
                var onlyCompatible = overlapping.Count > 0 && overlapping.All(s =>
                    s.Activity != candidateRef.Activity
                    && (candidateEffective < 0 || RefEffective(s, wouldBeDefaults) != candidateEffective));
                if (onlyCompatible && RefViolation(wouldBe.Where(s => s.Id != candidateRef.Id).ToList(), wouldBeDefaults) is null)
                    Assert.True(accepted, $"{where}: sobreposição com outras Atividades sem Responsável em comum foi recusada");
            }

            if (accepted)
            {
                refGrid = wouldBe;
                refDefaults = wouldBeDefaults;
            }

            // Estado real convertido para o modelo, lido das entidades
            var actual = slots
                .Select(s => new RefSlot(
                    s.Id,
                    activityIndex[s.ActivityId],
                    Array.IndexOf(Days, s.DayOfWeek),
                    (int)((s.StartTime - TimeSpan.FromHours(6)).TotalMinutes / 30),
                    (int)((s.EndTime - TimeSpan.FromHours(6)).TotalMinutes / 30),
                    s.ProfessionalId is { } p ? profIndex[p] : -1))
                .ToList();
            var actualDefaults = activities
                .Select(a => a.DefaultProfessionalId is { } p ? profIndex[p] : -1)
                .ToArray();

            Assert.True(actual.SequenceEqual(refGrid), $"{where}: grade real diferente do modelo");
            Assert.True(actualDefaults.SequenceEqual(refDefaults), $"{where}: padrões reais diferentes do modelo");

            // (1) Invariante da grade depois de cada operação
            var broken = RefViolation(actual, actualDefaults);
            Assert.True(broken is null, $"{where}: grade com conflito ({broken})");
        }
    }

    // Property 1: Grade sem sobreposição na mesma Atividade nem Profissional em dois lugares
    // **Validates: Requirements 4.5, 4.6, 4.7, 4.8, 4.9**
    [Property(MaxTest = 200)]
    public Property Property1_GradeSemSobreposicaoNaMesmaAtividadeNemProfissionalEmDoisLugares()
    {
        return Prop.ForAll(Arb.From(ScenarioGen), Check);
    }
}
