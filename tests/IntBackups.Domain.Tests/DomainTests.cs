using IntBackups.Domain;

namespace IntBackups.Domain.Tests;

[Trait("Task", "T01")]
public class ArchiveNamingTests
{
    [Theory]
    [InlineData(RunType.Manual, "WorldOffice_2026-12-13_manual")]
    [InlineData(RunType.Programado, "WorldOffice_2026-12-13_programado")]
    public void BaseName_follows_format(RunType type, string expected) =>
        Assert.Equal(expected, ArchiveNaming.BaseName("WorldOffice", new DateOnly(2026, 12, 13), type));

    [Fact]
    public void BaseName_sanitizes_invalid_characters() =>
        Assert.Equal("Datos-Abuelo-2_2026-01-05_manual",
            ArchiveNaming.BaseName(" Datos:Abuelo/2. ", new DateOnly(2026, 1, 5), RunType.Manual));

    [Fact]
    public void Names_sort_by_date()
    {
        var names = new[]
        {
            ArchiveNaming.BaseName("t", new DateOnly(2026, 12, 1), RunType.Programado),
            ArchiveNaming.BaseName("t", new DateOnly(2025, 3, 9), RunType.Manual),
            ArchiveNaming.BaseName("t", new DateOnly(2026, 2, 28), RunType.Manual),
        };
        var sorted = names.OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { names[1], names[2], names[0] }, sorted);
    }

    [Theory]
    [InlineData(1, "b.zip")]
    [InlineData(2, "b_2.zip")]
    [InlineData(10, "b_10.zip")]
    public void FileName_adds_sequence(int seq, string expected) =>
        Assert.Equal(expected, ArchiveNaming.FileName("b", seq));

    [Fact]
    public void FileName_rejects_sequence_below_one() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ArchiveNaming.FileName("b", 0));

    [Fact]
    public void FolderName_is_sanitized_task_name() =>
        Assert.Equal("Contabilidad-2026", ArchiveNaming.FolderName("Contabilidad?2026"));
}

[Trait("Task", "T02")]
public class OutcomeRulesTests
{
    private static DestinationResult Ok(string d) => new(d, true, d + "/x.zip", "aa", null);
    private static DestinationResult Bad(string d) => new(d, false, null, null, "no disponible");

    [Fact] public void All_ok_is_success() => Assert.Equal(RunOutcome.Success, OutcomeRules.Evaluate([Ok("C:"), Ok("D:"), Ok("E:")]));
    [Fact] public void Some_failed_is_warning() => Assert.Equal(RunOutcome.CompletedWithWarnings, OutcomeRules.Evaluate([Ok("C:"), Bad("E:")]));
    [Fact] public void All_failed_is_failed() => Assert.Equal(RunOutcome.Failed, OutcomeRules.Evaluate([Bad("C:"), Bad("E:")]));
    [Fact] public void Empty_is_failed() => Assert.Equal(RunOutcome.Failed, OutcomeRules.Evaluate([]));

    [Theory]
    [InlineData(null, TrafficLight.None)]
    [InlineData(RunOutcome.Success, TrafficLight.Green)]
    [InlineData(RunOutcome.CompletedWithWarnings, TrafficLight.Yellow)]
    [InlineData(RunOutcome.Failed, TrafficLight.Red)]
    public void Light_mapping(RunOutcome? outcome, TrafficLight light) => Assert.Equal(light, OutcomeRules.ToLight(outcome));

    [Fact]
    public void Messages_are_spanish_and_exact()
    {
        Assert.Equal("Cierra World Office para que se ejecute el respaldo", Messages.CloseProgram("World Office"));
        Assert.Equal("El respaldo \"WO\" no se pudo guardar en: E:\\, F:\\", Messages.DestinationsFailed("WO", ["E:\\", "F:\\"]));
        Assert.Equal("El respaldo \"WO\" falló: disco lleno", Messages.TaskFailed("WO", "disco lleno"));
    }
}

