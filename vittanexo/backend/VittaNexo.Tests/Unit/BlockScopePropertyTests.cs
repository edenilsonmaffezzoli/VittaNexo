using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade do escopo dos Bloqueios calculado por
/// <see cref="ActivityRules.IsBlocked(DayOfWeek, TimeSpan, TimeSpan, Guid, IEnumerable{TimeBlock})"/>
/// e pela sobrecarga com o Horário, comparado com um modelo de referência independente
/// escrito a partir dos Requisitos 6.1, 6.2 e 6.4.
/// </summary>
public class BlockScopePropertyTests
{
    // Horários numa grade de 15 minutos entre 06:00 (índice 0) e 10:00 (índice 16)
    private const int MaxQuarter = 16;
    private static readonly TimeSpan GridStart = TimeSpan.FromHours(6);

    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday];

    private static readonly Guid[] ActivityIds =
    [
        Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Guid.Parse("22222222-2222-2222-2222-222222222222"),
        Guid.Parse("33333333-3333-3333-3333-333333333333")
    ];

    /// <summary>Bloqueio gerado. <see cref="Activity"/> nulo = estúdio inteiro.</summary>
    public sealed record BlockSpec(int Day, int Start, int End, int? Activity, bool Active)
    {
        public override string ToString() =>
            $"[{Days[Day]} {Fmt(Start)}-{Fmt(End)} ativ={(Activity is null ? "estúdio" : $"A{Activity}")} " +
            $"{(Active ? "ativo" : "inativo")}]";
    }

    /// <summary>Horário consultado e Bloqueios existentes.</summary>
    public sealed record Scenario(int Day, int Start, int End, int Activity, BlockSpec[] Blocks)
    {
        public override string ToString() =>
            $"horário={Days[Day]} {Fmt(Start)}-{Fmt(End)} ativ=A{Activity}; bloqueios=" +
            (Blocks.Length == 0 ? "nenhum" : string.Join(" ", Blocks.Select(b => b.ToString())));
    }

    private static string Fmt(int quarter) => (GridStart + TimeSpan.FromMinutes(quarter * 15)).ToString(@"hh\:mm");

    private static TimeSpan ToTime(int quarter) => GridStart + TimeSpan.FromMinutes(quarter * 15);

    private static int Clamp(int quarter) => Math.Clamp(quarter, 0, MaxQuarter);

    // Intervalo do Horário: início de 06:00 a 09:45 e fim depois do início, até 10:00
    private static readonly Gen<(int Start, int End)> SlotIntervalGen =
        from start in Gen.Choose(0, MaxQuarter - 1)
        from end in Gen.Choose(start + 1, MaxQuarter)
        select (start, end);

    // Ponto da grade com viés para as bordas do Horário (encostar e sobrepor por 15 minutos)
    private static Gen<int> PointNear(int slotStart, int slotEnd) =>
        Gen.OneOf(
            Gen.Elements(
                slotStart, slotEnd,
                Clamp(slotStart - 1), Clamp(slotStart + 1),
                Clamp(slotEnd - 1), Clamp(slotEnd + 1)),
            Gen.Choose(0, MaxQuarter));

    // Intervalo do Bloqueio a partir de dois pontos distintos; pontos iguais viram um intervalo de 15 minutos
    private static Gen<(int Start, int End)> BlockIntervalGen(int slotStart, int slotEnd) =>
        from a in PointNear(slotStart, slotEnd)
        from b in PointNear(slotStart, slotEnd)
        let other = a != b ? b : (a < MaxQuarter ? a + 1 : a - 1)
        select (Math.Min(a, other), Math.Max(a, other));

    private static Gen<BlockSpec> BlockGen(int slotStart, int slotEnd) =>
        from day in Gen.Choose(0, Days.Length - 1)
        from interval in BlockIntervalGen(slotStart, slotEnd)
        from activity in Gen.Elements<int?>(null, 0, 1, 2)
        from active in Gen.Elements(true, false)
        select new BlockSpec(day, interval.Start, interval.End, activity, active);

    private static readonly Gen<Scenario> ScenarioGen =
        from day in Gen.Choose(0, Days.Length - 1)
        from slot in SlotIntervalGen
        from activity in Gen.Choose(0, ActivityIds.Length - 1)
        from count in Gen.Choose(0, 10)
        from blocks in BlockGen(slot.Start, slot.End).ArrayOf(count)
        select new Scenario(day, slot.Start, slot.End, activity, blocks);

    // Modelo de referência: o Horário está bloqueado quando algum Bloqueio ativo, no mesmo dia,
    // do estúdio inteiro ou da mesma Atividade, cobre ao menos uma faixa de 15 minutos em comum.
    // A sobreposição é calculada pelas faixas cobertas, sem comparar os limites dos intervalos.
    private static bool Expected(Scenario s)
    {
        var slotQuarters = Enumerable.Range(s.Start, s.End - s.Start).ToHashSet();
        foreach (var b in s.Blocks)
        {
            if (!b.Active) continue;
            if (b.Day != s.Day) continue;
            if (b.Activity is not null && b.Activity != s.Activity) continue;
            if (Enumerable.Range(b.Start, b.End - b.Start).Any(slotQuarters.Contains))
                return true;
        }
        return false;
    }

    private static TimeBlock ToEntity(BlockSpec b) => new()
    {
        ClientId = Guid.Empty,
        ActivityId = b.Activity is null ? null : ActivityIds[b.Activity.Value],
        DayOfWeek = Days[b.Day],
        StartTime = ToTime(b.Start),
        EndTime = ToTime(b.End),
        Reason = "Bloqueio gerado",
        IsActive = b.Active
    };

    private static bool Check(Scenario s)
    {
        var expected = Expected(s);
        var blocks = s.Blocks.Select(ToEntity).ToList();
        var activityId = ActivityIds[s.Activity];

        // Sobrecarga com dia, intervalo e Atividade
        var byInterval = ActivityRules.IsBlocked(
            Days[s.Day], ToTime(s.Start), ToTime(s.End), activityId, blocks);

        // Sobrecarga com o Horário da grade; lotação e Responsável não podem influenciar
        var slot = new AvailableSlot
        {
            ClientId = Guid.Empty,
            ActivityId = activityId,
            DayOfWeek = Days[s.Day],
            StartTime = ToTime(s.Start),
            EndTime = ToTime(s.End),
            Capacity = 5,
            ProfessionalId = Guid.NewGuid()
        };
        var bySlot = ActivityRules.IsBlocked(slot, blocks);

        return byInterval == expected && bySlot == expected;
    }

    // Property 4: Escopo dos Bloqueios
    // **Validates: Requirements 6.1, 6.2, 6.4**
    [Property(MaxTest = 200)]
    public Property Property4_EscopoDosBloqueiosIgualAoModeloDeReferencia()
    {
        return Prop.ForAll(Arb.From(ScenarioGen), Check);
    }
}
