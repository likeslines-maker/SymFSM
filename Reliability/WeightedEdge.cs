namespace SymFSM.Reliability;

/// <summary>
/// Тип семантической связи между событиями.
/// </summary>
public enum RelationType
{
    Cause,
    Support,
    Record,
    Contradict
}

/// <summary>
/// Ребро графа с семантикой надёжности.
/// Расширяет структуру SymFSM (int[][] succ) дополнительными атрибутами:
///   - Reliability  — надёжность ребра R ∈ [0,1]
///   - Consistency  — согласованность наблюдателей ∈ [0,1]
///   - Time         — время создания
///   - Observer     — источник (id наблюдателя)
///   - Type         — тип связи (Cause/Support/Record/Contradict)
///   - IsContradiction — флаг противоречия
/// </summary>
public sealed class WeightedEdge
{
    public int From { get; init; }
    public int To { get; init; }
    public double Reliability { get; init; } = 1.0;
    public double Consistency { get; init; } = 1.0;
    public int Time { get; init; }
    public int Observer { get; init; } = -1;
    public RelationType Type { get; init; } = RelationType.Cause;
    public bool IsContradiction { get; init; }

    public override string ToString()
        => $"{From} -> {To} [{Type}] R={Reliability:F3} C={Consistency:F3} t={Time} obs={Observer}";
}