[Trait("Task", "T03")]
public class TaskValidationTests
{
    private static BackupTask Task(string name, string[] src, string[] dst) => new(Guid.NewGuid(), name, src, dst, new TimeOnly(18, 0));

    [Fact]
    public void Valid_task_has_no_issues() =>
        Assert.Empty(TaskValidation.Validate(Task("WO", [@"C:\Datos"], [@"D:\Copias", @"E:\", @"F:\Nube"])));

    [Fact]
    public void Any_number_of_destinations_is_allowed() =>
        Assert.Empty(TaskValidation.Validate(Task("WO", [@"C:\Datos"], Enumerable.Range(0, 25).Select(i => $@"D:\c{i}").ToArray())));

    [Fact]
    public void Missing_fields_are_reported()
    {
        var codes = TaskValidation.Validate(Task(" ", [], [])).Select(i => i.Code).ToHashSet();
        Assert.Equal(new HashSet<ValidationCode> { ValidationCode.NameRequired, ValidationCode.SourceRequired, ValidationCode.DestinationRequired }, codes);
    }

    [Theory]
    [InlineData(@"C:\Datos\Copias")]
    [InlineData(@"c:/datos/copias/")]
    [InlineData(@"C:\Datos")]
    [InlineData(@"C:\DATOS\")]
    public void Destination_inside_source_is_reported(string dest) =>
        Assert.Contains(TaskValidation.Validate(Task("WO", [@"C:\Datos"], [dest])), i => i.Code == ValidationCode.DestinationInsideSource);

    [Fact]
    public void Sibling_with_common_prefix_is_not_inside()
    {
        Assert.False(TaskValidation.IsSameOrInside(@"C:\Datos2", @"C:\Datos"));
        Assert.Empty(TaskValidation.Validate(Task("WO", [@"C:\Datos"], [@"C:\Datos2"])));
    }

    [Fact]
    public void Duplicate_destination_is_reported() =>
        Assert.Contains(TaskValidation.Validate(Task("WO", [@"C:\Datos"], [@"E:\Copias", @"e:\copias\"])), i => i.Code == ValidationCode.DuplicateDestination);
}

[Trait("Task", "T03")]
public class ScheduleTests
{
    private static readonly TimeOnly SixPm = new(18, 0);

    [Fact] public void Due_when_time_crossed() => Assert.True(Schedule.IsDue(SixPm, new DateTime(2026, 12, 13, 17, 59, 30), new DateTime(2026, 12, 13, 18, 0, 0)));
    [Fact] public void Not_due_before_time() => Assert.False(Schedule.IsDue(SixPm, new DateTime(2026, 12, 13, 17, 0, 0), new DateTime(2026, 12, 13, 17, 59, 59)));
    [Fact] public void Not_due_twice() => Assert.False(Schedule.IsDue(SixPm, new DateTime(2026, 12, 13, 18, 0, 0), new DateTime(2026, 12, 13, 18, 0, 30)));
    [Fact] public void Due_across_midnight() => Assert.True(Schedule.IsDue(new TimeOnly(0, 5), new DateTime(2026, 12, 13, 23, 59, 0), new DateTime(2026, 12, 14, 0, 6, 0)));
    [Fact] public void Not_due_when_clock_goes_back() => Assert.False(Schedule.IsDue(SixPm, new DateTime(2026, 12, 13, 18, 1, 0), new DateTime(2026, 12, 13, 17, 0, 0)));
    [Fact] public void Next_run_today() => Assert.Equal(new DateTime(2026, 12, 13, 18, 0, 0), Schedule.NextRun(SixPm, new DateTime(2026, 12, 13, 9, 0, 0)));
    [Fact] public void Next_run_tomorrow() => Assert.Equal(new DateTime(2026, 12, 14, 18, 0, 0), Schedule.NextRun(SixPm, new DateTime(2026, 12, 13, 18, 0, 0)));
}
